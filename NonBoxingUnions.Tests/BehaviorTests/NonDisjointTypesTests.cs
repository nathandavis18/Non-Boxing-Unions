using NUnit.Framework;

namespace NonBoxingUnions.Tests.BehaviorTests;

[TestFixture]
internal partial class NonDisjointTypesTests
{
    [Test]
    public void NonDisjointTypesInUnionAreResolvedCorrectly()
    {
        NonDisjointTypesUnion x = new Test();
        Assert.That(x.TryGetValue(out ITest1? _), Is.True);
        Assert.That(x.TryGetValue(out ITest2? _), Is.True);
        Assert.That(x.TryGetValue(out Test? _), Is.True);
        Assert.That(x.TryGetValue(out int _), Is.False);

        x = (ITest1)new Test();
        Assert.That(x.TryGetValue(out ITest1? _), Is.True);
        Assert.That(x.TryGetValue(out ITest2? _), Is.True);
        Assert.That(x.TryGetValue(out Test? _), Is.True);
        Assert.That(x.TryGetValue(out int _), Is.False);

        x = (ITest2)new Test();
        Assert.That(x.TryGetValue(out ITest1? _), Is.True);
        Assert.That(x.TryGetValue(out ITest2? _), Is.True);
        Assert.That(x.TryGetValue(out Test? _), Is.True);
        Assert.That(x.TryGetValue(out int _), Is.False);

        x = 3;
        Assert.That(x.TryGetValue(out ITest1? _), Is.False);
        Assert.That(x.TryGetValue(out ITest2? _), Is.False);
        Assert.That(x.TryGetValue(out Test? _), Is.False);
        Assert.That(x.TryGetValue(out int _), Is.True);
    }

