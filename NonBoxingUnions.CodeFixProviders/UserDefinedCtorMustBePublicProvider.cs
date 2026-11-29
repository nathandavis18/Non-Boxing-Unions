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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UserDefinedCtorMustBePublicProvider)), Shared]
internal sealed class UserDefinedCtorMustBePublicProvider : CodeFixProvider
{
	public override ImmutableArray<string> FixableDiagnosticIds => [NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic.Id];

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
				title: "Make constructor public",
				createChangedDocument: token => AddModifiersAsync(context.Document, root, constructor, token),
				equivalenceKey: nameof(UserDefinedCtorMustBePublicProvider)),
			diagnostic);
	}

	private static Task<Document> AddModifiersAsync(
		Document document,
		SyntaxNode root,
		ConstructorDeclarationSyntax constructor,
		CancellationToken _)
	{
		SyntaxTokenList modifiers = constructor.Modifiers;
		SyntaxToken publicToken = SyntaxFactory.Token(SyntaxKind.PublicKeyword);

		if (modifiers.Any(SyntaxKind.PublicKeyword))
			return Task.FromResult(document);

		if (modifiers.Any(SyntaxKind.PrivateKeyword) || modifiers.Any(SyntaxKind.InternalKeyword) || modifiers.Any(SyntaxKind.ProtectedKeyword) || modifiers.Any(SyntaxKind.FileKeyword))
			modifiers = modifiers.Replace(modifiers.First(m =>
				m.IsKind(SyntaxKind.PrivateKeyword) || m.IsKind(SyntaxKind.InternalKeyword) || m.IsKind(SyntaxKind.ProtectedKeyword) || m.IsKind(SyntaxKind.FileKeyword)), publicToken);
		else
			modifiers = modifiers.Insert(0, publicToken);

		root = root.ReplaceNode(constructor, constructor.WithModifiers(modifiers));
		return Task.FromResult(document.WithSyntaxRoot(root));
	}
}