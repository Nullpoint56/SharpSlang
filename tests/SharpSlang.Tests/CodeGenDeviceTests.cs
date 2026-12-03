// Generated structs on a GPU: C# fills them, the shader reads every value back.
//
// The generator and Slang's reflection could agree with each other and both be wrong about the
// bytes, so reflection is no oracle here. The C# below is written against the generated types as a
// host would write it, compiled with them, and its bytes are given to the shader, which copies every
// component to a buffer. A field at the wrong offset, an array element at the wrong stride, or a
// store that reaches into the next field is a wrong word.
//
// On both backends from the same bytes, which is the claim: SPIR-V compiled with -fvk-use-dx-layout
// and DXIL, one C# struct.

using System.Runtime.InteropServices;
using SharpNRI;
using SharpNRI.Native;
using SharpNRI.Testing;
using SharpSlang.Baking;
using SharpSlang.CodeGen;
using SharpSlang.Pipeline.NRI;

namespace SharpSlang.Tests;

public class CodeGenDeviceTests(ITestOutputHelper output)
{
    private static readonly string[] Vulkan = ["-target", "spirv", "-profile", "spirv_1_5", "-fvk-use-dx-layout"];
    private static readonly string[] D3D12 = ["-target", "dxil", "-profile", "sm_6_5"];
    private static readonly string[] D3D12Layout = ["-target", "hlsl", "-profile", "sm_6_5"];

    private const int Words = 96;

    // A float there is in the matrix's padding, which Slang's release makes an invalid module of (U37);
    // a float4 starts a register.
    private static readonly bool PacksAfterMatrix = PayloadSkips.Patched("U37") is null;

    private static string Shader => PacksAfterMatrix ? Source.Replace("float4 afterNormal", "float afterNormal", StringComparison.Ordinal).Replace("afterNormal.x", "afterNormal", StringComparison.Ordinal) : Source;

    private static string Host => PacksAfterMatrix ? HostSource.Replace("new Vector4(20, 0, 0, 0)", "20", StringComparison.Ordinal) : HostSource;

    private const string Source = """
        module generated;

        public enum Kind : uint { point = 7, spot_light = 4294967295 }
        public struct Inner { public float2 uv; public float w; };
        public struct Generic<T> { public T value; public uint count; };

        public struct Light
        {
            public float3 position;
            public float radius;
            public uint3 cell;
            public Kind kind;
            public bool on;
            public bool2 flags;
            public Inner inner;
            public float after;
            public Generic<float3> generic;
            public float weights[3];
            public float3x3 basis;
            public float last;
        };

        public struct Material
        {
            public row_major float4x4 world;
            public row_major float3x3 normal;
            public float4 afterNormal;
            public column_major float3x4 bones;
            public float afterBones;
            public float rough[3];
            public float afterRough;
            public Inner inner;
            public float afterInner;
            public float grid[2][2];
            public float afterGrid;
            public Inner inners[2];
            public float afterInners;
            public int2 cell;
            public float3 tint;
            public bool on;
        };

        public struct Push { public uint index; public float2 offset; public uint3 tail; };

        ConstantBuffer<Material> gMaterial;
        StructuredBuffer<Light> gLights;
        RWStructuredBuffer<uint> gOut;
        [[vk::push_constant]] ConstantBuffer<Push> gPush;

        [shader("compute")]
        [numthreads(1, 1, 1)]
        void main()
        {
            uint n = 0;
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) gOut[n++] = asuint(gMaterial.world[r][c]);
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) gOut[n++] = asuint(gMaterial.normal[r][c]);
            gOut[n++] = asuint(gMaterial.afterNormal.x);
            for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) gOut[n++] = asuint(gMaterial.bones[r][c]);
            gOut[n++] = asuint(gMaterial.afterBones);
            for (int i = 0; i < 3; i++) gOut[n++] = asuint(gMaterial.rough[i]);
            gOut[n++] = asuint(gMaterial.afterRough);
            gOut[n++] = asuint(gMaterial.inner.uv.x); gOut[n++] = asuint(gMaterial.inner.uv.y); gOut[n++] = asuint(gMaterial.inner.w);
            gOut[n++] = asuint(gMaterial.afterInner);
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) gOut[n++] = asuint(gMaterial.grid[i][j]);
            gOut[n++] = asuint(gMaterial.afterGrid);
            for (int i = 0; i < 2; i++) { gOut[n++] = asuint(gMaterial.inners[i].uv.x); gOut[n++] = asuint(gMaterial.inners[i].uv.y); gOut[n++] = asuint(gMaterial.inners[i].w); }
            gOut[n++] = asuint(gMaterial.afterInners);
            gOut[n++] = uint(gMaterial.cell.x); gOut[n++] = uint(gMaterial.cell.y);
            gOut[n++] = asuint(gMaterial.tint.z);
            gOut[n++] = gMaterial.on ? 1 : 0;

            Light light = gLights[gPush.index];
            gOut[n++] = asuint(light.position.x); gOut[n++] = asuint(light.position.z); gOut[n++] = asuint(light.radius);
            gOut[n++] = light.cell.x; gOut[n++] = light.cell.z;
            gOut[n++] = uint(light.kind);
            gOut[n++] = light.on ? 1 : 0; gOut[n++] = light.flags.x ? 1 : 0; gOut[n++] = light.flags.y ? 1 : 0;
            gOut[n++] = asuint(light.inner.w); gOut[n++] = asuint(light.after);
            gOut[n++] = asuint(light.generic.value.z); gOut[n++] = light.generic.count;
            for (int i = 0; i < 3; i++) gOut[n++] = asuint(light.weights[i]);
            for (int i = 0; i < 3; i++) gOut[n++] = asuint(light.basis[i][i]);
            gOut[n++] = asuint(light.basis[0][2]);
            gOut[n++] = asuint(light.last);
            gOut[n++] = gPush.index; gOut[n++] = asuint(gPush.offset.y); gOut[n++] = gPush.tail.z;
        }
        """;

