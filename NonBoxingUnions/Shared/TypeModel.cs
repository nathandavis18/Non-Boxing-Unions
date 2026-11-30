using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NonBoxingUnions.Shared;

internal readonly record struct ContainingType(string Name, string FullName, bool IsValueType, bool IsRecord, int Arity, bool IsPartial, EquatableLocation Location);

internal readonly record struct FieldInfo(string FullyQualifiedName, string FullNameWithoutNullability, string FieldName, FieldType Type, bool IsNullable, bool IsUserDefined);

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
	PackedStruct,
	NonPackedStruct,
	GenericType,
	ReferenceType
}