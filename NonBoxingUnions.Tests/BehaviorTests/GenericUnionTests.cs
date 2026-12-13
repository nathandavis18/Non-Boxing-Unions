using NUnit.Framework;
using NUnit.Framework.Internal;

namespace NonBoxingUnions.Tests.BehaviorTests;

[TestFixture]
internal partial class GenericUnionTests
{
    [Test]
    public void DoesNotBoxWhenUnwrappingNullableStruct()
    {
        GenericUnion<int?> u = (int?)10;

        // Warm up the JIT
        _ = u.TryGetValue(out int _);

        // Calculate GC allocations made
        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

        // Run both checks to confirm no boxing happens in either direction
        bool result = u.TryGetValue(out int? nullableIntValue);
        result &= u.TryGetValue(out int intValue);

        long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.That(result, Is.True);
        Assert.That(intValue, Is.EqualTo(10));
        Assert.That(nullableIntValue, Is.EqualTo(10));
        Assert.That(bytesAfter - bytesBefore, Is.Zero);
    }

    [Test]
    public void DoesNotBoxWhenWrappingNullableStruct()
    {
        GenericUnion<int?> u = 10;

        // Warm up the JIT
        _ = u.TryGetValue(out int _);

        // Calculate GC allocations made
        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

        // Run both checks to confirm no boxing happens in either direction
        bool result = u.TryGetValue(out int? nullableIntValue);
        result &= u.TryGetValue(out int intValue);

        long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.That(result, Is.True);
        Assert.That(intValue, Is.EqualTo(10));
        Assert.That(nullableIntValue, Is.EqualTo(10));
        Assert.That(bytesAfter - bytesBefore, Is.Zero);
    }

    [Test]
    public void DoesNotBoxWhenNoConversionExistsBetweenValueTypes()
    {
        GenericUnion<double?> u = 10;

        // Warm up the JIT
        _ = u.TryGetValue(out double _);

        // Calculate GC allocations made
        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

        // Run both checks to confirm no boxing happens in either direction
        bool result = u.TryGetValue(out double? _);
        result |= u.TryGetValue(out double _);

        long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.That(result, Is.False);
        Assert.That(bytesAfter - bytesBefore, Is.Zero);
    }

    [NonBoxingUnion<double, int>]
    private partial struct GenericUnion<T>
    {
        public partial GenericUnion(T value);
    }
}
