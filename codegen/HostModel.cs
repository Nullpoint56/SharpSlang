// What one target says of the types a shader and its host share, before any C# is written. Every
// node is compared between targets as text, so two targets agree exactly when the C# would.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SharpSlang.Native;

namespace SharpSlang.CodeGen;

/// <summary>A type as C# will hold it, and the bytes its C# takes.</summary>
internal abstract record Host(int Size)
{
    /// <summary>The same text exactly when the C# is the same.</summary>
    public abstract string Describe();
}

internal sealed record HostScalar(SlangScalarType Scalar) : Host(Scalars.Size(Scalar))
{
    public override string Describe() => Scalars.Name(Scalar);
}

internal sealed record HostVector(SlangScalarType Scalar, int Count) : Host(Scalars.Size(Scalar) * Count)
{
    public override string Describe() => Scalars.Name(Scalar) + Count.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A matrix; its last row (or column) is not padded, so its C# never reaches past it.</summary>
internal sealed record HostMatrix(SlangScalarType Scalar, int Rows, int Columns, bool IsRowMajor, int Stride)
    : Host((((IsRowMajor ? Rows : Columns) - 1) * Stride) + (Scalars.Size(Scalar) * (IsRowMajor ? Columns : Rows)))
{
    public override string Describe() =>
        string.Create(CultureInfo.InvariantCulture, $"{Scalars.Name(Scalar)}{Rows}x{Columns} {(IsRowMajor ? "rows" : "columns")} of {Stride}");
}

/// <summary>An array; what follows its last element is not its C#'s, because the next field may be there.</summary>
internal sealed record HostArray(Host Element, int Count, int Stride) : Host(((Count - 1) * Stride) + Element.Size)
{
    public override string Describe() => string.Create(CultureInfo.InvariantCulture, $"{Count} of {Stride}: {Element.Describe()}");
}

internal sealed record HostEnum(EnumModel Model) : Host(Scalars.Size(Model.Scalar))
{
    public override string Describe() => "enum " + Model.SlangName;
}

internal sealed record HostMapped(string Name, int MappedSize) : Host(MappedSize)
{
    public override string Describe() => string.Create(CultureInfo.InvariantCulture, $"{Name} of {Size}");
}

internal sealed record HostStruct(StructModel Model) : Host(Model.Size)
{
    public override string Describe() => Model.Describe();
}

internal sealed record FieldModel(string SlangName, string Name, Host Type, int Offset);

/// <summary>A struct. Filled in after it is registered, so a mapping can name it from inside itself.</summary>
internal sealed class StructModel(string slangName, string name)
{
    public string SlangName { get; } = slangName;

    public string Name { get; } = name;

    public int Size { get; set; }

    public List<FieldModel> Fields { get; } = [];

    /// <summary>Whether its fields are still being read.</summary>
    public bool IsOpen { get; set; } = true;

    public SlangSourceLocation? Location { get; set; }

    public string Describe()
    {
        var text = new StringBuilder(SlangName).Append(CultureInfo.InvariantCulture, $"[{Size}]{{");
        foreach (var f in Fields) text.Append(CultureInfo.InvariantCulture, $"{f.SlangName}@{f.Offset} {f.Type.Describe()};");
        return text.Append('}').ToString();
    }

    public ulong Hash() =>
        BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(Describe())));

    /// <summary>The first thing two layouts of one struct differ in; null when they agree.</summary>
    public string? DifferenceFrom(StructModel other, string here, string there)
    {
        if (Describe() == other.Describe()) return null;
        for (var i = 0; i < Math.Min(Fields.Count, other.Fields.Count); i++)
        {
            var (a, b) = (Fields[i], other.Fields[i]);
            if (a.SlangName != b.SlangName) return $"field {i} is '{a.SlangName}' {here} and '{b.SlangName}' {there}";
            if (a.Offset != b.Offset) return string.Create(CultureInfo.InvariantCulture, $"'{a.SlangName}' is at byte {a.Offset} {here} and at byte {b.Offset} {there}");
            if (a.Type is HostStruct x && b.Type is HostStruct y)
            {
                if (x.Model.DifferenceFrom(y.Model, here, there) is { } inner) return $"in '{a.SlangName}', {inner}";
            }
            else if (a.Type.Describe() != b.Type.Describe())
            {
                return $"'{a.SlangName}' is {a.Type.Describe()} {here} and {b.Type.Describe()} {there}";
            }
        }

        return Fields.Count != other.Fields.Count
            ? string.Create(CultureInfo.InvariantCulture, $"it has {Fields.Count} fields {here} and {other.Fields.Count} {there}")
            : string.Create(CultureInfo.InvariantCulture, $"it is {Size} bytes {here} and {other.Size} {there}");
    }
}

internal sealed record EnumModel(string SlangName, string Name, SlangScalarType Scalar, IReadOnlyList<(string Name, long Value)> Cases);

internal sealed record ConstantModel(string Class, string Name, string Type, string Value);

internal sealed record VertexFieldModel(string SlangName, string Name, Host Type);

