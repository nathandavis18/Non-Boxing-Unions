using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using NonBoxingUnions.Shared;
using System.Collections.Immutable;

namespace NonBoxingUnions.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class NonBoxingUnionAttributeAnalyzer : DiagnosticAnalyzer
{
    private static readonly SymbolDisplayFormat Format = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.None);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        NonBoxingUnionDiagnostics.DuplicateUnionTypeRule,
        NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule,
        NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid,
        NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid,
        NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic,
        NonBoxingUnionDiagnostics.UserDefinedCtorMustOnlyAcceptSingleArgument,
        NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial,
        NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn,
        NonBoxingUnionDiagnostics.MultipleAttributesNotAllowed,
        NonBoxingUnionDiagnostics.UnionInvalidType,
        NonBoxingUnionDiagnostics.UserDefinedCtorShouldOnlyContainGenericType,
        NonBoxingUnionDiagnostics.RedundantDefaultRule,
    ];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterSymbolAction(AnalyzeAttributeForErrors, SymbolKind.NamedType);
        context.RegisterSyntaxNodeAction(AnalyzeAttributeArgument, SyntaxKind.AttributeArgument);
    }

    private static void AnalyzeAttributeArgument(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not AttributeArgumentSyntax { NameEquals.Name.Identifier.ValueText: Constants.EnableStructPacking or Constants.EnableStrictTypeCheck } argument)
            return;

        string argName = argument.NameEquals.Name.Identifier.ValueText;
        if (argument.Parent?.Parent is not AttributeSyntax attributeSyntax)
            return;

        if (context.SemanticModel.GetTypeInfo(attributeSyntax, context.CancellationToken).Type is not ITypeSymbol namedSymbol)
            return;

        if (namedSymbol.ToDisplayString(Format) != $"{Constants.AttributeNamespace}.{Constants.AttributeName}")
            return;

        Optional<object?> constantValue = context.SemanticModel.GetConstantValue(argument.Expression, context.CancellationToken);

        if (constantValue is { HasValue: true, Value: false })
        {
            context.ReportDiagnostic(Diagnostic.Create(
                NonBoxingUnionDiagnostics.RedundantDefaultRule,
                argument.GetLocation(),
                argName,
                "false"));
        }
    }

    private static void AnalyzeAttributeForErrors(SymbolAnalysisContext context)
    {
        if (context.Symbol is not INamedTypeSymbol type)
            return;

        AttributeData? attribute = null;
        foreach (AttributeData tmp in type.GetAttributes())
        {
            if (tmp.AttributeClass?.ToDisplayString(Format) == $"{Constants.AttributeNamespace}.{Constants.AttributeName}")
            {
                attribute = tmp;
                break;
            }
        }

        if (attribute is null)
            return;

        TypeModel model = Helpers.GetTypeModelForUnion(attribute, type, context.Compilation, false, false);
        IEnumerable<IMethodSymbol> ctors = type.InstanceConstructors.Where(c => !c.IsImplicitlyDeclared && !c.DeclaringSyntaxReferences.Any(r => r.SyntaxTree.FilePath.EndsWith(".g.cs")));
        bool hasDiagnostics = !ModelVerification.IsModelValid(model, context.Compilation, out IReadOnlyList<DiagnosticData> diagnostics);
        hasDiagnostics |= ModelVerification.HasConstructorDiagnositcData(model, ctors, context.Compilation, ref diagnostics);
        if (!hasDiagnostics)
            return;

        foreach (DiagnosticData diagnostic in diagnostics)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                diagnostic.Descriptor,
                diagnostic.Location,
                diagnostic.MessageFormatArguments));
        }
    }
}
