// What the generator writes and what it refuses, without a device.
//
// The C# is compiled and loaded, and .NET is asked what it is: sizes, offsets and constants are the
// runtime's answers, held to numbers worked out from HLSL's packing rules and the shader's own text,
// not to what the generator said. CodeGenDeviceTests is the half that runs.

using System.Reflection;
using System.Runtime.InteropServices;
using SharpSlang.CodeGen;

namespace SharpSlang.Tests;

public class CodeGenTests
{
    private static readonly string[] VulkanAsD3D12 = ["-target", "spirv", "-profile", "spirv_1_5", "-fvk-use-dx-layout"];
    private static readonly string[] Vulkan = ["-target", "spirv", "-profile", "spirv_1_5"];
    private static readonly string[] D3D12 = ["-target", "hlsl", "-profile", "sm_6_6"];

    private const string Attributes = """
        [__AttributeUsage(_AttributeTargets.Struct)]
        [__AttributeUsage(_AttributeTargets.Var)]
        public struct SharedAttribute {};

        """;

    private static readonly int[] Outside = [-1, 3, int.MinValue];
    private static readonly string[] ElementFields = ["Position", "Kind", "On", "Tint", "Id", "Inner", "List", "Basis", "Small", "Wide"];
    private static readonly string[] ConstantFields = ["Inner", "Next", "List", "After"];
    private static readonly string[] Axes = ["X", "Y", "Z"];

    private static ShaderCodeOptions Options => new() { Namespace = "Generated", IsPublic = true };

    private delegate void Add(ShaderCodeTarget target, SlangSession session, SlangModule module);

    /// <summary>The same source for every target given, read by <paramref name="add"/>.</summary>
    private static ShaderCode Generate(string source, Add add, ShaderCodeOptions? options = null, params string[][] targets)
    {
        using var global = SlangGlobalSession.Create();
        var generator = new ShaderCodeGenerator(options ?? Options);
        foreach (var target in targets.Length == 0 ? [VulkanAsD3D12, D3D12] : targets)
        {
            using var session = global.CreateSessionFromCommandLine(target);
            using var module = session.LoadModuleFromSource("shared", "shared.slang", "module shared;\n" + Attributes + source);
            add(generator.AddTarget(target[1], session, 0), session, module);
        }

        return generator.Generate();
    }

    private static ShaderCode Marked(string source, ShaderCodeOptions? options = null, params string[][] targets) =>
        Generate(source, (t, _, m) => t.AddModule(m), options, targets);

    private static ShaderCode Program(string source, params string[][] targets) => Generate(source, (t, s, m) =>
    {
        using var entry = m.FindEntryPoint("main");
        using var program = s.Link(m, entry);
        t.AddProgram("Program", program);
    }, null, targets);

    private static ShaderCodeException Refused(Func<ShaderCode> generate, params string[] says)
    {
        var e = Assert.Throws<ShaderCodeException>(generate);
        Assert.All(says, s => Assert.Contains(s, e.Message, StringComparison.Ordinal));
        return e;
    }

    private static int Offset(Type type, string field) => (int)type.GetField(field)!.GetCustomAttribute<FieldOffsetAttribute>()!.Value;

    // ---------------------------------------------------------------- structs

    [NativeFact]
    public void A_structured_buffers_struct_has_HLSLs_tight_packing()
    {
        var code = Marked("""
            public enum Kind : uint8_t { A = 1 }
            public struct Inner { public float2 uv; public float w; };
            [Shared] public struct Element
            {
                public float3 position; public Kind kind; public bool on; public half3 tint; public uint64_t id;
                public Inner inner; public float3 list[2]; public float3x3 basis; public int16_t small; public double wide;
            };
            """);
        using var assembly = new GeneratedAssembly(code.Source);
        var element = assembly.Type("Generated.Element");

        // Each field at the next multiple of its own scalar, by hand: 12, 1+3, 4, 6+6, 8, 12, 24, 36, 2+6, 8.
        Assert.Equal(
            [0, 12, 16, 20, 32, 40, 52, 76, 112, 120],
            ElementFields.Select(f => Offset(element, f)));
        Assert.Equal(128, Marshal.SizeOf(Activator.CreateInstance(element)!));
        Assert.Equal(128, assembly.Constant("Generated.Element", "SizeInBytes"));
        Assert.Equal(typeof(System.Numerics.Vector3), element.GetField("Position")!.FieldType);
        Assert.Equal(typeof(ulong), element.GetField("Id")!.FieldType);
        Assert.True(element.GetField("Kind")!.FieldType.IsEnum);
    }

