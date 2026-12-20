# NonBoxingUnions

A simple NuGet package which fills the gap that the .NET 11 release did not cover: Non-Boxing Unions.

Currently, if you just declare a union as `public union SomeUnion(int, double, float)`, the value will be boxed
into an `object`, which adds GC pressure and heap allocations that otherwise could have been avoided.

This package helps avoid all boxing conversions for value types with unions by creating `bool TryGetValue(out T value)` methods
for each type used by the union.

Under the hood, the C# compiler will utilize these methods when they exist, so instead of doing something like

```cs
if (union.Value is int i)
	return i;
```

It will instead call

```cs
if (union.TryGetValue(out int i))
	return i;
```

# Getting Started

To get started, run `dotnet package add NonBoxingUnions.Generator`, optionally specify the version with `dotnet package add NonBoxingUnions.Generator -v 4.1.0`.

# A Quick Example

This package will generate 17 attributes:

- 1 attribute which allows up to `int.MaxValue` types via a `params Type[]` ctor.
- 16 generic attributes, which will allow you to use anywhere from 1-16 generic type arguments

When declaring a non-boxing union, all you have to do is include the namespace, then apply the attribute to a partial struct (or alternatively fully qualify the attribute type):

```cs
using NonBoxingUnions;

[NonBoxingUnion(typeof(int), typeof(double), typeof(float), typeof(MyCustomStruct)]
partial struct MyUnion;

// or

[NonBoxingUnion<int, double, float, MyCustomStruct>]
partial struct MyOtherUnion;
```

When using generics, apply them through the constructor syntax:

```cs
[NonBoxingUnion<int, double, float, MyCustomStruct>]
partial struct MyUnion<T>
{
	public partial MyUnion(T value);
}
```

Note that if you declare a non boxing union as an enclosed type, the enclosing type must also be partial. If the enclosing type is also an enclosed type, its enclosing type must be partial, etc. etc.

# Analyzer Codes

Rule ID |  Severity |        Description
--------|-----------|------------------------
NBU001  |   Error   | Union cannot declare duplicate types
NBU002  |   Error   | Union must declare at least 1 type
NBU003  |   Error   | Invalid union type declaration - must be a `partial struct`, not a `record struct`, `ref struct`, and cannot be file-local
NBU004  |   Error   | Invalid enclosing type declaration - all enclosing types must be `partial` and cannot be file-local
NBU005  |   Error   | Invalid user defined constructor
NBU010  |   Error   | Cannot use multiple NonBoxingUnion attributes on a single struct
NBU011  |   Error   | Invalid union case type - certain types, like `ref struct` types, are not allowed in unions
NBU100  |   Hidden  | Redundant attribute parameter value - setting values like `EnableStrictTypeCheck` to `false` is redundant.

# Full Feature Set

* **Does not box value types:** Utilizes the compiler calling `union.TryGetValue(out T value)` to retrieve value types without boxing 
* **Incremental Generation:** Only re-generates the union when changes have been made
* **No External Dependencies:** The only dependency is that your consuming project targets .NET 11+
* **Compiler Errors for malformed attributes:** If your `[NonBoxingUnion]` attribute is malformed a compiler error will be generated tagging the malformed union or enclosing type.
* **Discriminated Tag Backing Size Growth:** If your union uses more than 255 types, the backing size of the underlying tag structure grows with it, up to `int`.
* **Unmanaged Value Type Packing When Non-Generic:** If your union is not enclosed within a generic type, and is not itself a generic type, all packable value types can be packed by setting the `EnableStructPacking` option to `true`.
	* This means if you have an `int`, `short`, `ushort`, `byte`, `sbyte`, and `char` the union will only be 8 bytes: 4 bytes for the int, 1 byte for a `byte`-sized tracking tag, and 3 bytes of padding.
	* For performance reasons, this option is disabled by default. If memory size matters more than speed you can enable this feature.
