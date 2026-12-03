using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SharpSlang.Interop;
using SharpSlang.Native;
using SharpSlang.Reflection;

namespace SharpSlang.CodeGen;

/// <summary>
/// What is generated, as one target lays it out: <see cref="ShaderCodeGenerator.AddTarget"/>. Each call
/// reads what it is given, so the module or program may be disposed once it returns.
/// </summary>
public sealed partial class ShaderCodeTarget
{
    private const string Handle = "DescriptorHandle";

    // The module that asks for an enum's values: one name per question, because a session keeps what it loads.
    private static int _questions;

    private readonly ShaderCodeOptions _options;
    private readonly SlangSession _session;
    private readonly int _targetIndex;
    private readonly Dictionary<string, EnumModel> _enums = new(StringComparer.Ordinal);

    internal ShaderCodeTarget(string name, ShaderCodeOptions options, SlangSession session, int targetIndex)
    {
        Name = name;
        _options = options;
        _session = session;
        _targetIndex = targetIndex;
    }

    /// <summary>The name messages give the target.</summary>
    public string Name { get; }

    internal Dictionary<string, StructModel> Structs { get; } = new(StringComparer.Ordinal);

    internal IReadOnlyCollection<EnumModel> Enums => _enums.Values;

    internal List<ConstantModel> Constants { get; } = [];

    internal List<ProgramModel> Programs { get; } = [];

    /// <summary>
    /// Every struct and constant a module declares with <see cref="ShaderCodeOptions.MarkerAttribute"/>,
    /// and the structs and enums they use. A constant is a <c>static const</c> integer, <c>bool</c> or
    /// <c>float</c>.
    /// </summary>
    /// <param name="module">A module of the target's session.</param>
    /// <param name="rules">
    /// The rules the structs are laid out by. A structured buffer's and a constant buffer's differ; a
    /// struct a program reads otherwise is refused.
    /// </param>
    /// <exception cref="ShaderCodeException">A declaration has no C#.</exception>
    public void AddModule(SlangModule module, LayoutRules rules = LayoutRules.DefaultStructuredBuffer)
    {
        ArgumentNullException.ThrowIfNull(module);
        using var declarations = new Declarations(_session);
        foreach (var (name, declaration) in Declarations.Of(module))
        {
            if (declaration.Kind == SlangDeclKind.SLANG_DECL_KIND_STRUCT && declaration.Type is { } type && IsMarked(type))
            {
                AddStruct(declarations, type, rules);
            }
            else if (declaration.Kind == SlangDeclKind.SLANG_DECL_KIND_VARIABLE && declaration.CastToVariable() is { } variable && IsMarked(variable))
            {
                AddConstant(declaration, variable, _options.Name(Path.GetFileNameWithoutExtension(module.Name)) + "Constants", name);
            }
        }
    }

