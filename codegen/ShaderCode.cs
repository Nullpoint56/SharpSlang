namespace SharpSlang.CodeGen;

/// <summary>Generated C#.</summary>
/// <param name="Source">The file: the same text for the same shaders, with <c>\n</c> line ends.</param>
/// <param name="Structs">The structs in it, by C# name.</param>
public sealed record ShaderCode(string Source, IReadOnlyList<ShaderCodeStruct> Structs);

/// <summary>A generated struct.</summary>
/// <param name="SlangName">Slang's full name for the type.</param>
/// <param name="Name">Its C# name.</param>
/// <param name="Size">Its size in bytes, in C# and in the shader.</param>
/// <param name="LayoutHash">
/// A hash of its fields' names, types and places, and of the structs in it: the generated
/// <c>LayoutHash</c>, for a host to tell that a shader it loads was built with another layout.
/// </param>
public sealed record ShaderCodeStruct(string SlangName, string Name, int Size, ulong LayoutHash);

/// <summary>The C# cannot be generated: what is wrong, and where it is declared when that is known.</summary>
public sealed class ShaderCodeException : Exception
{
    /// <summary>A problem with no place.</summary>
    public ShaderCodeException(string message) : this(message, (SlangSourceLocation?)null)
    {
    }

    /// <summary>A problem with a declaration.</summary>
    public ShaderCodeException(string message, SlangSourceLocation? location) : base(message) => Location = location;

    /// <summary>A problem with a cause.</summary>
    public ShaderCodeException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>Where the declaration is, or null.</summary>
    public SlangSourceLocation? Location { get; }
}
