// A matrix's stride where its last row or column is not padded.
//
// Slang reports a matrix's total size and no stride, so the walker derives it. Vulkan's std140 pads
// every row, and the total divided by the rows is the stride; D3D's constant buffers leave the last
// one unpadded (a float3x3 is 44 bytes: 16 + 16 + 12), and the same division is not.

using SharpSlang.Native;
using SharpSlang.Reflection;

namespace SharpSlang.Tests;

public class MatrixStrideTests
{
    private const string Source = """
        struct Matrices
        {
            row_major float3x3 rows33;
            row_major float4x3 rows43;
            row_major float3x4 rows34;
            row_major float2x2 rows22;
            column_major float3x4 columns34;
            column_major float4x3 columns43;
            row_major float4x4 rows44;
            row_major float1x3 rows13;
            row_major double2x3 doubles23;
        };
        ConstantBuffer<Matrices> constants;
        StructuredBuffer<Matrices> elements;
        RWStructuredBuffer<float> result;

        [shader("compute")]
        [numthreads(1, 1, 1)]
        void main()
        {
            result[0] = constants.rows33[0][0] + elements[0].rows33[0][0];
        }
        """;

    // HLSL's packing rules, not Slang's word: in a constant buffer every row (or column) starts a
    // 16-byte register, two for three doubles; in a structured buffer they are tight.
    [NativeTheory]
    [InlineData("rows33", 16, 12)]
    [InlineData("rows43", 16, 12)]
    [InlineData("rows34", 16, 16)]
    [InlineData("rows22", 16, 8)]
    [InlineData("columns34", 16, 12)]
    [InlineData("columns43", 16, 16)]
    [InlineData("rows44", 16, 16)]
    [InlineData("rows13", 12, 12)]
    [InlineData("doubles23", 32, 24)]
    public void The_stride_is_the_distance_between_rows_where_the_last_is_not_padded(string field, int constant, int element)
    {
        using var global = SlangGlobalSession.Create();
        // HLSL lays out as DXIL does and needs no dxc.
        using var session = global.CreateSession(new SessionOptions
        {
            Targets = [new TargetOptions { Format = SlangCompileTarget.SLANG_HLSL, Profile = "sm_6_5" }],
        });
        using var module = session.LoadModuleFromSource("strides", "strides.slang", Source);
        using var entry = module.FindEntryPoint("main");
        using var program = session.Link(module, entry);
        var layout = program.Reflect(0);

        Assert.Equal((ulong)constant, Matrix(layout, "constants", field).Stride);
        Assert.Equal((ulong)element, Matrix(layout, "elements", field).Stride);
    }

    private static MatrixLayout Matrix(ProgramLayout layout, string parameter, string field)
    {
        var type = layout.Parameter(parameter)!.Type;
        var element = type is ResourceLayout resource ? resource.ElementType : ((ContainerLayout)type).ElementType;
        return Assert.IsType<MatrixLayout>(((StructLayout)element!).Field(field)!.Type);
    }
}