    // As a host writes it. Every field that has a neighbour after it is stored after that neighbour,
    // so a store that reaches too far shows.
    private const string HostSource = """
        using System.Numerics;
        using System.Runtime.InteropServices;
        using Generated;

        public static class Host
        {
            public static byte[] Material()
            {
                var m = new Material { On = true, Tint = new Vector3(81, 82, 83), Cell = new Int2(-4, 5), AfterInners = 70, AfterGrid = 60, AfterInner = 50, AfterRough = 40, AfterBones = 30, AfterNormal = new Vector4(20, 0, 0, 0) };
                m.World = new Matrix4x4(101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116);
                m.Normal = new() { Row0 = new(1, 2, 3), Row1 = new(4, 5, 6), Row2 = new(7, 8, 9) };
                m.Bones = new() { Column0 = new(11, 15, 19), Column1 = new(12, 16, 20), Column2 = new(13, 17, 21), Column3 = new(14, 18, 22) };
                m.Rough[0] = 31; m.Rough[1] = 32; m.Rough[2] = 33;
                m.Inner = new Inner { Uv = new(41, 42), W = 43 };
                for (var i = 0; i < 2; i++)
                {
                    var row = m.Grid[i];
                    row[0] = 51 + (2 * i); row[1] = 52 + (2 * i);
                    m.Grid[i] = row;
                    m.Inners[i] = new Inner { Uv = new(61 + (3 * i), 62 + (3 * i)), W = 63 + (3 * i) };
                }
                return MemoryMarshal.AsBytes(new System.ReadOnlySpan<Material>(in m)).ToArray();
            }

            public static byte[] Lights()
            {
                var light = new Light { Last = 220, After = 213, Radius = 203, Kind = Kind.SpotLight, On = true };
                light.Position = new(201, -1, 202);
                light.Cell = new(204, 0, 205);
                light.Flags = new(false, true);
                light.Inner = new Inner { W = 212 };
                light.Generic = new GenericFloat3 { Value = new(0, 0, 214), Count = 215 };
                light.Weights[0] = 216; light.Weights[1] = 217; light.Weights[2] = 218;
                light.Basis = new() { Row0 = new(231, 0, 234), Row1 = new(0, 232, 0), Row2 = new(0, 0, 233) };
                // The second of two: an element's size is its stride.
                return MemoryMarshal.AsBytes<Light>(new[] { new Light { Radius = -1 }, light }).ToArray();
            }

            public static byte[] Push()
            {
                var push = new Push { Tail = new(0, 0, 303), Offset = new(0, 302), Index = 1 };
                return MemoryMarshal.AsBytes(new System.ReadOnlySpan<Push>(in push)).ToArray();
            }
        }
        """;