    [NativeFact]
    public void A_constant_buffers_struct_ends_where_its_last_field_does()
    {
        // D3D packs the next field into a nested struct's last register: the nested struct is 12
        // bytes, and one of 16 would overwrite it.
        var code = Program("""
            public struct Inner { public float2 uv; public float w; };
            public struct Constants { public Inner inner; public float next; public float list[2]; public float after; };
            ConstantBuffer<Constants> constants; RWStructuredBuffer<float> result;
            [shader("compute")] [numthreads(1, 1, 1)] void main() { result[0] = constants.next + constants.list[1] + constants.after; }
            """);
        using var assembly = new GeneratedAssembly(code.Source);
        var constants = assembly.Type("Generated.Constants");

        Assert.Equal([0, 12, 16, 36], ConstantFields.Select(f => Offset(constants, f)));
        Assert.Equal(12, Marshal.SizeOf(Activator.CreateInstance(assembly.Type("Generated.Inner"))!));
        Assert.Equal(20, Marshal.SizeOf(Activator.CreateInstance(constants.GetField("List")!.FieldType)!));
        Assert.Equal(40, Marshal.SizeOf(Activator.CreateInstance(constants)!));
    }

    [NativeFact]
    public void A_padded_array_is_indexed_and_bounded()
    {
        var code = Program("""
            public struct Constants { public float list[3]; public float after; };
            ConstantBuffer<Constants> constants; RWStructuredBuffer<float> result;
            [shader("compute")] [numthreads(1, 1, 1)] void main() { result[0] = constants.list[1] + constants.after; }
            """);
        using var assembly = new GeneratedAssembly(code.Source);
        var type = assembly.Type("Generated.Constants").GetField("List")!.FieldType;
        var item = type.GetProperty("Item")!;
        var list = Activator.CreateInstance(type)!;
        item.SetValue(list, 7f, [2]);
        Assert.Equal(7f, item.GetValue(list, [2]));
        Assert.Equal(0f, item.GetValue(list, [1]));
        foreach (var outside in Outside)
        {
            var e = Assert.Throws<TargetInvocationException>(() => item.GetValue(list, [outside]));
            Assert.IsType<ArgumentOutOfRangeException>(e.InnerException);
        }
    }

    [NativeFact]
    public void Every_buffer_of_a_program_is_found()
    {
        var code = Program("""
            public struct A { public float a; }; public struct B { public float b; }; public struct C { public float c; };
            public struct D { public float d; }; public struct E { public float e; }; public struct Loose { public float l; };
            public struct Block { public float x; public StructuredBuffer<D> inner; public Texture2D texture; };
            ConstantBuffer<A> a; StructuredBuffer<B> b; RWStructuredBuffer<C> c[2]; ParameterBlock<Block> block;
            [[vk::push_constant]] ConstantBuffer<E> e;
            uniform Loose loose;
            [shader("compute")] [numthreads(1, 1, 1)]
            void main() { c[0][0].c = a.a + b[0].b + block.x + block.inner[0].d + e.e + loose.l + block.texture.Load(int3(0)).x; }
            """, VulkanAsD3D12);
        Assert.Equal(["A", "B", "Block", "C", "D", "E", "Loose"], code.Structs.Select(s => s.SlangName).Order(StringComparer.Ordinal));
        using var assembly = new GeneratedAssembly(code.Source);
        Assert.Equal(["X"], assembly.Type("Generated.Block").GetFields(BindingFlags.Instance | BindingFlags.Public).Select(f => f.Name));
    }

    [NativeFact]
    public void Generics_and_namespaces_are_named_without_their_punctuation()
    {
        var code = Marked("""
            public struct Pair<T, U> { public T first; public U second; };
            public namespace inside
            {
                public struct Named { public float x; };
            }
            [Shared] public struct Uses { public Pair<float3, uint> a; public Pair<float2x2, int> b; public inside::Named named; };
            """);
        Assert.Equal(["Named", "PairFloat2x2Int", "PairFloat3Uint", "Uses"], code.Structs.Select(s => s.Name).Order(StringComparer.Ordinal));
        new GeneratedAssembly(code.Source).Dispose();
    }

    // ---------------------------------------------------------------- enums and constants

