using Microsoft.CodeAnalysis;
using NonBoxingUnions.Shared;
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.PortableExecutable;

namespace NonBoxingUnions.Generators;

internal static class UnionMemberHelpers
{
	private const string NotNullAttribute = "[global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] ";
	private const string PackedStructIdentifier = $"{Constants.TypePrefix}PackedStruct";
	private const string PackableFieldIdentifier = $"{Constants.FieldPrefix}packedField";
	private const string RefTypeEnumIdentifier = "__RefType__";
	private const string TagEnumIdentifier = $"{Constants.TypePrefix}Tag";
	private const string TagFieldIdentifier = $"{Constants.FieldPrefix}tag";
	private const string UninitializedTagIdentifier = "__Uninitialized__";

	private const string ConverterHelper = $"{Constants.TypePrefix}Converter";
	private const string ConverterHelperMethod = "TryConvertValueType";
	private const string ConverterUnwrap = "TryUnwrapNullable";
	private const string ConverterWrap = "TryWrapNullable";
	private const string ConverterBoxed = "TryBoxedConversion";
	private const string ConverterSameType = "SameType";
	private const string ConverterNoConversion = "NoConversion";

	internal static void AppendFieldDeclarations(CodeBuilder cb, TypeModel model)
	{
		if (model.Parameters.Any(t => t.TypeInfo.Type.IsReference))
			cb.AppendLine($"private readonly object? {Constants.RefTypeFieldIdentifier};");

		if (model.Parameters.Any(t => t.TypeInfo.Type is FieldType.Unmanaged))
			cb.AppendLine($"private readonly {PackedStructIdentifier} {PackableFieldIdentifier};");
		
		foreach (FieldInfo field in model.Parameters.Where(t => t.TypeInfo.Type is FieldType.Struct or FieldType.Generic or FieldType.GenericStruct))
		{
			string? nullabilityMarker = field.TypeInfo.Type is FieldType.Generic ? "?" : null;
			cb.AppendLine($"private readonly {field.TypeInfo.RawFullyQualifiedName}{nullabilityMarker} {field.FieldName};");
		}

		cb.AppendLine($"private readonly {TagEnumIdentifier} {TagFieldIdentifier};");
	}

