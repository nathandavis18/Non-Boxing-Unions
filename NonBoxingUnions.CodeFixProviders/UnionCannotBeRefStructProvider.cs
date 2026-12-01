using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NonBoxingUnions.Shared;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NonBoxingUnions.CodeFixProviders;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnionCannotBeRefStructProvider)), Shared]
internal sealed class UnionCannotBeRefStructProvider : CodeFixProvider
{
	public override ImmutableArray<string> FixableDiagnosticIds => [NonBoxingUnionDiagnostics.UnionCannotBeRefStruct.Id];

	public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

	public override async Task RegisterCodeFixesAsync(CodeFixContext context)
	{
		SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
		if (root is null)
			return;

		Diagnostic diagnostic = context.Diagnostics[0];
		SyntaxNode? node = root.FindNode(diagnostic.Location.SourceSpan);

		StructDeclarationSyntax? structDeclaration = node.FirstAncestorOrSelf<StructDeclarationSyntax>();
		if (structDeclaration is null)
			return;

		context.RegisterCodeFix(
			CodeAction.Create(
				title: "Remove 'ref' modifier",
				createChangedDocument: token => RemoveRefModifier(context.Document, root, structDeclaration, token),
				equivalenceKey: nameof(UnionCannotBeRefStructProvider)),
			diagnostic);
	}

	private static Task<Document> RemoveRefModifier(
		Document document,
		SyntaxNode root,
		StructDeclarationSyntax structDeclaration,
		CancellationToken _)
	{
		if (!structDeclaration.Modifiers.Any(SyntaxKind.RefKeyword))
			return Task.FromResult(document);

		SyntaxTokenList newModifiers = SyntaxFactory.TokenList(structDeclaration.Modifiers.Where(m => !m.IsKind(SyntaxKind.RefKeyword)));
		SyntaxNode newRoot = root.ReplaceNode(structDeclaration, structDeclaration.WithModifiers(newModifiers));
		return Task.FromResult(document.WithSyntaxRoot(newRoot));
	}
}
