using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NonBoxingUnions.Shared;

internal readonly record struct ContainingType(string Name, string FullName, FieldType Type, bool IsRecord, bool IsPartial, EquatableLocation Location);

internal readonly record struct TypeInfo(string FullyQualifiedName, string RawFullyQualifiedName, string MinimallyQualifiedName, FieldType Type, bool IsUserDefined, bool IsSealed, bool IsRefStruct, bool HasUnboundGeneric, bool IsVoid)
{
	public bool Equals(TypeInfo other) =>
		FullyQualifiedName == other.FullyQualifiedName && RawFullyQualifiedName == other.RawFullyQualifiedName && Type == other.Type && IsSealed == other.IsSealed && IsRefStruct == other.IsRefStruct && HasUnboundGeneric == other.HasUnboundGeneric;
	public override int GetHashCode() => FullyQualifiedName.GetHashCode() ^ RawFullyQualifiedName.GetHashCode() ^ Type.GetHashCode() ^ IsSealed.GetHashCode();
}

internal readonly record struct TypeNullabilityInfo(bool IsNullable, TypeInfo? UnderlyingType);

internal readonly record struct FieldInfo(string FieldName, string EnumIdentifier, TypeInfo TypeInfo, TypeNullabilityInfo NullabilityInfo, EquatableArray<TypeInfo> AssignableTo);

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
	bool IsRefStruct,
	bool EnableStrictValueTypeMatching,
	bool HasMultipleAttributes);

internal enum FieldType
{
	Unmanaged,
	Struct,
	Generic,
	GenericStruct,
	GenericReference,
	Class,
	Interface
}

internal static class TypeExtensions
{
	extension (FieldType type)
	{
		public bool RequiresDiscriminatedField => type is FieldType.Generic or FieldType.GenericStruct or FieldType.Struct or FieldType.Unmanaged;
		public bool IsReference => type is FieldType.Class or FieldType.Interface or FieldType.GenericReference;
		public bool UsesNullReference => type.IsReference || type is FieldType.Generic;
		public bool IsTypeKnown => type is FieldType.Unmanaged or FieldType.Struct or FieldType.Class or FieldType.Interface;
		public bool HasValueTypeConstraint => type is FieldType.Unmanaged or FieldType.Struct or FieldType.GenericStruct;
	}
}