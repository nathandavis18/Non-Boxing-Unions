using Microsoft.CodeAnalysis;
using NonBoxingUnions.Shared;
using System;
using System.Collections.Immutable;
using System.Linq;

namespace NonBoxingUnions.Generators;

internal static class UnionMemberHelpers
{
	private const string NotNullAttribute = "[global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] ";
	private const string ConverterHelper = $"{Constants.TypePrefix}Converter";
	private const string ConverterHelperMethod = "TryConvertValueType";
	private const string PackedStructIdentifier = $"{Constants.TypePrefix}PackedStruct";
	private const string PackableFieldIdentifier = $"{Constants.FieldPrefix}packedField";
	private const string RefTypeEnumIdentifier = "__RefType__";
	private const string TagEnumIdentifier = $"{Constants.TypePrefix}Tag";
	private const string TagFieldIdentifier = $"{Constants.FieldPrefix}tag";
	private const string UninitializedTagIdentifier = "__Uninitialized__";

	internal static void AppendFieldDeclarations(CodeBuilder cb, TypeModel model)
	{
		if (model.Parameters.Any(t => t.Type is FieldType.ReferenceType))
			cb.AppendLine($"private readonly object? {Constants.RefTypeFieldIdentifier};");

		if (model.Parameters.Any(t => t.Type is FieldType.PackedStruct))
			cb.AppendLine($"private readonly {PackedStructIdentifier} {PackableFieldIdentifier};");
		
		foreach (FieldInfo type in model.Parameters.Where(t => t.Type is FieldType.NonPackedStruct or FieldType.GenericType))
		{
			string? nullabilityMarker = type.Type is FieldType.GenericType ? "?" : null;
			cb.AppendLine($"private readonly {type.FullNameWithoutNullability}{nullabilityMarker} {type.FieldName};");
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
				if (field.Type is FieldType.PackedStruct)
					cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}({parameter.Name});");
				else
					cb.AppendLine($"{GetFieldName(field)} = {parameter.Name};");
			}
		}
		foreach (FieldInfo type in model.Parameters.Where(p => !p.IsUserDefined))
		{
			string? partialModifier = type.IsUserDefined ? "partial " : null;
			using (cb.WriteBlock($"public {partialModifier}{model.Name}({type.FullyQualifiedName} value)"))
			{
				cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{GetEnumIdentifier(type)};");
				if (type.Type is FieldType.PackedStruct)
					cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}(value);");
				else
					cb.AppendLine($"{GetFieldName(type)} = value;");
			}
		}
	}

	internal static void AppendValueProperty(CodeBuilder cb, TypeModel model)
	{
		using (cb.WriteBlock($"public object? Value => {TagFieldIdentifier} switch", false))
		{
			foreach (FieldInfo type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct or FieldType.NonPackedStruct or FieldType.GenericType))
				cb.AppendLine($"{TagEnumIdentifier}.{GetEnumIdentifier(type)} => {GetFieldName(type)},");

			if (model.Parameters.Any(p => p.Type is FieldType.ReferenceType))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {Constants.RefTypeFieldIdentifier},");

			cb.AppendLine("_ => null");
		}

		cb.AppendLine(";");
	}

	internal static void AppendHasValue(CodeBuilder cb, ImmutableArray<FieldInfo> types)
	{
		using (cb.WriteBlock($"public bool HasValue => {TagFieldIdentifier} switch", false))
		{
			foreach (FieldInfo type in types)
			{
				if (type.Type is FieldType.ReferenceType)
					continue;

				string returnStatement = type.IsNullable ? $"{GetFieldName(type)} is not null" : "true";
				cb.AppendLine($"{TagEnumIdentifier}.{type.FieldName} => {returnStatement},");
			}

			if (types.Any(t => t.Type is FieldType.ReferenceType))
				cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => {Constants.RefTypeFieldIdentifier} is not null,");

			cb.AppendLine("_ => false");
		}
		cb.AppendLine(";");
	}
		

	internal static void AppendTryGetValues(CodeBuilder cb, ImmutableArray<FieldInfo> types)
	{
		foreach (FieldInfo type in types)
		{
			string? notNullAttribute = type.Type is FieldType.ReferenceType or FieldType.GenericType ? NotNullAttribute : null;
			string? nullabilityMarker = type.Type is FieldType.ReferenceType or FieldType.GenericType ? "?" : null;
			using (cb.WriteBlock($"public bool TryGetValue({notNullAttribute}out {type.FullNameWithoutNullability}{nullabilityMarker} value)"))
			{
				using (cb.WriteBlock($"if ({TagFieldIdentifier} is {TagEnumIdentifier}.{GetEnumIdentifier(type)})"))
				{
					string field = type.Type is FieldType.ReferenceType ? $"{type.FieldName} as {type.FullNameWithoutNullability}" : GetFieldName(type);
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
		if (model.Parameters.Any(p => p.Type is FieldType.ReferenceType or FieldType.GenericType))
			WriteConvertHelperMethod(cb, $"private static bool TryConvertFromReferenceType<TOut>(object? value, {NotNullAttribute}out TOut? output)", "TOut");
		if (model.Parameters.Any(p => p.Type is FieldType.GenericType))
			cb.AppendLine(
				$"""
				private static bool TryConvertFromGenericType<TIn, TOut>(TIn? value, {NotNullAttribute}out TOut? output) =>
				    typeof(TIn).IsValueType ? {ConverterHelper}.{ConverterHelperMethod}(value, out output) : TryConvertFromReferenceType(value, out output);
				""");
	}

	internal static void AppendEnumDeclaration(CodeBuilder cb, ImmutableArray<FieldInfo> types)
	{
		// Each struct gets its own tag, plus a None tag and a tag for reference types when there is at least 1 reference type.
		int uniqueTags = types.Count(t => t.Type is FieldType.NonPackedStruct or FieldType.PackedStruct or FieldType.GenericType) 
			+ (types.Any(t => t.Type is FieldType.ReferenceType) ? 1 : 0);

		using (cb.WriteBlock($"private enum {TagEnumIdentifier} : {GetMinimumRequiredSizeTypeForTagIdentifer(uniqueTags)}"))
		{
			cb.AppendLine($"{UninitializedTagIdentifier} = 0,");

			foreach (FieldInfo type in types)
			{
				if (type.Type is FieldType.ReferenceType)
					continue;

				cb.AppendLine($"{type.FieldName},");
			}

			if (types.Any(t => t.Type is FieldType.ReferenceType))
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
			foreach (FieldInfo type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct))
				cb.AppendLine($"{fieldOffset} public readonly {type.FullyQualifiedName} {type.FieldName};");

			cb.AppendLine();

			foreach (FieldInfo type in model.Parameters.Where(t => t.Type is FieldType.PackedStruct))
				cb.AppendLine($"public {PackedStructIdentifier}({type.FullyQualifiedName} value) => {type.FieldName} = value;");
		}
	}

	internal static void WriteValueConverter(CodeBuilder cb)
	{
		const string subType = "GenericConverter";
		const string convertMethod = "Convert";
		const string convertHandler = "ConvertHandler";
		const string reader = "Reader";
		const string createReader = "CreateReader";
		const string unwrap = "UnwrapNullable";
		const string wrap = "WrapNullable";
		const string boxed = "BoxedConversion";
		const string sameType = "SameType";
		const string noConversion = "NoConversion";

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
						    return {sameType};

						if (!typeof(TOut).IsValueType)
						    return {boxed};

						if (global::System.Nullable.GetUnderlyingType(typeof(TIn)) == typeof(TOut))
						    return typeof({subType}<TIn, TOut>)
						        .GetMethod(nameof({unwrap}), {flags})!
						        .MakeGenericMethod(typeof(TOut))
						        .CreateDelegate<{convertHandler}>();

						if (global::System.Nullable.GetUnderlyingType(typeof(TOut)) == typeof(TIn))
						    return typeof({subType}<TIn, TOut>)
						        .GetMethod(nameof({wrap}), {flags})!
						        .MakeGenericMethod(typeof(TIn))
						        .CreateDelegate<{convertHandler}>();

						return {noConversion};
						""");
				}

				using (cb.WriteBlock($"private static bool {unwrap}<T>(T? value, out T output) where T : struct"))
				{
					using (cb.WriteBlock("if (value.HasValue)"))
					{
						cb.AppendLine("output = value.Value;");
						cb.AppendLine("return true;");
					}

					cb.AppendLine("output = default;");
					cb.AppendLine("return false;");
				}

				using (cb.WriteBlock($"private static bool {wrap}<T>(T value, out T? output) where T : struct"))
				{
					cb.AppendLine("output = value;");
					cb.AppendLine("return true;");
				}

				WriteConvertHelperMethod(cb, $"private static bool {boxed}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)", "T2");

				using (cb.WriteBlock($"private static bool {noConversion}<T1, T2>(T1 _, {NotNullAttribute}out T2? output)"))
				{
					cb.AppendLine("output = default;");
					cb.AppendLine("return false;");
				}

				using (cb.WriteBlock($"private static bool {sameType}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)"))
				{
					cb.AppendLine("output = global::System.Runtime.CompilerServices.Unsafe.As<T1, T2>(ref value);");
					cb.AppendLine("return output is not null;");
				}
			}
		}
	}

	private static void WriteTryConvertValueMethod(CodeBuilder cb, ImmutableArray<FieldInfo> types)
	{
		using (cb.WriteBlock($"private bool TryConvertValue<TOut>({NotNullAttribute}out TOut? output)"))
		{
			cb.AppendLine("output = default;");
			using (cb.WriteBlock($"bool result = {TagFieldIdentifier} switch", false))
			{
				foreach (FieldInfo type in types)
				{
					if (type.Type is FieldType.ReferenceType)
						continue;

					string methodToCall = type.Type is FieldType.GenericType ? "TryConvertFromGenericType" : $"{ConverterHelper}.{ConverterHelperMethod}";
					cb.AppendLine($"{TagEnumIdentifier}.{type.FieldName} => {methodToCall}({GetFieldName(type)}, out output),");
				}

				if (types.Any(t => t.Type is FieldType.ReferenceType))
					cb.AppendLine($"{TagEnumIdentifier}.{RefTypeEnumIdentifier} => TryConvertFromReferenceType({Constants.RefTypeFieldIdentifier}, out output),");

				cb.AppendLine("_ => false");
			}
			cb.AppendLine(";");

			cb.AppendLine();
			cb.AppendLine("return result;");
		}
	}

	private static void WriteConvertHelperMethod(CodeBuilder cb, string header, string tOut)
	{
		using (cb.WriteBlock(header))
		{
			using (cb.WriteBlock($"if (value is {tOut} t)"))
			{
				cb.AppendLine("output = t;");
				cb.AppendLine("return true;");
			}
			cb.AppendLine();
			cb.AppendLine("output = default;");
			cb.AppendLine("return false;");
		}
	}

	private static string GetFieldName(FieldInfo field)
	{
		if (field.Type is FieldType.PackedStruct)
			return $"{PackableFieldIdentifier}.{field.FieldName}";
		return field.FieldName;
	}

	private static string GetEnumIdentifier(FieldInfo field)
	{
		if (field.Type is FieldType.ReferenceType)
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