    private static uint F(float value) => BitConverter.SingleToUInt32Bits(value);

    private static uint[] Expected() =>
    [
        .. Enumerable.Range(101, 16).Select(i => F(i)),
        .. Enumerable.Range(1, 9).Select(i => F(i)),
        F(20),
        .. Enumerable.Range(11, 12).Select(i => F(i)),
        F(30),
        F(31), F(32), F(33), F(40),
        F(41), F(42), F(43), F(50),
        F(51), F(52), F(53), F(54), F(60),
        F(61), F(62), F(63), F(64), F(65), F(66), F(70),
        unchecked((uint)-4), 5, F(83), 1,
        F(201), F(202), F(203), 204, 205, 4294967295, 1, 0, 1, F(212), F(213), F(214), 215, F(216), F(217), F(218),
        F(231), F(232), F(233), F(234), F(220),
        1, F(302), 303,
    ];

    [NriVulkanFact]
    public void Every_value_the_host_wrote_is_the_one_the_shader_reads_on_vulkan() => Run(GraphicsAPI.VK, Vulkan);

    [NriD3D12Fact]
    public void Every_value_the_host_wrote_is_the_one_the_shader_reads_on_d3d12() => Run(GraphicsAPI.D3D12, D3D12);

    private void Run(GraphicsAPI api, string[] target)
    {
        using var host = new GeneratedAssembly(Generate().Source, Host);
        var expected = Expected();

        using var global = SlangGlobalSession.Create();
        using var session = global.CreateSessionFromCommandLine(target);
        using var module = session.LoadModuleFromSource("generated", "generated.slang", Shader);
        using var entry = module.FindEntryPoint("main");
        using var program = session.Link(module, entry);
        var package = ShaderPackageBaker.Bake(program, Shader, 0);
        var projection = package.Layout.ToNri(new NriProjectionOptions { RootConstantParameters = ["gPush"] });

        using var fixture = NriTestDevice.Create(api);
        var produced = Dispatch(fixture.Device, projection, package.EntryPoints[0].ToNriShaderDesc(),
            host.Bytes("Host", "Material"), host.Bytes("Host", "Lights"), host.Bytes("Host", "Push"), (uint)(int)host.Constant("Generated.Light", "SizeInBytes"));

        foreach (var m in fixture.Messages) output.WriteLine(m.ToString());
        Assert.Equal(expected, produced[..expected.Length]);
        Assert.All(produced[expected.Length..], w => Assert.Equal(0u, w));
        Assert.Empty(fixture.Errors);
    }

    private static ShaderCode Generate()
    {
        using var global = SlangGlobalSession.Create();
        var generator = new ShaderCodeGenerator(new ShaderCodeOptions { Namespace = "Generated", IsPublic = true });
        foreach (var (name, arguments) in new[] { ("vulkan", Vulkan), ("d3d12", D3D12Layout) })
        {
            using var session = global.CreateSessionFromCommandLine(arguments);
            using var module = session.LoadModuleFromSource("generated", "generated.slang", Shader);
            using var entry = module.FindEntryPoint("main");
            using var program = session.Link(module, entry);
            generator.AddTarget(name, session, 0).AddProgram("Compute", program);
        }

        return generator.Generate();
    }