internal sealed record ProgramModel(
    string Name,
    IReadOnlyList<string> Parameters,
    IReadOnlyList<VertexFieldModel> Vertex,
    IReadOnlyList<(string EntryPoint, ulong X, ulong Y, ulong Z)> ThreadGroups);

internal static class Scalars
{
    public static int Size(SlangScalarType scalar) => scalar switch
    {
        SlangScalarType.SLANG_SCALAR_TYPE_INT8 or SlangScalarType.SLANG_SCALAR_TYPE_UINT8 => 1,
        SlangScalarType.SLANG_SCALAR_TYPE_INT16 or SlangScalarType.SLANG_SCALAR_TYPE_UINT16 or SlangScalarType.SLANG_SCALAR_TYPE_FLOAT16 => 2,
        SlangScalarType.SLANG_SCALAR_TYPE_INT64 or SlangScalarType.SLANG_SCALAR_TYPE_UINT64 or SlangScalarType.SLANG_SCALAR_TYPE_FLOAT64 => 8,
        _ => 4,
    };

    public static bool IsKnown(SlangScalarType scalar) => Keyword(scalar) is not null;

    /// <summary>The name generated helper types are built from; Slang's own spelling, in upper camel case.</summary>
    public static string Name(SlangScalarType scalar) => scalar switch
    {
        SlangScalarType.SLANG_SCALAR_TYPE_BOOL => "Bool",
        SlangScalarType.SLANG_SCALAR_TYPE_INT8 => "SByte",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT8 => "Byte",
        SlangScalarType.SLANG_SCALAR_TYPE_INT16 => "Short",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT16 => "UShort",
        SlangScalarType.SLANG_SCALAR_TYPE_INT32 => "Int",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT32 => "UInt",
        SlangScalarType.SLANG_SCALAR_TYPE_INT64 => "Long",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT64 => "ULong",
        SlangScalarType.SLANG_SCALAR_TYPE_FLOAT16 => "Half",
        SlangScalarType.SLANG_SCALAR_TYPE_FLOAT64 => "Double",
        _ => "Float",
    };

    /// <summary>The C# type of one value in memory; null for a scalar C# has nothing for.</summary>
    /// <remarks>A bool is four bytes in a shader and one in C#, so it has a type of its own.</remarks>
    public static string? Keyword(SlangScalarType scalar) => scalar switch
    {
        SlangScalarType.SLANG_SCALAR_TYPE_BOOL => "ShaderBool",
        SlangScalarType.SLANG_SCALAR_TYPE_INT8 => "sbyte",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT8 => "byte",
        SlangScalarType.SLANG_SCALAR_TYPE_INT16 => "short",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT16 => "ushort",
        SlangScalarType.SLANG_SCALAR_TYPE_INT32 => "int",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT32 => "uint",
        SlangScalarType.SLANG_SCALAR_TYPE_INT64 => "long",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT64 => "ulong",
        SlangScalarType.SLANG_SCALAR_TYPE_FLOAT16 => "global::System.Half",
        SlangScalarType.SLANG_SCALAR_TYPE_FLOAT32 => "float",
        SlangScalarType.SLANG_SCALAR_TYPE_FLOAT64 => "double",
        _ => null,
    };

    public static bool IsInteger(SlangScalarType scalar) =>
        IsKnown(scalar) && scalar is not (SlangScalarType.SLANG_SCALAR_TYPE_BOOL or SlangScalarType.SLANG_SCALAR_TYPE_FLOAT16
            or SlangScalarType.SLANG_SCALAR_TYPE_FLOAT32 or SlangScalarType.SLANG_SCALAR_TYPE_FLOAT64);

    /// <summary>A value as its type spells it: Slang hands every integer over as a signed 64-bit one.</summary>
    public static string Literal(SlangScalarType scalar, long value) => scalar switch
    {
        SlangScalarType.SLANG_SCALAR_TYPE_UINT8 => unchecked((byte)value).ToString(CultureInfo.InvariantCulture),
        SlangScalarType.SLANG_SCALAR_TYPE_UINT16 => unchecked((ushort)value).ToString(CultureInfo.InvariantCulture),
        SlangScalarType.SLANG_SCALAR_TYPE_UINT32 => unchecked((uint)value).ToString(CultureInfo.InvariantCulture) + "u",
        SlangScalarType.SLANG_SCALAR_TYPE_UINT64 => unchecked((ulong)value).ToString(CultureInfo.InvariantCulture) + "ul",
        SlangScalarType.SLANG_SCALAR_TYPE_INT64 => value == long.MinValue ? "long.MinValue" : value.ToString(CultureInfo.InvariantCulture) + "L",
        SlangScalarType.SLANG_SCALAR_TYPE_INT32 => unchecked((int)value) == int.MinValue ? "int.MinValue" : unchecked((int)value).ToString(CultureInfo.InvariantCulture),
        SlangScalarType.SLANG_SCALAR_TYPE_INT16 => unchecked((short)value).ToString(CultureInfo.InvariantCulture),
        SlangScalarType.SLANG_SCALAR_TYPE_INT8 => unchecked((sbyte)value).ToString(CultureInfo.InvariantCulture),
        _ => value.ToString(CultureInfo.InvariantCulture),
    };
}
