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

    [NonBoxingUnion<int, double, float>]
    private partial struct MyUnion;

    [NonBoxingUnion(typeof((int a, int b)), typeof((int, int)?))]
    private partial struct MyTupleUnion;

    [NonBoxingUnion(typeof(Func<string>), typeof(Func<object>))]
    private partial struct MyDelegateUnion;
}
