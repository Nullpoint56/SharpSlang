namespace SharpSlang.CodeGen;

/// <summary>
/// Generates the C# of what a shader and its host share. Add every target the shader is compiled for,
/// give each the same modules and programs, and <see cref="Generate"/>: a struct the targets lay out
/// differently is refused, because no one C# struct is right for both.
/// </summary>
/// <remarks>
/// Vulkan's layouts and Direct3D's differ by default. Compiling SPIR-V with <c>-fvk-use-dx-layout</c>
/// (<c>CompilerOptionName.ForceDXLayout</c>) lays it out as Direct3D does. Direct3D's layouts can be
/// read from an HLSL target, which needs no dxc.
/// </remarks>
public sealed class ShaderCodeGenerator
{
    private readonly ShaderCodeOptions _options;
    private readonly List<ShaderCodeTarget> _targets = [];

    /// <summary>A generator with nothing to generate yet.</summary>
    public ShaderCodeGenerator(ShaderCodeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(options.Namespace);
        _options = options;
    }

    /// <summary>One target the shader is compiled for.</summary>
    /// <param name="name">What messages call it: <c>vulkan</c>, <c>d3d12</c>.</param>
    /// <param name="session">The session whose modules and programs it is given; it must outlive those calls.</param>
    /// <param name="targetIndex">Which of the session's targets it is.</param>
    public ShaderCodeTarget AddTarget(string name, SlangSession session, int targetIndex)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegative(targetIndex);
        var target = new ShaderCodeTarget(name, _options, session, targetIndex);
        _targets.Add(target);
        return target;
    }

    /// <summary>The C# every target agrees on.</summary>
    /// <exception cref="ShaderCodeException">Two targets disagree, or two names are one in C#.</exception>
    public ShaderCode Generate()
    {
        if (_targets.Count == 0) throw new InvalidOperationException("No target was added (AddTarget).");
        var structs = new SortedDictionary<string, StructModel>(StringComparer.Ordinal);
        var enums = new SortedDictionary<string, EnumModel>(StringComparer.Ordinal);
        var constants = new SortedDictionary<string, ConstantModel>(StringComparer.Ordinal);
        var programs = new SortedDictionary<string, ProgramModel>(StringComparer.Ordinal);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var from = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var target in _targets)
        {
            foreach (var s in target.Structs.Values)
            {
                Claim(s.Name, "struct " + s.SlangName, s.Location);
                if (structs.TryAdd(s.Name, s))
                {
                    from[s.Name] = target.Name;
                }
                else if (structs[s.Name].DifferenceFrom(s, "on " + from[s.Name], "on " + target.Name) is { } difference)
                {
                    throw new ShaderCodeException(
                        $"'{s.SlangName}' is not laid out alike on every target: {difference}. Compiling SPIR-V with -fvk-use-dx-layout lays it out "
                        + "as Direct3D does; or pad the fields until both agree", s.Location);
                }
            }

            foreach (var e in target.Enums)
            {
                Claim(e.Name, "enum " + e.SlangName, null);
                if (!enums.TryAdd(e.Name, e) && !enums[e.Name].Cases.SequenceEqual(e.Cases))
                    throw new ShaderCodeException($"enum '{e.SlangName}' has other values on {target.Name}");
            }

            foreach (var c in target.Constants)
            {
                Claim(c.Class, "constants " + c.Class, null);
                if (!constants.TryAdd(c.Class + "." + c.Name, c) && constants[c.Class + "." + c.Name] != c)
                    throw new ShaderCodeException($"constant '{c.Name}' of {c.Class} has two values");
            }

            foreach (var p in target.Programs)
            {
                Claim(p.Name, "program " + p.Name, null);
                programs[p.Name] = programs.TryGetValue(p.Name, out var same) ? Merge(same, p, target.Name) : p;
            }
        }

        return new CSharpWriter(_options, names).Write([.. structs.Values], [.. enums.Values], [.. constants.Values], [.. programs.Values]);

        void Claim(string name, string of, SlangSourceLocation? location)
        {
            if (!names.TryAdd(name, of) && names[name] != of)
                throw new ShaderCodeException($"{names[name]} and {of} are both {name} in C#", location);
        }
    }

    private static ProgramModel Merge(ProgramModel a, ProgramModel b, string target)
    {
        if (!a.Vertex.Select(v => (v.Name, v.Type.Describe())).SequenceEqual(b.Vertex.Select(v => (v.Name, v.Type.Describe()))))
            throw new ShaderCodeException($"{a.Name} has other vertex inputs on {target}");
        if (!a.ThreadGroups.SequenceEqual(b.ThreadGroups))
            throw new ShaderCodeException($"{a.Name} has other thread groups on {target}");

        // A target may drop a parameter nothing reads; the names are the same everywhere.
        return a with { Parameters = [.. a.Parameters.Union(b.Parameters, StringComparer.Ordinal)] };
    }
}
