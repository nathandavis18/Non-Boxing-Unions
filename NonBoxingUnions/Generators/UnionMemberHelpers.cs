using Microsoft.CodeAnalysis.CSharp;
using NonBoxingUnions.Shared;
using System;
using System.Collections.Immutable;
using System.Linq;

namespace NonBoxingUnions.Generators;

internal static class UnionMemberHelpers
{
	private const string NotNullAttribute = "[global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] ";
	private const string PackableFieldIdentifier = "_packedField";
	private const string RefTypeEnumIdentifier = "__RefType__";
	private const string RefTypeFieldIdentifier = "_refTypeField";
	private const string TagEnumIdentifier = "Tag";
	private const string TagFieldIdentifier = "_tag";
	private const string UninitializedTagIdentifier = "__Uninitialized__";

	internal static void AppendFieldDeclarations(CodeBuilder cb, TypeModel model)
	{
		if (model.Parameters.Any(t => t.Type is FieldType.ReferenceType))
			cb.AppendLine($"private readonly object? {RefTypeFieldIdentifier};");

		if (model.Parameters.Any(t => t.Type is FieldType.PackedStruct))
			cb.AppendLine($"private readonly {GetPackedStructIdentifier(model)} {PackableFieldIdentifier};");
		
		foreach (Parameter type in model.Parameters.Where(t => t.Type is FieldType.NonPackedStruct or FieldType.GenericType))
		{
			string? nullabilityMarker = type.Type is FieldType.GenericType ? "?" : null;
			cb.AppendLine($"private readonly {type.FullyQualifiedName}{nullabilityMarker} {GetFieldName(type)};");
		}

		cb.AppendLine($"private readonly {TagEnumIdentifier} {TagFieldIdentifier};");
	}

	internal static void AppendConstructors(CodeBuilder cb, TypeModel model)
	{
		foreach (Parameter type in model.Parameters)
		{
			using (cb.WriteBlock($"public {model.Name}({type.FullyQualifiedName} value)"))
			{
				cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{GetEnumIdentifier(type)};");
				if (type.Type is FieldType.PackedStruct)
					cb.AppendLine($"{PackableFieldIdentifier} = new {GetPackedStructIdentifier(model)}(value);");
				else
					cb.AppendLine($"{GetFieldName(type)} = value;");
			}
		}
	}

	internal static void AppendValueProperty(CodeBuilder cb, TypeModel model)
	{
		using (cb.WriteBlock($"public object? Value => {TagFieldIdentifier} switch", false))
		{
			foreach (Parameter type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct or FieldType.NonPackedStruct or FieldType.GenericType))
				cb.AppendLine($"{TagEnumIdentifier}.{GetEnumIdentifier(type)} => {GetFieldName(type)},");

			if (model.Parameters.Any(p => p.Type is FieldType.ReferenceType))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {RefTypeFieldIdentifier},");

			cb.AppendLine("_ => null");
		}

