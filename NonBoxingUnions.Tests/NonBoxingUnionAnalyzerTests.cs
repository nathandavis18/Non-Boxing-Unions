using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using NonBoxingUnions.Analyzers;
using NonBoxingUnions.Generators;
using NonBoxingUnions.Shared;
using NUnit.Framework;

namespace NonBoxingUnions.Tests;

[TestFixture]
public class NonBoxingUnionAnalyzerTests
{
    [Test]
    public async Task AnalyzerMarksUnionsWithDuplicateTypes()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int, double, float, string, {|{{NonBoxingUnionDiagnostics.DuplicateUnionTypeRule.Id}}:int|}>]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsWithDuplicateTypesUsingParams()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion(typeof(int), typeof(double), typeof(float), {|{{NonBoxingUnionDiagnostics.DuplicateUnionTypeRule.Id}}:typeof(double)|})]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsMissingType()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion]
            public partial struct {|{{NonBoxingUnionDiagnostics.UnionMustDeclareTypeRule.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsMissingPartialModifier()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int, char>]
            public struct {|{{NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsWhoseEnclosingTypesAreMissingPartialModifier()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            class {|{{NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid.Id}}:OuterDummy|}
            {
                class {|{{NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid.Id}}:InnerDummy|}
                {
                    [NonBoxingUnion<int, char>]
                    public partial struct MyUnion;
                }
            }
            """;

        await VerifyAnalyzer(testCode);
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
                public partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(T value, T? otherValue);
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
                private partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(T value);
                private protected partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(T? value);
                partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(in T2 value);
            }
            """;

        await VerifyAnalyzer(testCode);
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
                public {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(T value);
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsDeclaredAsRecords()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int, char>]
            public partial record struct {|{{NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsDeclaredAsRefStruct()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int, char>]
            public partial ref struct {|{{NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionsDeclaredAsFileLocal()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int, char>]
            file partial struct {|{{NonBoxingUnionDiagnostics.UnionDeclarationIsInvalid.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksEnclosingTypesDeclaredAsFileLocal()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;
            
            file partial class {|{{NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid.Id}}:OuterDummy|}
            {
                file partial class {|{{NonBoxingUnionDiagnostics.EnclosingTypeIsInvalid.Id}}:InnerDummy|}
                {
                    [NonBoxingUnion<int, char>]
                    public partial struct MyUnion;
                }
            }
            """;

        await VerifyAnalyzer(testCode);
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
                public partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(ref T1 value);
                public partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(ref readonly T2 value);
                public partial {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(out T3 value);
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithMultipleNonBoxingUnionAttributes()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            [NonBoxingUnion<int, char>]
            public partial struct {|{{NonBoxingUnionDiagnostics.MultipleAttributesNotAllowed.Id}}:MyUnion|};
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeNull()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:NonBoxingUnion(null)|}]
            public partial struct MyUnion;

            [NonBoxingUnion(typeof(int), {|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:null|})]
            public partial struct MyUnion2;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeRefStruct()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(System.Span<int>)|})]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeRefStructAsGeneric()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct MyUnion<T> where T : allows ref struct
            {
                public partial MyUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:T|} value);
            };
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeUnboundGeneric()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(System.Collections.Generic.List<>)|})]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeVoid()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(void)|})]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeFileLocal()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(Something)|})]
            public partial struct MyUnion;

            [NonBoxingUnion<{|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:Something|}>]
            public partial struct MyUnion2;

            file struct Something;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypePointer()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(int*)|})]
            public partial struct MyUnion;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerMarksUnionWithInvalidTypeStatic()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion({|{{NonBoxingUnionDiagnostics.UnionInvalidType.Id}}:typeof(Something)|})]
            public partial struct MyUnion;

            static class Something;
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task DynamicAndObjectPickedUpAsDuplicateTypes()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<object>]
            public partial struct MyUnion
            {
                public partial MyUnion({|{{NonBoxingUnionDiagnostics.DuplicateUnionTypeRule.Id}}:dynamic|} value);
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task AnalyzerAllowsConvenienceConstructors()
    {
        string testCode =
            """
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct MyUnion
            {
                public MyUnion(int a, int b) : this(a + b)
                {}

                private MyUnion(double a) : this((int)a)
                {}
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task NonPartialPublicSingleParameterConstructorsAreNotAllowed()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct MyUnion
            {
                public {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(string s) : this(int.Parse(s))
                {}
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task ConstructorThatModifiesUnionCaseDataGetsAnError()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct MyUnion
            {
                public MyUnion(int a, int b) : this(a + b)
                {
                    {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:__nbu__field1 = 3|};
                }
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task ConstructorThatDoesNotCallCaseConstructorGetsAnError()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct MyUnion
            {
                public {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(double a, double b)
                { }
                public {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(int a, int b) : this((double)a, (double)b)
                { }
            }
            """;

        await VerifyAnalyzer(testCode);
    }

    [Test]
    public async Task PrimaryConstructorsNotAllowed()
    {
        string testCode =
            $$"""
            namespace NonBoxingUnions.Tests;

            [NonBoxingUnion<int>]
            public partial struct {|{{NonBoxingUnionDiagnostics.InvalidUserDefinedCtor.Id}}:MyUnion|}(double a)
            """;

        await VerifyAnalyzer(testCode);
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

    private sealed class NonBoxingUnionAnalyzerTest() : CSharpAnalyzerTest<NonBoxingUnionAttributeAnalyzer, DefaultVerifier>
    {
        protected override IEnumerable<Type> GetSourceGenerators() => [typeof(NonBoxingUnionGenerator)];
    }
}