    [Test]
    public void NonDisjointGenericTypesAreResolvedCorrectly()
    {
        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u1 = new Test();

        Assert.That(u1.TryGetValue(out ITest1? _), Is.True);
        Assert.That(u1.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u1.TryGetValue(out Test1 _), Is.False);
        Assert.That(u1.TryGetValue(out Test2 _), Is.False);
        Assert.That(u1.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u1.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u1.TryGetValue(out ITest2? _), Is.True);
        Assert.That(u1.TryGetValue(out Test? _), Is.True);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u2 = (ITest2)new Test();

        Assert.That(u2.TryGetValue(out ITest1? _), Is.True);
        Assert.That(u2.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u2.TryGetValue(out Test1 _), Is.False);
        Assert.That(u2.TryGetValue(out Test2 _), Is.False);
        Assert.That(u2.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u2.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u2.TryGetValue(out ITest2? _), Is.True);
        Assert.That(u2.TryGetValue(out Test? _), Is.True);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u3 = (ITest1)new Test();

        Assert.That(u3.TryGetValue(out ITest1? _), Is.True);
        Assert.That(u3.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u3.TryGetValue(out Test1 _), Is.False);
        Assert.That(u3.TryGetValue(out Test2 _), Is.False);
        Assert.That(u3.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u3.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u3.TryGetValue(out ITest2? _), Is.True);
        Assert.That(u3.TryGetValue(out Test? _), Is.True);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u4 = new Test1();

        Assert.That(u4.TryGetValue(out ITest1? _), Is.True);
        Assert.That(u4.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u4.TryGetValue(out Test1 _), Is.True);
        Assert.That(u4.TryGetValue(out Test2 _), Is.False);
        Assert.That(u4.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u4.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u4.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u4.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u5 = (ITest1)new Test1();

        Assert.That(u5.TryGetValue(out ITest1? _), Is.True);
        Assert.That(u5.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u5.TryGetValue(out Test1 _), Is.True);
        Assert.That(u5.TryGetValue(out Test2 _), Is.False);
        Assert.That(u5.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u5.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u5.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u5.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u6 = new Test2();

        Assert.That(u6.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u6.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u6.TryGetValue(out Test1 _), Is.False);
        Assert.That(u6.TryGetValue(out Test2 _), Is.True);
        Assert.That(u6.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u6.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u6.TryGetValue(out ITest2? _), Is.True);
        Assert.That(u6.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, Test2, ITest2, Test> u7 = (ITest2)new Test2();

        Assert.That(u7.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u7.TryGetValue(out IReadOnlyList<int>? _), Is.False);
        Assert.That(u7.TryGetValue(out Test1 _), Is.False);
        Assert.That(u7.TryGetValue(out Test2 _), Is.True);
        Assert.That(u7.TryGetValue(out Test2[]? _), Is.False);
        Assert.That(u7.TryGetValue(out IReadOnlyList<Test2>? _), Is.False);
        Assert.That(u7.TryGetValue(out ITest2? _), Is.True);
        Assert.That(u7.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, int, ITest2, Test> u8 = (int[])[1, 2, 3, 4];

        Assert.That(u8.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u8.TryGetValue(out IReadOnlyList<int>? _), Is.True);
        Assert.That(u8.TryGetValue(out Test1 _), Is.False);
        Assert.That(u8.TryGetValue(out int _), Is.False);
        Assert.That(u8.TryGetValue(out int[]? _), Is.True);
        Assert.That(u8.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u8.TryGetValue(out Test? _), Is.False);

        AssertWhenCreatedAsGeneric<int>();
        AssertWhenCreatedAsGeneric<double>();
    }

    private static void AssertWhenCreatedAsGeneric<T>() where T : unmanaged
    {
        NonDisjointGenericUnion<Test1, T, ITest2, Test> u1 = (int[])[1, 2, 3, 4];

        Assert.That(u1.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u1.TryGetValue(out IReadOnlyList<int>? _), Is.True);
        Assert.That(u1.TryGetValue(out Test1 _), Is.False);
        Assert.That(u1.TryGetValue(out T _), Is.False);
        Assert.That(u1.TryGetValue(out T[]? _), Is.EqualTo(typeof(T) == typeof(int)));
        Assert.That(u1.TryGetValue(out IReadOnlyList<T>? _), Is.EqualTo(typeof(T) == typeof(int)));
        Assert.That(u1.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u1.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, T, ITest2, Test> u2 = (T[])[new T()];

        Assert.That(u2.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u2.TryGetValue(out IReadOnlyList<int>? _), Is.EqualTo(typeof(T) == typeof(int)));
        Assert.That(u2.TryGetValue(out Test1 _), Is.False);
        Assert.That(u2.TryGetValue(out T _), Is.False);
        Assert.That(u2.TryGetValue(out T[]? _), Is.True);
        Assert.That(u2.TryGetValue(out IReadOnlyList<T>? _), Is.True);
        Assert.That(u2.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u2.TryGetValue(out Test? _), Is.False);

        NonDisjointGenericUnion<Test1, T, ITest2, Test> u3 = (IReadOnlyList<T>)[];

        Assert.That(u3.TryGetValue(out ITest1? _), Is.False);
        Assert.That(u3.TryGetValue(out IReadOnlyList<int>? _), Is.EqualTo(typeof(T) == typeof(int)));
        Assert.That(u3.TryGetValue(out Test1 _), Is.False);
        Assert.That(u3.TryGetValue(out T _), Is.False);
        Assert.That(u3.TryGetValue(out T[]? _), Is.True);
        Assert.That(u3.TryGetValue(out IReadOnlyList<T>? _), Is.True);
        Assert.That(u3.TryGetValue(out ITest2? _), Is.False);
        Assert.That(u3.TryGetValue(out Test? _), Is.False);
    }

    [NonBoxingUnion<int, ITest1, ITest2, Test>]
    private partial struct NonDisjointTypesUnion;

    [NonBoxingUnion<ITest1, IReadOnlyList<int>>]
    private partial struct NonDisjointGenericUnion<T1, T2, T3, T4>
        where T1 : unmanaged
        where T2 : struct
        where T3 : class
    {
        public partial NonDisjointGenericUnion(in T1 value);
        public partial NonDisjointGenericUnion(T2 value);
        public partial NonDisjointGenericUnion(params T2[] someName);
        public partial NonDisjointGenericUnion(IReadOnlyList<T2> lst);
        public partial NonDisjointGenericUnion(T3 @class);
        public partial NonDisjointGenericUnion(T4 value);
    }

    private interface ITest1;
    private interface ITest2;
    private class Test : ITest1, ITest2;
    private struct Test1 : ITest1;
    private struct Test2 : ITest2;
}
