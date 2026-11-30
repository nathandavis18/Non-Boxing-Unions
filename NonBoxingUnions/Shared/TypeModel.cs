using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NonBoxingUnions.Shared;

internal readonly record struct ContainingType(string Name, string FullName, FieldType Type, bool IsRecord, bool IsPartial, EquatableLocation Location);

internal readonly record struct FieldInfo(string FullyQualifiedName, string FullNameWithoutNullability, string FieldName, FieldType Type, FieldNullabilityInfo NullabilityInfo, bool IsUserDefined);

internal readonly record struct ConstructorParameter(string Name, string FullyQualifiedName, RefKind RefKind, bool IsParams);

internal readonly record struct EquatableLocation(string FilePath, TextSpan Source, LinePositionSpan Position)
{
	public EquatableLocation(Location location)
	: this(location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan().Span)
	{ }

	public Location ToLocation() => Location.Create(FilePath, Source, Position);
}

internal readonly record struct DuplicateType(string Name, EquatableLocation Location);

internal readonly record struct TypeModel(
	string Name,
	string? Namespace,
	string FullName,
	EquatableArray<ContainingType> ContainingTypes,
	EquatableArray<DuplicateType> DuplicateTypes,
	EquatableArray<FieldInfo> Parameters,
	EquatableArray<ConstructorParameter> Constructors,
	bool IsPartial,
	bool IsRecord,
	bool HasMultipleAttributes);

internal enum FieldType
{
	Unmanaged,
	Struct,
	Generic,
	GenericStruct,
	Reference,
	Interface
}

internal readonly record struct FieldNullabilityInfo(bool IsNullable, string? UnderlyingType);

internal static class TypeExtensions
{
	extension (FieldType type)
	{
		public bool RequiresDiscriminatedField => type is FieldType.Generic or FieldType.GenericStruct or FieldType.Struct or FieldType.Unmanaged;
	}
}