		cb.AppendLine(";");
	}

	internal static void AppendHasValue(CodeBuilder cb, ImmutableArray<Parameter> types)
	{
		using (cb.WriteBlock("public bool HasValue => _tag switch", false))
		{
			foreach (Parameter type in types)
			{
				if (type.Type is FieldType.ReferenceType)
					continue;

				string returnStatement = type.IsNullable ? $"{GetFieldName(type)} is not null" : "true";
				cb.AppendLine($"{TagEnumIdentifier}.{GetIdentifierName(type.FullyQualifiedName)} => {returnStatement},");
			}

			if (types.Any(t => t.Type is FieldType.ReferenceType))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {RefTypeFieldIdentifier} is not null,");

			cb.AppendLine("_ => false");
		}
		cb.AppendLine(";");
	}
		

	internal static void AppendTryGetValues(CodeBuilder cb, ImmutableArray<Parameter> types)
	{
		foreach (Parameter type in types)
		{
			string? notNullAttribute = type.Type is FieldType.ReferenceType or FieldType.GenericType ? NotNullAttribute : null;
			string? nullabilityMarker = type.Type is FieldType.ReferenceType or FieldType.GenericType ? "?" : null;
			using (cb.WriteBlock($"public bool TryGetValue({notNullAttribute}out {type.FullyQualifiedName}{nullabilityMarker} value)"))
			{
				using (cb.WriteBlock($"if ({TagFieldIdentifier} is {TagEnumIdentifier}.{GetEnumIdentifier(type)})"))
				{
					string field = type.Type is FieldType.ReferenceType ? $"{RefTypeFieldIdentifier} as {type.FullyQualifiedName}" : GetFieldName(type);
					cb.AppendLine($"value = {field};");
					string returnStatement = type.IsNullable ? "value is not null" : "true";
					cb.AppendLine($"return {returnStatement};");				
				}

				cb.AppendLine();
				cb.AppendLine("return TryConvertValue(out value);");
			}
		}
	}

	internal static void AppendConvertHelperMethods(CodeBuilder cb, TypeModel model)
	{
		WriteTryConvertValueMethod(cb, model.Parameters.AsImmutableArray());

		if (model.Parameters.Any(p => p.Type is FieldType.PackedStruct or FieldType.NonPackedStruct or FieldType.GenericType))
			WriteConvertHelperMethod(cb, $"private static bool TryConvertFromValueType<TIn, TOut>(TIn? value, {NotNullAttribute}out TOut? output)");
		if (model.Parameters.Any(p => p.Type is FieldType.ReferenceType or FieldType.GenericType))
			WriteConvertHelperMethod(cb, $"private static bool TryConvertFromReferenceType<TOut>(object? value, {NotNullAttribute}out TOut? output)");
		if (model.Parameters.Any(p => p.Type is FieldType.GenericType))
			cb.AppendLine(
				$"""
				private static bool TryConvertFromGenericType<TIn, TOut>(TIn? value, {NotNullAttribute}out TOut? output) =>
				    typeof(TIn).IsValueType ? TryConvertFromValueType(value, out output) : TryConvertFromReferenceType(value, out output);
				""");
	}

	internal static void AppendEnumDeclaration(CodeBuilder cb, ImmutableArray<Parameter> types)
	{
		// Each struct gets its own tag, plus a None tag and a tag for reference types when there is at least 1 reference type.
		int uniqueTags = types.Count(t => t.Type is FieldType.NonPackedStruct or FieldType.PackedStruct or FieldType.GenericType) 
			+ (types.Any(t => t.Type is FieldType.ReferenceType) ? 2 : 1);

		using (cb.WriteBlock($"private enum {TagEnumIdentifier} : {GetMinimumRequiredSizeTypeForTagIdentifer(uniqueTags)}"))
		{
			cb.AppendLine($"{UninitializedTagIdentifier} = 0,");

			foreach (Parameter type in types)
			{
				if (type.Type is FieldType.ReferenceType)
					continue;

				cb.AppendLine($"{GetIdentifierName(type.FullyQualifiedName)},");
			}

			if (types.Any(t => t.Type is FieldType.ReferenceType))
				cb.AppendLine($"{RefTypeEnumIdentifier}");
		}
	}

	internal static void AppendEnclosedStruct(CodeBuilder cb, TypeModel model)
	{
		cb.AppendLine("[global::System.Obsolete(\"Internal generated type. Do not use directly.\")]");
		cb.AppendGeneratedCodeAttribute();
		cb.AppendLine("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
		cb.AppendLine("[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit)]");
		using (cb.WriteBlock($"internal readonly struct {GetPackedStructIdentifier(model)}"))
		{
			const string fieldOffset = "[global::System.Runtime.InteropServices.FieldOffset(0)]";
			foreach (Parameter type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct))
				cb.AppendLine($"{fieldOffset} public readonly {type.FullyQualifiedName} {GetIdentifierName(type.FullyQualifiedName)};");

			cb.AppendLine();

			foreach (Parameter type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct))
				cb.AppendLine($"public {GetPackedStructIdentifier(model)}({type.FullyQualifiedName} value) => {GetIdentifierName(type.FullyQualifiedName)} = value;");
		}
	}

	private static void WriteTryConvertValueMethod(CodeBuilder cb, ImmutableArray<Parameter> types)
	{
		using (cb.WriteBlock($"private bool TryConvertValue<TOut>({NotNullAttribute}out TOut? output)"))
		{
			cb.AppendLine("output = default;");
			using (cb.WriteBlock($"bool result = {TagFieldIdentifier} switch", false))
			{
				foreach (Parameter type in types)
				{
					if (type.Type is FieldType.ReferenceType)
						continue;

					string methodToCall = type.Type is FieldType.GenericType ? "TryConvertFromGenericType" : "TryConvertFromValueType";
					cb.AppendLine($"{TagEnumIdentifier}.{GetIdentifierName(type.FullyQualifiedName)} => {methodToCall}({GetFieldName(type)}, out output),");
				}

				if (types.Any(t => t.Type is FieldType.ReferenceType))
					cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => TryConvertFromReferenceType({RefTypeFieldIdentifier}, out output),");

				cb.AppendLine("_ => false");
			}
			cb.AppendLine(";");

			cb.AppendLine();
			cb.AppendLine("return result;");
		}
	}

	private static void WriteConvertHelperMethod(CodeBuilder cb, string header)
	{
		using (cb.WriteBlock(header))
		{
			using (cb.WriteBlock("if (value is TOut t)"))
			{
				cb.AppendLine("output = t;");
				cb.AppendLine("return output is not null;");
			}
			cb.AppendLine();
			cb.AppendLine("output = default;");
			cb.AppendLine("return false;");
		}
	}

	private static string GetPackedStructIdentifier(TypeModel model) =>
		$"__NonBoxingUnion_Generated_{GetIdentifierName(GeneratorHelpers.GetModelFullyQualifiedName(model), prefix: null)}_PackedStruct";

	private static string GetFieldName(Parameter field)
	{
		if (field.Type is FieldType.ReferenceType)
			return RefTypeFieldIdentifier;
		if (field.Type is FieldType.PackedStruct)
			return $"{PackableFieldIdentifier}.{GetIdentifierName(field.FullyQualifiedName)}";
		return GetIdentifierName(field.FullyQualifiedName, prefix: '_', convertToCamelCase: true, forcePrefix: true);
	}

	private static string GetEnumIdentifier(Parameter field)
	{
		if (field.Type is FieldType.ReferenceType)
			return RefTypeEnumIdentifier;
		return GetIdentifierName(field.FullyQualifiedName);
	}

	private static string GetIdentifierName(string fullyQualifiedName, char? prefix = '@', bool convertToCamelCase = false, bool forcePrefix = false)
	{
		char[] chars = fullyQualifiedName.ToCharArray();

		if (convertToCamelCase)
			chars[0] = char.ToLower(chars[0]);

		for (int i = 0; i < chars.Length; ++i)
		{
			if (!SyntaxFacts.IsIdentifierPartCharacter(chars[i]))
				chars[i] = '_';
		}

		string replaced = new(chars);
		return forcePrefix || replaced == fullyQualifiedName ? $"{prefix}{replaced}" : replaced;
	}

	private static string GetMinimumRequiredSizeTypeForTagIdentifer(int identifierCount) => identifierCount switch
	{
		> 0 and <= byte.MaxValue => "byte",
		> byte.MaxValue and <= ushort.MaxValue => "ushort",
		> ushort.MaxValue and <= int.MaxValue => "int",
		_ => throw new ArgumentOutOfRangeException(nameof(identifierCount))
	};
}
