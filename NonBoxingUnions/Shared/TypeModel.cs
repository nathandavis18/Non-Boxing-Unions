using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NonBoxingUnions.Shared;

internal readonly record struct ContainingType(string Name, string FullName, FieldType Type, TypeDeclarationQualifiers Qualifiers, EquatableLocation Location);

internal readonly record struct TypeInfo(string FullyQualifiedName, string RawFullyQualifiedName, string MinimallyQualifiedName, string TypeIdentity, FieldType Type, AdditionalTypeFlags AdditonalFlags, UserDefinedConstructor? UserDefined, InvalidTypes InvalidTypes, EquatableLocation Location)
{
    public bool AreTypesEqual(TypeInfo? other) => other.HasValue && TypeIdentity == other.Value.TypeIdentity;
}

internal readonly record struct TypeNullabilityInfo(bool IsNullable, TypeInfo? UnderlyingType);

internal readonly record struct FieldInfo(string FieldName, string EnumIdentifier, TypeInfo TypeInfo, TypeNullabilityInfo NullabilityInfo, EquatableArray<TypeInfo> AssignableTo);

internal readonly record struct UserDefinedConstructor(bool IsPartial, bool IsPrimary, bool CallsCaseTypeCtor, UserDefinedCaseType? CaseType);

internal readonly record struct UserDefinedCaseType(string ParameterName, RefKind RefKind, bool IsParams, bool IsScoped);

internal readonly record struct EquatableLocation(string FilePath, TextSpan Source, LinePositionSpan Position)
{
    public EquatableLocation(Location location)
    : this(location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan().Span)
    { }

    public Location ToLocation(Compilation? compilation)
    {
        if (compilation is not null)
        {
            foreach (SyntaxTree tree in compilation.SyntaxTrees)
            {
                if (tree.FilePath == FilePath)
                    return Location.Create(tree, Source);
            }
        }

        return Location.Create(FilePath, Source, Position);
    }
}

internal readonly record struct DuplicateType(string Name, EquatableLocation Location);

internal readonly record struct TypeModel(
    string Name,
    string? Namespace,
    string FullName,
    EquatableArray<ContainingType> ContainingTypes,
    EquatableArray<DuplicateType> DuplicateTypes,
    EquatableArray<FieldInfo> Parameters,
    TypeDeclarationQualifiers Qualifiers,
    bool EnableStrictValueTypeMatching,
    bool HasMultipleAttributes,
    EquatableLocation Location);

[Flags]
internal enum AdditionalTypeFlags
{
    None = 0,
    Sealed = 1 << 0,
    Delegate = 1 << 1
}

[Flags]
internal enum InvalidTypes
{
    None = 0,
    RefStruct = 1 << 0,
    UnboundGeneric = 1 << 1,
    Void = 1 << 2,
    Null = 1 << 3,
    FileLocal = 1 << 4,
    Pointer = 1 << 5,
    Static = 1 << 6
}

[Flags]
internal enum TypeDeclarationQualifiers
{
    None = 0,
    Partial = 1 << 0,
    Record = 1 << 1,
    RefStruct = 1 << 2,
    FileLocal = 1 << 3
}

internal enum FieldType
{
    Unmanaged,
    Struct,
    Generic,
    GenericStruct,
    GenericReference,
    Class,
    Interface,
    Unknown
}

internal static class TypeExtensions
{
    extension(FieldType type)
    {
        public bool RequiresDiscriminatedField => type is FieldType.Generic or FieldType.GenericStruct or FieldType.Struct or FieldType.Unmanaged;
        public bool IsReference => type is FieldType.Class or FieldType.Interface or FieldType.GenericReference;
        public bool UsesNullReference => type.IsReference || type is FieldType.Generic;
        public bool IsTypeKnown => type is FieldType.Unmanaged or FieldType.Struct or FieldType.Class or FieldType.Interface;
        public bool HasValueTypeConstraint => type is FieldType.Unmanaged or FieldType.Struct or FieldType.GenericStruct;
    }
}
