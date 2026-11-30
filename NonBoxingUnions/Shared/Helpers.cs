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

	private static readonly SymbolDisplayFormat AttributeNameFormat = new(
		typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
		genericsOptions: SymbolDisplayGenericsOptions.None);

	internal static TypeModel GetTypeModelForUnion(AttributeData attribute, INamedTypeSymbol typeSymbol, bool disableStructPacking)
	{
		(ITypeSymbol, Location)[] types = [.. GetTypesFromAttributeData(attribute)];

		HashSet<ITypeSymbol> seen = new(SymbolEqualityComparer.Default);
		List<DuplicateType> duplicateTypes = [];

		foreach ((ITypeSymbol type, Location location) in types)
		{
			if (!seen.Add(type))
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
				current.IsValueType ? FieldType.Struct : current.TypeKind == TypeKind.Interface ? FieldType.Interface : FieldType.Reference,
				current.IsRecord,
				IsSymbolPartial(current),
				new EquatableLocation(current.Locations.FirstOrDefault() ?? Location.None)));

			current = current.ContainingType;
		}

		disableStructPacking |= ContainsOpenTypeParameter(typeSymbol);
		HashSet<string> existingNames = [.. typeSymbol.GetMembers().Select(m => m.Name)];
		int fieldCount = 1;

		List<(ITypeSymbol symbol, FieldType type)> userFieldsInfo = [];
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

			userFieldsInfo.Add((parameter.Type, GetFieldType(parameter.Type, disableStructPacking, typeSymbol.IsRefLikeType)));

			userCtors.Add(new ConstructorParameter(
				parameter.Name,
				parameter.Type.ToDisplayString(Format),
				parameter.RefKind,
				parameter.IsParams));
		}

		IEnumerable<FieldInfo> userFields = userFieldsInfo.Select(f => new FieldInfo(
			f.symbol.ToDisplayString(Format),
			f.symbol.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format),
			f.type is FieldType.Reference ? Constants.RefTypeFieldIdentifier : GenerateFieldName(existingNames, f.type, ref fieldCount),
			f.type,
			new FieldNullabilityInfo(CanTypeBeNull(f.symbol), null),
			true
			));

		IEnumerable<(ITypeSymbol symbol, FieldType type)> otherFieldsInfo = types.Select(t => (t.Item1, GetFieldType(t.Item1, disableStructPacking, typeSymbol.IsRefLikeType)));

		IEnumerable<FieldInfo> otherFields = otherFieldsInfo.Select(f => new FieldInfo(
			f.symbol.ToDisplayString(Format),
			f.symbol.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format),
			f.type is FieldType.Reference ? Constants.RefTypeFieldIdentifier : GenerateFieldName(existingNames, f.type, ref fieldCount),
			f.type,
			new FieldNullabilityInfo(CanTypeBeNull(f.symbol), null),
			false));

		IEnumerable<FieldInfo> combinedFields = [.. userFields, .. otherFields];

		return new TypeModel(
			typeSymbol.Name,
			typeNamespace,
			typeSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
			containingTypes.ToEquatableArray(),
			duplicateTypes.ToEquatableArray(),
			combinedFields.ToEquatableArray(),
			userCtors.ToEquatableArray(),
			IsSymbolPartial(typeSymbol),
			typeSymbol.IsRecord,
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

	private static bool CanTypeBeNull(ITypeSymbol symbol) => !symbol.IsValueType || symbol.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;

	private static IEnumerable<(ITypeSymbol, Location)> GetTypesFromAttributeData(AttributeData attributeData)
	{
		AttributeSyntax attributeSyntax = (AttributeSyntax)attributeData.ApplicationSyntaxReference!.GetSyntax();
		if (attributeData.ConstructorArguments.Length > 0)
		{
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
					.Zip(typeOfExpressions, (ctor, @typeof) => ((ITypeSymbol)ctor.Value!, @typeof.GetLocation()));

			return attributeData.ConstructorArguments[0].Values.Select(t => ((ITypeSymbol)t.Value!, argument.GetLocation()));
		}

		GenericNameSyntax genericName = attributeSyntax.Name.DescendantNodesAndSelf().OfType<GenericNameSyntax>().First();
		return attributeData.AttributeClass!.TypeArguments
			.Zip(genericName.TypeArgumentList.Arguments, (argument, generic) => (argument, generic.GetLocation()));
	}

	private static bool IsSymbolPartial(INamedTypeSymbol symbol) =>
		symbol.DeclaringSyntaxReferences
			.Select(s => s.GetSyntax())
			.OfType<BaseTypeDeclarationSyntax>()
			.Any(s => s.Modifiers.Any(SyntaxKind.PartialKeyword));

	private static FieldType GetFieldType(ITypeSymbol symbol, bool disableStructPacking, bool isUnionRefStruct)
	{
		if (symbol is ITypeParameterSymbol genericType)
		{
			if (genericType.HasReferenceTypeConstraint)
				return FieldType.Reference;
			if (genericType.HasValueTypeConstraint)
				return FieldType.GenericStruct;
			return FieldType.Generic;
		}

		if (!symbol.IsValueType)
			return FieldType.Reference;
		if (disableStructPacking)
			return FieldType.Struct;
		return IsTypeSafeToPack(symbol, isUnionRefStruct, []) ? FieldType.Unmanaged : FieldType.Struct;
	}

	private static bool IsTypeSafeToPack(ITypeSymbol symbol, bool isUnionRefStruct, HashSet<ITypeSymbol> seen)
	{
		if (!seen.Add(symbol))
			return false;

		if (!symbol.IsUnmanagedType)
			return false;

		if (symbol.IsRefLikeType && !isUnionRefStruct)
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

				if (!IsTypeSafeToPack(field.Type, isUnionRefStruct, seen))
					return false;
			}
		}

		seen.Remove(symbol);
		return true;
	}

	private static bool IsPartial(ITypeSymbol symbol) =>
		symbol.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax t && t.Modifiers.Any(SyntaxKind.PartialKeyword));
}
