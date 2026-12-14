using Microsoft.CodeAnalysis;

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
            if (field.TypeInfo.UserDefined?.IsScoped is true)
            {
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UnionInvalidType,
                    field.TypeInfo.Location.ToLocation(compilation),
                    $"Cannot use 'scoped' on a union type"));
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

    internal static bool HasConstructorDiagnositcData(TypeModel source, IEnumerable<IMethodSymbol> ctors, Compilation compilation, ref IReadOnlyList<DiagnosticData> diagnostics)
    {
        List<DiagnosticData> tmpDiagnostics = [.. diagnostics];

        foreach (IMethodSymbol ctor in ctors)
        {
            if (ctor.DeclaredAccessibility is not Accessibility.Public)
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic,
                    ctor.Locations.FirstOrDefault() ?? Location.None,
                    MessageFormatArguments: source.Name));

            if (ctor.Parameters.Length != 1)
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UserDefinedCtorMustOnlyAcceptSingleArgument,
                    ctor.Locations.FirstOrDefault() ?? Location.None,
                    MessageFormatArguments: source.Name));

            if (!ctor.IsPartialDefinition)
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial,
                    ctor.Locations.FirstOrDefault() ?? Location.None,
                    MessageFormatArguments: source.Name));

            if (ctor.Parameters.Length == 1 && !(Helpers.ContainsOpenTypeParameter(ctor.Parameters[0].Type) || ctor.Parameters[0].Type.Equals(compilation.DynamicType, SymbolEqualityComparer.Default)))
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UserDefinedCtorShouldOnlyContainGenericType,
                    ctor.Locations.FirstOrDefault() ?? Location.None));

            if (ctor.Parameters.Length == 1 && ctor.Parameters[0].RefKind is not RefKind.In and not RefKind.None)
                tmpDiagnostics.Add(new DiagnosticData(
                    NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn,
                    ctor.Locations.FirstOrDefault() ?? Location.None,
                    MessageFormatArguments: source.Name));
        }

        diagnostics = tmpDiagnostics;
        return diagnostics.Count > 0;
    }
}