    /// <summary>A struct or an enum by its full name, marked or not, and the structs and enums it uses.</summary>
    /// <param name="module">The module that declares it.</param>
    /// <param name="name">Its name; <c>space.Name</c> in a namespace or another type.</param>
    /// <param name="rules">The rules a struct is laid out by.</param>
    /// <exception cref="ShaderCodeException">The module does not declare it, or it has no C#.</exception>
    public void AddType(SlangModule module, string name, LayoutRules rules = LayoutRules.DefaultStructuredBuffer)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrEmpty(name);
        using var declarations = new Declarations(_session);
        var found = Declarations.Of(module).FirstOrDefault(d => d.Name == name).Declaration;
        if (found?.Kind == SlangDeclKind.SLANG_DECL_KIND_STRUCT && found.Type is { } type) AddStruct(declarations, type, rules);
        else if (found?.Kind == SlangDeclKind.SLANG_DECL_KIND_ENUM && found.Type is { } enumeration) Enum(declarations, enumeration, name);
        else throw new ShaderCodeException($"module '{module.Name}' declares no struct or enum '{name}'");
    }

    /// <summary>
    /// What a linked program reads: the structs of its constant buffers, push constants, parameter
    /// blocks and structured buffers, its parameters' names, its vertex inputs and thread groups.
    /// </summary>
    /// <param name="name">What the class that holds them is named from.</param>
    /// <param name="program">A program of the target's session.</param>
    /// <exception cref="ShaderCodeException">A struct has no C#, or is read by rules that lay it out differently.</exception>
    public void AddProgram(string name, LinkedProgram program)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(program);
        using var declarations = new Declarations(_session);
        var reflection = program.GetLayout(_targetIndex);
        for (uint i = 0; i < reflection.ParameterCount; i++)
        {
            if (reflection.GetParameterByIndex(i)?.TypeLayout is { } parameter) Parameter(declarations, parameter);
        }

        for (uint i = 0; i < reflection.EntryPointCount; i++)
        {
            var entry = reflection.GetEntryPointByIndex(i);
            for (uint p = 0; entry is not null && p < entry.ParameterCount; p++)
            {
                if (entry.GetParameterByIndex(p)?.TypeLayout is { } parameter) Parameter(declarations, parameter);
            }
        }

        var layout = program.Reflect(_targetIndex);
        var vertex = layout.VertexInputs().Select(v => new VertexFieldModel(v.Name, _options.Name(v.Name), VertexType(v))).ToList();
        Distinct(vertex.Select(v => (v.Name, v.SlangName)), $"{name}'s vertex inputs");
        Programs.Add(new ProgramModel(
            _options.Name(name),
            [.. layout.Parameters.Select(p => p.Name)],
            vertex,
            [.. layout.EntryPoints.Where(e => e.ThreadGroupSize is { IsSpecialized: false })
                .Select(e => (e.Name, e.ThreadGroupSize!.Value.X, e.ThreadGroupSize.Value.Y, e.ThreadGroupSize.Value.Z))]));
    }

    // ---------------------------------------------------------------- parameters

    private void Parameter(Declarations declarations, SlangTypeLayout layout)
    {
        // A struct with bytes of its own is the host's to fill: a loose uniform, an entry point's uniform.
        if (layout.Kind == SlangTypeKind.SLANG_TYPE_KIND_STRUCT && HasBytes(layout) && layout.Type is { } type)
            Struct(declarations, layout, type, LayoutRules.DefaultConstantBuffer);
        Resources(declarations, layout, []);
    }

    /// <summary>The structs of the buffers in a type.</summary>
    private void Resources(Declarations declarations, SlangTypeLayout layout, HashSet<string> within)
    {
        switch (layout.Kind)
        {
            case SlangTypeKind.SLANG_TYPE_KIND_CONSTANT_BUFFER:
            case SlangTypeKind.SLANG_TYPE_KIND_PARAMETER_BLOCK:
            case SlangTypeKind.SLANG_TYPE_KIND_TEXTURE_BUFFER:
                Element(declarations, layout, LayoutRules.DefaultConstantBuffer, within);
                break;
            case SlangTypeKind.SLANG_TYPE_KIND_SHADER_STORAGE_BUFFER:
            case SlangTypeKind.SLANG_TYPE_KIND_RESOURCE:
                Element(declarations, layout, LayoutRules.DefaultStructuredBuffer, within);
                break;
            case SlangTypeKind.SLANG_TYPE_KIND_ARRAY:
                // Its element, never its length: asking one sized by a specialization constant ends the process (U1).
                if (layout.ElementTypeLayout is { } element) Resources(declarations, element, within);
                break;
            case SlangTypeKind.SLANG_TYPE_KIND_STRUCT when within.Add(layout.Type?.FullName ?? ""):
                for (uint i = 0; i < layout.FieldCount; i++)
                {
                    if (layout.GetFieldByIndex(i)?.TypeLayout is { } field) Resources(declarations, field, within);
                }

                break;
        }
    }

    private void Element(Declarations declarations, SlangTypeLayout container, LayoutRules rules, HashSet<string> within)
    {
        if (container.ElementTypeLayout is not { } element) return;
        if (element.Kind == SlangTypeKind.SLANG_TYPE_KIND_STRUCT && HasBytes(element) && element.Type is { } type)
            Struct(declarations, element, type, rules);
        Resources(declarations, element, within);
    }

    private static bool HasBytes(SlangTypeLayout layout)
    {
        for (uint c = 0; c < layout.CategoryCount; c++)
        {
            if (layout.GetCategoryByIndex(c) == SlangParameterCategory.SLANG_PARAMETER_CATEGORY_UNIFORM) return layout.GetSize() > 0;
        }

        return false;
    }

    private static Host VertexType(VertexInput input) => input.Type switch
    {
        ScalarLayout { ScalarType: var s } when Scalars.IsKnown(s) && s != SlangScalarType.SLANG_SCALAR_TYPE_BOOL => new HostScalar(s),
        VectorLayout { ElementType: var s, ElementCount: > 0 and var n } when Scalars.IsKnown(s) && s != SlangScalarType.SLANG_SCALAR_TYPE_BOOL => Vector(s, n),
        _ => throw new ShaderCodeException($"vertex input '{input.Name}' has a type C# has nothing for"),
    };

    // ---------------------------------------------------------------- structs

    private StructModel AddStruct(Declarations declarations, SlangType type, LayoutRules rules) =>
        Struct(declarations, _session.GetTypeLayout(type, _targetIndex, rules), type, rules);

    private StructModel Struct(Declarations declarations, SlangTypeLayout layout, SlangType type, LayoutRules rules)
    {
        var name = type.FullName ?? throw new ShaderCodeException("a struct without a name");
        if (Structs.TryGetValue(name, out var known) && known.IsOpen) return known;

        var model = new StructModel(name, CSharpName(name)) { Location = declarations.Location(name) };
        if (known is null) Structs[name] = model;
        try
        {
            Fill(declarations, model, layout, rules);
        }
        catch
        {
            if (known is null) Structs.Remove(name);
            throw;
        }

        if (known is null) return model;
        return known.DifferenceFrom(model, "in one place", "in another") is { } difference
            ? throw new ShaderCodeException(
                $"'{name}' is laid out in two ways on {Name}: {difference}. A constant buffer and a structured buffer lay a struct out by "
                + "different rules; give each a struct of its own, or arrange the fields so that both agree", model.Location)
            : known;
    }

    private void Fill(Declarations declarations, StructModel model, SlangTypeLayout layout, LayoutRules rules)
    {
        // An element of a buffer is a stride from the next; a block of constants ends where its last field does.
        var size = rules == LayoutRules.DefaultStructuredBuffer ? layout.GetStride() : layout.GetSize();
        model.Size = Known(size, model, "its size");
        for (uint i = 0; i < layout.FieldCount; i++)
        {
            if (layout.GetFieldByIndex(i) is not { TypeLayout: { } fieldLayout } field || !HasBytes(fieldLayout)) continue;
            var slangName = field.Variable?.Name ?? "";
            model.Fields.Add(new FieldModel(
                slangName,
                _options.Name(slangName),
                Type(declarations, model, slangName, fieldLayout, field.Variable?.Type, rules),
                Known(field.GetOffset(), model, $"the offset of '{slangName}'")));
        }

        if (model.Fields.Count == 0) throw new ShaderCodeException($"'{model.SlangName}' has no field a host fills", model.Location);
        Distinct(model.Fields.Select(f => (f.Name, f.SlangName)), $"'{model.SlangName}'", model.Location);

        // The C# of one field must never reach into the next: storing one would overwrite the other.
        var fields = model.Fields.OrderBy(f => f.Offset).ToList();
        for (var i = 0; i < fields.Count; i++)
        {
            var end = i + 1 < fields.Count ? fields[i + 1].Offset : model.Size;
            if (fields[i].Offset + fields[i].Type.Size > end)
            {
                throw Problem(model, fields[i].SlangName, string.Create(CultureInfo.InvariantCulture,
                    $"takes {fields[i].Type.Size} bytes at {fields[i].Offset} in C#, past byte {end}, where {(i + 1 < fields.Count ? $"'{fields[i + 1].SlangName}' starts" : "the struct ends")} on {Name}"));
            }
        }

        model.IsOpen = false;
    }

    private Host Type(Declarations declarations, StructModel model, string field, SlangTypeLayout layout, SlangType? declared, LayoutRules rules)
    {
        // A layout's type is the specialized one, where a generic's declaration names its parameter.
        // An enum's and a handle's, though, are the integers they are stored as: those are asked of the
        // declaration.
        var type = (declared is { Kind: SlangTypeKind.SLANG_TYPE_KIND_ENUM } or { DeclaredName: Handle } ? declared : layout.Type ?? declared)
            ?? throw Problem(model, field, "has no type");

        // Before anything else is asked of the type: one sized by a specialization constant has no
        // number for a size, and asking such an array for its length ends the process (U1).
        var size = layout.GetSize();
        if (!new CategorySize(SlangParameterCategory.SLANG_PARAMETER_CATEGORY_UNIFORM, size).IsKnown)
            throw Problem(model, field, "has no fixed size: it depends on a specialization constant, or is unbounded");

        if (_options.MapType?.Invoke(new HostTypeContext(type, size, Name, (t, r) => AddStruct(declarations, t, r).Name)) is { } mapped)
        {
            return mapped.Size > 0 && (ulong)mapped.Size <= size
                ? new HostMapped(mapped.Name, mapped.Size)
                : throw Problem(model, field, string.Create(CultureInfo.InvariantCulture, $"is mapped to {mapped.Name} of {mapped.Size} bytes, and {type.FullName} is {size} on {Name}"));
        }

        switch (type.Kind)
        {
            case SlangTypeKind.SLANG_TYPE_KIND_SCALAR when Scalars.IsKnown(type.ScalarType):
                return new HostScalar(type.ScalarType);

            case SlangTypeKind.SLANG_TYPE_KIND_VECTOR when Scalars.IsKnown(type.ScalarType) && type.ElementCount is > 0 and <= 4:
                return Vector(type.ScalarType, (int)type.ElementCount);

            case SlangTypeKind.SLANG_TYPE_KIND_MATRIX when Scalars.IsKnown(type.ScalarType) && type.RowCount is > 0 and <= 4 && type.ColumnCount is > 0 and <= 4:
                return new HostMatrix(type.ScalarType, (int)type.RowCount, (int)type.ColumnCount,
                    layout.MatrixLayoutMode == SlangMatrixLayoutMode.SLANG_MATRIX_LAYOUT_ROW_MAJOR, (int)layout.GetMatrixStride());

            case SlangTypeKind.SLANG_TYPE_KIND_ENUM:
                return new HostEnum(Enum(declarations, type, type.FullName ?? ""));

            case SlangTypeKind.SLANG_TYPE_KIND_ARRAY when layout.ElementTypeLayout is { } elementLayout:
                var count = type.ElementCount;
                if (count is 0 or > int.MaxValue) throw Problem(model, field, "has no fixed length");
                var element = Type(declarations, model, field, elementLayout, declared?.ElementType, rules);
                var stride = Known(layout.GetElementStride(), model, $"the stride of '{field}'");
                return element.Size <= stride
                    ? new HostArray(element, (int)count, stride)
                    : throw Problem(model, field, string.Create(CultureInfo.InvariantCulture, $"has elements of {element.Size} bytes in C#, {stride} apart on {Name}"));

            case SlangTypeKind.SLANG_TYPE_KIND_STRUCT when type.DeclaredName != Handle:
                return new HostStruct(Struct(declarations, layout, type, rules));

            default:
                throw Problem(model, field, $"is {type.FullName}, which C# has nothing for; ShaderCodeOptions.MapType can name a type for it");
        }
    }

    private static Host Vector(SlangScalarType scalar, int count) => count == 1 ? new HostScalar(scalar) : new HostVector(scalar, count);

    // ---------------------------------------------------------------- enums and constants

    /// <summary>An enum. Reflection names its cases and not their values, so Slang is asked for those, as constants.</summary>
    private EnumModel Enum(Declarations declarations, SlangType type, string name)
    {
        if (_enums.TryGetValue(name, out var known)) return known;
        if (declarations.Find(name) is not { Declaration: var declaration, Module: var module })
            throw new ShaderCodeException($"enum '{name}' is declared in no module the session has loaded");
        var location = declarations.Location(name);
        if (type.ElementType?.ScalarType is not { } scalar || !Scalars.IsInteger(scalar))
            throw new ShaderCodeException($"enum '{name}' is of a type C# has no enum of", location);

        List<string> cases = [];
        for (uint i = 0; i < declaration.ChildrenCount; i++)
        {
            // A case is a declaration reflection has no kind for; the compiler's own are named with a '$'.
            if (declaration.GetChild(i) is { Kind: SlangDeclKind.SLANG_DECL_KIND_UNSUPPORTED_FOR_REFLECTION, Name: { Length: > 0 } child } && child[0] != '$')
                cases.Add(child);
        }

        Distinct(cases.Select(c => (_options.Name(c), c)), $"enum '{name}'", location);
        var values = Values(module, name, cases, location);
        var model = new EnumModel(name, CSharpName(name), scalar, [.. cases.Select((c, i) => (_options.Name(c), values[i]))]);
        _enums.Add(name, model);
        return model;
    }

    private List<long> Values(string module, string name, List<string> cases, SlangSourceLocation? location)
    {
        var question = $"sharpslang_codegen_{Interlocked.Increment(ref _questions).ToString(CultureInfo.InvariantCulture)}";
        var source = new StringBuilder($"import \"{module}\";\n");
        for (var i = 0; i < cases.Count; i++)
            source.Append(CultureInfo.InvariantCulture, $"public static const int64_t value{i} = int64_t({name}.{cases[i]});\n");

        var values = new List<long>();
        try
        {
            using var asked = _session.LoadModuleFromSource(question, question + ".slang", source.ToString());
            foreach (var (_, declaration) in Declarations.Of(asked))
            {
                if (declaration.CastToVariable() is { } variable && variable.TryGetDefaultValueInt(out var value)) values.Add(value);
            }
        }
        catch (SlangException e)
        {
            throw new ShaderCodeException($"the values of enum '{name}' cannot be read; it has to be public in module '{module}'. {e.Message}", location);
        }

        return values.Count == cases.Count ? values : throw new ShaderCodeException($"the values of enum '{name}' cannot be read", location);
    }

    private void AddConstant(SlangDecl declaration, SlangVariable variable, string within, string name)
    {
        var location = _session.GetDeclSourceLocation(declaration);
        var scalar = variable.Type is { Kind: SlangTypeKind.SLANG_TYPE_KIND_SCALAR } type ? type.ScalarType : SlangScalarType.SLANG_SCALAR_TYPE_NONE;
        var isConstant = variable.FindModifier(SlangModifierID.SLANG_MODIFIER_STATIC) is not null && variable.FindModifier(SlangModifierID.SLANG_MODIFIER_CONST) is not null;
        string? value = null;
        if (isConstant && Scalars.IsInteger(scalar) && variable.TryGetDefaultValueInt(out var integer)) value = Scalars.Literal(scalar, integer);
        else if (isConstant && scalar == SlangScalarType.SLANG_SCALAR_TYPE_BOOL && variable.TryGetDefaultValueInt(out var boolean)) value = boolean != 0 ? "true" : "false";
        else if (isConstant && scalar == SlangScalarType.SLANG_SCALAR_TYPE_FLOAT32 && variable.TryGetDefaultValueFloat(out var number) && float.IsFinite(number))
            value = number.ToString("R", CultureInfo.InvariantCulture) + "f";

        if (value is null)
            throw new ShaderCodeException($"'{name}' is not a static const integer, bool or float whose value Slang knows; no other constant is generated", location);
        Constants.Add(new ConstantModel(within, _options.Name(name), scalar == SlangScalarType.SLANG_SCALAR_TYPE_BOOL ? "bool" : Scalars.Keyword(scalar)!, value));
    }

    private bool IsMarked(SlangType type)
    {
        for (uint i = 0; i < type.UserAttributeCount; i++)
        {
            if (type.GetUserAttribute(i)?.Name == _options.MarkerAttribute) return true;
        }

        return false;
    }

    private bool IsMarked(SlangVariable variable)
    {
        for (uint i = 0; i < variable.UserAttributeCount; i++)
        {
            if (variable.GetUserAttribute(i)?.Name == _options.MarkerAttribute) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- names and problems

    /// <summary>The C# name of a type: its own, without the namespaces and types it is in, its arguments after it.</summary>
    private string CSharpName(string fullName)
    {
        var plain = Numeric.Replace(fullName, m =>
            _options.Name(m.Groups["scalar"].Value) + m.Groups["rows"].Value + (m.Groups["columns"].Success ? "x" + m.Groups["columns"].Value : ""));
        return string.Concat(plain.Split(['<', '>', ',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(part => _options.Name(part[(part.LastIndexOf('.') + 1)..])));
    }

    [GeneratedRegex(@"(vector|matrix)<(?<scalar>\w+),\s*(?<rows>\d+)(,\s*(?<columns>\d+))?>", RegexOptions.ExplicitCapture)]
    private static partial Regex Numeric { get; }

    private int Known(ulong bytes, StructModel model, string what) =>
        new CategorySize(SlangParameterCategory.SLANG_PARAMETER_CATEGORY_UNIFORM, bytes).IsKnown && bytes <= int.MaxValue
            ? (int)bytes
            : throw new ShaderCodeException($"{what} in '{model.SlangName}' is not known on {Name}", model.Location);

    private static ShaderCodeException Problem(StructModel model, string field, string what) =>
        new($"'{model.SlangName}.{field}' {what}", model.Location);

    private static void Distinct(IEnumerable<(string Name, string SlangName)> names, string of, SlangSourceLocation? location = null)
    {
        foreach (var same in names.GroupBy(n => n.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            throw new ShaderCodeException($"{of}: {string.Join(" and ", same.Select(s => $"'{s.SlangName}'"))} are both {same.Key} in C#", location);
    }

    /// <summary>The declarations of every module the session has loaded, by full name; its modules are held while it lives.</summary>
    private sealed class Declarations(SlangSession session) : IDisposable
    {
        private readonly List<SlangModule> _modules = [];
        private Dictionary<string, (SlangDecl Declaration, string Module)>? _types;

        public (SlangDecl Declaration, string Module)? Find(string name)
        {
            if (_types is null)
            {
                _types = new Dictionary<string, (SlangDecl, string)>(StringComparer.Ordinal);
                for (var i = 0; i < session.LoadedModuleCount; i++)
                {
                    var module = session.GetLoadedModule(i);
                    _modules.Add(module);
                    foreach (var (full, declaration) in Of(module)) _types.TryAdd(full, (declaration, module.Name));
                }
            }

            return _types.TryGetValue(name, out var found) ? found : null;
        }

        public SlangSourceLocation? Location(string name) =>
            Find(name) is { Declaration: var declaration } ? session.GetDeclSourceLocation(declaration) : null;

        /// <summary>A module's structs, enums and variables, those in namespaces and types too, in the order declared.</summary>
        public static IEnumerable<(string Name, SlangDecl Declaration)> Of(SlangModule module) =>
            module.GetModuleReflection() is { } root ? Of(root, "") : [];

        public void Dispose()
        {
            foreach (var module in _modules) module.Dispose();
        }

        private static IEnumerable<(string Name, SlangDecl Declaration)> Of(SlangDecl parent, string within)
        {
            for (uint i = 0; i < parent.ChildrenCount; i++)
            {
                if (parent.GetChild(i) is not { Name: { Length: > 0 } name } child) continue;
                if (child.Kind is SlangDeclKind.SLANG_DECL_KIND_STRUCT or SlangDeclKind.SLANG_DECL_KIND_ENUM or SlangDeclKind.SLANG_DECL_KIND_VARIABLE)
                    yield return (within + name, child);
                if (child.Kind is SlangDeclKind.SLANG_DECL_KIND_STRUCT or SlangDeclKind.SLANG_DECL_KIND_NAMESPACE)
                {
                    foreach (var inner in Of(child, within + name + ".")) yield return inner;
                }
            }
        }
    }
}