    [NativeFact]
    public void Enums_and_constants_have_the_shaders_values()
    {
        var code = Marked("""
            public enum Small : uint8_t { first = 200, second_one }
            public enum Big : uint64_t { top = 0xFFFFFFFFFFFFFFFFull }
            public enum Signed { low = -2147483648, next }
            [Shared] public struct Uses { public Small small; public Big big; public Signed signed_; };
            [Shared] public static const uint max = 0xFFFFFFFFu;
            [Shared] public static const int negative = -5;
            [Shared] public static const uint64_t wide = 0xFFFFFFFFFFFFFFFFull;
            [Shared] public static const float ratio = 0.1;
            [Shared] public static const bool on = true;
            public static const int unmarked = 1;
            """);
        using var assembly = new GeneratedAssembly(code.Source);
        Assert.Equal(uint.MaxValue, assembly.Constant("Generated.SharedConstants", "Max"));
        Assert.Equal(-5, assembly.Constant("Generated.SharedConstants", "Negative"));
        Assert.Equal(ulong.MaxValue, assembly.Constant("Generated.SharedConstants", "Wide"));
        Assert.Equal(0.1f, assembly.Constant("Generated.SharedConstants", "Ratio"));
        Assert.Equal(true, assembly.Constant("Generated.SharedConstants", "On"));
        Assert.Null(assembly.Type("Generated.SharedConstants").GetField("Unmarked"));

        Assert.Equal(typeof(byte), Enum.GetUnderlyingType(assembly.Type("Generated.Small")));
        Assert.Equal((byte)201, assembly.Constant("Generated.Small", "SecondOne"));
        Assert.Equal(ulong.MaxValue, assembly.Constant("Generated.Big", "Top"));
        Assert.Equal(int.MinValue, assembly.Constant("Generated.Signed", "Low"));
        Assert.Equal(int.MinValue + 1, assembly.Constant("Generated.Signed", "Next"));
    }

    [NativeFact]
    public void Another_attribute_can_be_the_marker()
    {
        const string Source = "[__AttributeUsage(_AttributeTargets.Struct)] public struct HostAttribute {};\n[Host] public struct Mine { public float x; };\n[Shared] public struct Other { public float x; };";
        Assert.Equal("Mine", Assert.Single(Marked(Source, Options with { MarkerAttribute = "Host" }).Structs).Name);
    }

    [NativeFact]
    public void A_type_is_added_by_name_unmarked()
    {
        var code = Generate("""
            public namespace inside
            {
                public enum Mode { a = 3 }
            }
            public struct Plain { public float x; };
            """, (t, _, m) => { t.AddType(m, "Plain"); t.AddType(m, "inside.Mode"); });
        using var assembly = new GeneratedAssembly(code.Source);
        Assert.Equal(3, assembly.Constant("Generated.Mode", "A"));
        Assert.NotNull(assembly.Type("Generated.Plain"));

        Refused(() => Generate("public struct Plain { public float x; };", (t, _, m) => t.AddType(m, "Other")), "declares no struct or enum 'Other'");
    }

    [NativeFact]
    public void An_enum_of_an_imported_module_is_asked_of_that_module()
    {
        using var global = SlangGlobalSession.Create();
        using var session = global.CreateSessionFromCommandLine(D3D12);
        using var kinds = session.LoadModuleFromSource("lib/kinds", "lib/kinds.slang", "public enum Kind { a = 9 }");
        using var module = session.LoadModuleFromSource("uses", "uses.slang", Attributes + "import \"lib/kinds\";\n[Shared] public struct Uses { public Kind kind; };");
        var generator = new ShaderCodeGenerator(Options);
        generator.AddTarget("d3d12", session, 0).AddModule(module);
        using var assembly = new GeneratedAssembly(generator.Generate().Source);
        Assert.Equal(9, assembly.Constant("Generated.Kind", "A"));
    }

    // ---------------------------------------------------------------- programs

    [NativeFact]
    public void A_programs_names_thread_groups_and_vertex_inputs_are_generated()
    {
        var code = Program("""
            Texture2D gAlbedo; RWStructuredBuffer<float> Program;
            [shader("compute")] [numthreads(8, 4, 2)] void main() { Program[0] = gAlbedo.Load(int3(0)).x; }
            """);
        using var compute = new GeneratedAssembly(code.Source);
        Assert.Equal("gAlbedo", compute.Constant("Generated.Program+Parameters", "GAlbedo"));
        Assert.Equal("Program", compute.Constant("Generated.Program+Parameters", "Program"));
        Assert.Equal([8, 4, 2], Axes.Select(n => (int)compute.Constant("Generated.Program+MainThreadGroup", n)));

        code = Program("""
            struct Input { float3 position : POSITION; uint4 bones : BONES; float2 uv : TEXCOORD0; };
            [shader("vertex")] float4 main(Input input, uint id : SV_VertexID) : SV_Position { return float4(input.position + input.uv.x + input.bones.x + id, 1); }
            """);
        using var vertex = new GeneratedAssembly(code.Source);
        var type = vertex.Type("Generated.Program+Vertex");
        Assert.Equal([("Position", 0), ("Bones", 12), ("Uv", 28)], type.GetFields(BindingFlags.Instance | BindingFlags.Public).Select(f => (f.Name, Offset(type, f.Name))));
        Assert.Equal(36, Marshal.SizeOf(Activator.CreateInstance(type)!));
    }

