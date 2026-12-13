using NUnit.Framework;

namespace NonBoxingUnions.Tests.BehaviorTests;

[TestFixture]
internal partial class ParamsConstructorTests
{
    [Test]
    public void ParamsNonBoxingUnionGetsIntValue()
    {
        ParamsUnion x = 5;

        Assert.That(x.TryGetValue(out int y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void ParamsNonBoxingUnionGetsDoubleValue()
    {
        ParamsUnion x = 5d;

        Assert.That(x.TryGetValue(out double y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void ParamsNonBoxingUnionGetsFloatValue()
    {
        ParamsUnion x = 5f;

        Assert.That(x.TryGetValue(out float y), Is.True);
        Assert.That(y, Is.EqualTo(5));
    }

    [Test]
    public void ParamsNonBoxingUnionFailsWhenTypesAreNotTheSame()
    {
        ParamsUnion x = 5f;

        Assert.That(x.TryGetValue(out int _), Is.False);
        Assert.That(x.TryGetValue(out double _), Is.False);
    }

    [Test]
    public void ParamsHasValueReturnsTrueWhenNotDefault()
    {
        ParamsUnion x = 5;
        ParamsUnion y = 5d;
        ParamsUnion z = 5f;
        ParamsUnion fail = new();

        Assert.That(x.HasValue, Is.True);
        Assert.That(y.HasValue, Is.True);
        Assert.That(z.HasValue, Is.True);
        Assert.That(fail.HasValue, Is.False);
    }

    [Test]
    public void ParamsValueReturnsCorrectValue()
    {
        ParamsUnion x = 10;

        Assert.That(x.Value, Is.EqualTo(10));
        Assert.That(x.Value, Is.TypeOf<int>());
        Assert.That(x.Value, Is.Not.TypeOf<double>());
        Assert.That(x.Value, Is.Not.TypeOf<float>());
    }

    [Test]
    public void ParamsNonBoxingUnionDoesNotCreateHeapAllocation()
    {
        ParamsUnion x = 10;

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

        Assert.That(bytesAfter - bytesBefore, Is.EqualTo(0));
    }

    [NonBoxingUnion(typeof(int), typeof(float), typeof(double))]
    private partial struct ParamsUnion;
}
