using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using NonBoxingUnions.Analyzers;
using NonBoxingUnions.CodeFixProviders;
using NonBoxingUnions.Generators;
using NonBoxingUnions.Shared;
using NUnit.Framework;

namespace NonBoxingUnions.Tests;

[TestFixture]
public class NonBoxingUnionAnalyzerAndCodeFixProviderTests
{
	[Test]
	public async Task AnalyzerMarksUnionsWithDuplicateTypes()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  {|{{NonBoxingUnionDiagnostics.DuplicateUnionTypeRule.Id}}:[NonBoxingUnion<int, double, float, string, int>]
			  public partial struct MyUnion;|}
			  """;

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, double, float, string>]
			public partial struct MyUnion;
			""";

		await VerifyCodeFixProvider<DuplicateUnionTypeProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionsWithDuplicateTypesUsingParams()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  {|{{NonBoxingUnionDiagnostics.DuplicateUnionTypeRule.Id}}:[NonBoxingUnion(typeof(int), typeof(double), typeof(float), typeof(double))]
			  public partial struct MyUnion;|}
			  """;

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion(typeof(int), typeof(double), typeof(float))]
			public partial struct MyUnion;
			""";

		await VerifyCodeFixProvider<DuplicateUnionTypeProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionsMissingType()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  {|{{NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule.Id}}:[NonBoxingUnion]
			  public partial struct MyUnion;|}
			  """;

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionsMissingPartialModifier()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  {|{{NonBoxingUnionDiagnostics.UnionMustBePartialRule.Id}}:[NonBoxingUnion<int, char>]
			  public struct MyUnion;|}
			  """;

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion;
			""";

		await VerifyCodeFixProvider<MissingPartialKeywordProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionsWhoseEnclosingTypesAreMissingPartialModifier()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  class OuterDummy
			  {
			      class InnerDummy
			      {
			          {|{{NonBoxingUnionDiagnostics.AllEnclosingTypesMustBePartialRule.Id}}:[NonBoxingUnion<int, char>]
			          public partial struct MyUnion;|}
			      }
			  }
			  """;

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			partial class OuterDummy
			{
			    partial class InnerDummy
			    {
			        [NonBoxingUnion<int, char>]
			        public partial struct MyUnion;
			    }
			}
			""";

		await VerifyCodeFixProvider<AllEnclosingTypesMustBePartialProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionThatDeclaresRedundantArgument()
	{
		string testCode =
			$$"""
			  namespace NonBoxingUnions.Tests;

			  [NonBoxingUnion<int, char>({|{{NonBoxingUnionDiagnostics.RedundantDefaultRule.Id}}:{{Constants.EnableStructPacking}} = false|})]
			  public partial struct MyUnion;
			  """;

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion;
			""";

