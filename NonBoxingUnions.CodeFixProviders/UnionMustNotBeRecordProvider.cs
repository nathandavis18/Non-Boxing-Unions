using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NonBoxingUnions.Shared;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;

namespace NonBoxingUnions.CodeFixProviders;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnionMustNotBeRecordProvider)), Shared]
internal sealed class UnionMustNotBeRecordProvider : CodeFixProvider
{
	public override ImmutableArray<string> FixableDiagnosticIds => [NonBoxingUnionDiagnostics.UnionMustNotBeRecordType.Id];

	public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

	public override async Task RegisterCodeFixesAsync(CodeFixContext context)
	{
		SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
		if (root is null)
			return;

		Diagnostic diagnostic = context.Diagnostics[0];
		SyntaxNode? node = root.FindNode(diagnostic.Location.SourceSpan);

		RecordDeclarationSyntax? type = node.FirstAncestorOrSelf<RecordDeclarationSyntax>();
		if (type is null)
			return;

		context.RegisterCodeFix(
			CodeAction.Create(
				title: "Remove Record Keyword",
				createChangedDocument: token => RemoveRecordType(context.Document, root, type, token),
				equivalenceKey: nameof(UnionMustNotBeRecordProvider)),
			diagnostic);
	}

	private static Task<Document> RemoveRecordType(
		Document document,
		SyntaxNode root,
		TypeDeclarationSyntax type,
		CancellationToken _)
	{
		if (type is not RecordDeclarationSyntax record)
			return Task.FromResult(document);

		root = root.ReplaceNode(type, SyntaxFactory.StructDeclaration(
				record.AttributeLists,
				record.Modifiers,
				SyntaxFactory.Token(
					record.Keyword.LeadingTrivia,
					SyntaxKind.StructKeyword,
					record.Keyword.TrailingTrivia),
				record.Identifier,
				record.TypeParameterList,
				record.BaseList,
				record.ConstraintClauses,
				record.OpenBraceToken,
				record.Members,
				record.CloseBraceToken,
				record.SemicolonToken)
			.WithLeadingTrivia(record.GetLeadingTrivia())
			.WithTrailingTrivia(record.GetTrailingTrivia()));

		return Task.FromResult(document.WithSyntaxRoot(root));
	}
}