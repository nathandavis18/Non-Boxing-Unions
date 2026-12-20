using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NonBoxingUnions.Shared;

internal readonly record struct DiagnosticData(DiagnosticDescriptor Descriptor, Location Location, params string[] MessageFormatArguments);

internal static class ModelVerification
{
    internal static bool IsModelValid(TypeModel source, Compilation? compilation, out IReadOnlyList<DiagnosticData> diagnostics)
    {
        List<DiagnosticData> tmpDiagnostics = [];

        foreach (FieldInfo field in source.Parameters)
        {
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.Null))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use 'null' as a union type"));
                continue;
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.UnboundGeneric))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use unbounded generic '{field.TypeInfo.MinimallyQualifiedName}' as a union type"));
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.RefStruct))
            {
                string? additionalInfo = field.TypeInfo.Type is FieldType.Generic or FieldType.GenericReference or FieldType.GenericStruct ? "potential " : null;
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use {additionalInfo}ref struct '{field.TypeInfo.MinimallyQualifiedName}' as a union type"));
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.Void))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use '{field.TypeInfo.MinimallyQualifiedName}' as a union type"));
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.FileLocal))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use file-local type '{field.TypeInfo.MinimallyQualifiedName}' in a NonBoxingUnion"));
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.Pointer))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use pointer type '{field.TypeInfo.MinimallyQualifiedName}' in a union"));
            }
            if (field.TypeInfo.InvalidTypes.HasFlag(InvalidTypes.Static))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use static type '{field.TypeInfo.MinimallyQualifiedName}' in a union"));
            }
        }

        foreach (DuplicateType duplicate in source.DuplicateTypes)
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.DuplicateUnionTypeRule,
                duplicate.Location.ToLocation(compilation),
                source.Name));
        }

        foreach (ContainingType containingType in source.ContainingTypes)
        {
            if (!containingType.Qualifiers.HasFlag(TypeDeclarationQualifiers.Partial))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid,
                    containingType.Location.ToLocation(compilation),
                    source.Name,
                    "be declared as partial"));
            }
            if (containingType.Qualifiers.HasFlag(TypeDeclarationQualifiers.FileLocal))
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid,
                    containingType.Location.ToLocation(compilation),
                    source.Name,
                    "not be file local"));
            }
        }

        if (source.HasMultipleAttributes)
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.MultipleAttributesNotAllowed,
                source.Location.ToLocation(compilation),
                source.Name));
        }

        if (source.Parameters.IsDefaultOrEmpty)
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule,
                source.Location.ToLocation(compilation),
                source.Name));
        }

        if (source.Qualifiers.HasFlag(TypeDeclarationQualifiers.RefStruct))
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid,
                source.Location.ToLocation(compilation),
                source.Name,
                "not be a 'ref struct'"));
        }

        if (!source.Qualifiers.HasFlag(TypeDeclarationQualifiers.Partial))
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid,
                source.Location.ToLocation(compilation),
                source.Name,
                "be declared as 'partial'"));
        }

        if (source.Qualifiers.HasFlag(TypeDeclarationQualifiers.Record))
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid,
                source.Location.ToLocation(compilation),
                source.Name,
                "not be a 'record'"));
        }

        if (source.Qualifiers.HasFlag(TypeDeclarationQualifiers.FileLocal))
        {
            tmpDiagnostics.Add(new DiagnosticData(
                NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid,
                source.Location.ToLocation(compilation),
                source.Name,
                "not be file local"));
        }

        diagnostics = tmpDiagnostics;
        return diagnostics.Count == 0;
    }

    internal static bool HasConstructorDiagnositcData(TypeModel source, INamedTypeSymbol symbol, Compilation compilation, ref IReadOnlyList<DiagnosticData> diagnostics)
    {
        List<DiagnosticData> tmpDiagnostics = [.. diagnostics];
        HashSet<IMethodSymbol> caseTypes = [with(SymbolEqualityComparer.Default), .. symbol.InstanceConstructors.Where(c => IsGeneratedByThisGenerator(c, Helpers.GetFileHintName(source)))];

        foreach (IMethodSymbol ctor in symbol.InstanceConstructors)
        {
            if (ctor.IsImplicitlyDeclared)
                continue;

            if (caseTypes.Contains(ctor))
            {
                if (ctor.Parameters.Length == 1 && ctor.Parameters[0].RefKind is not RefKind.None and not RefKind.In)
                {
                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        ctor.Locations.FirstOrDefault() ?? Location.None,
                        "Case type constructor parameters can only be declared as `in` or by value"));
                }
            }
            else
            {
                UserDefinedConstructor userDefined = GetUserDefinedCtor(ctor, compilation, caseTypes);
                if (userDefined.IsPrimary)
                {
                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        ctor.Locations.FirstOrDefault() ?? Location.None,
                        "Primary Constructors are not allowed with NonBoxingUnions"));
                }
                if (userDefined.IsPartial)
                {
                    string? publicPrefix = ctor.DeclaredAccessibility is not Accessibility.Public ? "be public and " : null;
                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        ctor.Locations.FirstOrDefault() ?? Location.None,
                        $"Partial constructors must either have an implementation that calls a case type constructor or must {publicPrefix}only have a single parameter"));
                }
                if (!userDefined.IsPartial && !userDefined.CallsCaseTypeCtor)
                {
                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        ctor.Locations.FirstOrDefault() ?? Location.None,
                        "User defined constructors must call one of the case type constructors"));
                }
            }
        }

        diagnostics = tmpDiagnostics;
        return diagnostics.Count > 0;
    }

    private static UserDefinedConstructor GetUserDefinedCtor(IMethodSymbol ctor, Compilation compilation, HashSet<IMethodSymbol> caseTypes)
    {
        bool isPartial = ctor.IsPartialDefinition && ctor.PartialImplementationPart is null;
        bool isPrimary = IsPrimaryConstructor(ctor);

        ConstructorInitializerSyntax? initializer = null;
        IMethodSymbol? target = ctor;
        do
        {
            IMethodSymbol implementation = NormalizeConstructor(target);

            ConstructorDeclarationSyntax? declaration = implementation.DeclaringSyntaxReferences
                .Select(r => r.GetSyntax())
                .OfType<ConstructorDeclarationSyntax>()
                .FirstOrDefault(d => d.Body is not null || d.ExpressionBody is not null);
            initializer = declaration?.Initializer;

            if (initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) is not true)
                break;

            SemanticModel semanticModel = compilation.GetSemanticModel(initializer.SyntaxTree);
            SymbolInfo info = semanticModel.GetSymbolInfo(initializer);
            target = info.Symbol as IMethodSymbol;
        } while (target is not null && !caseTypes.Contains(target));

        if (target is not null && caseTypes.Contains(target))
            return new UserDefinedConstructor(false, false, true, null);
        return new UserDefinedConstructor(isPartial, isPrimary, false, null);
    }

    private static IMethodSymbol NormalizeConstructor(IMethodSymbol constructor)
    {
        constructor = constructor.OriginalDefinition;
        return constructor.PartialImplementationPart ?? constructor;
    }

    private static bool IsPrimaryConstructor(IMethodSymbol ctor) =>
        ctor.MethodKind == MethodKind.Constructor && !ctor.IsImplicitlyDeclared && ctor.DeclaringSyntaxReferences.Any(r =>
            r.GetSyntax() is TypeDeclarationSyntax { ParameterList: not null });

    private static bool IsGeneratedByThisGenerator(IMethodSymbol ctor, string hintName)
    {
        ctor = NormalizeConstructor(ctor);
        return ctor.DeclaringSyntaxReferences.Any(r =>
        {
            string path = r.SyntaxTree.FilePath;
            return path == hintName || path.EndsWith($"\\{hintName}", StringComparison.Ordinal) || path.EndsWith($"/{hintName}", StringComparison.Ordinal);
        });
    }
}