	internal static void AppendConstructors(CodeBuilder cb, TypeModel model)
	{
		for (int i = 0; i < model.Constructors.Length; ++i)
		{
			ConstructorParameter parameter = model.Constructors[i];
			if (parameter.RefKind is not RefKind.In and not RefKind.None)
				continue;

			FieldInfo field = model.Parameters[i];

			string? prefix = parameter.RefKind is RefKind.In ? "in " : parameter.IsParams ? "params " : null;
			using (cb.WriteBlock($"public partial {model.Name}({prefix}{parameter.FullyQualifiedName} {parameter.Name})"))
			{
				cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{GetEnumIdentifier(field)};");
				if (field.TypeInfo.Type is FieldType.Unmanaged)
					cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}({parameter.Name});");
				else
					cb.AppendLine($"{GetFieldName(field)} = {parameter.Name};");
			}
		}
		foreach (FieldInfo field in model.Parameters.Where(p => !p.TypeInfo.IsUserDefined))
		{
			using (cb.WriteBlock($"public {model.Name}({field.TypeInfo.FullyQualifiedName} value)"))
			{
				cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{GetEnumIdentifier(field)};");
				if (field.TypeInfo.Type is FieldType.Unmanaged)
					cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}(value);");
				else
					cb.AppendLine($"{GetFieldName(field)} = value;");
			}
		}
	}

	internal static void AppendValueProperty(CodeBuilder cb, TypeModel model)
	{
		using (cb.WriteBlock($"public object? Value => {TagFieldIdentifier} switch", false))
		{
			foreach (FieldInfo field in model.Parameters.Where(t => t.TypeInfo.Type.RequiresDiscriminatedField))
				cb.AppendLine($"{TagEnumIdentifier}.{GetEnumIdentifier(field)} => {GetFieldName(field)},");

			if (model.Parameters.Any(p => p.TypeInfo.Type.IsReference))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {Constants.RefTypeFieldIdentifier},");

			cb.AppendLine("_ => null");
		}

		cb.AppendLine(";");
	}

	internal static void AppendHasValue(CodeBuilder cb, ImmutableArray<FieldInfo> fields)
	{
		using (cb.WriteBlock($"public bool HasValue => {TagFieldIdentifier} switch", false))
		{
			foreach (FieldInfo field in fields)
			{
				if (field.TypeInfo.Type.IsReference)
					continue;

				string returnStatement = field.NullabilityInfo.IsNullable ? $"{GetFieldName(field)} is not null" : "true";
				cb.AppendLine($"{TagEnumIdentifier}.{field.FieldName} => {returnStatement},");
			}

			if (fields.Any(t => t.TypeInfo.Type.IsReference))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {Constants.RefTypeFieldIdentifier} is not null,");

			cb.AppendLine("_ => false");
		}
		cb.AppendLine(";");
	}
		

	internal static void AppendTryGetValues(CodeBuilder cb, TypeModel model)
	{
		foreach (FieldInfo field in model.Parameters)
		{
			string? notNullAttribute = field.TypeInfo.Type.UsesNullReference ? NotNullAttribute : null;
			string? nullabilityMarker = field.TypeInfo.Type.UsesNullReference ? "?" : null;
			using (cb.WriteBlock($"public bool TryGetValue({notNullAttribute}out {field.TypeInfo.RawFullyQualifiedName}{nullabilityMarker} value)"))
			{
				using (cb.WriteBlock($"if ({TagFieldIdentifier} is {TagEnumIdentifier}.{GetEnumIdentifier(field)})"))
				{
					string fieldName = field.TypeInfo.Type.IsReference ? $"{Constants.RefTypeFieldIdentifier} as {field.TypeInfo.RawFullyQualifiedName}" : GetFieldName(field);
					cb.AppendLine($"value = {fieldName};");
					string returnStatement = field.NullabilityInfo.IsNullable ? "value is not null" : "true";
					cb.AppendLine($"return {returnStatement};");				
				}
				cb.AppendLine();

				if (model.EnableStrictValueTypeMatching)
				{
					cb.AppendLine("value = default;");
					cb.AppendLine("return false;");
				}
				else
					WriteTryGetValueConversion(cb, field, model.Parameters.AsImmutableArray());
			}
		}
	}

	internal static void AppendEnumDeclaration(CodeBuilder cb, ImmutableArray<FieldInfo> types)
	{
		// Each struct gets its own tag, plus a None tag and a tag for reference types when there is at least 1 reference type.
		int uniqueTags = types.Count(t => t.TypeInfo.Type.RequiresDiscriminatedField) 
			+ (types.Any(t => t.TypeInfo.Type.IsReference) ? 1 : 0);

		using (cb.WriteBlock($"private enum {TagEnumIdentifier} : {GetMinimumRequiredSizeTypeForTagIdentifer(uniqueTags)}"))
		{
			cb.AppendLine($"{UninitializedTagIdentifier} = 0,");

			foreach (FieldInfo type in types)
			{
				if (type.TypeInfo.Type.IsReference)
					continue;

				cb.AppendLine($"{type.FieldName},");
			}

			if (types.Any(t => t.TypeInfo.Type.IsReference))
				cb.AppendLine($"{RefTypeEnumIdentifier}");
		}
	}

	internal static void AppendEnclosedStruct(CodeBuilder cb, TypeModel model)
	{
		cb.AppendLine("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
		cb.AppendLine("[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit)]");
		using (cb.WriteBlock($"private readonly struct {PackedStructIdentifier}"))
		{
			const string fieldOffset = "[global::System.Runtime.InteropServices.FieldOffset(0)]";
			foreach (FieldInfo type in model.Parameters.Where(t => t.TypeInfo.Type is FieldType.Unmanaged))
				cb.AppendLine($"{fieldOffset} public readonly {type.TypeInfo.FullyQualifiedName} {type.FieldName};");

			cb.AppendLine();

			foreach (FieldInfo type in model.Parameters.Where(t => t.TypeInfo.Type is FieldType.Unmanaged))
				cb.AppendLine($"public {PackedStructIdentifier}({type.TypeInfo.FullyQualifiedName} value) => {type.FieldName} = value;");
		}
	}

	internal static void WriteValueConverter(CodeBuilder cb)
	{
		const string subType = "GenericConverter";
		const string convertMethod = "Convert";
		const string convertHandler = "ConvertHandler";
		const string reader = "Reader";
		const string createReader = "CreateReader";

		const string flags = "global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.Static";

		using (cb.WriteBlock($"file static class {ConverterHelper}"))
		{
			cb.AppendLine(
				$"""
				public static bool {ConverterHelperMethod}<TIn, TOut>(TIn value, {NotNullAttribute}out TOut? output) =>
				    {subType}<TIn, TOut>.{convertMethod}(value, out output);
				""");

			using (cb.WriteBlock($"private static class {subType}<TIn, TOut>"))
			{
				cb.AppendLine($"private delegate bool {convertHandler}(TIn value, {NotNullAttribute}out TOut? output);");
				cb.AppendLine($"private static readonly {convertHandler} {reader} = {createReader}();");
				cb.AppendLine(
					$"""
					public static bool {convertMethod}(TIn value, {NotNullAttribute}out TOut? output) =>
					    {reader}(value, out output);
					""");

				using (cb.WriteBlock($"private static {convertHandler} {createReader}()"))
				{
					cb.AppendLine(
						$"""
						if (typeof(TIn) == typeof(TOut))
						    return {ConverterSameType};

						if (!typeof(TOut).IsValueType || !typeof(TIn).IsValueType)
						    return {ConverterBoxed};

						if (global::System.Nullable.GetUnderlyingType(typeof(TIn)) == typeof(TOut))
						    return typeof({ConverterHelper})
						        .GetMethod(nameof({ConverterUnwrap}), {flags})!
						        .MakeGenericMethod(typeof(TOut))
						        .CreateDelegate<{convertHandler}>();

						if (global::System.Nullable.GetUnderlyingType(typeof(TOut)) == typeof(TIn))
						    return typeof({ConverterHelper})
						        .GetMethod(nameof({ConverterWrap}), {flags})!
						        .MakeGenericMethod(typeof(TIn))
						        .CreateDelegate<{convertHandler}>();

						return {ConverterNoConversion};
						""");
				}
			}
			cb.AppendLine();

			using (cb.WriteBlock($"internal static bool {ConverterUnwrap}<T>(T? value, out T output) where T : struct"))
			{
				using (cb.WriteBlock("if (value.HasValue)"))
				{
					cb.AppendLine("output = value.Value;");
					cb.AppendLine("return true;");
				}

				cb.AppendLine("output = default;");
				cb.AppendLine("return false;");
			}

			using (cb.WriteBlock($"internal static bool {ConverterWrap}<T>(T value, out T? output) where T : struct"))
			{
				cb.AppendLine("output = value;");
				cb.AppendLine("return true;");
			}

			using (cb.WriteBlock($"internal static bool {ConverterBoxed}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)"))
			{
				using (cb.WriteBlock($"if (value is T2 t)"))
				{
					cb.AppendLine("output = t;");
					cb.AppendLine("return true;");
				}
				cb.AppendLine();
				cb.AppendLine("output = default;");
				cb.AppendLine("return false;");
			}

			using (cb.WriteBlock($"internal static bool {ConverterSameType}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)"))
			{
				cb.AppendLine("output = global::System.Runtime.CompilerServices.Unsafe.As<T1, T2>(ref value);");
				cb.AppendLine("return output is not null;");
			}

			using (cb.WriteBlock($"internal static bool {ConverterNoConversion}<T>({NotNullAttribute}out T? output)"))
			{
				cb.AppendLine("output = default;");
				cb.AppendLine("return false;");
			}

			using (cb.WriteBlock($"private static bool {ConverterNoConversion}<T1, T2>(T1 _, {NotNullAttribute}out T2? output)"))
			{
				cb.AppendLine("output = default;");
				cb.AppendLine("return false;");
			}
		}
	}

	private static void WriteTryGetValueConversion(CodeBuilder cb, FieldInfo currentField, ImmutableArray<FieldInfo> allFields)
	{
		using (cb.WriteBlock($"return {TagFieldIdentifier} switch", false))
		{
			foreach (FieldInfo field in allFields)
			{
				if (field == currentField || field.TypeInfo.Type.IsReference)
					continue;

				cb.Append($"{TagEnumIdentifier}.{GetEnumIdentifier(field)} => ");
				if (currentField.TypeInfo.Type.IsTypeKnown && field.TypeInfo.Type.IsTypeKnown)
				{
					if (currentField.NullabilityInfo.UnderlyingType == field.TypeInfo)
						cb.AppendLine($"{ConverterHelper}.{ConverterWrap}({GetFieldName(field)}, out value),");
					else if (currentField.TypeInfo == field.NullabilityInfo.UnderlyingType)
						cb.AppendLine($"{ConverterHelper}.{ConverterUnwrap}({GetFieldName(field)}, out value),");
					else if (currentField.TypeInfo.Type.IsReference)
						cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
					else
						cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
				}
				else
				{
					if (currentField.TypeInfo.Type.HasValueTypeConstraint && field.TypeInfo.Type.HasValueTypeConstraint)
					{
						if (currentField.NullabilityInfo.IsNullable == field.NullabilityInfo.IsNullable)
							cb.AppendLine($"typeof({currentField.TypeInfo.FullyQualifiedName}) == typeof({field.TypeInfo.FullyQualifiedName}) ? {ConverterHelper}.{ConverterSameType}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
						else if (currentField.NullabilityInfo.IsNullable)
							cb.AppendLine($"global::System.Nullable.GetUnderlyingType(typeof({currentField.TypeInfo.FullyQualifiedName})) == typeof({field.TypeInfo.FullyQualifiedName}) ? {ConverterHelper}.{ConverterSameType}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
						else
							cb.AppendLine($"typeof({currentField.TypeInfo.FullyQualifiedName}) == global::System.Nullable.GetUnderlyingType(typeof({field.TypeInfo.FullyQualifiedName})) ? {ConverterHelper}.{ConverterSameType}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
					}
					else if (currentField.TypeInfo.Type.IsReference || field.TypeInfo.Type.IsReference)
						cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
					else
						cb.AppendLine($"{ConverterHelper}.{ConverterHelperMethod}({GetFieldName(field)}, out value),");
				}
			}

			if (allFields.Any(f => f.TypeInfo.Type.IsReference))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {ConverterHelper}.{ConverterBoxed}({Constants.RefTypeFieldIdentifier}, out value),");

			cb.AppendLine($"_ => {ConverterHelper}.{ConverterNoConversion}(out value)");
		}
		cb.AppendLine(";");
	}

	private static string GetFieldName(FieldInfo field)
	{
		if (field.TypeInfo.Type is FieldType.Unmanaged)
			return $"{PackableFieldIdentifier}.{field.FieldName}";
		return field.FieldName;
	}

	private static string GetEnumIdentifier(FieldInfo field)
	{
		if (field.TypeInfo.Type.IsReference)
			return RefTypeEnumIdentifier;
		return field.FieldName;
	}

	private static string GetMinimumRequiredSizeTypeForTagIdentifer(int identifierCount) => identifierCount switch
	{
		> 0 and <= byte.MaxValue => "byte",
		> byte.MaxValue and <= ushort.MaxValue => "ushort",
		> ushort.MaxValue and <= int.MaxValue => "int",
		_ => throw new ArgumentOutOfRangeException(nameof(identifierCount))
	};
}
