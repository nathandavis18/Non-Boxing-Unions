using NUnit.Framework;

namespace NonBoxingUnions.Tests.BehaviorTests;

[TestFixture]
public partial class NonBoxingUnionTests
{
    [Test]
    public void NonBoxingUnionGetsIntValue()
    {
        MyUnion x = 5;

        Assert.That(x.TryGetValue(out int y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void NonBoxingUnionGetsDoubleValue()
    {
        MyUnion x = 5d;

        Assert.That(x.TryGetValue(out double y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void NonBoxingUnionGetsFloatValue()
    {
        MyUnion x = 5f;

        Assert.That(x.TryGetValue(out float y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void NonBoxingUnionFailsWhenTypesAreNotTheSame()
    {
        MyUnion x = 5f;

        Assert.That(x.TryGetValue(out int _), Is.False);
        Assert.That(x.TryGetValue(out double _), Is.False);
    }

    [Test]
    public void HasValueReturnsTrueWhenNotDefault()
    {
        MyUnion x = 5;
        MyUnion y = 5d;
        MyUnion z = 5f;
        MyUnion fail = new();

        Assert.That(x.HasValue, Is.True);
        Assert.That(y.HasValue, Is.True);
        Assert.That(z.HasValue, Is.True);
        Assert.That(fail.HasValue, Is.False);
    }

    [Test]
    public void ValueReturnsCorrectValueType()
    {
        MyUnion x = 10;

        Assert.That(x.Value, Is.EqualTo(10));
        Assert.That(x.Value, Is.TypeOf<int>());
        Assert.That(x.Value, Is.Not.TypeOf<double>());
        Assert.That(x.Value, Is.Not.TypeOf<float>());
    }

    [Test]
    public void TupleTypesAreResolvedCorrectly()
    {
        MyTupleUnion u = (1, 2);

        Assert.That(u.TryGetValue(out (int, int)? _), Is.True);
        Assert.That(u.TryGetValue(out (int, int) _), Is.True);

        MyTupleUnion u2 = ((int, int)?)(1, 2);

        Assert.That(u2.TryGetValue(out (int, int)? _), Is.True);
        Assert.That(u2.TryGetValue(out (int, int) _), Is.True);
    }

    [Test]
    public void DelegateTypesAreResolvedCorrectly()
    {
        Func<string> d = SomeDelegate;
        MyDelegateUnion u = d;

        Assert.That(u.TryGetValue(out Func<string>? _), Is.True);
        Assert.That(u.TryGetValue(out Func<object>? _), Is.True);

        Func<object> o = d;
        MyDelegateUnion u2 = o;

        Assert.That(u2.TryGetValue(out Func<string>? _), Is.True);
        Assert.That(u2.TryGetValue(out Func<object>? _), Is.True);

        static string SomeDelegate() => "";
    }

    [Test]
    public void NonBoxingUnionDoesNotCreateHeapAllocation()
    {
        MyUnion x = 10;

        // Warm up the JIT
        x.TryGetValue(out int _);

        // Calculate GC allocations made
        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

        // Assign to double since all 3 types can be implicitly cast to double at compile time
        double _ = x switch
        {
            int i => i,
            double d => d,
            float f => f
        };

        long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.That(bytesAfter - bytesBefore, Is.Zero);
    }

    [Test]
    public void ValueTypesAreBoxedCorrectlyWhenRequired()
    {
        BoxingConversionsUnion u = 10;

        Assert.That(u.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u.TryGetValue(out Enum? _), Is.False);
        Assert.That(u.TryGetValue(out object? _), Is.True);
        Assert.That(u.TryGetValue(out int _), Is.True);

        BoxingConversionsUnion u2 = (ValueType)10;

        Assert.That(u2.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u2.TryGetValue(out Enum? _), Is.False);
        Assert.That(u2.TryGetValue(out object? _), Is.True);
        Assert.That(u2.TryGetValue(out int _), Is.True);

        BoxingConversionsUnion u3 = (object)10;

        Assert.That(u3.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u3.TryGetValue(out Enum? _), Is.False);
        Assert.That(u3.TryGetValue(out object? _), Is.True);
        Assert.That(u3.TryGetValue(out int _), Is.True);

        BoxingConversionsUnion u4 = TestEnum.Test;

        Assert.That(u4.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u4.TryGetValue(out Enum? _), Is.True);
        Assert.That(u4.TryGetValue(out object? _), Is.True);
        Assert.That(u4.TryGetValue(out TestEnum _), Is.True);

        BoxingConversionsUnion u5 = (Enum)TestEnum.Test;

        Assert.That(u5.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u5.TryGetValue(out Enum? _), Is.True);
        Assert.That(u5.TryGetValue(out object? _), Is.True);
        Assert.That(u5.TryGetValue(out TestEnum _), Is.True);

        BoxingConversionsUnion u6 = (object)TestEnum.Test;

        Assert.That(u6.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u6.TryGetValue(out Enum? _), Is.True);
        Assert.That(u6.TryGetValue(out object? _), Is.True);
        Assert.That(u6.TryGetValue(out TestEnum _), Is.True);

        BoxingConversionsUnion u7 = (ValueType)TestEnum.Test;

        Assert.That(u7.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u7.TryGetValue(out Enum? _), Is.True);
        Assert.That(u7.TryGetValue(out object? _), Is.True);
        Assert.That(u7.TryGetValue(out TestEnum _), Is.True);
    }

    [Test]
    public void StrictTypeCheckingRequiresExactCaseTypeMatch()
    {
        StrictTypeCheck u = 5;

        Assert.That(u.TryGetValue(out int _), Is.True);
        Assert.That(u.TryGetValue(out int? _), Is.False);

        StrictTypeCheck u2 = (int?)5;

        Assert.That(u2.TryGetValue(out int _), Is.False);
        Assert.That(u2.TryGetValue(out int? _), Is.True);
    }

    [Test]
    public void UnionsWithDifferentCaseTypesReturnEqualIfUnderlyingValueIsEqual()
    {
        BoxingConversionsUnion u = 15;
        BoxingConversionsUnion u2 = (ValueType)15;

        Assert.That(u.Equals(u2), Is.True);
    }

    [NonBoxingUnion<int, double, float>]
    private partial struct MyUnion;

    [NonBoxingUnion(typeof((int a, int b)), typeof((int, int)?))]
    private partial struct MyTupleUnion;

    [NonBoxingUnion(typeof(Func<string>), typeof(Func<object>))]
    private partial struct MyDelegateUnion;

    [NonBoxingUnion<int, ValueType, object, Enum, TestEnum>]
    private partial struct BoxingConversionsUnion;

    [NonBoxingUnion<int, int?>(EnableStrictTypeCheck = true)]
    private partial struct StrictTypeCheck;

    private enum TestEnum { Test }
}
