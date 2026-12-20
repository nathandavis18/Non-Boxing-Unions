using Microsoft.CodeAnalysis;
using NonBoxingUnions.Shared;
using System.Collections.Immutable;

namespace NonBoxingUnions.Generators;

internal static class UnionMemberHelpers
{
    private const string NotNullAttribute = "[global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] ";
    private const string PackedStructIdentifier = $"{Constants.TypePrefix}PackedStruct";
    private const string PackableFieldIdentifier = $"{Constants.FieldPrefix}packedField";
    private const string TagEnumIdentifier = $"{Constants.TypePrefix}Tag";
    private const string TagFieldIdentifier = $"{Constants.FieldPrefix}tag";
    private const string UninitializedTagIdentifier = "__Uninitialized__";

    private const string ConverterHelper = $"{Constants.TypePrefix}Converter";
    private const string GenericConvertMethod = "TryConvertUnknownGeneric";
    private const string GenericToStructConvertMethod = "TryConvertGenericToStruct";
    private const string StructToGenericConvertMethod = "TryConvertStructToGeneric";
    private const string ConverterUnwrap = "TryUnwrapNullable";
    private const string ConverterWrap = "TryWrapNullable";
    private const string ConverterUnwrapGeneric = "TryUnwrapGenericNullable";
    private const string ConverterWrapGeneric = "TryWrapGenericNullable";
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
        foreach (FieldInfo field in model.Parameters.Where(p => p.TypeInfo.UserDefined?.CaseType is not null))
        {
            UserDefinedCaseType userDefined = field.TypeInfo.UserDefined!.Value.CaseType!.Value;
            string? refKind = userDefined.RefKind switch
            {
                RefKind.In => "in ",
                RefKind.Out => "out ",
                RefKind.Ref => "ref ",
                RefKind.RefReadOnlyParameter => "ref readonly ",
                _ => null
            };
            string? paramsKind = userDefined.IsParams ? "params " : null;
            string prefix = $"{paramsKind}{refKind}"; 
            string? scoped = userDefined.IsScoped ? "scoped " : null;
            using (cb.WriteBlock($"public partial {model.Name}({scoped}{prefix}{field.TypeInfo.FullyQualifiedName} {userDefined.ParameterName})"))
            {
                cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{field.EnumIdentifier};");
                if (field.TypeInfo.Type is FieldType.Unmanaged)
                    cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}({userDefined.ParameterName});");
                else
                    cb.AppendLine($"{GetFieldName(field)} = {userDefined.ParameterName};");
            }
        }

        foreach (FieldInfo field in model.Parameters.Where(p => p.TypeInfo.UserDefined is null))
        {
            using (cb.WriteBlock($"public {model.Name}({field.TypeInfo.FullyQualifiedName} value)"))
            {
                cb.AppendLine($"{TagFieldIdentifier} = {TagEnumIdentifier}.{field.EnumIdentifier};");
                if (field.TypeInfo.Type is FieldType.Unmanaged)
                    cb.AppendLine($"{PackableFieldIdentifier} = new {PackedStructIdentifier}(value);");
                else
                    cb.AppendLine($"{GetFieldName(field)} = value;");
            }
        }
    }

    internal static void AppendValueProperty(CodeBuilder cb, ImmutableArray<FieldInfo> fields)
    {
        using (cb.WriteBlock($"public object? Value => {TagFieldIdentifier} switch", false))
        {
            foreach (FieldInfo field in fields.Where(t => t.TypeInfo.Type.RequiresDiscriminatedField))
                cb.AppendLine($"{TagEnumIdentifier}.{field.EnumIdentifier} => {GetFieldName(field)},");

            if (fields.Any(p => p.TypeInfo.Type.IsReference))
            {
                string refTypeEnums = string.Join(" or ", fields.Where(p => p.TypeInfo.Type.IsReference).Select(p => $"{TagEnumIdentifier}.{p.EnumIdentifier}"));
                cb.AppendLine($"{refTypeEnums} => {Constants.RefTypeFieldIdentifier},");
            }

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
                cb.AppendLine($"{TagEnumIdentifier}.{field.EnumIdentifier} => {returnStatement},");
            }

            if (fields.Any(p => p.TypeInfo.Type.IsReference))
            {
                string refTypeEnums = string.Join(" or ", fields.Where(p => p.TypeInfo.Type.IsReference).Select(p => $"{TagEnumIdentifier}.{p.EnumIdentifier}"));
                cb.AppendLine($"{refTypeEnums} => {Constants.RefTypeFieldIdentifier} is not null,");
            }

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
                using (cb.WriteBlock($"if ({TagFieldIdentifier} is {TagEnumIdentifier}.{field.EnumIdentifier})"))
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
        using (cb.WriteBlock($"private enum {TagEnumIdentifier} : {GetMinimumRequiredSizeTypeForTagIdentifer(types.Length)}"))
        {
            cb.AppendLine($"{UninitializedTagIdentifier} = 0,");
            cb.AppendLine(string.Join(",\n", types.Select(t => t.EnumIdentifier)));
        }
    }

    internal static void AppendEqualsAndGetHashCode(CodeBuilder cb, TypeModel model)
    {
        using (cb.WriteBlock("public override bool Equals(object? obj)"))
        {
            cb.AppendLine($"if (obj is not {model.FullName} other)");
            cb.Indent();
            cb.AppendLine("return false;");
            cb.UnIndent();

            cb.AppendLine();
            cb.AppendLine($"if (Value is null)");
            cb.Indent();
            cb.AppendLine("return other.Value is null;");
            cb.UnIndent();

            cb.AppendLine("return Value.Equals(other.Value);");
        }
        cb.AppendLine();
        cb.AppendLine($"public override int GetHashCode() => Value?.GetHashCode() ?? 0;");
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

    internal static void WriteValueConverter(CodeBuilder cb, ImmutableArray<FieldInfo> fields)
    {
        const string unconstrainedSubType = "GenericConverter";
        const string structToGenericSubType = "StructToGenericConverter";
        const string genericToStructSubType = "GenericToStructConverter";
        const string unwrapGeneric = "GenericToStructUnwrapper";
        const string wrapGeneric = "GenericToStructWrapper";
        const string convertMethod = "Convert";
        const string convertHandler = "ConvertHandler";
        const string reader = "Reader";
        const string createReader = "CreateReader";
        const string isSameType = "IsSameType";
        const string isSameNullableType = "IsSameNullableType";
        const string isAssignable = "IsAssignable";
        const string isInNullableOfOut = "IsInNullableOfOut";
        const string isOutNullableOfIn = "IsOutNullableOfIn";
        const string unsafeAs = "global::System.Runtime.CompilerServices.Unsafe.As";
        const string aggressiveInline = "[global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]";

        const string flags = "global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.Static";

        using (cb.WriteBlock($"file static class {ConverterHelper}"))
        {
            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic) >= 2)
            {
                cb.AppendLine(
                    $"""
					{aggressiveInline}
					public static bool {GenericConvertMethod}<TIn, TOut>(TIn value, {NotNullAttribute}out TOut? output) =>
					    {unconstrainedSubType}<TIn, TOut>.{convertMethod}(value, out output);
					""");
                cb.AppendLine();
            }
            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic or FieldType.GenericStruct) >= 1 && fields.Count(f => f.TypeInfo.Type.HasValueTypeConstraint) >= 1)
            {
                cb.AppendLine(
                    $"""
					{aggressiveInline}
					public static bool {GenericToStructConvertMethod}<TIn, TOut>(TIn value, out TOut output) where TOut : struct =>
					    {genericToStructSubType}<TIn, TOut>.{convertMethod}(value, out output);
					""");
                cb.AppendLine();
                cb.AppendLine(
                    $"""
					{aggressiveInline}
					public static bool {GenericToStructConvertMethod}<TIn, TOut>(TIn value, {NotNullAttribute}out TOut? output) where TOut : struct =>
					    {genericToStructSubType}<TIn, TOut>.{convertMethod}(value, out output);
					""");
                cb.AppendLine();
                cb.AppendLine(
                    $"""
					{aggressiveInline}
					public static bool {StructToGenericConvertMethod}<TIn, TOut>(TIn value, {NotNullAttribute}out TOut? output) where TIn : struct =>
					    {structToGenericSubType}<TIn, TOut>.{convertMethod}(value, out output);
					""");
                cb.AppendLine();
                cb.AppendLine(
                    $"""
					{aggressiveInline}
					public static bool {StructToGenericConvertMethod}<TIn, TOut>(TIn? value, {NotNullAttribute}out TOut? output) where TIn : struct =>
					    {structToGenericSubType}<TIn, TOut>.{convertMethod}(value, out output);
					""");

                cb.AppendLine();
                using (cb.WriteBlock($"private static class {genericToStructSubType}<TIn, TOut> where TOut : struct"))
                {
                    cb.AppendLine($"private static readonly bool {isSameType} = typeof(TIn) == typeof(TOut);");
                    cb.AppendLine($"private static readonly bool {isSameNullableType} = typeof(TIn) == typeof(TOut?);");
                    cb.AppendLine($"private static readonly bool {isAssignable} = typeof(TIn).IsInterface || typeof(TIn) == typeof(global::System.ValueType) || typeof(TIn) == typeof(object) || (typeof(TOut).IsEnum && typeof(TIn) == typeof(global::System.Enum));");
                    cb.AppendLine($"private static readonly bool {isInNullableOfOut} = {isSameNullableType};");
                    cb.AppendLine($"private static readonly bool {isOutNullableOfIn} = {isSameType};");
                    cb.AppendLine();

                    cb.AppendLine(aggressiveInline);
                    using (cb.WriteBlock($"public static bool {convertMethod}(TIn value, out TOut output)"))
                    {
                        cb.AppendLine(
                            $"""
							if ({isSameType})
							    return {ConverterSameType}(value, out output);

							if ({isAssignable})
							    return {ConverterBoxed}(value, out output);

							if ({isInNullableOfOut})
							    return {ConverterUnwrapGeneric}(value, out output);

							return {ConverterNoConversion}(out output);
							""");
                    }

                    cb.AppendLine();
                    cb.AppendLine(aggressiveInline);
                    using (cb.WriteBlock($"public static bool {convertMethod}(TIn value, {NotNullAttribute}out TOut? output)"))
                    {
                        cb.AppendLine(
                            $"""
							if ({isSameNullableType})
							    return {ConverterSameType}(value, out output);

							if ({isAssignable})
							    return {ConverterBoxed}(value, out output);

							if ({isOutNullableOfIn})
							    return {ConverterWrapGeneric}(value, out output);

							return {ConverterNoConversion}(out output);
							""");
                    }
                }
                cb.AppendLine();

                using (cb.WriteBlock($"private static class {structToGenericSubType}<TIn, TOut> where TIn : struct"))
                {
                    cb.AppendLine($"private static readonly bool {isSameType} = typeof(TIn) == typeof(TOut);");
                    cb.AppendLine($"private static readonly bool {isSameNullableType} = typeof(TIn?) == typeof(TOut);");
                    cb.AppendLine($"private static readonly bool {isAssignable} = typeof(TOut).IsInterface || typeof(TOut) == typeof(global::System.ValueType) || typeof(TOut) == typeof(object) || (typeof(TIn).IsEnum && typeof(TOut) == typeof(global::System.Enum));");
                    cb.AppendLine($"private static readonly bool {isInNullableOfOut} = {isSameType};");
                    cb.AppendLine($"private static readonly bool {isOutNullableOfIn} = {isSameNullableType};");
                    cb.AppendLine();

                    cb.AppendLine(aggressiveInline);
                    using (cb.WriteBlock($"public static bool {convertMethod}(TIn value, {NotNullAttribute}out TOut? output)"))
                    {
                        cb.AppendLine(
                            $"""
							if ({isSameType})
							    return {ConverterSameType}(value, out output);

							if ({isAssignable})
							    return {ConverterBoxed}(value, out output);

							if ({isOutNullableOfIn})
							    return {wrapGeneric}(value, out output);

							return {ConverterNoConversion}(out output);
							""");
                    }

                    cb.AppendLine();
                    cb.AppendLine(aggressiveInline);
                    using (cb.WriteBlock($"public static bool {convertMethod}(TIn? value, {NotNullAttribute}out TOut? output)"))
                    {
                        cb.AppendLine(
                            $"""
							if ({isSameNullableType})
							    return {ConverterSameType}(value, out output);

							if ({isAssignable})
							    return {ConverterBoxed}(value, out output);

							if ({isInNullableOfOut})
							    return {unwrapGeneric}(value, out output);

							return {ConverterNoConversion}(out output);
							""");
                    }
                }
                cb.AppendLine();
            }

            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic) >= 2)
            {
                using (cb.WriteBlock($"private static class {unconstrainedSubType}<TIn, TOut>"))
                {
                    cb.AppendLine($"private delegate bool {convertHandler}(TIn value, {NotNullAttribute}out TOut? output);");
                    cb.AppendLine($"private static readonly {convertHandler} {reader} = {createReader}();");
                    cb.AppendLine();

                    cb.AppendLine(aggressiveInline);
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
            }

            cb.AppendLine(aggressiveInline);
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

            cb.AppendLine();
            cb.AppendLine(aggressiveInline);
            using (cb.WriteBlock($"internal static bool {ConverterWrap}<T>(T value, out T? output) where T : struct"))
            {
                cb.AppendLine("output = value;");
                cb.AppendLine("return true;");
            }

            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic or FieldType.GenericStruct) >= 1 && fields.Count(f => f.TypeInfo.Type.HasValueTypeConstraint) >= 1)
            {
                cb.AppendLine();
                cb.AppendLine(aggressiveInline);
                using (cb.WriteBlock($"internal static bool {ConverterUnwrapGeneric}<T1, T2>(T1 value, out T2 output) where T2 : struct"))
                {
                    cb.AppendLine($"T2? tmp = {unsafeAs}<T1, T2?>(ref value);");
                    using (cb.WriteBlock("if (tmp.HasValue)"))
                    {
                        cb.AppendLine("output = tmp.Value;");
                        cb.AppendLine("return true;");
                    }

                    cb.AppendLine("output = default;");
                    cb.AppendLine("return false;");
                }

                cb.AppendLine();
                cb.AppendLine(aggressiveInline);
                using (cb.WriteBlock($"internal static bool {ConverterWrapGeneric}<T1, T2>(T1 value, out T2? output) where T2 : struct"))
                {
                    cb.AppendLine($"T2 tmp = {unsafeAs}<T1, T2>(ref value);");
                    cb.AppendLine("output = tmp;");
                    cb.AppendLine("return true;");
                }
            }

            cb.AppendLine();
            cb.AppendLine(aggressiveInline);
            using (cb.WriteBlock($"internal static bool {ConverterBoxed}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)"))
            {
                using (cb.WriteBlock("if (value is T2 t)"))
                {
                    cb.AppendLine("output = t;");
                    cb.AppendLine("return true;");
                }
                cb.AppendLine();
                cb.AppendLine("output = default;");
                cb.AppendLine("return false;");
            }

            cb.AppendLine();
            cb.AppendLine(aggressiveInline);
            using (cb.WriteBlock($"internal static bool {ConverterSameType}<T1, T2>(T1 value, {NotNullAttribute}out T2? output)"))
            {
                cb.AppendLine($"output = {unsafeAs}<T1, T2>(ref value);");
                cb.AppendLine("return output is not null;");
            }

            cb.AppendLine();
            cb.AppendLine(aggressiveInline);
            using (cb.WriteBlock($"internal static bool {ConverterNoConversion}<T>({NotNullAttribute}out T? output)"))
            {
                cb.AppendLine("output = default;");
                cb.AppendLine("return false;");
            }

            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic or FieldType.GenericStruct) >= 1 && fields.Count(f => f.TypeInfo.Type.HasValueTypeConstraint) >= 1)
            {
                cb.AppendLine();
                cb.AppendLine(aggressiveInline);
                using (cb.WriteBlock($"private static bool {wrapGeneric}<T1, T2>(T1 value, out T2 output) where T1 : struct"))
                {
                    cb.AppendLine("T1? tmp = value;");
                    cb.AppendLine($"output = {unsafeAs}<T1?, T2>(ref tmp);");
                    cb.AppendLine("return true;");
                }

                cb.AppendLine();
                cb.AppendLine(aggressiveInline);
                using (cb.WriteBlock($"private static bool {unwrapGeneric}<T1, T2>(T1? value, {NotNullAttribute}out T2? output) where T1 : struct"))
                {
                    using (cb.WriteBlock("if (value.HasValue)"))
                    {
                        cb.AppendLine("T1 tmp = value.Value;");
                        cb.AppendLine($"output = {unsafeAs}<T1, T2>(ref tmp)!;");
                        cb.AppendLine("return true;");
                    }
                    cb.AppendLine();
                    cb.AppendLine("output = default;");
                    cb.AppendLine("return false;");
                }
            }

            if (fields.Count(f => f.TypeInfo.Type is FieldType.Generic) >= 2)
            {
                cb.AppendLine();
                cb.AppendLine(aggressiveInline);
                using (cb.WriteBlock($"private static bool {ConverterNoConversion}<T1, T2>(T1 _, {NotNullAttribute}out T2? output)"))
                {
                    cb.AppendLine("output = default;");
                    cb.AppendLine("return false;");
                }
            }
        }
    }

    private static void WriteTryGetValueConversion(CodeBuilder cb, FieldInfo currentField, ImmutableArray<FieldInfo> allFields)
    {
        using (cb.WriteBlock($"return {TagFieldIdentifier} switch", false))
        {
            foreach (FieldInfo field in allFields)
            {
                if (field == currentField)
                    continue;

                cb.Append($"{TagEnumIdentifier}.{field.EnumIdentifier} => ");
                if (currentField.TypeInfo.Type.IsTypeKnown && field.TypeInfo.Type.IsTypeKnown)
                {
                    if (field.TypeInfo.Type.HasValueTypeConstraint)
                    {
                        if (currentField.NullabilityInfo.UnderlyingType?.AreTypesEqual(field.TypeInfo) ?? false)
                            cb.AppendLine($"{ConverterHelper}.{ConverterWrap}({GetFieldName(field)}, out value),");
                        else if (currentField.TypeInfo.AreTypesEqual(field.NullabilityInfo.UnderlyingType))
                            cb.AppendLine($"{ConverterHelper}.{ConverterUnwrap}({GetFieldName(field)}, out value),");
                        else if (field.AssignableTo.Any(t => t.AreTypesEqual(currentField.TypeInfo)) || currentField.AssignableTo.Any(t => t.AreTypesEqual(field.TypeInfo)) || field.TypeInfo.Type is FieldType.Interface || currentField.TypeInfo.Type is FieldType.Interface)
                            cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                        else
                            cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
                    }
                    else
                    {
                        if (currentField.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Delegate) && field.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Delegate))
                            cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                        else if (currentField.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Sealed) || field.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Sealed))
                        {
                            if (field.AssignableTo.Any(t => t.AreTypesEqual(currentField.TypeInfo)) || currentField.AssignableTo.Any(t => t.AreTypesEqual(field.TypeInfo)) || field.TypeInfo.Type is FieldType.Interface || currentField.TypeInfo.Type is FieldType.Interface)
                                cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                            else
                                cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
                        }
                        else
                            cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                    }
                }
                else
                {
                    if (currentField.TypeInfo.Type.HasValueTypeConstraint && field.TypeInfo.Type.HasValueTypeConstraint)
                    {
                        if (currentField.NullabilityInfo.UnderlyingType?.AreTypesEqual(field.TypeInfo) ?? false)
                            cb.AppendLine($"{ConverterHelper}.{ConverterWrap}({GetFieldName(field)}, out value),");
                        else if (currentField.TypeInfo.AreTypesEqual(field.NullabilityInfo.UnderlyingType))
                            cb.AppendLine($"{ConverterHelper}.{ConverterUnwrap}({GetFieldName(field)}, out value),");
                        else if (currentField.NullabilityInfo.IsNullable == field.NullabilityInfo.IsNullable)
                            cb.AppendLine($"typeof({currentField.TypeInfo.FullyQualifiedName}) == typeof({field.TypeInfo.FullyQualifiedName}) ? {ConverterHelper}.{ConverterSameType}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
                        else if (currentField.NullabilityInfo.IsNullable)
                            cb.AppendLine($"typeof({currentField.NullabilityInfo.UnderlyingType!.Value.RawFullyQualifiedName}) == typeof({field.TypeInfo.FullyQualifiedName}) ? {ConverterHelper}.{ConverterWrapGeneric}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
                        else if (field.NullabilityInfo.IsNullable)
                            cb.AppendLine($"typeof({currentField.TypeInfo.FullyQualifiedName}) == typeof({field.NullabilityInfo.UnderlyingType!.Value.RawFullyQualifiedName}) ? {ConverterHelper}.{ConverterUnwrapGeneric}({GetFieldName(field)}, out value) : {ConverterHelper}.{ConverterNoConversion}(out value),");
                        else
                            cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
                    }
                    else if (field.TypeInfo.Type.HasValueTypeConstraint)
                    {
                        if (currentField.TypeInfo.Type is FieldType.GenericReference or FieldType.Interface || field.AssignableTo.Any(t => t.AreTypesEqual(currentField.TypeInfo)) || currentField.AssignableTo.Any(t => t.AreTypesEqual(field.TypeInfo)))
                            cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                        else if ((field.TypeInfo.Type is FieldType.GenericStruct && !currentField.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Sealed)) || currentField.TypeInfo.Type is FieldType.Generic)
                            cb.AppendLine($"{ConverterHelper}.{StructToGenericConvertMethod}({GetFieldName(field)}, out value),");
                        else
                            cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
                    }
                    else if (currentField.TypeInfo.Type.HasValueTypeConstraint)
                    {
                        if (field.TypeInfo.Type is FieldType.GenericReference or FieldType.Interface || field.AssignableTo.Any(t => t.AreTypesEqual(currentField.TypeInfo)) || currentField.AssignableTo.Any(t => t.AreTypesEqual(field.TypeInfo)))
                            cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                        else if ((currentField.TypeInfo.Type is FieldType.GenericStruct && !field.TypeInfo.AdditonalFlags.HasFlag(AdditionalTypeFlags.Sealed)) || field.TypeInfo.Type is FieldType.Generic)
                            cb.AppendLine($"{ConverterHelper}.{GenericToStructConvertMethod}({GetFieldName(field)}, out value),");
                        else
                            cb.AppendLine($"{ConverterHelper}.{ConverterNoConversion}(out value),");
                    }
                    else if (currentField.TypeInfo.Type.IsReference || field.TypeInfo.Type.IsReference)
                        cb.AppendLine($"{ConverterHelper}.{ConverterBoxed}({GetFieldName(field)}, out value),");
                    else
                        cb.AppendLine($"{ConverterHelper}.{GenericConvertMethod}({GetFieldName(field)}, out value),");
                }
            }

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

    private static string GetMinimumRequiredSizeTypeForTagIdentifer(int identifierCount) => identifierCount switch
    {
        > 0 and <= byte.MaxValue => "byte",
        > byte.MaxValue and <= ushort.MaxValue => "ushort",
        > ushort.MaxValue and <= int.MaxValue => "int",
        _ => throw new ArgumentOutOfRangeException(nameof(identifierCount))
    };
}
