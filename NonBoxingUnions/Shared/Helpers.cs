using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Immutable;
using System.Text;

namespace NonBoxingUnions.Shared;

internal static class Helpers
{
    private static readonly SymbolDisplayFormat Format =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly SymbolDisplayFormat EscapedNameOnlyFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.None,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    private static readonly SymbolDisplayFormat AttributeNameFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.None);

    private static readonly SymbolDisplayFormat IdentityFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.ExpandValueTuple);

    internal static TypeModel GetTypeModelForUnion(AttributeData attribute, INamedTypeSymbol typeSymbol, Compilation compilation, bool enableStructPacking, bool enableStrictValueTypeMatching)
    {
        (ITypeSymbol?, Location)[] types = [.. GetTypesFromAttributeData(attribute)];

        HashSet<string> seen = [];
        List<DuplicateType> duplicateTypes = [];

        foreach ((ITypeSymbol? type, Location location) in types)
        {
            if (type is not null)
            {
                if (seen.Add(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat)))
                {
                    if (type.Equals(compilation.ObjectType, SymbolEqualityComparer.Default))
                        seen.Add(compilation.DynamicType.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat));
                    else if (type.Equals(compilation.DynamicType, SymbolEqualityComparer.Default))
                        seen.Add(compilation.ObjectType.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat));
                }
                else
                {
                    duplicateTypes.Add(new DuplicateType(
                        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        new EquatableLocation(location)));
                }

            }
        }

        string? typeNamespace = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? null
            : typeSymbol.ContainingNamespace.ToDisplayString();

        Stack<ContainingType> containingTypes = new();
        INamedTypeSymbol? current = typeSymbol.ContainingType;
        while (current is not null)
        {
            TypeDeclarationQualifiers containingQualifiers = current.IsRecord ? TypeDeclarationQualifiers.Record : TypeDeclarationQualifiers.None;
            if (IsSymbolPartial(current))
                containingQualifiers |= TypeDeclarationQualifiers.Partial;
            if (current.IsFileLocal)
                containingQualifiers |= TypeDeclarationQualifiers.FileLocal;

            containingTypes.Push(new ContainingType(
                current.Name,
                current.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                current.IsValueType ? FieldType.Struct : current.TypeKind is TypeKind.Interface ? FieldType.Interface : FieldType.Class,
                containingQualifiers,
                new EquatableLocation(current.Locations.FirstOrDefault() ?? Location.None)));

            current = current.ContainingType;
        }

        enableStructPacking &= !ContainsOpenTypeParameter(typeSymbol);
        HashSet<string> existingNames = [.. typeSymbol.GetMembers().Select(m => m.Name)];
        int fieldCount = 1;
        int enumCount = 1;

        IEnumerable<FieldInfo> userFields = GetUserDefinedCtors(typeSymbol, seen, duplicateTypes, enableStructPacking, existingNames, compilation, ref fieldCount, ref enumCount);

        IEnumerable<FieldInfo> otherFields = types.Select(f =>
            GetFieldInfo(f.Item1, compilation, null, f.Item2, enableStructPacking, existingNames, ref fieldCount, ref enumCount));

        IEnumerable<FieldInfo> combinedFields = [.. userFields, .. otherFields];

        TypeDeclarationQualifiers qualifiers = IsSymbolPartial(typeSymbol) ? TypeDeclarationQualifiers.Partial : TypeDeclarationQualifiers.None;
        if (typeSymbol.IsRecord)
            qualifiers |= TypeDeclarationQualifiers.Record;
        if (typeSymbol.IsRefLikeType)
            qualifiers |= TypeDeclarationQualifiers.RefStruct;
        if (typeSymbol.IsFileLocal)
            qualifiers |= TypeDeclarationQualifiers.FileLocal;

        return new TypeModel(
            typeSymbol.ToDisplayString(EscapedNameOnlyFormat),
            typeNamespace,
            typeSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            containingTypes.ToEquatableArray(),
            duplicateTypes.ToEquatableArray(),
            combinedFields.ToEquatableArray(),
            qualifiers,
            enableStrictValueTypeMatching,
            typeSymbol.GetAttributes().Count(a => a.AttributeClass?.ToDisplayString(AttributeNameFormat) == $"{Constants.AttributeNamespace}.{Constants.AttributeName}") > 1,
            new EquatableLocation(typeSymbol.Locations.FirstOrDefault() ?? Location.None));
    }

    internal static string GetFileHintName(TypeModel source)
    {
        StringBuilder sb = new();

        if (!string.IsNullOrEmpty(source.Namespace))
            sb.Append($"{source.Namespace!.Replace("@", "{at}")}.");

        foreach (ContainingType type in source.ContainingTypes)
            sb.Append($"{type.FullName.Replace('<', '{').Replace('>', '}').Replace("@", "{at}")}.");

        sb.Append(source.FullName.Replace('<', '{').Replace('>', '}').Replace("@", "{at}"));

        return $"{sb}.g.cs";
    }

    private static bool ContainsOpenTypeParameter(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.TypeParameter)
            return true;

        if (type is IArrayTypeSymbol arrayType)
            return ContainsOpenTypeParameter(arrayType.ElementType);

        if (type is IPointerTypeSymbol pointerType)
            return ContainsOpenTypeParameter(pointerType.PointedAtType);

        if (type is INamedTypeSymbol namedType)
        {
            for (INamedTypeSymbol? current = namedType; current is not null; current = current.ContainingType)
            {
                foreach (ITypeSymbol typeArg in current.TypeArguments)
                {
                    if (ContainsOpenTypeParameter(typeArg))
                        return true;
                }
            }
        }

        return false;
    }

    private static List<FieldInfo> GetUserDefinedCtors(INamedTypeSymbol symbol, HashSet<string> seen, List<DuplicateType> duplicateTypes, bool enableStructPacking, HashSet<string> existingNames, Compilation compilation, ref int fieldCount, ref int enumCount)
    {
        List<FieldInfo> userFields = [];
        HashSet<IMethodSymbol> caseCtors = [with(SymbolEqualityComparer.Default)];

        foreach (IMethodSymbol constructor in symbol.InstanceConstructors)
        {
            if (constructor.DeclaringSyntaxReferences.Any(r => r.SyntaxTree.FilePath.EndsWith(".g.cs")))
                continue;

            bool isPartial = constructor.IsPartialDefinition;
            bool hasSingleParameter = constructor.Parameters.Length == 1;
            bool isPublic = constructor.DeclaredAccessibility is Accessibility.Public;

            if (isPartial && hasSingleParameter && isPublic)
            {
                IParameterSymbol parameter = constructor.Parameters[0];
                Location? location = null;
                if (parameter.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is ParameterSyntax paramSyntax)
                    location = paramSyntax.Type?.GetLocation();
                location ??= parameter.Locations.FirstOrDefault() ?? Location.None;

                if (seen.Add(parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat)))
                {
                    if (parameter.Type.Equals(compilation.ObjectType, SymbolEqualityComparer.Default))
                        seen.Add(compilation.DynamicType.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat));
                    else if (parameter.Type.Equals(compilation.DynamicType, SymbolEqualityComparer.Default))
                        seen.Add(compilation.ObjectType.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat));
                }
                else
                {
                    duplicateTypes.Add(new DuplicateType(
                        parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        new EquatableLocation(location ?? Location.None)));
                }

                UserDefinedCaseType caseType = new(parameter.ToDisplayString(EscapedNameOnlyFormat), parameter.RefKind, parameter.IsParams, parameter.ScopedKind != ScopedKind.None && parameter.RefKind != RefKind.Out);
                UserDefinedConstructor ctor = new(true, false, false, caseType);
                userFields.Add(GetFieldInfo(parameter.Type, compilation, ctor, location!, enableStructPacking, existingNames, ref fieldCount, ref enumCount));
                caseCtors.Add(constructor);
            }
        }

        return userFields;
    }

    private static TypeInfo GetTypeInfo(ITypeSymbol? typeSymbol, UserDefinedConstructor? userDefined, bool enableStructPacking, Location location)
    {
        FieldType type = typeSymbol is null ? FieldType.Unknown : GetFieldType(typeSymbol, enableStructPacking);
        InvalidTypes invalidTypes = typeSymbol is null ? InvalidTypes.Null : InvalidTypes.None;
        if (typeSymbol?.IsRefLikeType is true || typeSymbol is ITypeParameterSymbol { AllowsRefLikeType: true })
            invalidTypes |= InvalidTypes.RefStruct;
        if (typeSymbol is INamedTypeSymbol { IsUnboundGenericType: true })
            invalidTypes |= InvalidTypes.UnboundGeneric;
        if (typeSymbol?.SpecialType is SpecialType.System_Void)
            invalidTypes |= InvalidTypes.Void;
        if (typeSymbol is not null && IsTypeFileLocal(typeSymbol))
            invalidTypes |= InvalidTypes.FileLocal;
        if (typeSymbol?.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
            invalidTypes |= InvalidTypes.Pointer;
        if (typeSymbol?.IsStatic is true)
            invalidTypes |= InvalidTypes.Static;

        AdditionalTypeFlags extra = AdditionalTypeFlags.None;
        if (typeSymbol is not null && (typeSymbol.IsValueType || typeSymbol.IsSealed))
            extra |= AdditionalTypeFlags.Sealed;
        if (typeSymbol?.TypeKind is TypeKind.Delegate)
            extra |= AdditionalTypeFlags.Delegate;

        return new TypeInfo(
            typeSymbol?.ToDisplayString(Format) ?? "",
            typeSymbol?.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format) ?? "",
            typeSymbol?.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) ?? "",
            typeSymbol?.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(IdentityFormat) ?? "",
            type,
            extra,
            userDefined,
            invalidTypes,
            new EquatableLocation(location));
    }

    private static bool IsTypeFileLocal(ITypeSymbol symbol)
    {
        if (symbol is ITypeParameterSymbol)
            return false;
        if (symbol is INamedTypeSymbol { IsFileLocal: true })
            return true;
        if (symbol is IArrayTypeSymbol array)
            return IsTypeFileLocal(array.ElementType);
        if (symbol.ContainingType is ITypeSymbol containing && IsTypeFileLocal(containing))
            return true;
        if (symbol is INamedTypeSymbol named)
        {
            foreach (ITypeSymbol inner in named.TypeArguments)
            {
                if (IsTypeFileLocal(inner))
                    return true;
            }
        }

        return false;
    }

    private static FieldInfo GetFieldInfo(ITypeSymbol? typeSymbol, Compilation compilation, UserDefinedConstructor? userDefined, Location location, bool enableStructPacking, HashSet<string> existingNames, ref int fieldCount, ref int enumCount, bool extractNullable = true)
    {
        TypeInfo typeInfo = GetTypeInfo(typeSymbol, userDefined, enableStructPacking, location);
        bool canTypeBeNull = CanTypeBeNull(typeSymbol);
        TypeNullabilityInfo nullabilityInfo = new(canTypeBeNull,
            canTypeBeNull && typeSymbol?.IsValueType is true ?
            GetTypeInfo(((INamedTypeSymbol)typeSymbol).TypeArguments[0], userDefined, enableStructPacking, Location.None)
            : null);

        List<TypeInfo> assignableTo = [];
        if (extractNullable && typeInfo.Type.HasValueTypeConstraint && typeSymbol?.OriginalDefinition is { SpecialType: not SpecialType.System_Nullable_T })
        {
            INamedTypeSymbol nullableDef = compilation.GetSpecialType(SpecialType.System_Nullable_T);
            assignableTo.Add(GetTypeInfo(nullableDef.Construct(typeSymbol), null, enableStructPacking, Location.None));
        }
        else if (typeSymbol?.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T)
        {
            ITypeSymbol underlyingType = ((INamedTypeSymbol)typeSymbol).TypeArguments[0];
            int tmp = 0;
            assignableTo.AddRange(GetFieldInfo(underlyingType, compilation, null, Location.None, enableStructPacking, existingNames, ref tmp, ref tmp, false).AssignableTo);
        }
        foreach (ITypeSymbol @interface in typeSymbol?.AllInterfaces ?? [])
            assignableTo.Add(GetTypeInfo(@interface, null, enableStructPacking, Location.None));
        for (ITypeSymbol? current = typeSymbol?.BaseType; current is not null; current = current.BaseType)
            assignableTo.Add(GetTypeInfo(current, null, enableStructPacking, Location.None));

        return new FieldInfo(
            typeInfo.Type.IsReference ? Constants.RefTypeFieldIdentifier : GenerateFieldName(existingNames, typeInfo.Type, ref fieldCount),
            $"{Constants.TypePrefix}tag_id{enumCount++}",
            typeInfo,
            nullabilityInfo,
            assignableTo.ToEquatableArray());
    }

    private static string GenerateFieldName(HashSet<string> existingNames, FieldType fieldType, ref int fieldCount)
    {
        const string packedFieldIdentifier = "packedField";
        const string otherFieldIdentifier = "field";

        if (fieldType is FieldType.Unmanaged)
        {
            int packedStructCounter = 1;
            string nameToUse = $"{Constants.FieldPrefix}{packedFieldIdentifier}{packedStructCounter++}";
            while (!existingNames.Add(nameToUse))
                nameToUse = $"{Constants.FieldPrefix}{packedFieldIdentifier}{packedStructCounter++}";

            return nameToUse;
        }

        string name = $"{Constants.FieldPrefix}{otherFieldIdentifier}{fieldCount++}";
        while (!existingNames.Add(name))
            name = $"{Constants.FieldPrefix}{otherFieldIdentifier}{fieldCount++}";

        return name;
    }

    private static bool CanTypeBeNull(ITypeSymbol? symbol) => symbol?.IsValueType is false || symbol?.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;

    private static IEnumerable<(ITypeSymbol?, Location)> GetTypesFromAttributeData(AttributeData attributeData)
    {
        AttributeSyntax attributeSyntax = (AttributeSyntax)attributeData.ApplicationSyntaxReference!.GetSyntax();
        if (attributeData.ConstructorArguments.Length > 0)
        {
            if (attributeData.ConstructorArguments[0].IsNull)
                return [(null, attributeSyntax.GetLocation())];

            if (attributeSyntax.ArgumentList is not { Arguments.Count: > 0 } argList)
                return [];

            // Exclude property assignments like `SomeProp = typeof(...)`
            ImmutableArray<AttributeArgumentSyntax> ctorArgs = [.. argList.Arguments.Where(a => a.NameEquals is null)];
            if (ctorArgs.Length == 0)
                return [];

            ExpressionSyntax[] typeOfExpressions =
                ExtractTypeExpression(ctorArgs[0].Expression) switch
                {
                    ArrayCreationExpressionSyntax array => [.. array.Initializer?.Expressions ?? []],
                    ImplicitArrayCreationExpressionSyntax array => [.. array.Initializer.Expressions],
                    CollectionExpressionSyntax array => [.. array.Elements.OfType<ExpressionElementSyntax>().Select(e => e.Expression)],
                    _ => [.. ctorArgs.Select(a => a.Expression)]
                };

            typeOfExpressions = [.. typeOfExpressions.Select(ExtractTypeExpression)];

            List<(ITypeSymbol?, Location)> valuesToReturn = [];
            for (int i = 0; i < attributeData.ConstructorArguments[0].Values.Length; ++i)
            {
                TypedConstant arg = attributeData.ConstructorArguments[0].Values[i];
                Location location = i < typeOfExpressions.Length ? typeOfExpressions[i].GetLocation() : attributeSyntax.GetLocation();
                valuesToReturn.Add((arg.IsNull ? null : (ITypeSymbol)arg.Value!, location));
            }

            return valuesToReturn;
        }

        GenericNameSyntax? genericName = attributeSyntax.Name.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault();
        if (genericName is null)
            return attributeData.AttributeClass!.TypeArguments.Select(t => ((ITypeSymbol?)t, attributeSyntax.GetLocation()));

        return attributeData.AttributeClass!.TypeArguments
            .Zip(genericName.TypeArgumentList.Arguments, (argument, generic) => ((ITypeSymbol?)argument, generic.GetLocation()));
    }

    private static ExpressionSyntax ExtractTypeExpression(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
            expression = parenthesized.Expression;
        return expression;
    }

    private static bool IsSymbolPartial(INamedTypeSymbol symbol) =>
        symbol.DeclaringSyntaxReferences
            .Select(s => s.GetSyntax())
            .OfType<BaseTypeDeclarationSyntax>()
            .Any(s => s.Modifiers.Any(SyntaxKind.PartialKeyword));

    private static FieldType GetFieldType(ITypeSymbol? symbol, bool enableStructPacking)
    {
        if (symbol is ITypeParameterSymbol genericType)
        {
            if (genericType.HasReferenceTypeConstraint)
                return FieldType.GenericReference;
            if (genericType.HasValueTypeConstraint)
                return FieldType.GenericStruct;
            return FieldType.Generic;
        }

        if (symbol is not null && ContainsOpenTypeParameter(symbol))
            return symbol.IsValueType ? FieldType.GenericStruct : FieldType.GenericReference;

        if (symbol is IArrayTypeSymbol array && array.ElementType is ITypeParameterSymbol)
            return FieldType.GenericReference;

        if (symbol?.IsValueType is false)
            return symbol.TypeKind is TypeKind.Interface ? FieldType.Interface : FieldType.Class;
        if (!enableStructPacking)
            return FieldType.Struct;
        return IsTypeSafeToPack(symbol, []) ? FieldType.Unmanaged : FieldType.Struct;
    }

    private static bool IsTypeSafeToPack(ITypeSymbol? symbol, HashSet<ITypeSymbol> seen)
    {
        if (symbol is null)
            return false;

        // Decimal relies on a lot of JIT optimizations, and packing it can remove those optimizations and slow down the union a lot.
        if (symbol.SpecialType is SpecialType.System_Decimal)
            return false;

        // These other types can also slow down the JIT if they are packed in a struct, so we shouldn't allow it.
        bool isDisallowedSymbol = symbol is INamedTypeSymbol
        {
            Name: "DateTimeOffset" or "Int128" or "UInt128",
            ContainingNamespace:
            {
                Name: "System",
                ContainingNamespace.IsGlobalNamespace: true
            }
        };

        if (isDisallowedSymbol)
            return false;

        if (!seen.Add(symbol))
            return false;

        if (!symbol.IsUnmanagedType)
            return false;

        if (symbol.IsRefLikeType)
            return false;

        if (symbol.TypeKind == TypeKind.TypeParameter)
            return false;

        if (symbol.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T)
            return false;

        if (ContainsOpenTypeParameter(symbol))
            return false;

        if (IsPartial(symbol))
            return false;

        if (symbol is INamedTypeSymbol namedType)
        {
            foreach (IFieldSymbol field in namedType.GetMembers().OfType<IFieldSymbol>())
            {
                if (field.IsStatic)
                    continue;

                if (!IsTypeSafeToPack(field.Type, seen))
                    return false;
            }
        }

        seen.Remove(symbol);
        return true;
    }

    private static bool IsPartial(ITypeSymbol symbol) =>
        symbol.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax t && t.Modifiers.Any(SyntaxKind.PartialKeyword));
}