* **Supports Generic Types:** You can define constructors using generic types. Doing so will automatically fill out the union with a field for the generic type, depending on its generic constraints:
	* Unconstrained generic types and generic types constrained to `struct` or `unmanaged` get their own discriminated field to prevent boxing.
	* Generic types constrained to `class` or wrapped in a reference type (such as `List<T>`) get assigned to the shared reference type field.
	* Constructors for the union must be `public partial` and can only accept a single argument. Analyzer errors will be triggered for invalid constructors.
		* Invalid: `public MyUnion(T value) {}`, `public partial MyUnion(T value, T2 value2);`, `public MyUnion() {}`
		* Valid: `public partial MyUnion(T value);`
* **Non-Boxing Conversion between `Nullable<T>` and `T`:** Uses (and reuses) a delegate when attempting to extract the current value type. Even value types passed in through an unconstrained generic avoid boxing when they are not being assigned to an interface type.
* **Optionally enforce strict type matching:** Set the `EnableStrictTypeCheck` option to `true` to require the value extracted from the `TryGetValue` methods to have been the same type whose constructor/implicit conversion operator was called.
	* This means if you have a union with `int` and `int?`, switching on `int` will only return `true` if the `int` constructor was called. If the `int?` constructor was called, you must extract the value via the `int?` variant.
* **Convenience Constructor Support:** Allows defining multiple parameter constructors to conveniently and consistenly make certain calculations:
	* Convenience constructors must not declare exactly 1 parameter or they must be declared as non-public.
		* The `[Union]` attribute treats all public constructors with 1 parameter as a case type. To ensure the union is properly initialized, an analyzer error `NBU005` will be triggered for invalid constructors.
		* Convenience Constructors must also call `: this(X)`, and the constructor chain must end with a case type constructor. Any constructor chain not ending with a case type constructor will also trigger the `NBU005` analyzer error.
	* Example:
	```cs
	[NonBoxingUnion<int>]
	public partial struct MyUnion
	{
	    // Calls the generator-defined `public MyUnion(int)` ctor, and is therefore valid
	    public MyUnion(int a, int b) : this(a + b)
	    {}

	    // Valid, as it is a non-public constructor
	    private MyUnion(double a) : this((int)a)
	    {}
	
	    // NBU005 Error: public constructors with a single parameter must be `public partial`
	    // public MyUnion(double a)
	    // {}
	
	    // NBU005 Error: Must call down to one of the case-type constructors
	    // private MyUnion(double a)
	    // {}
	}
	```

# Benchmark Data

These benchmarks were done with BenchmarkDotNet. While the specific performance will vary based on your hardware, this gives the general idea of how this union compares to the built in `union` type. These benchmarks were done using `int`, `double`, `float`, and `decimal` as the types. The generic unions took in `decimal`, or `float` and `decimal` for the double unconstrained generic unions.

As you will see from these benchmarks, these `NonBoxingUnion`'s are about 2x as fast in hot loops compared to the built in `union` when working strictly with value types and up to 1 unconstrained generic field.
Increasing the number of unconstrained generic types prevents certain optimizations from being done when handling those types, as I have to rely on reflection to ensure no boxing conversion happens.
Despite this, a double unconstrained `NonBoxingUnion` still outperforms the built in `union` type when working with value types in hot loops.

* `CreateAndReturnBuiltInUnion` - The built in `union` type
* `CreateAndReturnCustomUnion` - A standard `NonBoxingUnion`
* `CreateAndReturnCustomGenericUnionConstrainedToStruct` - A generic `NonBoxingUnion`, where `T` is constrained to `struct`
* `CreateAndReturnCustomGenericUnion` - A generic `NonBoxingUnion`, where `T` is unconstrained
* `CreateAndReturnCustomGenericUnionStrict` - A generic `NonBoxingUnion` with `EnableStrictTypeCheck = true`
* `CreateAndReturnCustomGenericUnionDoubleUnconstrained` - A generic `NonBoxingUnion` with 2 unconstrained types `T1` and `T2`
* `CreateAndReturnCustomGenericUnionDoubleUnconstrainedStrict` - A generic `NonBoxingUnion` with 2 unconstrained types `T1` and `T2` with `EnableStrictTypeCheck = true`

<img width="1763" height="511" alt="image" src="https://github.com/user-attachments/assets/95be90f5-d111-4e13-b862-f035c6b499a3" />

# Known Issues

See the Issues tab for a list of all known issues. I will be tracking any issues as well as feature requests from that tab.
