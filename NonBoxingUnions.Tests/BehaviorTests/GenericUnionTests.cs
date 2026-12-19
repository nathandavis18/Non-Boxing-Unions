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

    [Test]
    public void GenericStructTypeConvertsToObjectAndValueType()
    {
        GenericStructConversions<int> u = 10;

        Assert.That(u.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u.TryGetValue(out Enum? _), Is.False);
        Assert.That(u.TryGetValue(out object? _), Is.True);
        Assert.That(u.TryGetValue(out int _), Is.True);

        GenericStructConversions<int> u2 = (ValueType)10;

        Assert.That(u2.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u2.TryGetValue(out Enum? _), Is.False);
        Assert.That(u2.TryGetValue(out object? _), Is.True);
        Assert.That(u2.TryGetValue(out int _), Is.True);

        GenericStructConversions<int> u3 = (object)10;

        Assert.That(u3.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u3.TryGetValue(out Enum? _), Is.False);
        Assert.That(u3.TryGetValue(out object? _), Is.True);
        Assert.That(u3.TryGetValue(out int _), Is.True);

        GenericStructConversions<TestEnum> u4 = TestEnum.Test;

        Assert.That(u4.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u4.TryGetValue(out Enum? _), Is.True);
        Assert.That(u4.TryGetValue(out object? _), Is.True);
        Assert.That(u4.TryGetValue(out TestEnum _), Is.True);

        GenericStructConversions<TestEnum> u5 = (Enum)TestEnum.Test;

        Assert.That(u5.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u5.TryGetValue(out Enum? _), Is.True);
        Assert.That(u5.TryGetValue(out object? _), Is.True);
        Assert.That(u5.TryGetValue(out TestEnum _), Is.True);

        GenericStructConversions<TestEnum> u6 = (object)TestEnum.Test;

        Assert.That(u6.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u6.TryGetValue(out Enum? _), Is.True);
        Assert.That(u6.TryGetValue(out object? _), Is.True);
        Assert.That(u6.TryGetValue(out TestEnum _), Is.True);

        GenericStructConversions<TestEnum> u7 = (ValueType)TestEnum.Test;

        Assert.That(u7.TryGetValue(out ValueType? _), Is.True);
        Assert.That(u7.TryGetValue(out Enum? _), Is.True);
        Assert.That(u7.TryGetValue(out object? _), Is.True);
        Assert.That(u7.TryGetValue(out TestEnum _), Is.True);
    }

    [NonBoxingUnion<double, int>]
    private partial struct GenericUnion<T>
    {
        public partial GenericUnion(T value);
    }

    [NonBoxingUnion<object, ValueType, Enum>]
    private partial struct GenericStructConversions<T> where T : struct
    {
        public partial GenericStructConversions(T value);
    }

    private enum TestEnum { Test }
}
