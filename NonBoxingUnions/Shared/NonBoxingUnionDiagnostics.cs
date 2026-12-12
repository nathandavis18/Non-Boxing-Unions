using Microsoft.CodeAnalysis;

namespace NonBoxingUnions.Shared;

internal static class NonBoxingUnionDiagnostics
{
	internal static readonly DiagnosticDescriptor DuplicateUnionTypeRule = new(
		id: "NBU001",
		title: "Duplicate type in union",
		messageFormat: "NonBoxingUnion '{0}' cannot contain duplicate types",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UnionMustDeclareTypeRule = new(
		id: "NBU002",
		title: "Invalid Union Declaration",
		messageFormat: "NonBoxingUnion '{0}' must declare at least 1 type",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UnionMustBePartialRule = new(
		id: "NBU003",
		title: "Invalid Struct Declaration",
		messageFormat: "NonBoxingUnion '{0}' must be declared as `partial`",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor AllEnclosingTypesMustBePartialRule = new(
		id: "NBU004",
		title: "Invalid Enclosing Type Declaration",
		messageFormat: "The enclosing types of NonBoxingUnion '{0}' must be declared as partial: {1}",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UserDefinedCtorMustBePublic = new(
		id: "NBU005",
		title: "Union Constructor Must Be Public",
		messageFormat: "Constructor of NonBoxingUnion '{0}' must be declared as public",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UserDefinedCtorMustOnlyAcceptSingleArgument = new(
		id: "NBU006",
		title: "Union Constructor Must Only Accept A Single Argument",
		messageFormat: "Constructor of NonBoxingUnion '{0}' must accept exactly 1 argument",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UserDefinedCtorMustBePartial = new(
		id: "NBU007",
		title: "Union Constructor Must Be Declared As Partial",
		messageFormat: "Constructor of NonBoxingUnion '{0}' must be partial",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UnionMustNotBeRecordType = new(
		id: "NBU008",
		title: "Union Must Not Be A Record",
		messageFormat: "NonBoxingUnion '{0}' must not be declared as a record",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UserDefinedCtorRefTypeCanOnlyBeIn = new(
		id: "NBU009",
		title: "Invalid Union Constructor Parameter Ref Type",
		messageFormat: "Constructor of NonBoxingUnion '{0}' is declaring an invalid ref type parameter",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor MultipleAttributesNotAllowed = new(
		id: "NBU010",
		title: "Multiple 'NonBoxingUnion' Attributes Not Allowed",
		messageFormat: "NonBoxingUnion '{0}' cannot have multiple 'NonBoxingUnion' attributes",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UnionCannotBeRefStruct = new(
		id: "NBU011",
		title: "NonBoxingUnion Must Not Be A Ref Struct",
		messageFormat: "NonBoxingUnion '{0}' must not have the 'ref' qualifier",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UnionInvalidType = new(
		id: "NBU012",
		title: "Invalid Union Type",
		messageFormat: "{0}",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor UserDefinedCtorShouldOnlyContainGenericType = new(
		id: "NBU050",
		title: "Non Generic Type in User Defined Constructor",
		messageFormat: "Prefer declaring non-generic types in the attribute",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Warning,
		isEnabledByDefault: true);

	internal static readonly DiagnosticDescriptor RedundantDefaultRule = new(
		id: "NBU100",
		title: "Redundant Attribute Parameter Value",
		messageFormat: "Setting '{0}' to its default value '{1}' is redundant",
		category: "NonBoxingUnion",
		defaultSeverity: DiagnosticSeverity.Hidden,
		isEnabledByDefault: true,
		customTags: [WellKnownDiagnosticTags.Unnecessary]);
}
