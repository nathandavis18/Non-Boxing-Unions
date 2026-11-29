using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Generic;
using System.Linq;

namespace NonBoxingUnions.Shared;

internal static class Helpers
{
	private static readonly SymbolDisplayFormat Format =
		SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted);

	internal static TypeModel GetTypeModelForUnion(AttributeData attribute, INamedTypeSymbol typeSymbol, bool disableStructPacking)
	{
		(ITypeSymbol, Location)[] types =
		[
			.. GetTypesFromAttributeData(attribute),
			.. typeSymbol.TypeArguments.Select(t => (t, t.Locations.FirstOrDefault() ?? Location.None))
		];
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
				current.IsValueType,
				current.IsRecord,
				current.Arity,
				IsSymbolPartial(current),
				new EquatableLocation(current.Locations.FirstOrDefault() ?? Location.None)));

			current = current.ContainingType;
		}

		disableStructPacking |= ContainsOpenTypeParameter(typeSymbol);

		HashSet<string> existingNames = [.. typeSymbol.GetMembers().Select(m => m.Name)];
		int fieldCount = 1;

		return new TypeModel(
			typeSymbol.Name,
			typeNamespace,
			typeSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
			containingTypes.ToEquatableArray(),
			duplicateTypes.ToEquatableArray(),
			types.Select(t => new FieldInfo(
				t.Item1.ToDisplayString(Format),
				GenerateFieldName(existingNames, GetFieldType(t.Item1, disableStructPacking, typeSymbol.IsRefLikeType), ref fieldCount),
				GetFieldType(t.Item1, disableStructPacking, typeSymbol.IsRefLikeType),
				CanTypeBeNull(t.Item1))).ToEquatableArray(),
				IsSymbolPartial(typeSymbol));
	}

	private static string GenerateFieldName(HashSet<string> existingNames, FieldType fieldType, ref int fieldCount)
	{
		const string packedFieldIdentifier = "packedField";
		const string otherFieldIdentifier = "field";
		if (fieldType is FieldType.ReferenceType)
		{
			existingNames.Add(Constants.RefTypeFieldIdentifier);
			return Constants.RefTypeFieldIdentifier;
		}

		if (fieldType is FieldType.PackedStruct)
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
			if (attributeSyntax.ArgumentList?.Arguments.Count is not > 0)
				return [];

			return attributeData.ConstructorArguments[0].Values.Where(kvp => kvp.Value is ITypeSymbol)
				.Zip(attributeSyntax.ArgumentList.Arguments.Where(a => a.Expression is TypeOfExpressionSyntax), (ctor, @typeof) => ((ITypeSymbol)ctor.Value!, @typeof.GetLocation()));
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
				return FieldType.ReferenceType;
			if (genericType.HasValueTypeConstraint)
				return FieldType.NonPackedStruct;
			return FieldType.GenericType;
		}

		if (!symbol.IsValueType)
			return FieldType.ReferenceType;
		if (disableStructPacking)
			return FieldType.NonPackedStruct;
		return IsTypeSafeToPack(symbol, isUnionRefStruct) ? FieldType.PackedStruct : FieldType.NonPackedStruct;
	}

	private static bool IsTypeSafeToPack(ITypeSymbol symbol, bool isUnionRefStruct)
	{
		if (!symbol.IsUnmanagedType)
			return false;

		if (symbol.IsRefLikeType && !isUnionRefStruct)
			return false;

		if (symbol.TypeKind == TypeKind.TypeParameter)
			return false;

		if (ContainsOpenTypeParameter(symbol))
			return false;

		if (IsPartial(symbol))
			return false;

		return true;
	}

	private static bool IsPartial(ITypeSymbol symbol) =>
		symbol.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax t && t.Modifiers.Any(SyntaxKind.PartialKeyword));

	private static bool ContainsOpenTypeParameter(ITypeSymbol type)
	{
		if (type.TypeKind == TypeKind.TypeParameter)
			return true;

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
}