    // ---------------------------------------------------------------- options

    [NativeFact]
    public void A_mapped_type_takes_the_place_of_the_generators()
    {
        const string Source = """
            public struct Inner { public float x; };
            [Shared] public struct Uses { public float3 position; public float3 list[2]; public DescriptorHandle<StructuredBuffer<Inner>> inner; };
            """;
        var asked = new List<string>();
        var code = Marked(Source, Options with
        {
            MapType = context =>
            {
                asked.Add(context.Target);
                if (context.Type.FullName == "vector<float,3>") return new HostType("global::Mine.Float3", 12);
                return context.Type.DeclaredName == "DescriptorHandle" && context.Type.GenericContainer is { } generic
                    ? new HostType($"global::Mine.Handle<{context.Struct(generic.GetConcreteType(generic.GetTypeParameter(0)!)!.ElementType!)}>", (int)context.Size)
                    : null;
            },
        });
        using var assembly = new GeneratedAssembly(code.Source, "namespace Mine { public struct Float3 { public float X, Y, Z; } public struct Handle<T> { public ulong Value; } }");
        var uses = assembly.Type("Generated.Uses");
        Assert.Equal("Mine.Float3", uses.GetField("Position")!.FieldType.FullName);
        Assert.Equal(assembly.Type("Generated.Inner"), uses.GetField("Inner")!.FieldType.GetGenericArguments()[0]);
        Assert.Contains("spirv", asked);
        Assert.Contains("hlsl", asked);

        Refused(() => Marked(Source, Options with { MapType = c => c.Type.FullName == "vector<float,3>" ? new HostType("Big", 16) : null }),
            "'Uses.position'", "is mapped to Big of 16 bytes", "is 12");
    }

    [NativeFact]
    public void Names_access_and_namespace_are_the_options()
    {
        var code = Marked("[Shared] public struct Uses { public float base_color; };", new ShaderCodeOptions { Namespace = "A.B", Name = n => "x_" + n });
        using var assembly = new GeneratedAssembly(code.Source);
        var type = assembly.Type("A.B.x_Uses");
        Assert.False(type.IsPublic);
        Assert.NotNull(type.GetField("x_base_color"));
    }

    [Theory]
    [InlineData("base_color", "BaseColor")]
    [InlineData("gMaterial", "GMaterial")]
    [InlineData("_x", "X")]
    [InlineData("2d", "_2d")]
    [InlineData("a.b[0]", "AB0")]
    [InlineData("_", "_")]
    public void Upper_camel_case(string slang, string csharp) => Assert.Equal(csharp, ShaderCodeOptions.Pascal(slang));

    [NativeFact]
    public void The_same_shaders_give_the_same_text_and_another_layout_another_hash()
    {
        const string Source = "[Shared] public struct Uses { public float3 a; public float b; };";
        var first = Marked(Source);
        Assert.Equal(first.Source, Marked(Source).Source);
        Assert.DoesNotContain('\r', first.Source);
        Assert.NotEqual(first.Structs[0].LayoutHash, Marked("[Shared] public struct Uses { public float b; public float3 a; };").Structs[0].LayoutHash);
        Assert.NotEqual(first.Structs[0].LayoutHash, Marked("[Shared] public struct Uses { public float3 a; public uint b; };").Structs[0].LayoutHash);
        using var assembly = new GeneratedAssembly(first.Source);
        Assert.Equal(first.Structs[0].LayoutHash, assembly.Constant("Generated.Uses", "LayoutHash"));
    }

    // ---------------------------------------------------------------- refusals

    [NativeFact]
    public void Targets_that_lay_a_struct_out_differently_are_refused_by_field()
    {
        var e = Refused(() => Marked("\n[Shared] public struct Light { public float3 a; public float2 b; };", null, Vulkan, D3D12),
            "'Light' is not laid out alike on every target", "'b' is at byte 16 on spirv and at byte 12 on hlsl", "-fvk-use-dx-layout");
        Assert.Equal("shared.slang", e.Location!.Value.FilePath);
        Assert.True(e.Location.Value.Line > 0);

        // Nested: the field in the nested struct is the one named.
        Refused(() => Marked("public struct Inner { public float3 a; public float2 b; }; [Shared] public struct Outer { public Inner inner; };", null, Vulkan, D3D12),
            "'b' is at byte 16 on spirv and at byte 12 on hlsl");
    }

