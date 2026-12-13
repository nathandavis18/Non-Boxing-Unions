using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using NonBoxingUnions.Benchmarks;

_ = BenchmarkRunner.Run<UnionBenchmarks>();

namespace NonBoxingUnions.Benchmarks
{
    [MemoryDiagnoser]
    [DisassemblyDiagnoser]
    public class UnionBenchmarks
    {
        [Params(100, 10_000, 1_000_000)]
        public int Count { get; set; } = 100;

        [Benchmark(Baseline = true)]
        public long CreateAndReturnBuiltInUnion()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                BuiltInUnion x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomUnion()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyUnion x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomGenericUnionConstrainedToStruct()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyGenericStructUnion<decimal> x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomGenericUnion()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyGenericUnion<decimal> x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomGenericUnionStrict()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyGenericUnionStrict<decimal> x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomGenericUnionDoubleUnconstrained()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyGenericUnionDoubleUnconstrained<float, decimal> x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }

        [Benchmark]
        public long CreateAndReturnCustomGenericUnionDoubleUnconstrainedStrict()
        {
            long sum = 0;
            for (int i = 0; i < Count; ++i)
            {
                MyGenericUnionDoubleUnconstrainedStrict<float, decimal> x = i switch
                {
                    _ when i % 4 == 1 => (double)i,
                    _ when i % 4 == 2 => (float)i,
                    _ when i % 4 == 3 => (decimal)i,
                    _ => i
                };

                sum += x switch
                {
                    int @int => @int,
                    double d => (long)d,
                    float f => (long)f,
                    decimal dd => (long)dd
                };
            }

            return sum;
        }
    }

    [NonBoxingUnion<int, double, float, decimal>]
    partial struct MyUnion;

    [NonBoxingUnion<int, double, float>]
    partial struct MyGenericStructUnion<T> where T : struct
    {
        public partial MyGenericStructUnion(T value);
    }

    [NonBoxingUnion<int, double, float>]
    partial struct MyGenericUnion<T>
    {
        public partial MyGenericUnion(T value);
    }

    [NonBoxingUnion<int, double, float>(EnableStrictTypeCheck = true)]
    partial struct MyGenericUnionStrict<T>
    {
        public partial MyGenericUnionStrict(T value);
    }

    [NonBoxingUnion<int, double>]
    partial struct MyGenericUnionDoubleUnconstrained<T1, T2>
    {
        public partial MyGenericUnionDoubleUnconstrained(T1 value);
        public partial MyGenericUnionDoubleUnconstrained(T2 value);
    }

    [NonBoxingUnion<int, double>(EnableStrictTypeCheck = true)]
    partial struct MyGenericUnionDoubleUnconstrainedStrict<T1, T2>
    {
        public partial MyGenericUnionDoubleUnconstrainedStrict(T1 value);
        public partial MyGenericUnionDoubleUnconstrainedStrict(T2 value);
    }

    readonly union BuiltInUnion(int, double, float, decimal);
}
