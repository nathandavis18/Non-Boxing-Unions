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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UserDefinedCtorMustBePartialProvider)), Shared]
internal sealed class UserDefinedCtorMustBePartialProvider : CodeFixProvider
{
	public override ImmutableArray<string> FixableDiagnosticIds => [NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial.Id];

	public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

	public override async Task RegisterCodeFixesAsync(CodeFixContext context)
	{
		SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
		if (root is null)
			return;

		Diagnostic diagnostic = context.Diagnostics[0];
		SyntaxNode? node = root.FindNode(diagnostic.Location.SourceSpan);

		ConstructorDeclarationSyntax? constructor = node.FirstAncestorOrSelf<ConstructorDeclarationSyntax>();
		if (constructor is null)
			return;

		context.RegisterCodeFix(
			CodeAction.Create(
				title: "Make constructor partial",
				createChangedDocument: token => AddModifiersAsync(context.Document, root, constructor, token),
				equivalenceKey: nameof(UserDefinedCtorMustBePartialProvider)),
			diagnostic);
	}

	private static Task<Document> AddModifiersAsync(
		Document document,
		SyntaxNode root,
		ConstructorDeclarationSyntax constructor,
		CancellationToken _)
	{
		if (constructor.Modifiers.Any(SyntaxKind.PartialKeyword) && constructor.Body is null && constructor.ExpressionBody is null)
			return Task.FromResult(document);

		ConstructorDeclarationSyntax modifiedCtor = constructor.Modifiers.Any(SyntaxKind.PartialKeyword) ? constructor :
			constructor.AddModifiers(SyntaxFactory.Token(SyntaxKind.PartialKeyword));

		root = root.ReplaceNode(constructor, modifiedCtor.WithBody(null)
														 .WithExpressionBody(null)
														 .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken)));
		return Task.FromResult(document.WithSyntaxRoot(root));
	}
}