    private static uint[] Dispatch(
        NriDevice device, NriPipelineProjection projection, NriShaderDesc shader, byte[] constants, byte[] elements, byte[] push, uint stride)
    {
        using var layout = device.CreatePipelineLayout(projection.Layout);
        using var pipeline = device.CreateComputePipeline(new NriComputePipelineDesc { PipelineLayout = layout, Shader = shader });
        using var pool = device.CreateDescriptorPool(new DescriptorPoolDesc
        {
            descriptorSetMaxNum = 4, constantBufferMaxNum = 4, structuredBufferMaxNum = 4, storageStructuredBufferMaxNum = 4,
        });
        var queue = device.GetQueue(QueueType.GRAPHICS);

        // A constant buffer view is a multiple of 256 bytes on D3D12.
        using var constant = Buffer(256 * ((constants.Length + 255) / 256), 0, BufferUsageBits.CONSTANT, constants, AccessBits.CONSTANT_BUFFER);
        using var structured = Buffer(elements.Length, stride, BufferUsageBits.SHADER_RESOURCE, elements, AccessBits.SHADER_RESOURCE);
        using var result = Buffer(Words * sizeof(uint), sizeof(uint), BufferUsageBits.SHADER_RESOURCE_STORAGE, [], AccessBits.SHADER_RESOURCE_STORAGE);
        using var constantView = constant.CreateView(BufferView.CONSTANT_BUFFER);
        using var structuredView = structured.CreateView(BufferView.STRUCTURED_BUFFER, structureStride: stride);
        using var resultView = result.CreateView(BufferView.STORAGE_STRUCTURED_BUFFER, structureStride: sizeof(uint));
        using var readback = device.CreateCommittedBuffer(MemoryLocation.HOST_READBACK, new BufferDesc { size = Words * sizeof(uint) });

        var sets = projection.DescriptorSets.ToDictionary(s => s.SetIndex, s => pool.AllocateDescriptorSet(layout, s.SetIndex));
        foreach (var (name, view) in new[] { ("gMaterial", constantView), ("gLights", structuredView), ("gOut", resultView) })
        {
            var (set, range) = projection.Range(name) ?? throw new InvalidOperationException($"no range named {name}");
            sets[set.SetIndex].Update(range.RangeIndex, 0, view);
        }

        var block = Assert.Single(projection.RootConstants);
        Assert.Equal((uint)push.Length, block.Desc.size);

        using var allocator = queue.CreateCommandAllocator();
        using var cmd = allocator.CreateCommandBuffer();
        using var fence = device.CreateFence();
        cmd.Begin(pool);
        cmd.SetPipelineLayout(BindPoint.COMPUTE, layout);
        cmd.SetPipeline(pipeline);
        foreach (var (index, set) in sets) cmd.SetDescriptorSet(index, set, BindPoint.COMPUTE);
        cmd.SetRootConstants(block.Index, in MemoryMarshal.AsRef<PushBytes>(push), 0, BindPoint.COMPUTE);
        cmd.Dispatch(1);
        cmd.Barrier(new NriBufferBarrier(result,
            new AccessStage { access = AccessBits.SHADER_RESOURCE_STORAGE, stages = StageBits.COMPUTE_SHADER },
            new AccessStage { access = AccessBits.COPY_SOURCE, stages = StageBits.COPY }));
        cmd.CopyBuffer(readback, 0, result, 0, Words * sizeof(uint));
        cmd.End();
        queue.Submit(cmd, fence, 1);
        GpuWait.For(fence, 1, "the dispatch");
        var words = MemoryMarshal.Cast<byte, uint>(readback.Map()).ToArray();
        readback.Unmap();
        return words;

        NriBuffer Buffer(int size, uint structure, BufferUsageBits usage, byte[] data, AccessBits after)
        {
            var buffer = device.CreateCommittedBuffer(MemoryLocation.DEVICE, new BufferDesc { size = (ulong)size, structureStride = structure, usage = usage });
            var initial = new byte[size];
            data.CopyTo(initial, 0);
            queue.UploadData([], [new NriBufferUpload(buffer, initial, new AccessStage { access = after, stages = StageBits.COMPUTE_SHADER })]);
            return buffer;
        }
    }

    /// <summary>The push block's bytes, whatever they are: SetRootConstants takes its size from the type.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 28)]
    private readonly struct PushBytes
    {
        private readonly uint _first;
    }
}
