using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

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
        string hintName = Helpers.GetFileHintName(source);

        HashSet<IMethodSymbol> caseTypes = [with(SymbolEqualityComparer.Default), .. symbol.InstanceConstructors.Where(c => IsGeneratedByThisGenerator(c, hintName))];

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
                if (ctor.Parameters.Length == 1 && ctor.DeclaredAccessibility is Accessibility.Public)
                {
                    // This just means there was an otherwise invalid parameter, such as a ref struct. Don't give false information about this being an invalid constructor declaration,
                    // just set off the analyzer error for an invalid case type.
                    if (ctor.OriginalDefinition.IsPartialDefinition && ctor.OriginalDefinition.PartialImplementationPart is null)
                        continue;

                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        ctor.Locations.FirstOrDefault() ?? Location.None,
                        "Public union constructors with a single parameter are treated as case types, and must be declared as `partial` without an implementation"));

                    continue;
                }

                HashSet<ISymbol> protectedSymbols = [.. symbol.GetMembers().OfType<IFieldSymbol>().Where(f => IsGeneratedByThisGenerator(f, hintName))];
                UserDefinedConstructor userDefined = GetUserDefinedCtor(symbol, protectedSymbols, ctor, compilation, caseTypes, location =>
                {
                    tmpDiagnostics.Add(new DiagnosticData(
                        NonBoxingUnionDiagnostics.InvalidUserDefinedCtor,
                        location,
                        "User defined constructors must not modify union case type data"));
                });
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

    private static UserDefinedConstructor GetUserDefinedCtor(ITypeSymbol unionInstance, HashSet<ISymbol> protectedSymbols, IMethodSymbol ctor, Compilation compilation, HashSet<IMethodSymbol> caseTypes, Action<Location> report)
    {
        bool isPartial = ctor.IsPartialDefinition && ctor.PartialImplementationPart is null;
        bool isPrimary = IsPrimaryConstructor(ctor);

        IMethodSymbol? target = ctor;
        HashSet<IMethodSymbol> seen = [with(SymbolEqualityComparer.Default), target];
        ConstructorInitializerSyntax? initializer = null;
        do
        {
            IMethodSymbol implementation = NormalizeConstructor(target);

            ConstructorDeclarationSyntax? declaration = implementation.DeclaringSyntaxReferences
                .Select(r => r.GetSyntax())
                .OfType<ConstructorDeclarationSyntax>()
                .FirstOrDefault(d => d.Body is not null || d.ExpressionBody is not null);
            initializer = declaration?.Initializer;

            if (declaration is not null)
            {
                IOperation? body = compilation.GetSemanticModel(declaration.SyntaxTree).GetOperation(declaration);
                FieldWalker walker = new(unionInstance, protectedSymbols, report);
                walker.Visit(body);
            }

            if (initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) is not true)
                break;

            SemanticModel semanticModel = compilation.GetSemanticModel(initializer.SyntaxTree);
            SymbolInfo info = semanticModel.GetSymbolInfo(initializer);
            target = info.Symbol as IMethodSymbol;
        } while (target is not null && !caseTypes.Contains(target) && seen.Add(target));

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

    private static bool IsGeneratedByThisGenerator(ISymbol symbol, string hintName)
    {
        if (symbol is IMethodSymbol method)
            symbol = NormalizeConstructor(method);

        return symbol.DeclaringSyntaxReferences.Any(r =>
        {
            string path = r.SyntaxTree.FilePath;
            return path == hintName || path.EndsWith($"\\{hintName}", StringComparison.Ordinal) || path.EndsWith($"/{hintName}", StringComparison.Ordinal);
        });
    }

    private sealed class FieldWalker(ITypeSymbol unionInstance, HashSet<ISymbol> protectedFields, Action<Location> report) : OperationWalker
    {
        public override void VisitSimpleAssignment(ISimpleAssignmentOperation operation)
        {
            if (IsProtectedTarget(operation.Target) || (operation.IsRef && IsProtectedTarget(operation.Value)))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitSimpleAssignment(operation);
        }

        public override void VisitCompoundAssignment(ICompoundAssignmentOperation operation)
        {
            if (IsProtectedTarget(operation.Target))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitCompoundAssignment(operation);
        }

        public override void VisitIncrementOrDecrement(IIncrementOrDecrementOperation operation)
        {
            if (IsProtectedTarget(operation.Target))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitIncrementOrDecrement(operation);
        }

        public override void VisitDeconstructionAssignment(IDeconstructionAssignmentOperation operation)
        {
            if (IsProtectedTarget(operation.Target))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitDeconstructionAssignment(operation);
        }

        public override void VisitArgument(IArgumentOperation operation)
        {
            if (operation.Parameter?.RefKind is RefKind.Ref or RefKind.Out && IsProtectedTarget(operation.Value))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitArgument(operation);
        }

        public override void VisitVariableDeclarator(IVariableDeclaratorOperation operation)
        {
            if (operation.Symbol.RefKind == RefKind.Ref && operation.Initializer is { } initializer && IsProtectedTarget(initializer.Value))
                report.Invoke(operation.Syntax.GetLocation());

            base.VisitVariableDeclarator(operation);
        }

        private bool IsProtectedTarget(IOperation target)
        {
            if (target is ITupleOperation tuple)
                return tuple.Elements.Any(IsProtectedTarget);

            if (target is IFieldReferenceOperation field)
                if (protectedFields.Contains(field.Field))
                    return true;

            if (target is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } instance && 
                SymbolEqualityComparer.Default.Equals(instance.Type?.OriginalDefinition, unionInstance.OriginalDefinition))
                return true;

            return false;
        }
    }
}