		await VerifyCodeFixProvider<RemoveRedundantAttributeArgumentProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionConstructorWithNonGenericType()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion
			{
			    public partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorShouldOnlyContainGenericType.Id}}:MyUnion|}(double value);
			}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionConstructorWithMultipleTypes()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T> where T : struct
			{
			    public partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorMustOnlyAcceptSingleArgument.Id}}:MyUnion|}(T value, T? otherValue);
			}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionConstructorWithIncorrectAccessibilityModifier()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T, T2> where T : struct
			{
			    private partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic.Id}}:MyUnion|}(T value);
			    private protected partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic.Id}}:MyUnion|}(T? value);
				partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorMustBePublic.Id}}:MyUnion|}(in T2 value);
			}
			""";

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T, T2> where T : struct
			{
			    public partial MyUnion(T value);
			    public partial MyUnion(T? value);
			    public partial MyUnion(in T2 value);
			}
			""";

		await VerifyCodeFixProvider<UserDefinedCtorMustBePublicProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionConstructorMissingPartialModifier()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T> where T : struct
			{
			    public {|{{NonBoxingUnionDiagnostics.UserDefinedCtorMustBePartial.Id}}:MyUnion|}(T value);
			}
			""";

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T> where T : struct
			{
			    public partial MyUnion(T value);
			}
			""";

		await VerifyCodeFixProvider<UserDefinedCtorMustBePartialProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionsDeclaredAsRecords()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionMustNotBeRecordType.Id}}:[NonBoxingUnion<int, char>]
			public partial record struct MyUnion;|}
			""";

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion;
			""";

		await VerifyCodeFixProvider<UnionMustNotBeRecordProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionConstructorsWithInvalidRefTypeParameter()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T1, T2, T3>
			{
			    public partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn.Id}}:MyUnion|}(ref T1 value);
			    public partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn.Id}}:MyUnion|}(ref readonly T2 value);
			    public partial {|{{NonBoxingUnionDiagnostics.UserDefinedCtorRefTypeCanOnlyBeIn.Id}}:MyUnion|}(out T3 value);
			}
			""";

		const string fixedCode =
			"""
			namespace NonBoxingUnions.Tests;

			[NonBoxingUnion<int, char>]
			public partial struct MyUnion<T1, T2, T3>
			{
			    public partial MyUnion(in T1 value);
			    public partial MyUnion(in T2 value);
			    public partial MyUnion(in T3 value);
			}
			""";

		await VerifyCodeFixProvider<UserDefinedCtorRefTypeProvider>(testCode, fixedCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithMultipleNonBoxingUnionAttributes()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.MultipleAttributesNotAllowed.Id}}:[NonBoxingUnion<int>]
			[NonBoxingUnion<int, char>]
			public partial struct MyUnion;|}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithInvalidTypeNull()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:[NonBoxingUnion(null)]
			public partial struct MyUnion;|}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithInvalidTypeRefStruct()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:[NonBoxingUnion(typeof(System.Span<int>))]
			public partial struct MyUnion;|}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithInvalidTypeRefStructAsGeneric()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:[NonBoxingUnion<int>]
			public partial struct MyUnion<T> where T : allows ref struct
			{
			    public partial MyUnion(T value);
			};|}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithInvalidTypeUnboundGeneric()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:[NonBoxingUnion(typeof(System.Collections.Generic.List<>))]
			public partial struct MyUnion;|}
			""";

		await VerifyAnalyzer(testCode);
	}

	[Test]
	public async Task AnalyzerMarksUnionWithInvalidTypeVoid()
	{
		string testCode =
			$$"""
			namespace NonBoxingUnions.Tests;

			{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:[NonBoxingUnion(typeof(void))]
			public partial struct MyUnion;|}
			""";

		await VerifyAnalyzer(testCode);
	}

	private static async Task VerifyCodeFixProvider<TProvider>(string testCode, string fixedCode) where TProvider : CodeFixProvider, new()
	{
		NonBoxingUnionCodeFixProviderTest<TProvider> test = new()
		{
			TestCode = testCode,
			FixedCode = fixedCode,
			ReferenceAssemblies = Net110,
			MarkupOptions = MarkupOptions.UseFirstDescriptor,
			CompilerDiagnostics = CompilerDiagnostics.None
		};
		test.TestBehaviors |= TestBehaviors.SkipGeneratedSourcesCheck;

		await test.RunAsync();
	}

	private static async Task VerifyAnalyzer(string testCode)
	{
		NonBoxingUnionAnalyzerTest test = new()
		{
			TestCode = testCode,
			ReferenceAssemblies = Net110,
			MarkupOptions = MarkupOptions.UseFirstDescriptor,
			CompilerDiagnostics = CompilerDiagnostics.None
		};
		test.TestBehaviors |= TestBehaviors.SkipGeneratedSourcesCheck;
		await test.RunAsync();
	}
	private static readonly ReferenceAssemblies Net110 = new(
		"net11.0",
		new PackageIdentity("Microsoft.NETCore.App.Ref", "11.0.0"),
		Path.Combine("ref", "net11.0"));

	private sealed class NonBoxingUnionCodeFixProviderTest<TProvider> : CSharpCodeFixTest<NonBoxingUnionAttributeAnalyzer, TProvider, DefaultVerifier> where TProvider : CodeFixProvider, new()
	{
		protected override IEnumerable<System.Type> GetSourceGenerators() => [typeof(NonBoxingUnionGenerator)];
	}

	private sealed class NonBoxingUnionAnalyzerTest() : CSharpAnalyzerTest<NonBoxingUnionAttributeAnalyzer, DefaultVerifier>
	{
		protected override IEnumerable<System.Type> GetSourceGenerators() => [typeof(NonBoxingUnionGenerator)];
	}
}