    [NativeFact]
    public void A_struct_read_by_two_rules_that_differ_is_refused()
    {
        const string Read = "StructuredBuffer<S> b; ConstantBuffer<S> c; RWStructuredBuffer<float> o; [shader(\"compute\")] [numthreads(1, 1, 1)] void main() { o[0] = b[0].list[1] + c.list[1]; }";
        Refused(() => Program("public struct S { public float list[2]; };" + Read), "'S' is laid out in two ways on spirv", "list");

        // And one both lay out alike is one struct.
        Assert.Single(Program("public struct S { public float4 list[2]; };" + Read.Replace("list[1]", "list[1].x", StringComparison.Ordinal)).Structs);
    }

    [NativeTheory]
    [InlineData("[Shared] public struct S { public DescriptorHandle<Texture2D> t; };", "'S.t' is DescriptorHandle<", "MapType")]
    [InlineData("[Shared] public struct S { public float* p; };", "'S.p' is Ptr<", "MapType")]
    [InlineData("[Shared] public struct S { public float a_b; public float aB; };", "'a_b' and 'aB' are both AB in C#", "'S'")]
    [InlineData("[Shared] public struct S { public Texture2D t; };", "'S' has no field a host fills", "")]
    [InlineData("public namespace x\n{\n[Shared] public struct S { public float a; };\n}\npublic namespace y\n{\n[Shared] public struct S { public float a; };\n}", "are both S in C#", "struct x.S")]
    [InlineData("[Shared] public struct UInt2 { public uint2 a; };", "has the name of a type the generated C# needs, UInt2", "struct UInt2")]
    public void What_has_no_CSharp_is_refused_by_name(string source, string says, string also) =>
        Refused(() => Marked(source), says, also);

    [NativeFact]
    public void An_array_sized_by_a_specialization_constant_is_refused_and_not_asked_for_its_length()
    {
        // Asking ends the process (U1): what is tested is that this test finishes.
        Refused(() => Program("""
            [SpecializationConstant] const int count = 4;
            public struct S { public float list[count]; };
            ConstantBuffer<S> c; RWStructuredBuffer<float> o;
            [shader("compute")] [numthreads(1, 1, 1)] void main() { o[0] = c.list[0]; }
            """, VulkanAsD3D12), "in 'S' is not known");
    }

    [NativeTheory]
    [InlineData("[Shared] public static const float2 v = float2(1, 2);")]
    [InlineData("[Shared] public static const double d = 1.0;")]
    [InlineData("[Shared] public static int mutable = 1;")]
    public void A_constant_without_a_value_is_refused(string source) =>
        Refused(() => Marked(source), "is not a static const integer, bool or float");

    [NativeFact]
    public void A_generator_is_asked_for_something()
    {
        Assert.Throws<InvalidOperationException>(() => new ShaderCodeGenerator(Options).Generate());
        Assert.Throws<ArgumentException>(() => new ShaderCodeGenerator(new ShaderCodeOptions { Namespace = "" }));
    }

    // ---------------------------------------------------------------- layouts

    [DxcFact]
    public void An_HLSL_targets_layouts_are_DXILs()
    {
        // What lets a build read D3D12's layouts without dxc: the same C# from either.
        const string Source = """
            public struct Inner { public float2 uv; public float w; };
            public enum Kind : uint { a }
            public struct Element { public Inner i; public float n; public float l[3]; public float after; public float3x3 m; public float4x3 n4; public Inner k[2]; public half3 h; public bool2 b; public Kind kind; public double d; };
            public struct Constants { public float4x4 w; public row_major float3x3 m; public float n; public float l[3]; public float after; public float4x3 n4; public uint2 k[2]; public bool2 b; public Kind kind; public int3 last; };
            StructuredBuffer<Element> e; ConstantBuffer<Constants> c; RWStructuredBuffer<float> o;
            [shader("compute")] [numthreads(1, 1, 1)] void main() { o[0] = e[0].n + c.n; }
            """;
        var hlsl = Program(Source, D3D12);
        Assert.Equal(["Constants", "Element", "Inner"], hlsl.Structs.Select(s => s.Name));
        Assert.Equal(hlsl.Source, Program(Source, ["-target", "dxil", "-profile", "sm_6_6"]).Source);
    }
}
