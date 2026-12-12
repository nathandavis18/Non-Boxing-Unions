using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Generic;
using System.Linq;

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

	internal static TypeModel GetTypeModelForUnion(AttributeData attribute, INamedTypeSymbol typeSymbol, Compilation? compilation, bool enableStructPacking, bool enableStrictValueTypeMatching)
	{
		(ITypeSymbol?, Location)[] types = [.. GetTypesFromAttributeData(attribute)];

		HashSet<ITypeSymbol> seen = new(SymbolEqualityComparer.Default);
		List<DuplicateType> duplicateTypes = [];

		foreach ((ITypeSymbol? type, Location location) in types)
		{
			if (type is not null && !seen.Add(type))
				duplicateTypes.Add(new DuplicateType(
					type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
					new EquatableLocation(location)));
		}

		string? typeNamespace = typeSymbol.ContainingNamespace.IsGlobalNamespace
			? null
			: typeSymbol.ContainingNamespace.ToDisplayString();

		Stack<ContainingType> containingTypes = new();
		INamedTypeSymbol? current = typeSymbol.ContainingType;
		while (current is not null)
		{
			containingTypes.Push(new ContainingType(
				current.Name,
				current.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
				current.IsValueType ? FieldType.Struct : current.TypeKind is TypeKind.Interface ? FieldType.Interface : FieldType.Class,
				current.IsRecord,
				IsSymbolPartial(current),
				new EquatableLocation(current.Locations.FirstOrDefault() ?? Location.None)));

			current = current.ContainingType;
		}

		List<ITypeSymbol> userFieldsInfo = [];
		List<ConstructorParameter> userCtors = [];
		foreach (IMethodSymbol constructor in typeSymbol.InstanceConstructors)
		{
			if (constructor.DeclaringSyntaxReferences.Any(r => r.SyntaxTree.FilePath.EndsWith(".g.cs")) || constructor.Parameters.Length != 1)
				continue;

			IParameterSymbol parameter = constructor.Parameters[0];
			if (!seen.Add(parameter.Type))
				duplicateTypes.Add(new DuplicateType(
					parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
					new EquatableLocation(constructor.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None)));

			userFieldsInfo.Add(parameter.Type);

			userCtors.Add(new ConstructorParameter(
				parameter.ToDisplayString(EscapedNameOnlyFormat),
				parameter.Type.ToDisplayString(Format),
				parameter.RefKind,
				parameter.IsParams));
		}

		enableStructPacking &= !ContainsOpenTypeParameter(typeSymbol);
		HashSet<string> existingNames = [.. typeSymbol.GetMembers().Select(m => m.Name)];
		int fieldCount = 1;
		int enumCount = 1;

		IEnumerable<FieldInfo> userFields = userFieldsInfo.Select(f => 
			GetFieldInfo(f, compilation, true, enableStructPacking, existingNames, ref fieldCount, ref enumCount));

		IEnumerable<FieldInfo> otherFields = types.Select(f =>
			GetFieldInfo(f.Item1, compilation, false, enableStructPacking, existingNames, ref fieldCount, ref enumCount));

		IEnumerable<FieldInfo> combinedFields = [.. userFields, .. otherFields];

		return new TypeModel(
			typeSymbol.ToDisplayString(EscapedNameOnlyFormat),
			typeNamespace,
			typeSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
			containingTypes.ToEquatableArray(),
			duplicateTypes.ToEquatableArray(),
			combinedFields.ToEquatableArray(),
			userCtors.ToEquatableArray(),
			IsSymbolPartial(typeSymbol),
			typeSymbol.IsRecord,
			typeSymbol.IsRefLikeType,
			enableStrictValueTypeMatching,
			typeSymbol.GetAttributes().Count(a => a.AttributeClass?.ToDisplayString(AttributeNameFormat) == $"{Constants.AttributeNamespace}.{Constants.AttributeName}") > 1);
	}

	internal static bool ContainsOpenTypeParameter(ITypeSymbol type)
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
				foreach (var typeArg in current.TypeArguments)
				{
					if (ContainsOpenTypeParameter(typeArg))
						return true;
				}
			}
		}

		return false;
	}

	private static TypeInfo GetTypeInfo(ITypeSymbol? typeSymbol, bool isUserDefined, bool enableStructPacking)
	{
		FieldType type = typeSymbol is null ? FieldType.Unknown : GetFieldType(typeSymbol, enableStructPacking);
		InvalidTypes invalidTypes = typeSymbol is null ? InvalidTypes.Null : InvalidTypes.None;
		if (typeSymbol?.IsRefLikeType is true || typeSymbol is ITypeParameterSymbol { AllowsRefLikeType: true })
			invalidTypes |= InvalidTypes.RefStruct;
		if (typeSymbol is INamedTypeSymbol { IsUnboundGenericType: true })
			invalidTypes |= InvalidTypes.UnboundGeneric;
		if (typeSymbol?.SpecialType is SpecialType.System_Void)
			invalidTypes |= InvalidTypes.Void;

		return new TypeInfo(
			typeSymbol?.ToDisplayString(Format) ?? "",
			typeSymbol?.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format) ?? "",
			typeSymbol?.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) ?? "",
			type,
			isUserDefined,
			typeSymbol?.IsSealed ?? false,
			invalidTypes);
	}

	private static FieldInfo GetFieldInfo(ITypeSymbol? typeSymbol, Compilation? compilation, bool isUserDefined, bool enableStructPacking, HashSet<string> existingNames, ref int fieldCount, ref int enumCount, bool extractNullable = true)
	{
		TypeInfo typeInfo = GetTypeInfo(typeSymbol, isUserDefined, enableStructPacking);
		bool canTypeBeNull = CanTypeBeNull(typeSymbol);
		TypeNullabilityInfo nullabilityInfo = new(canTypeBeNull,
			canTypeBeNull && typeSymbol?.IsValueType is true ?
			GetTypeInfo(((INamedTypeSymbol)typeSymbol).TypeArguments[0], isUserDefined, enableStructPacking)
			: null);

		List<TypeInfo> assignableTo = [];
		if (compilation is not null)
		{
			if (extractNullable && typeInfo.Type.HasValueTypeConstraint && typeSymbol?.OriginalDefinition is { SpecialType: not SpecialType.System_Nullable_T })
			{
				INamedTypeSymbol nullableDef = compilation.GetSpecialType(SpecialType.System_Nullable_T);
				assignableTo.Add(GetTypeInfo(nullableDef.Construct(typeSymbol), isUserDefined, enableStructPacking));
			}
			else if (typeSymbol?.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T)
			{
				ITypeSymbol underlyingType = ((INamedTypeSymbol)typeSymbol).TypeArguments[0];
				int tmp = 0;
				assignableTo.AddRange(GetFieldInfo(underlyingType, compilation, isUserDefined, enableStructPacking, existingNames, ref tmp, ref tmp, false).AssignableTo);
			}
			foreach (ITypeSymbol @interface in typeSymbol?.AllInterfaces ?? [])
				assignableTo.Add(GetTypeInfo(@interface, isUserDefined, enableStructPacking));
			for (ITypeSymbol? current = typeSymbol?.BaseType; current is not null; current = current.BaseType)
				assignableTo.Add(GetTypeInfo(current, isUserDefined, enableStructPacking));
		}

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

			if (attributeSyntax.ArgumentList?.Arguments.FirstOrDefault() is not { } argument)
				return [];

			TypeOfExpressionSyntax[] typeOfExpressions =
				argument.Expression switch
				{
					ArrayCreationExpressionSyntax array =>
						[.. array.Initializer?.Expressions.OfType<TypeOfExpressionSyntax>() ?? []],

					ImplicitArrayCreationExpressionSyntax array =>
						[.. array.Initializer.Expressions.OfType<TypeOfExpressionSyntax>()],

					_ => [.. attributeSyntax.ArgumentList!.Arguments
								.SelectMany(a => a.DescendantNodesAndSelf())
								.OfType<TypeOfExpressionSyntax>()]
				};

			if (attributeData.ConstructorArguments[0].Values.Length == typeOfExpressions.Length)
				return attributeData.ConstructorArguments[0].Values.Where(kvp => kvp.Value is ITypeSymbol)
					.Zip(typeOfExpressions, (ctor, @typeof) => (ctor.IsNull ? null : (ITypeSymbol)ctor.Value!, @typeof.GetLocation()));

			return attributeData.ConstructorArguments[0].Values.Select(t => (t.IsNull ? null : (ITypeSymbol)t.Value!, argument.GetLocation()));
		}

		GenericNameSyntax? genericName = attributeSyntax.Name.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault();
		if (genericName is null)
			return attributeData.AttributeClass!.TypeArguments.Select(t => ((ITypeSymbol?)t, attributeSyntax.GetLocation()));

		return attributeData.AttributeClass!.TypeArguments
			.Zip(genericName.TypeArgumentList.Arguments, (argument, generic) => ((ITypeSymbol?)argument, generic.GetLocation()));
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

		if (symbol is INamedTypeSymbol named && named.TypeArguments.Any(t => t is ITypeParameterSymbol))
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
