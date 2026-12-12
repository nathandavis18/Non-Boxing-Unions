using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;

namespace NonBoxingUnions.Shared;

internal readonly record struct DiagnosticData(DiagnosticDescriptor Descriptor, Location Location, IEnumerable<Location>? AdditionalLocations = null, params string[] MessageFormatArguments);

internal static class ModelVerification
{
	internal static bool IsModelValid(TypeModel source, out IReadOnlyList<DiagnosticData> diagnostics, Location reportLocation)
	{
		List<DiagnosticData> tmpDiagnostics = [];

		if (source.IsRefStruct)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionCannotBeRefStruct,
				reportLocation,
				MessageFormatArguments: [source.Name]));
		}

		foreach (var field in source.Parameters)
		{
			if (field.TypeInfo.HasUnboundGeneric)
			{
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UnionInvalidType,
					reportLocation,
					MessageFormatArguments: [$"Unbounded generic type '{field.TypeInfo.MinimallyQualifiedName}' is invalid and cannot be used with NonBoxingUnion"]));
			}
			if (field.TypeInfo.IsRefStruct)
			{
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UnionInvalidType,
					reportLocation,
					MessageFormatArguments: [$"'{field.TypeInfo.MinimallyQualifiedName}' disallows boxing and cannot be used in a union type"]));
			}
			if (field.TypeInfo.IsVoid)
			{
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UnionInvalidType,
					reportLocation,
					MessageFormatArguments: [$"'{field.TypeInfo.MinimallyQualifiedName}' is an invalid type"]));
			}
		}

		if (source.HasMultipleAttributes)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.MultipleAttributesNotAllowed,
				reportLocation,
				MessageFormatArguments: [source.Name]));
		}

		if (source.Parameters.IsDefaultOrEmpty)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule,
				reportLocation,
				MessageFormatArguments: [source.Name]));
		}

		if (source.DuplicateTypes.Length > 0)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.DuplicateUnionTypeRule,
				reportLocation,
				source.DuplicateTypes.Select(t => t.Location.ToLocation()),
				source.Name));
		}

		if (!source.IsPartial)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionMustBePartialRule,
				reportLocation,
				MessageFormatArguments: [source.Name]));
		}

		if (source.ContainingTypes.Any(t => !t.IsPartial))
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.AllEnclosingTypesMustBePartialRule,
				reportLocation,
				source.ContainingTypes.Where(t => !t.IsPartial).Select(t => t.Location.ToLocation()),
				source.Name,
				string.Join(",", source.ContainingTypes.Where(t => !t.IsPartial).Select(t => t.Name))));
		}

		if (source.IsRecord)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionMustNotBeRecordType,
				reportLocation,
				MessageFormatArguments: source.Name));
		}

		diagnostics = tmpDiagnostics;
		return diagnostics.Count == 0;
	}

	internal static bool HasConstructorDiagnositcData(TypeModel source, IEnumerable<IMethodSymbol> ctors, ref IReadOnlyList<DiagnosticData> diagnostics)
	{
		List<DiagnosticData> tmpDiagnostics = [.. diagnostics];

		foreach (IMethodSymbol ctor in ctors)
		{
			if (ctor.DeclaredAccessibility is not Accessibility.Public)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic,
					ctor.Locations.FirstOrDefault() ?? Location.None,
					MessageFormatArguments: source.Name));

			if (ctor.Parameters.Length != 1)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustOnlyAcceptSingleArgument,
					ctor.Locations.FirstOrDefault() ?? Location.None,
					MessageFormatArguments: source.Name));

			if (!ctor.IsPartialDefinition)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial,
					ctor.Locations.FirstOrDefault() ?? Location.None,
					MessageFormatArguments: source.Name));

			if (ctor.Parameters.Length == 1 && !Helpers.ContainsOpenTypeParameter(ctor.Parameters[0].Type))
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorShouldOnlyContainGenericType,
					ctor.Locations.FirstOrDefault() ?? Location.None));

			if (ctor.Parameters.Length == 1 && ctor.Parameters[0].RefKind is not RefKind.In and not RefKind.None)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn,
					ctor.Locations.FirstOrDefault() ?? Location.None,
					MessageFormatArguments: source.Name));
		}

		diagnostics = tmpDiagnostics;
		return diagnostics.Count > 0;
	}
}
