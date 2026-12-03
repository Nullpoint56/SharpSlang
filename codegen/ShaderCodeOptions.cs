using System.Globalization;
using System.Text;
using SharpSlang.Native;

namespace SharpSlang.CodeGen;

/// <summary>How generated C# is spelled, and what it maps Slang's types to.</summary>
public sealed record ShaderCodeOptions
{
    /// <summary>The namespace of everything generated.</summary>
    public required string Namespace { get; init; }

    /// <summary>Whether the generated types are <c>public</c>; <c>internal</c> otherwise.</summary>
    public bool IsPublic { get; init; }

    /// <summary>
    /// The user attribute that marks a declaration <see cref="ShaderCodeTarget.AddModule"/> generates:
    /// its name without <c>Attribute</c>, as Slang reports it. A shader declares it itself, for
    /// structs and variables:
    /// <c>[__AttributeUsage(_AttributeTargets.Struct)] public struct SharedAttribute {}</c>.
    /// </summary>
    public string MarkerAttribute { get; init; } = "Shared";

    /// <summary>The C# name of a Slang name. Upper camel case by default: <c>base_color</c> is <c>BaseColor</c>.</summary>
    public Func<string, string> Name { get; init; } = Pascal;

    /// <summary>
    /// The C# type of a Slang type, or null for the generator's own: the way to a math library, or to
    /// a type the generator has nothing for (a <c>DescriptorHandle</c>, a pointer). Asked for every
    /// field and element, the type itself first and then what it is made of.
    /// </summary>
    public Func<HostTypeContext, HostType?>? MapType { get; init; }

    /// <summary>Upper camel case: the first letter and each one after an underscore.</summary>
    public static string Pascal(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var text = new StringBuilder(name.Length);
        var upper = true;
        foreach (var c in name)
        {
            if (!char.IsLetterOrDigit(c))
            {
                upper = true;
                continue;
            }

            if (text.Length == 0 && char.IsDigit(c)) text.Append('_');
            text.Append(upper ? char.ToUpper(c, CultureInfo.InvariantCulture) : c);
            upper = false;
        }

        return text.Length == 0 ? "_" : text.ToString();
    }
}

/// <summary>A C# type that stands for a Slang type.</summary>
/// <param name="Name">The type, as C# names it from anywhere: <c>global::My.Math.Float3</c>.</param>
/// <param name="Size">Its size in bytes in C#; it may not exceed the room Slang gives the type.</param>
public readonly record struct HostType(string Name, int Size);

/// <summary>A type <see cref="ShaderCodeOptions.MapType"/> is asked for.</summary>
public sealed class HostTypeContext
{
    private readonly Func<SlangType, LayoutRules, string> _struct;

    internal HostTypeContext(SlangType type, ulong size, string target, Func<SlangType, LayoutRules, string> structOf)
    {
        Type = type;
        Size = size;
        Target = target;
        _struct = structOf;
    }

    /// <summary>The Slang type. Borrowed: use it during the call.</summary>
    public SlangType Type { get; }

    /// <summary>The bytes it takes on <see cref="Target"/>.</summary>
    public ulong Size { get; }

    /// <summary>The target whose layout is being read.</summary>
    public string Target { get; }

    /// <summary>
    /// The C# name of a struct, which is generated too: for a mapping that names one, such as a handle
    /// to a buffer of it. .NET cannot load a struct with a field whose generic type argument leads back
    /// to the struct itself; a mapping of a handle to its own struct has to be without one.
    /// </summary>
    /// <param name="type">A struct type.</param>
    /// <param name="rules">The rules it is laid out by where the mapping's type reads it.</param>
    public string Struct(SlangType type, LayoutRules rules = LayoutRules.DefaultStructuredBuffer)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _struct(type, rules);
    }
}
