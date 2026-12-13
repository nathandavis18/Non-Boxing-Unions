using NUnit.Framework;
using System.Runtime.CompilerServices;

namespace NonBoxingUnions.Tests.BehaviorTests;

[TestFixture]
internal partial class StructPackingTests
{
    // Packs the int/byte/char/short/sbyte/ushort into a struct where all the fields live at the same memory
    // Since they all live at the same memory, the size of the packed enclosing struct is the size of its largest type (int)
    // Then there is an extra byte field for tracking which value is currently held by the union, which puts us to 5 bytes.
    // 5 bytes isn't word aligned, so the compiler automatically pads the struct with 3 extra bytes, putting the total to 8.
    // Even with padding, the union struct's total size is 8 bytes, which is less than if each type had its own field.
    // Without packing, this struct would optimally be 16 bytes, though with improper padding it could be even bigger.
    [Test]
    public void UnionPacksStruct() => Assert.That(Unsafe.SizeOf<PackingTest>(), Is.EqualTo(8));

    // Same as above, with the addition of some reference types.
    // When at least 1 reference type is added, a single `object` field is added, which adds another 8 bytes to the union.
    [Test]
    public void UnionPacksStructWithReferenceTypes() => Assert.That(Unsafe.SizeOf<PackingWithReferenceTypeTest>(), Is.EqualTo(16));

    // 8 bytes from the packed double/int/short, 8 bytes for the TestDummy struct, 1 byte for the tag identifier, and 7 bytes of padding.
    // If the managed struct was packed this would only be 16 bytes (8 bytes for packed struct + 1 byte for tag + 7 bytes of padding).
    // But since managed structs can't be packed it gets its own space, increasing the size to 24.
    [Test]
    public void UnionDoesNotPackNonPackableStructs() => Assert.That(Unsafe.SizeOf<DoesNotPackNonPackableStructs>(), Is.EqualTo(24));

    [NonBoxingUnion<int, byte, char, short, sbyte, ushort>(EnableStructPacking = true)]
    private partial struct PackingTest;

    [NonBoxingUnion<int, byte, char, short, sbyte, ushort, string, List<int>, char[]>(EnableStructPacking = true)]
    private partial struct PackingWithReferenceTypeTest;

    [NonBoxingUnion<double, int, short, NonPackableDummy>(EnableStructPacking = true)]
    private partial struct DoesNotPackNonPackableStructs;

    private struct NonPackableDummy
    {
#pragma warning disable CS0649
        public string Field1;
#pragma warning restore CS0649
    }
}
