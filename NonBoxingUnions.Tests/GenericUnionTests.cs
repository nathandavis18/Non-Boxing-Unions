using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace NonBoxingUnions.Tests;

[TestFixture]
internal partial class GenericUnionTests
{
	[Test]
	public void UnionsOnGenericTypesWorkAsExpected()
	{
		GenericUnion<int, TestDummy, ITest2, Test> u1 = new Test();

		Assert.That(u1.TryGetValue(out ITest1? _), Is.True);
		Assert.That(u1.TryGetValue(out ITest2? _), Is.True);
		Assert.That(u1.TryGetValue(out int _), Is.False);
		Assert.That(u1.TryGetValue(out double _), Is.False);
		Assert.That(u1.TryGetValue(out short _), Is.False);
		Assert.That(u1.TryGetValue(out TestDummy[]? _), Is.False);
		Assert.That(u1.TryGetValue(out Test? _), Is.True);

		GenericUnion<int, TestDummy, ITest2, char> u2 = (ITest2)new Test();

		Assert.That(u2.TryGetValue(out ITest1? _), Is.True);
		Assert.That(u2.TryGetValue(out ITest2? _), Is.True);
		Assert.That(u2.TryGetValue(out int _), Is.False);
		Assert.That(u2.TryGetValue(out double _), Is.False);
		Assert.That(u2.TryGetValue(out short _), Is.False);
		Assert.That(u2.TryGetValue(out TestDummy[]? _), Is.False);
		Assert.That(u2.TryGetValue(out char _), Is.False);

		GenericUnion<int, TestDummy, Test, ITest2> u3 = new Test();

		Assert.That(u3.TryGetValue(out ITest1? _), Is.True);
		Assert.That(u3.TryGetValue(out ITest2? _), Is.True);
		Assert.That(u3.TryGetValue(out int _), Is.False);
		Assert.That(u3.TryGetValue(out double _), Is.False);
		Assert.That(u3.TryGetValue(out short _), Is.False);
		Assert.That(u3.TryGetValue(out TestDummy[]? _), Is.False);
		Assert.That(u3.TryGetValue(out Test? _), Is.True);

		GenericUnion<int, TestDummy, Test, ITest2> u4 = new(new TestDummy());

		Assert.That(u4.TryGetValue(out ITest1? _), Is.False);
		Assert.That(u4.TryGetValue(out ITest2? _), Is.False);
		Assert.That(u4.TryGetValue(out int _), Is.False);
		Assert.That(u4.TryGetValue(out double _), Is.False);
		Assert.That(u4.TryGetValue(out short _), Is.False);
		Assert.That(u4.TryGetValue(out TestDummy[]? _), Is.True);
		Assert.That(u4.TryGetValue(out Test? _), Is.False);

		GenericUnion<float, char, IComparable<int>, int?> u5 = (int?)10;

		Assert.That(u5.TryGetValue(out int _), Is.True);
		Assert.That(u5.TryGetValue(out int? _), Is.True);
		Assert.That(u5.TryGetValue(out IComparable<int>? _), Is.True);
		Assert.That(u5.TryGetValue(out float _), Is.False);
		Assert.That(u5.TryGetValue(out char[]? _), Is.False);
		Assert.That(u5.TryGetValue(out double _), Is.False);
		Assert.That(u5.TryGetValue(out short _), Is.False);
		Assert.That(u5.TryGetValue(out ITest1? _), Is.False);
	}

	[Test]
	public void DoesNotBoxWhenConvertingBetweenNullableAndNonNullableStruct()
	{
		GenericUnion<float, char, IComparable<int>, int?> u5 = (int?)10;

		// Warm up the JIT
		_ = u5.TryGetValue(out int _);

		// Calculate GC allocations made
		long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

		// Run both checks to confirm no boxing happens in either direction
		bool result = u5.TryGetValue(out int? nullableIntValue);
		result &= u5.TryGetValue(out int intValue);

		long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

		Assert.That(result, Is.True);
		Assert.That(intValue, Is.EqualTo(10));
		Assert.That(nullableIntValue, Is.EqualTo(10));
		Assert.That(bytesAfter - bytesBefore, Is.EqualTo(0));
	}

	[Test]
	public void DoesNotBoxWhenNoConversionExistsBetweenValueTypes()
	{
		GenericUnion<float, char, IComparable<int>, double?> u5 = 10;

		// Warm up the JIT
		_ = u5.TryGetValue(out double _);
		_ = u5.TryGetValue(out double? _);

		// Calculate GC allocations made
		long bytesBefore = GC.GetAllocatedBytesForCurrentThread();

		// Run both checks to confirm no boxing happens in either direction
		bool result = u5.TryGetValue(out double? _);
		result |= u5.TryGetValue(out double _);

		long bytesAfter = GC.GetAllocatedBytesForCurrentThread();

		Assert.That(result, Is.False);
		Assert.That(bytesAfter - bytesBefore, Is.EqualTo(0));
	}

	[NonBoxingUnion<double, int, short, ITest1, IReadOnlyList<int>>]
	private partial struct GenericUnion<T1, T2, T3, T4>
		where T1 : unmanaged
		where T2 : struct
		where T3 : class
	{
		public partial GenericUnion(in T1 value);
		public partial GenericUnion(params T2[] someName);
		public partial GenericUnion(IReadOnlyList<T2> lst);
		public partial GenericUnion(in T3 test);
		public partial GenericUnion(T4 something);
	}

	private interface ITest1;
	private interface ITest2;
	private class Test : ITest1, ITest2;
	private struct TestDummy;
}