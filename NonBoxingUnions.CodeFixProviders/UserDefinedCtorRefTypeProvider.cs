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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UserDefinedCtorRefTypeProvider)), Shared]
internal sealed class UserDefinedCtorRefTypeProvider : CodeFixProvider
{
	public override ImmutableArray<string> FixableDiagnosticIds => [NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn.Id];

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
				title: "Change to 'in'",
				createChangedDocument: token => ReplaceRefTypeParameter(context.Document, root, constructor.ParameterList, token),
				equivalenceKey: nameof(UserDefinedCtorRefTypeProvider)),
			diagnostic);
	}

	private static Task<Document> ReplaceRefTypeParameter(
		Document document,
		SyntaxNode root,
		ParameterListSyntax parameters,
		CancellationToken _)
	{
		ParameterListSyntax newParameters = parameters.ReplaceNodes(
			parameters.Parameters.Where(p =>
				p.Modifiers.Any(SyntaxKind.OutKeyword) ||
				p.Modifiers.Any(SyntaxKind.RefKeyword) ||
				p.Modifiers.Any(SyntaxKind.ReadOnlyKeyword)),
			(oldNode, newNode) =>
			{
				SyntaxToken inToken = SyntaxFactory.Token(
					newNode.GetLeadingTrivia(),
					SyntaxKind.InKeyword,
					newNode.Modifiers.Last().TrailingTrivia);

				return newNode.WithModifiers(SyntaxFactory.TokenList(inToken));
			});

		root = root.ReplaceNode(parameters, newParameters);
		return Task.FromResult(document.WithSyntaxRoot(root));
	}
}
