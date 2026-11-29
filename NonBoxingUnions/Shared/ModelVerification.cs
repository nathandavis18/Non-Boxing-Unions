using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;

namespace NonBoxingUnions.Shared;

internal readonly record struct DiagnosticData(DiagnosticDescriptor Descriptor, Location Location, IEnumerable<Location>? AdditionalLocations = null, params string[] MessageFormatArguments);

internal static class ModelVerification
{
	internal static bool IsModelValid(TypeModel source, out IReadOnlyList<DiagnosticData> diagnostics)
	{
		List<DiagnosticData> tmpDiagnostics = [];

		if (source.Parameters.IsDefaultOrEmpty)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule,
				Location.None,
				MessageFormatArguments: [source.Name]));
		}

		if (source.DuplicateTypes.Length > 0)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.DuplicateUnionTypeRule,
				Location.None,
				source.DuplicateTypes.Select(t => t.Location.ToLocation()),
				source.Name));
		}

		if (!source.IsPartial)
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.UnionMustBePartialRule,
				Location.None,
				MessageFormatArguments: [source.Name]));
		}

		if (source.ContainingTypes.Any(t => !t.IsPartial))
		{
			tmpDiagnostics.Add(new DiagnosticData(
				NonBoxingUnionDiagnostics.AllEnclosingTypesMustBePartialRule,
				Location.None,
				source.ContainingTypes.Where(t => !t.IsPartial).Select(t => t.Location.ToLocation()),
				source.Name,
				string.Join(",", source.ContainingTypes.Where(t => !t.IsPartial).Select(t => t.Name))));
		}

		foreach (UserDefinedCtor ctor in source.UserCtors)
		{
			if (!ctor.IsPublic)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic,
					ctor.Location.ToLocation(),
					MessageFormatArguments: source.Name));

			if (!ctor.ContainsExactlyOneType)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustOnlyAcceptSingleArgument,
					ctor.Location.ToLocation(),
					MessageFormatArguments: source.Name));

			if (!ctor.IsPartial)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial,
					ctor.Location.ToLocation(),
					MessageFormatArguments: source.Name));
		}

		diagnostics = tmpDiagnostics;
		return diagnostics.Count == 0;
	}

	internal static bool HasAdditionalDiagnositcData(TypeModel source, ref IReadOnlyList<DiagnosticData> diagnostics)
	{
		List<DiagnosticData> tmpDiagnostics = [.. diagnostics];

		foreach (UserDefinedCtor ctor in source.UserCtors)
		{
			if (!ctor.ContainsGenericType)
				tmpDiagnostics.Add(new DiagnosticData(
					NonBoxingUnionDiagnostics.UserDefinedCtorShouldOnlyContainGenericType,
					ctor.Location.ToLocation()));
		}

		diagnostics = tmpDiagnostics;
		return diagnostics.Count > 0;
	}
}
