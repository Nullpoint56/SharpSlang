# SharpSlang — Guide

How to use it: what to type, and what Slang does that will surprise you.

Every code sample here is the real API — the signatures were checked against the source, not
recalled — and the traps flagged along the way are the ones that actually bit somebody.

---

## Contents

- [The two halves](#the-two-halves)
- [Referencing SharpSlang from source](#referencing-sharpslang-from-source)
- [Compiling](#compiling)
- [Reflecting](#reflecting)
- [Filling a uniform buffer](#filling-a-uniform-buffer)
- [Generating C#](#generating-c)
- [Projecting to NRI](#projecting-to-nri)
- [Targeting D3D12](#targeting-d3d12)
- [Specialization constants](#specialization-constants)
- [Compute and dispatch](#compute-and-dispatch)
- [Baking and loading](#baking-and-loading)
- [Serving shaders from your own filesystem](#serving-shaders-from-your-own-filesystem)
- [Diagnostics](#diagnostics)
- [Reading a shader's functions](#reading-a-shaders-functions)
- [Linking with options](#linking-with-options)
- [Laying out a generic before you use it](#laying-out-a-generic-before-you-use-it)
- [Which bindings the code actually reads](#which-bindings-the-code-actually-reads)
- [Caching parsed modules](#caching-parsed-modules)
- [Tools, editors and pipelines](#tools-editors-and-pipelines)
- [The payload has to be the pinned one](#the-payload-has-to-be-the-pinned-one)
- [Lifetime](#lifetime)
- [Threads](#threads)
- [What allocates](#what-allocates)
- [Traps worth knowing](#traps-worth-knowing)

---

## The two halves

Reference `SharpSlang.Pipeline.Bake` in the tool that cooks shaders. Reference
`SharpSlang.Pipeline` — and `SharpSlang.Pipeline.NRI` for the NRI pipeline descs — in the game that
loads them. The runtime half has no native dependency, so a shipped build carries no compiler.

```xml
<!-- asset pipeline: the cooker brings SharpSlang, the compiler and the reader with it -->
<PackageReference Include="SharpSlang.Pipeline.Bake" Version="2026231.0.0-beta.1" />
<PackageReference Include="SharpSlang.Pipeline.NRI" Version="2026231.0.0-beta.1" />

<!-- game -->
<PackageReference Include="SharpSlang.Pipeline" Version="2026231.0.0-beta.1" />
<PackageReference Include="SharpSlang.Pipeline.NRI" Version="2026231.0.0-beta.1" />
```

`ShaderPackage` — the container, its reader, and the staleness checks — is in the runtime half.
`ShaderPackageBaker` and `program.Reflect()`, which need a compiler, are in the cooker.

| Package | What it holds | Native content |
|---|---|---|
| `SharpSlang` | the binding: compilation, and Slang's reflection objects one for one | `slang-compiler` and `slang-glslang` per RID, and Slang's standard modules |
| `SharpSlang.Descs` | Slang's enums, descriptor structs, COM interface layouts and IIDs (`SharpSlang.Native`), generated from `slang.h`, and `SpirvVersion` | none |
| `SharpSlang.Dxc` | targets that copy Microsoft's dxc into the output (DXIL) | none; depends on `Microsoft.Direct3D.DXC` |
| `SharpSlang.Pipeline` | the reader: `ShaderPackage`, `ProgramLayout`, `SpirvModule` | none |
| `SharpSlang.Pipeline.Bake` | the cooker: `Reflect()` (the reflection snapshot), `ShaderPackageBaker`, and the snapshot conveniences (`SpecializeGeneric`, `FindFunction`, `UnusedBindings`, ...) | none; depends on `SharpSlang` and `SharpSlang.Pipeline` |
| `SharpSlang.Pipeline.NRI` | the projection onto SharpNRI's descs, and the same descs stored in a package at bake time | none; depends on `SharpSlang.Pipeline` and `SharpNRI.Descs` |

`SharpSlang` and `SharpSlang.Pipeline` depend on `SharpSlang.Descs` and come with it, and neither
on the other; reference Descs on its own to name Slang's types (a `SlangStage`, a
`SlangParameterCategory`) in a library that neither compiles nor reads packages.

**Versions.** Every package's major is the Slang version as `YYYYRRP`: Slang 2026.23.1 is
`2026231`, 2026.21 was `2026210`. A new Slang version is a new major, because Slang's ABI is
not stable between releases. Within one Slang version the second number moves on a breaking
change of the binding and the third on a fix; `-beta` while the API may still change. The packages
depend on each other at exact versions. `SharpSlang.Descs` and `SharpSlang.Pipeline` move only
when they change, so a release of the binding alone can leave them at an earlier version.

**What lands beside your application.** `SharpSlang`'s build targets copy, with the compiler:

- Slang's standard modules, the `slang-standard-module-<version>/` folder Slang looks for beside
  the library it runs from: beside the application in a RID-specific build, `dotnet run -r`,
  `dotnet publish -r` and Native AOT, and under `runtimes/<rid>/native/` in a portable build;
- the notices of what the application now ships, Slang's licence, the licences it names, the
  notices of what it links statically, and SharpSlang's own, in `licenses/SharpSlang/<rid>/`: the
  build's RID, or every packed RID in a portable build. Set `SharpSlangCopyLicenses` to `false`
  when the application gathers its notices itself.

`SharpSlang`, `SharpSlang.Descs` and the three pipeline packages declare trimming and Native AOT
compatibility (`IsAotCompatible`); a Native AOT publish of a cooker built on them warns nothing.

**Keep `SharpSlang.Descs` at the version `SharpSlang` depends on.** A direct reference to another
version wins NuGet's restore with only the warning NU1608; SharpSlang's build targets turn that
into error `SHARPSLANG005`, and `SlangGlobalSession.Create` refuses a mismatched one at run time
(see [The payload has to be the pinned one](#the-payload-has-to-be-the-pinned-one)).

## Referencing SharpSlang from source

An application developed alongside SharpSlang can reference its projects instead of its packages: a
sibling checkout and `ProjectReference`s, so a change on one side is visible on the other without
a pack in between.

```xml
<!-- the cooker; ../SharpSlang is the checkout -->
<ProjectReference Include="..\SharpSlang\bake\SharpSlang.Pipeline.Bake.csproj" />
<ProjectReference Include="..\SharpSlang\pipeline-nri\SharpSlang.Pipeline.NRI.csproj" />
```

**Stage the payload in the checkout.** Run `pwsh tools/build-native.ps1` there once per Slang pin,
which builds the compiler the packages ship (`tools/fetch-native.ps1` stages Slang's own release
archive instead, without the fixes `docs/upstream.md` lists). The cooker's reference to
`dotnet/SharpSlang.csproj` then copies the host RID's payload flat into the application's output,
beside its own assemblies.

**DXIL takes the targets by hand.** A package's `build/` files do not flow through a project
reference, so referencing `dxc/SharpSlang.Dxc.csproj` would copy no dxc. The cooker does
what the package does: reference Microsoft's package at SharpSlang's `DxcPackageVersion` and import
the targets file, as `tests/SharpSlang.Tests/SharpSlang.Tests.csproj` does. The targets read the
restored version, so without the reference the build fails with `SHARPSLANG010`, and at another
version with `SHARPSLANG011`.

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.Direct3D.DXC" Version="[1.9.2609.5]" PrivateAssets="all" />
</ItemGroup>
<Import Project="..\SharpSlang\dxc\buildTransitive\SharpSlang.Dxc.targets" />
```

**Both solutions build into SharpSlang's `obj/` and `bin/`.** The application builds SharpSlang's
projects in place, so each solution's restore rewrites the other's. With the same target framework
on both sides that is harmless.

**Start it from anywhere.** As its own executable or as `dotnet app.dll`, from any directory.
Slang loads `slang-glslang` and `dxcompiler` itself, by name, and Windows looks for a name beside
the executable and in the working directory rather than beside the compiler; so on Windows
`SlangGlobalSession.Create` first loads them from where the compiler was loaded from, and dxc from
the application's directory as well. On Linux the payload's own `$ORIGIN` search path does the
same, measured; on macOS its `@loader_path` rpaths should, and the osx-arm64 test leg measures it.

## Compiling

```csharp
using SharpSlang;
using SharpSlang.Spirv;

using var global = SlangGlobalSession.Create();

using var session = global.CreateSession(new SessionOptions
{
    Targets      = [new TargetOptions { SpirvVersion = SpirvVersion.V1_4 }],
    SearchPaths  = ["assets/shaders"],
    PreprocessorMacros = new Dictionary<string, string> { ["MAX_LIGHTS"] = "64" },
});

using var module  = session.LoadModule("standard_surface");   // resolves via SearchPaths
using var vertex  = module.FindEntryPoint("vertexMain");
using var pixel   = module.FindEntryPoint("fragmentMain");
using var program = session.Link(module, vertex, pixel);

byte[] vertexSpirv = program.GetEntryPointCodeBytes(0, targetIndex: 0);
byte[] pixelSpirv  = program.GetEntryPointCodeBytes(1, targetIndex: 0);
```

`LoadModuleFromSource(name, path, source)` compiles a string instead, for generated shaders.

**A function with no `[shader]` attribute needs its stage.** `FindEntryPoint(name)` only sees
functions Slang already knows the stage of, which means ones carrying `[shader("vertex")]` and
friends. A plain `float4 main() : SV_Target` is invisible to it, and to `Module.EntryPointCount`,
because nothing in the declaration says which stage it is for — the semantic does not, and neither
does the name. Supply it:

```csharp
using var pixel = module.FindEntryPoint("main", SlangStage.SLANG_STAGE_FRAGMENT);
```

This is what `slangc -stage fragment -entry main` does. Slang type-checks the function against the
stage at that point rather than at link time, so a mismatch is reported with diagnostics naming the
shader. Most HLSL written before the attribute existed is in this shape.

**Pin the SPIR-V version.** `SpirvVersion` defaults to unset, which means Slang picks — measured as
1.5. A device running Vulkan 1.1 accepts at most SPIR-V 1.3, and above that `vkCreateShaderModule`
fails with nothing useful to say. The Vulkan specification fixes the ceiling per API version: 1.0
for Vulkan 1.0, 1.3 for 1.1, 1.5 for 1.2, 1.6 from 1.3. With a version pinned, `TargetOptions.VerifyEmittedSpirv` (on by default) parses
the emitted header and throws if Slang produced something else.

**Name the target.** Every call that reads one target of a session takes its index, as Slang's
own `getEntryPointCode` and `getTargetCode` do: index 0 is the first target in
`SessionOptions.Targets`. Nothing picks it for you, so a session with a SPIR-V and a DXIL target
gets the answer for the target it asks about.

**Link's three steps, one at a time.** `session.Link(module, entryPoints, options)` is
`CreateCompositeComponentType`, then `Specialize` when there are specialization arguments, then
`Link` or `LinkWithOptions`, each available on its own when a program needs another order or wants
to reflect the composite before linking it:

```csharp
using var composite = session.CreateCompositeComponentType(module, vertex, pixel);
using var specialized = composite.Specialize(module.RequireType(0, "Lambert"));
using var program = specialized.Link();
```

A composite may be linked more than once, each `LinkWithOptions` call with options of its own;
`session.Link` composes afresh for each call.

**One path per module.** Loading a second module from source under a path the session already
loaded one from fails with E38208, naming the path. Give each module from source its own path.

**Slang's standard modules.** `import slang.neural`, `slang.numerics`, `slang.functional`, `slang.raytracing.portable` and
`experimental.workgraph` resolve to the `slang-standard-module-<version>/` folder beside the
compiler, which the package puts there in every kind of output. Slang declares each of them
experimental and refuses the import (`E00104`, "is an experimental module") unless the session asks
for experimental features:

```csharp
using var session = global.CreateSession(new SessionOptions { ExperimentalFeatures = true });
using var module = session.LoadModuleFromSource("net", "net.slang", "import slang.neural; ...");
```

An `E00001` "cannot open file 'slang/neural.slang'" instead means the folder is not beside the
compiler the process loaded.

## Reflecting

```csharp
using SharpSlang.Reflection;

ProgramLayout layout = program.Reflect(targetIndex: 0);   // SharpSlang.Pipeline.Bake
```

`ProgramLayout` is an **immutable managed snapshot**, not a proxy. It stays valid after the program,
session and global session are all disposed, and it serialises to JSON. That is deliberate: Slang's
reflection pointers are interior pointers owned by the object that produced them, so a proxy would
become a use-after-free presenting as corrupt bindings rather than a clean crash
([Reflection snapshot](../AGENTS.md#reflection-snapshot)).

```csharp
foreach (var p in layout.Parameters)
    Console.WriteLine($"{p.Name}: set {p.DescriptorSet}, {p.Type.Kind}");

foreach (var e in layout.EntryPoints)
    Console.WriteLine($"{e.Name}: {e.Stage} {e.ThreadGroupSize}");

foreach (var c in layout.SpecializationConstants)
    Console.WriteLine($"{c.Name} = constant_id {c.ConstantId}, default {c.DefaultInt}");
```

`layout.SubObjectRanges` is the one view connecting a descriptor space back to the parameter that
owns it — a `ParameterBlock` takes a space of its own and nothing else in the reflection says whose
it is. Empty for a shader whose parameters are all bound directly.

**Slang's own reflection, one for one.** `Reflect()` is built on the binding's reflection objects,
which are public: `program.GetLayout(targetIndex)` is Slang's `ShaderReflection` as `SlangShaderReflection`,
and from it `SlangTypeLayout`, `SlangVariableLayout`, `SlangEntryPointReflection`, `SlangFunction`
and the rest, one member per `spReflection*` function under Slang's own names. They borrow from the
program: read one after the program is disposed and it throws `ObjectDisposedException`. Reach
for them for a question the snapshot does not answer; `NativeHandle` on each is the pointer the raw
`spReflection*` functions take.

```csharp
var scope = program.GetLayout(0).GlobalParamsTypeLayout!;
for (long b = 0; b < scope.BindingRangeCount; b++)
    Console.WriteLine($"{scope.GetBindingRangeLeafVariable(b)?.Name}: {scope.GetBindingRangeType(b)}");
```

## Filling a uniform buffer

The part most likely to go wrong silently. A `ConstantBuffer<T>` reflects as a `ContainerLayout`
whose `ElementType` is the struct:

```csharp
var block = (StructLayout)((ContainerLayout)layout.Parameter("gMaterial")!.Type).ElementType;

foreach (var field in block.Fields)
{
    if (!field.IsUniformOffsetKnown) continue;      // see the note below
    Console.WriteLine($"{field.Name} @ {field.UniformOffset}");
}
```

**A matrix is not its components packed together.** A `float3x3` occupies 48 bytes, not 36: three
rows on a 16-byte stride. A row-major `float4x2` is 64 bytes for eight floats.

```csharp
var m = (MatrixLayout)block.Field("normalMatrix")!.Type;
m.Stride;                          // 16 — bytes between rows (or columns, under COLUMN_MAJOR)
m.ComponentOffset(row: 2, column: 1); // does the arithmetic for you, either major axis
```

`MatrixLayout.Mode` is stated in Slang's terms, and **the emitted module decorates the opposite
word** — a session set to `ROW_MAJOR` emits members decorated `ColMajor`. That is not a
contradiction: HLSL writes rows-by-columns while SPIR-V's `OpTypeMatrix` is a list of columns, so
the same bytes get opposite names. Read `Mode` and `Stride` together and ignore the decoration.

Arrays have `ElementStride` — a `float2[3]` in a constant buffer strides 16, not 8. A
`StructuredBuffer<T>` reports `ResourceLayout.ElementType` and `ElementStride` for T.

**Check `IsUniformOffsetKnown` / `IsUniformSizeKnown`** before doing arithmetic. Slang answers
"I do not know" with a number near `ulong.MaxValue`, not with a null,
and a field after an array whose length is a specialization constant has no offset until the
pipeline is created.

## Generating C#

`SharpSlang.Pipeline.CodeGen` writes the C# a shader shares with its host, so the host fills a struct
instead of computing offsets. Run it in the asset pipeline or a build step; the file it writes
references nothing of SharpSlang.

```csharp
using SharpSlang.CodeGen;

var generator = new ShaderCodeGenerator(new ShaderCodeOptions { Namespace = "Game.Shaders" });
foreach (var (name, arguments) in new[]
{
    ("vulkan", new[] { "-target", "spirv", "-profile", "spirv_1_5", "-fvk-use-dx-layout" }),
    ("d3d12",  new[] { "-target", "hlsl", "-profile", "sm_6_5" }),   // DXIL's layouts, without dxc
})
{
    using var session = global.CreateSessionFromCommandLine(arguments);
    using var module  = session.LoadModule("lighting");
    using var entry   = module.FindEntryPoint("main");
    using var program = session.Link(module, entry);

    var target = generator.AddTarget(name, session, 0);
    target.AddProgram("Lighting", program);   // the structs its buffers hold, parameter names, vertex inputs, thread groups
    target.AddModule(module);                 // what it marks [Shared], read by a program or not
}

File.WriteAllText("Lighting.g.cs", generator.Generate().Source);
```

```csharp
var material = new Material { Tint = new(1, 0, 0), Kind = Kind.SpotLight };
material.Rough[2] = 0.5f;                                              // 16 bytes apart, only the floats written
ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<Material>(in material));
var (set, range) = nri.Range(Lighting.Parameters.GMaterial)!.Value;    // or however your renderer finds a parameter
```

**Every target the shader ships on is added**, and one struct has to be right on all of them. Vulkan and
D3D12 lay structs out differently by default, and `Generate` refuses the first that differs, naming the
field and both bytes. Compiling SPIR-V with `-fvk-use-dx-layout` makes them agree, and asks
`VK_EXT_scalar_block_layout` (core in Vulkan 1.2, a feature to enable) of the device. With Slang's
own release instead of the packaged compiler, a `row_major` matrix narrower than four columns in a
constant buffer has to be last, or before a member that starts a register (U37 in `docs/upstream.md`).

- **What is marked**: `AddModule` generates structs and `static const` integers, bools and floats with the
  attribute `ShaderCodeOptions.MarkerAttribute` names, which the shader declares for itself:
  `[__AttributeUsage(_AttributeTargets.Struct)] [__AttributeUsage(_AttributeTargets.Var)] public struct
  SharedAttribute {};`. `AddType` generates one by name. Either lays it out as a structured buffer's
  element unless told otherwise.
- **Types**: `float2` to `float4` and `float4x4` are System.Numerics'; other vectors and matrices, and
  `bool` (four bytes in a shader), are small structs generated with the rest. `MapType` puts your own
  in their place, and is how a `DescriptorHandle` or a pointer gets a type; unmapped, they are refused.
- **Matrices keep the shader's memory**: a column-major one's rows in C# are its columns, so a
  `Matrix4x4` used the .NET way (`v * M`) is the shader's `mul(M, v)`; a row-major one is `mul(v, M)`.
- **One struct, one layout**: a struct read by a constant buffer and by a structured buffer, which pack
  differently, is refused where the two differ.
- **`LayoutHash`** is on every struct and in `ShaderCode.Structs`: keep it with a cooked shader to tell
  that the C# was generated from another layout.

## Projecting to NRI

```csharp
using SharpSlang.Pipeline.NRI;

NriPipelineProjection nri = layout.ToNri(new NriProjectionOptions { UnboundedArrayCap = 1024 });
using var pipelineLayout = device.CreatePipelineLayout(nri.Layout);
```

`nri.Layout` is a SharpNRI `NriPipelineLayoutDesc`, filled in from the snapshot: one `NriDescriptorSetDesc` per register space the shader uses, one
`DescriptorRangeDesc` per binding, one `RootConstantDesc` per push-constant block, and
`ShaderStages` set to every stage the program has. `SharpSlang.Pipeline.NRI` references `SharpNRI.Descs`
only — the descs as plain types, no `NRI.dll` — so this runs wherever `SharpSlang.Pipeline` does.

**Project at bake time.** The cooker can store the projection in the package, and the game reads
the descs back instead of projecting:

```csharp
// In the cooker, after baking:
ShaderPackageBaker.Bake(program, module, targetIndex: 0)
    .WithNriProjection(new NriProjectionOptions { UnboundedArrayCap = 1024 })
    .WriteToFile("cooked/standard_surface.pslb");

// In the game:
var package = ShaderPackage.ReadFromFile("cooked/standard_surface.pslb");
NriPipelineProjection nri = package.ReadNriProjection()   // null when the cooker stored none
    ?? package.Layout.ToNri(options);
```

What is stored is the projection's result, so the options are the cooker's and the game needs
none. Reading it once per shader builds the same descs `ToNri` would, and every lookup on the result
afterwards allocates nothing. A package projected against another `SharpNRI.Descs` (another
`NriHeaders.Version`, or other values for the NRI enums stored) is refused with `InvalidDataException` saying to rebake: NRI's values are
stored as that version numbers them.

What NRI's API is indexed by, and the desc cannot carry, is on the projection beside it:

```csharp
var (set, range) = nri.Range("albedo")!.Value;        // which set, which range, by parameter name
var descriptorSet = pool.AllocateDescriptorSet(pipelineLayout, set.SetIndex);
descriptorSet.Update(range.RangeIndex, 0, albedoView);

var push = nri.RootConstants[0];                       // Index for cmd.SetRootConstants, Desc.size
cmd.SetRootConstants(push.Index, in myPushData);

foreach (var a in nri.VertexAttributes)                // Location, Format and D3D semantic filled
    attributes.Add(a.Desc with { StreamIndex = 0, Offset = myOffsetFor(a.Name) });

var shader = package.EntryPoints[0].ToNriShaderDesc(); // stage, bytes, ModuleEntryPointName
```

**Per frame, keep the integers and your own storage.** Look names up once, at load, and keep the
set and range indices. Every frame, reset the pool and allocate each projected set into an array you
own with SharpNRI's span overload; `NriDescriptorSet` is a struct, so the array holds the sets
themselves and none of this allocates:

```csharp
// Once, at load: the integers NRI is indexed by, and somewhere for the sets to live.
var (set, range) = nri.Range("albedo")!.Value;
uint albedoSet = set.SetIndex, albedoRange = range.RangeIndex;
var sets = new NriDescriptorSet[nri.DescriptorSets.Count];  // SetIndex is the position: index by it

// Every frame, once the GPU has finished with what this pool held:
pool.Reset();
for (var i = 0; i < sets.Length; i++)
    pool.AllocateDescriptorSets(pipelineLayout, nri.DescriptorSets[i].SetIndex, sets.AsSpan(i, 1));
sets[albedoSet].Update(albedoRange, 0, albedoView);
for (var i = 0; i < sets.Length; i++)
    cmd.SetDescriptorSet(nri.DescriptorSets[i].SetIndex, sets[i]);
```

Two things undo that, both measured: the array-returning `AllocateDescriptorSets(layout, setIndex,
count)`, which allocates its array on every call, and a `foreach` over `DescriptorSets` or `Ranges`,
which boxes an enumerator, hence the indexed loops. [What allocates](#what-allocates) has the frame
they were measured in.

**`SetIndex` is not the register space.** NRI's descriptor API is indexed by position in the desc's
`DescriptorSets` array; the SPIR-V is indexed by `set = N`. They coincide until a shader skips a
space — `[[vk::binding(0, 2)]]` with nothing in space 1 — and then set index 1 is register space
2. The projection reports both; NRI's Vulkan backend places each set at its register space and
fills the gap with an empty layout, so the module binds where it says.

**An unbounded array needs a cap.** `Texture2D t[];` is a runtime-sized array, and NRI's
`DescriptorRangeDesc.descriptorNum` has no spelling for "unbounded" — whatever number goes there is
the size of the binding the device creates. `ToNri` refuses the program unless
`UnboundedArrayCap` is set; the range comes back `ARRAY | PARTIALLY_BOUND` with that count. Add
`VARIABLE_SIZED_ARRAY` yourself only if the range is the last binding of its set, which Slang does
not arrange for.

**`ARRAY` is on every array range**, and it is load-bearing: NRI's Vulkan backend reads a range
without it as `descriptorNum` consecutive bindings of one descriptor each — the D3D register-range
reading — where Slang's SPIR-V declares one binding of `descriptorNum` descriptors.

**The device must have zero `VkBindingOffsets`.** NRI's Vulkan backend adds the per-register-class
shifts to every binding it builds, assuming the shader compiler was told the same shifts. Slang was
not. State the device's offsets in `NriProjectionOptions.VkBindingOffsets` and the projection refuses
a non-zero set rather than let the mismatch surface as a wrong texture at draw time.

What NRI has no word for is refused with the construct named: a
combined texture sampler (`Sampler2D` — declare a `Texture2D` and a `SamplerState`), an inline
uniform block, a 64-bit or three-component half vertex attribute (`Format` has none), a second
push-constant block. NRI also has no specialization constants: a shader that declares them is
specialized at link time, and a compute stage whose group size is a specialization constant reports
`ThreadGroupSize.IsSpecialized` with nothing to resolve it against.

Both NRI backends judge this: `NriDeviceTests` builds every corpus shader into real NRI pipeline
layouts and pipelines on a validated Vulkan device from SPIR-V and on a validated D3D12 device from
DXIL, and dispatches compute work bound through the projection on each. The `STRUCTURED_BUFFER` /
`STORAGE_STRUCTURED_BUFFER` and `BUFFER` / `STORAGE_BUFFER` splits are what tell an SRV from a UAV
on D3D12; on Vulkan both halves of each pair are the same descriptor type.

## Targeting D3D12

The same shader, cooked twice: one session per target, one baked package per target, and the same
`ToNri` call on each. What changes is below.

```csharp
using var dxil = global.CreateSession(new SessionOptions
{
    Targets = [new TargetOptions { Format = SlangCompileTarget.SLANG_DXIL, Profile = "sm_6_5" }],
});
```

**Name the shader model.** SharpSlang sets no DXIL profile of its own, so without `Profile` Slang
picks one, and for a compute shader it picks 6.0. `sm_6_5` is the first with mesh shaders and
inline ray tracing.

**dxc has to be there.** Slang emits DXIL by handing HLSL to dxc, and ships none. Reference
`SharpSlang.Dxc`, which stages `dxcompiler.dll` and `dxil.dll` in the application's output
for `win-x64`; `CreateSession` refuses a DXIL target without it, naming the package, so the failure
is at session creation rather than inside the first compile. It copies from exactly the
`Microsoft.Direct3D.DXC` version it depends on: a project that restores another one, through a
direct reference of its own, fails the build with `SHARPSLANG011` naming both versions, whatever the
package cache already holds. Drop the direct reference or match the version.

**Registers are per class.** A DXIL layout reports `b0`, `t0`, `s0` and `u0` as four bindings at
index 0 in the categories `CONSTANT_BUFFER`, `SHADER_RESOURCE`, `SAMPLER_STATE` and
`UNORDERED_ACCESS`, where a SPIR-V layout numbers every descriptor of a set consecutively. The
projection passes each index through as `baseRegisterIndex` and NRI's D3D12 backend sorts them by
descriptor type, which is what makes the same projection code correct on both. `[[vk::binding]]`
is ignored on DXIL: measured, a texture declared `[[vk::binding(3, 2)]]` lands at the next free
`t` register of space 0.

**Push constants need a name.** On a SPIR-V target `[vk::push_constant]` makes the block root
constants on its own. On DXIL Slang drops the attribute and lays the block out as an ordinary
constant buffer, and reflection keeps no trace of the attribute on either target. So the host names
the block:

```csharp
var options = new NriProjectionOptions { RootConstantParameters = ["push"] };
var vk  = spirvPackage.Layout.ToNri(options);   // "push" is already root constants: a no-op
var d3d = dxilPackage.Layout.ToNri(options);    // "push" leaves the descriptor set and becomes
                                                // RootConstantDesc at its b register
```

One list serves both builds. Naming a constant buffer that is not a push-constant block on a
SPIR-V layout is refused, because the SPIR-V reads it through its descriptor and root constants
there would be a push-constant range the shader never reads. On DXIL, NRI's D3D12 backend binds
root constants at `b<registerIndex>` of `RootRegisterSpace`, which the projection sets to the
block's space, so the shader needs no change.

**A thread-group size cannot be a specialization constant.** D3D12 has none, and Slang lowers the
other uses of one to members of a constant buffer at `b0` that the host fills. `numthreads` has no
such fallback: `[numthreads(kGroupX, 1, 1)]` fails the compile with `E55205`, "specialization
constants not supported for numthreads". A DXIL build needs a literal size.

**What a DXIL package does not carry.** `BakedEntryPoint.SpirvVersion` is `Unspecified` and
`WorkgroupSize` is null, because there is no SPIR-V module to read them from; `ToNriShaderDesc`
does not need either. The thread-group size still comes from reflection on `ProjectedStage`.
`ModuleEntryPointName` is `main`, which D3D12 ignores: a DXIL container has one entry point.

## Specialization constants

The snapshot lists every specialization constant with the id the module decorates it with, its
scalar type, its size and the default the shader declared, so a host reads `constant_id` rather
than hardcoding it twice:

```csharp
foreach (var c in layout.SpecializationConstants)
{
    // c.Name, c.ConstantId, c.ScalarType, c.ByteSize, c.DefaultInt or c.DefaultFloat
}
```

NRI has no specialization constants, so on NRI a shader that declares them is specialized at link
time. The ids are what a host on another API packs its values against.

## Compute and dispatch

```csharp
var size = nri.Stage("computeMain")!.ThreadGroupSize!.Value;     // [numthreads(x, y, z)]
var groups = (width + (uint)size.X - 1) / (uint)size.X;           // ceil-divided
```

Check `IsSpecialized` first: `[numthreads(kGroupX, 1, 1)]` with a specialization constant makes
Slang report `0` for that dimension, and dividing by it is the bug. The module knows what
reflection does not — the constant id and the declared default — so resolve it from there:

```csharp
var declared = SpirvModule.Read(spirv).EntryPoints[0].WorkgroupSize!;
var (x, y, z) = declared.Resolve(new Dictionary<uint, uint> { [0] = 128 });
```

A constant the dictionary does not supply keeps the shader's default, because that is what Vulkan
does with one.

## Baking and loading

In the asset pipeline:

```csharp
using SharpSlang.Baking;

ShaderPackage package = ShaderPackageBaker.Bake(program, module, targetIndex: 0);   // module, for its imports
package.WriteToFile("cooked/standard_surface.pslb");
```

`ShaderPackageBaker` is in `SharpSlang.Pipeline.Bake`; `WithNriProjection`, if the application renders
through NRI, stores the projection beside the code (see [Projecting to NRI](#projecting-to-nri)).

In the game, with no compiler present:

```csharp
var package = ShaderPackage.ReadFromFile("cooked/standard_surface.pslb");
var nri = package.ReadNriProjection()!;

foreach (var e in package.EntryPoints)
{
    NriShaderDesc shader = e.ToNriShaderDesc();   // stage, bytes, e.ModuleEntryPointName — NOT e.Name
}
```

**`Name` and `ModuleEntryPointName` are different things.** `Name` is the Slang function, for
looking a shader up. `ModuleEntryPointName` is what the entry point is called *inside the SPIR-V*,
which is what `VkPipelineShaderStageCreateInfo::pName` needs — and Slang names every
per-entry-point module `main` by default, whatever the function was called. It is read from the
module, never derived.

Staleness, for a build system:

```csharp
if (!package.IsCurrent(SlangGlobalSession.BuildTag))
    foreach (var path in package.StaleDependencies())
        Console.WriteLine($"rebuild: {path} changed");
```

`Bake(program, module)` records a content hash for the shader **and everything it imports or
includes**. Prefer it over the string overload for anything loaded from disk: hashing only the named
file leaves a bake claiming to be current after a shared lighting module changed, and the symptom is
a shader running the version before last. Content hashes, not timestamps, so a checkout does not
rebuild the project.

`ReadFrom` has exactly one failure mode — `InvalidDataException` — whatever is wrong with the bytes,
including a package of an older format, which says to rebake. `Bake` reads its own layout back
before returning, and throws `InvalidOperationException` if the package could not be loaded again;
`WithNriProjection` does the same with the projection it stores. That is a defect in SharpSlang to
report, not an error in the shader.

**Sections.** A package carries named sections other packages wrote at bake time (the NRI
projection is one: `NriPackage.SectionName`), and keeps each whole whether or not its reader knows
what is inside: `package.WithSection(new ShaderPackageSection(name, bytes))`,
`package.Section(name)`.

## Serving shaders from your own filesystem

```csharp
sealed class PackFileProvider(AssetPack pack) : ISlangFileProvider
{
    public byte[]? TryRead(string path) => pack.TryGetEntry(path);   // null means "not found"
}

using var fs = new SlangFileSystem(new PackFileProvider(pack));
using var session = global.CreateSession(new SessionOptions
{
    Targets = [new TargetOptions()],
    FileSystem = fs,
    SearchPaths = ["/shaders"],
});
```

Returning null is a miss, and Slang continues searching. Throwing is safe — the callback boundary
catches everything and turns it into a failure code, because an exception unwinding into native
code is undefined behaviour. Dispose the filesystem *after* the session: Slang holds the pointer for
the session's lifetime, and `Dispose` refuses with `InvalidOperationException` while a session
created with it is alive (`LiveSessions`).

For tests and generated shaders there is `InMemoryFileProvider`, which needs no implementation:

```csharp
using var fs = new SlangFileSystem(new InMemoryFileProvider(new Dictionary<string, string>
{
    ["/shaders/lighting.slang"] = generatedSource,
}));
```

## Diagnostics

An error-level diagnostic on a **successful** compile is fatal by default, because Slang can report
degraded output on a successful result. With `slang-glslang` absent, a SPIR-V compile still
succeeds, unoptimised and noticeably larger, and reports error E00100: on the first such compile of
a global session only.

```csharp
SlangDiagnostics.Policy  = SlangDiagnosticPolicy.Report;      // default: ThrowOnError
SlangDiagnostics.Handler = (operation, severity, text) =>
    log.Write(severity >= SlangDiagnosticSeverity.Error ? Level.Error : Level.Warn, text);
```

The severity is handed to you already classified. Slang has no structured severity — it comes from
parsing message prefixes — so deriving it again means reimplementing `SlangDiagnostics.Classify`.

The output is already degraded when that is said, so there is a second mechanism:
`GlobalSessionOptions.RequireSpirvOptimizer` (on by default) checks for the downstream compiler at
session creation, before a single shader is compiled.

## Reading a shader's functions

The declaration tree says what a module offers; `FunctionSignature` says what each one looks like,
which is what a material system needs to check a candidate against a hook.

```csharp
foreach (var d in module.ReflectDeclarations().Descendants(DeclarationKind.Func))
    Console.WriteLine(d.Function);      // vector<float,3> shade(Surface s, out float occlusion)

var fn = program.FindFunction(0, "shade");              // by name, across the linked program
var m  = program.FindFunction(0, surfaceType, "tinted");// a method on a type
```

Two things to know before matching on strings:

- **Type names are Slang's canonical spelling.** `float3` is `vector<float,3>`, and
  `StructuredBuffer<float4>` is `StructuredBuffer<vector<float,4>, DefaultDataLayout>`.
- **Overloads are only visible by name.** The declaration tree gives two sibling nodes with real
  signatures; `FindFunction` gives one function with `IsOverloaded` set, `Overloads` populated, and
  its *own* signature empty. Check `IsOverloaded` before reading `Parameters`.

To pick between overloads, hand Slang the call's argument types:

```csharp
var chosen = program.ResolveOverload(0, "blend", program.FindType(0, "Lambert")!, floatType);
```

Types and their tags come off the same objects: `SlangType.Fields` lists a struct's members
structurally (no layout, so it works for a type no shader parameter uses), `SlangType.FindAttribute`
looks one up by name, and `TypeLayout.Attributes` enumerates them where the type has a layout.
`UserAttribute.ArgumentTypes` says what each argument was *declared* as, next to the probed value.

## Linking with options

`Link` takes an optional `LinkOptions`, carrying the three things that can only be decided at link
time.

```csharp
using var program = session.Link(module, [vertex, fragment], new LinkOptions
{
    SpecializationArguments = [lambertType],   // concrete types for the program's generics
    TypeConformances        = [lambert],       // implementations reachable by dynamic dispatch
    CompilerOptions         = new LinkTimeOptions
    {
        Optimization = SlangOptimizationLevel.SLANG_OPTIMIZATION_LEVEL_MAXIMAL,
    },
});
```

**Type conformances** are how a shader dispatching through an interface reaches an implementation
the module never named:

```csharp
var material = module.RequireType(0, "IMaterial");        // FindType returns null instead
using var lambert  = session.CreateTypeConformance(module.RequireType(0, "Lambert"),  material, 0);
using var emissive = session.CreateTypeConformance(module.RequireType(0, "Emissive"), material, 1);
```

The trailing id is the value written into the shader's dynamic-dispatch table, so a host selecting
an implementation by number can pin it; omit it and Slang assigns one. Registering a type that does
not implement the interface throws rather than linking something that cannot dispatch. Without the
conformance the implementation is not in the program at all, however visible it looks in the source.

**`CompilerOptions` has exactly two typed properties**, and that is not an oversight. Slang accepts
the whole `CompilerOptionName` range at `linkWithOptions`, and not every option applies there, with
nothing said about the ones that do not, so a typed property for one would read as a feature and do
nothing:

| Option | At link time |
|---|---|
| `Optimization` | works |
| `FloatingPointMode` | works; Fast *is* the default |
| `DebugInformation` | no effect; it is a session/target setting |
| `VulkanUseEntryPointName` | no effect at link time; give it to the session or target |
| `Capability` | no effect: it applies to the target, so give it in the target description. The profile is the only version knob |

The others are reachable through `RawEntries`, and a test asserts a raw entry and its typed
equivalent emit identical bytes, so the escape hatch cannot rot.

The main use is one session producing debug and release variants of the same shader, rather than a
session per configuration.

## Laying out a generic before you use it

"What would `Wrapper<Lambert>` lay out as" — asked without authoring a shader that declares one,
which is what a material system needs after it picks an implementation.

```csharp
var specialized = program.SpecializeGeneric(0, "Wrapper", GenericArgument.OfType(lambert));
// specialized.Name       -> "Wrapper<Lambert>"
// specialized.Arguments  -> [T = Lambert]
// specialized.Layout     -> field offsets, sizes, strides — a snapshot, so it outlives the program

var cascades = program.SpecializeGeneric(0, "Cascades", GenericArgument.OfInt(4));   // Cascades<4>
```

Value generics are only reachable this way: `LinkOptions.SpecializationArguments` specializes the
*program* and reports type parameters exclusively.

**Argument kinds are checked before Slang sees them, and that is not politeness.** Given a value
where a type parameter belongs, `spReflection_specializeGeneric` access-violates and ends the
process on every platform. `SpecializeGeneric` refuses the combination with a message naming what
was expected. A generic mixing type *and* value parameters can still be given them in the wrong
order — the counts match, and Slang reports the two lists separately so the interleaving is not
recoverable.

## Which bindings the code actually reads

Reflection reports the shader's interface, which includes parameters the emitted code never touches.
`IMetadata` is the only thing that knows the difference, and the answer differs per stage.

```csharp
using var metadata = program.GetEntryPointMetadata(entryPointIndex, targetIndex);
foreach (var b in metadata.UnusedBindings(layout))      // SharpSlang.Pipeline.Bake
    log.Info($"{b.Category} set {b.Space} binding {b.Index} is declared but never read");
```

A binding reported unused still has to appear in the descriptor set layout — the SPIR-V declares it
either way. What you save is the descriptor write and the resource behind it.

`metadata.TryBindlessResourceMetadata?.UsesBindlessResourceHeap` says whether the generated code
still reads a bindless heap after the target's lowering; `ProgramLayout.BindlessSpaceIndex` is the
space the front end reserved for one, which it reports whether or not the code uses it.
`program.TryComponentType2` gives an entry point's code and its metadata as one compile result.

## Caching parsed modules

For a library where many entry points import the same modules, serialize the shared ones once.

```csharp
File.WriteAllBytes(cache, module.Serialize().ToArray());

// Later, in a fresh session:
if (session.IsBinaryModuleUpToDate(sourcePath, ir))
    session.LoadModuleFromIRBlob("mylib", sourcePath, ir);
```

**`IsBinaryModuleUpToDate` answers from the session's file cache**: the session that loaded the module
keeps answering for the files as it first read them, even after they change. Ask a session that has not
loaded it, as above. `ReadModuleInfo(ir)` reports the compiler build that wrote the blob, and a blob is only
loadable by that build.

## Tools, editors and pipelines

Calls a shader editor, a build tool or an asset pipeline reaches for, beyond compiling and reflecting:

```csharp
// The same options as a slangc command line, and a cache key for a session's options.
using var session = global.CreateSessionFromCommandLine("-target", "spirv", "-profile", "spirv_1_5");
byte[] optionsKey = global.GetSessionDescDigest(options);

// Where a declaration is written, for errors that point at source.
var where = session.GetDeclSourceLocation(decl);          // file, 1-based line and column

// A type's layout under a target's rules, without a program that uses it.
var element = session.GetTypeLayout(type, targetIndex, LayoutRules.DefaultStructuredBuffer);

// Every module the session holds, the ones an import pulled in included.
for (var i = 0; i < session.LoadedModuleCount; i++) { using var m = session.GetLoadedModule(i); }

// What Slang made of a module, and everything it writes for an entry point.
string ir = module.Disassemble();
var files = program.GetResultFiles(entryPointIndex, targetIndex);
```

- **Specialization by name**: `Specialize(SpecializationArgument.OfExpression("MyMaterial"))`
  resolves the name in the program's scope and emits what specializing by the type emits.
- **One entry point under another name**: `entryPoint.RenameEntryPoint("shadowMain")`, composed in
  place of the original.
- **Coverage tracing**: compile with `-trace-coverage`, bind the buffer
  `metadata.CoverageTracingMetadata.Buffer` (or `SyntheticResourceMetadata`) names, read back
  `CounterCount` counters and attribute them per entry; `ToManifestJson()` writes Slang's manifest.
- **Cooperative types**: `metadata.CooperativeTypesMetadata` lists the cooperative matrix and vector
  types and combinations the code uses, to compare with the device's.
- **Precompiled modules**: `module.PrecompileService.PrecompileForTarget(SLANG_SPIRV)` embeds the
  target code in the module before `Serialize` (experimental in Slang).
- **Running Slang on the CPU**: compile for `SLANG_HOST_VM`, then `SlangByteCodeRunner` loads the
  target code, selects a function and executes it, with `printf` through `SetPrintCallback`.
- **Downstream compilers**: `SetDownstreamCompilerPath`, `SetLanguagePrelude`,
  `SetDefaultDownstreamCompiler`, `SetDownstreamCompilerForTransition`, or a whole
  `SetSharedLibraryLoader` to load them your own way.
- **A repro for a compiler bug**: `SlangRecordReplay.Directory = folder; SlangRecordReplay.IsEnabled = true;`
  at startup records every Slang call. It is process-wide.
## The payload has to be the pinned one

`SlangGlobalSession.Create` refuses a `slang-compiler` that is not the release these bindings were
generated from, and throws `SlangVersionMismatchException` naming both versions. Slang states its
ABI is not stable between releases, and this layer calls COM vtables by slot ordinal taken from one
specific header — a payload with a reordered interface links, calls, and calls the wrong function.

The realistic way to hit it is undramatic: `runtimes/` is gitignored, so bumping `$(SlangVersion)`
without re-running `fetch-native.ps1` leaves the previous release staged and everything builds.

```csharp
SlangGlobalSession.PinnedBuildTag    // what these bindings expect, e.g. "2026.23.1"
SlangGlobalSession.BuildTag          // what the loaded library reports

// Deliberately running something else:
using var global = SlangGlobalSession.Create(
    new GlobalSessionOptions { RequirePinnedSlangVersion = false });
```

It refuses a mismatched `SharpSlang.Descs` the same way, with or without that option: one generated
from another Slang release, or another package version than the one `SharpSlang` depends on
exactly. Either way the exception names both versions and the file that was loaded
(`SlangVersionMismatchException.LibraryPath`).

The versions, twice: what your code was compiled against, as constants, and what is loaded, read
at run time.

```csharp
Slang.SlangVersion          // const: the Slang release the SharpSlang you compiled against was built for
SlangHeaders.Version        // const: the Slang release of the SharpSlang.Descs you compiled against
Slang.BindingVersion        // the loaded SharpSlang package version, e.g. "2026231.0.0-beta.1"
Slang.BindingSlangVersion   // the Slang release the loaded SharpSlang was built for
Slang.DescsVersion          // the loaded SharpSlang.Descs package version
Slang.DescsSlangVersion     // the Slang release the loaded SharpSlang.Descs was generated from
```

**The packaged compiler carries fixes.** The `SharpSlang` package's compiler is Slang built from
source at the pinned tag with fixes for the Slang defects found here; `docs/upstream.md` lists every
defect and whether the release carries a fix. This guide describes the packaged compiler.

**No library at all.** Without `slang-compiler` beside the application the first call into Slang
(`Create`, `BuildTag`, `RequirePinnedVersion`, `HashString`) throws a `DllNotFoundException` that
names the file, the RID, the directories the runtime looked in and where the library comes from,
with the runtime's own exception inside. SharpSlang's `ResolvingUnmanagedDll` handler only notes
the miss; it never answers or throws, so a handler your application registers still runs.

## Lifetime

Dispose everything, children before the objects they came from; `using` declarations in creation
order do exactly that:

```csharp
using var global  = SlangGlobalSession.Create();
using var session = global.CreateSession(options);
using var module  = session.LoadModule("surface");
using var entry   = module.FindEntryPoint("fragmentMain");
using var program = session.Link(module, entry);
```

- **A parent refuses `Dispose` while a child lives.** Disposing a session while a module or program
  from it is alive throws `InvalidOperationException` naming how many, and the session stays alive
  and usable. `LiveChildren` says how many there are. The children are the sessions of a global
  session, the modules and programs of a session, the entry points of a module, and the code
  blobs, metadata and compile results of a program. Each wrapper also holds a native reference on
  everything above it, because Slang does not on its own (`IModule` does *not* retain `ISession`),
  so no order can destroy an object under a live one.
- **Reflection objects borrow.** A `SlangTypeLayout` or any other reflection object from
  `GetLayout(targetIndex)` throws `ObjectDisposedException` once its program is disposed; there is nothing to
  dispose on it.
- **Double dispose is a no-op**, including concurrently.
- **Use after dispose throws** `ObjectDisposedException` rather than dereferencing.
- **Forgetting to dispose leaks** until process exit — it does not corrupt. A forgotten child keeps
  its parent from disposing, which leaks both. There is deliberately no finalizer: the GC finalizes
  in arbitrary order, and Slang's objects form an ownership hierarchy it knows nothing about, so a
  finalizer could release a module into a session whose allocator has gone.
- **The native pointer** of every wrapper is `NativeHandle`, for calling a vtable method of the
  generated structs in `SharpSlang.Native` that the binding has no managed form for. Last resort:
  the binding sees none of those calls.
- A `ProgramLayout` outlives all of it. That is the point of a snapshot.

## Threads

**A `SlangGlobalSession` and everything made from it belong to one thread at a time.** This is
Slang's rule, not a limitation of the binding — `slang.h` says a global session "is currently *not*
thread-safe" and that it "and the objects created from it should be externally synchronized when
shared across threads".

Sharing one across threads without a lock has been measured doing four different things: an access
violation inside `loadModuleFromSource`, a clean `SlangException` out of one thread while the others
carried on, once nothing at all, and once **five of eight threads returning success with SPIR-V
that differed from a serial compile**.

**Do not count on the crash to tell you.** The access violation stops the cook, which is the outcome
you want. The `SlangException` says `load module 'x' failed: SLANG_FAIL`, and that is
indistinguishable from a shader that genuinely does not compile: a cooker that logs a per-shader
failure and keeps going will blame the file, ship the rest of the batch, and blame a different file
next time. Getting this wrong does not reliably announce itself.

The last outcome is the unrecoverable one: the shader compiles, nothing is reported, and different
bytes ship. So there is no safe way to share a global session without a lock, and no test pins any
outcome of doing it, because no outcome holds on every run. Use one of the two patterns below.

### Cooking on all your cores

**One global session per worker thread.** `slang.h`: "Distinct global sessions may be used from
different threads in parallel." No locks anywhere, and each thread's output is byte-identical to a
serial compile.

```csharp
var shaders = new ConcurrentQueue<string>(work);

Parallel.For(0, Environment.ProcessorCount, _ =>
{
    // One per worker, created once and reused for every shader that worker takes.
    using var global = SlangGlobalSession.Create();
    using var session = global.CreateSession(options);

    while (shaders.TryDequeue(out var name))
    {
        using var module = session.LoadModule(name);
        // ... link, GetTargetCode, write the cooked asset
    }
});
```

The cost is that a global session amortizes Slang's standard-library load and this pays for it once
per worker — **about 80 ms each**, measured on a developer machine. Sixteen workers is a little over
a second, once, which is nothing against a cook of any size. Create it *outside* the work loop and
this is the pattern to use.

### If you cannot afford a global session per thread

Serialize the front end and parallelize the back end. `slang.h` marks this **experimental**: once a
component type "has been fully specialized and linked", `getTargetCode`, `getEntryPointCode`,
`getTargetMetadata`, `getEntryPointMetadata` and `getResultAsFileSystem` support "concurrent backend
code generation, including from multiple threads compiling different linked `IComponentType`
instances", while "front end operations such as loading modules, specialization, and linking still
require external synchronization".

```csharp
var programs = new List<LinkedProgram>();
lock (gate)                                     // front end: one at a time
{
    foreach (var name in work)
        programs.Add(Link(session, session.LoadModule(name)));
}

Parallel.ForEach(programs, p =>                 // back end: parallel
{
    using var code = p.GetTargetCode(0);
    Write(code.ToArray());
});
```

Both patterns are measured on every platform in CI, byte-compared against a serial baseline, by
`Threads_with_their_own_global_session_agree_with_a_serial_compile` and
`The_back_end_may_be_parallelised_once_the_front_end_has_finished`.

### Two things that are process-global

- **`SlangDiagnostics.Policy` and `SlangDiagnostics.Handler` are static.** Slang's diagnostics are
  per-call with no session to hang a policy off, so redirecting them is necessarily process-wide.
  Set them once at startup. Changing either while other threads are compiling changes it for them
  too.
- **A `ProgramLayout` is immutable managed data** and is safe to read from any number of threads,
  with no lock and no relationship to the objects it came from. That is what the snapshot is for.

## What allocates

Two halves, and they allocate differently on purpose.

**Once per shader, in the cooker or at load:** compiling, reflecting, baking, reading a package and
projecting it. All of it builds trees of records and lists of descs, and all of it is garbage you
pay once. Measured on a two-stage shader with five descriptors: reading a package parses about
100 KB, and `ToNri` allocates about 5 KB.

**After load, nothing.** Every property and indexer on a projection, and every lookup on it —
`Range(name)`, `Set(space)` and `Stage(name)` — allocates zero
bytes per call, whether the projection was computed with `ToNri` or read back from the package with
`ReadNriProjection`, and `AllocationTests` measures that with `GC.GetAllocatedBytesForCurrentThread` so
it stays zero. Cache the results anyway: a lookup by name is still a string comparison per range,
and what a renderer wants per draw is the set index and the range index, which are plain integers
on the projected records.

The same holds on Vulkan and on D3D12. The NRI projection is one object whichever backend consumes
it, and the DXIL build differs only in what was baked.

**A whole frame, measured.** SharpNRI measures its own per-frame calls at zero on NRI's NONE
backend, and the lookups above are zero one at a time, but the frame an application writes is the two
together, and `AllocationTests` measures that as well: a compute frame driven purely through an
`NriPipelineProjection`, with the sets allocated into an array it owns by the span overload and
bound by `SetIndex`, every range written by `RangeIndex`, three ranges found by name, root constants
set by `Index` from a struct, the group count read from `ThreadGroupSize`, then submit and wait. It
allocates 0 bytes over 300 frames after one warm-up frame. Planted in it, the array-returning
`AllocateDescriptorSets` cost 40 bytes per set per frame and a `foreach` over `DescriptorSets` and
`Ranges` 40 per enumerator it boxed; the one-buffer `queue.Submit(cmd, fence, value)` costs nothing,
like the span form. It runs where the NRI device tests do, on win-x64 and linux-x64.

## Traps worth knowing

Each of these was a real defect, found by measurement, and is handled now; the table is so you
recognise the shape if you meet a cousin of one. Symptom first, because that is what you will see.
The section column says where the guide covers it.

| Symptom | Cause | Section |
|---|---|---|
| `vkCreateGraphicsPipelines` cannot find the entry point by its function name | Slang names the entry point of every per-entry-point module `main`. Use `BakedEntryPoint.ModuleEntryPointName`, which is read from the module, never the Slang function name. | [Baking and loading](#baking-and-loading) |
| Vertex attributes after a matrix read garbage | A `float4x4` input takes four locations. Locations come from the offsets Slang reports, never from counting fields. | [Projecting to NRI](#projecting-to-nri) |
| A `float3x3` in a constant buffer reads skewed | It is 48 bytes, not 36: rows on a 16-byte stride. Use `MatrixLayout.Stride` and `ComponentOffset`. | [Filling a uniform buffer](#filling-a-uniform-buffer) |
| The module says `ColMajor` where reflection says `ROW_MAJOR` | Same bytes, opposite vocabulary: HLSL writes rows by columns, SPIR-V's `OpTypeMatrix` is a list of columns. Read `Mode` and `Stride`; ignore the decoration. | [Filling a uniform buffer](#filling-a-uniform-buffer) |
| An offset or size is about 18 quintillion | `CategorySize.Unknown` is `ulong.MaxValue - 1`: Slang's "I do not know", for anything sized by a specialization constant. Check `IsKnown` / `IsUniformOffsetKnown` before arithmetic. | [Filling a uniform buffer](#filling-a-uniform-buffer) |
| A workgroup size of `0`, or a divide by zero dispatching | The dimension is a specialization constant. Check `ThreadGroupSize.IsSpecialized`, and resolve it against the values you supply. | [Compute and dispatch](#compute-and-dispatch) |
| A `double3` or `double4` vertex input is refused | NRI has no 64-bit vertex format. Use `float`. | [Projecting to NRI](#projecting-to-nri) |
| Reflecting a shader throws `NotSupportedException` naming an array | A resource array sized by a specialization constant (`Texture2D t[kCount]`): its descriptor count is unknown until specialization, so it cannot work on Vulkan, where `descriptorCount` is fixed first. Do not write one. | [Reflecting](#reflecting) |
| The descriptor set layout is short two storage buffers | An `AppendStructuredBuffer` or `ConsumeStructuredBuffer` costs two descriptors: Slang adds a counter buffer, a binding named `counter` that is absent from `Parameters`. Build layouts from `DescriptorSets`, and pair counters with `CounterBinding`: with both kinds in one shader the two counters have the same name. | [Reflecting](#reflecting) |
| A descriptor range with a null name | Loose global uniforms (`uniform float4 gTint;` at file scope) become a constant buffer nobody declared. Check `DescriptorRange.IsImplicitGlobalBuffer`, and `ProgramLayout.GlobalConstantBufferSize` for its size. | [Reflecting](#reflecting) |
| Two option sets emit identical code under different `GetEntryPointIdentityHash` values | The hash follows the source and the compile options, not the code: naming the default optimisation level explicitly changes it. Fine as a conservative cache key; hash `GetEntryPointCodeBytes` to answer "same code". | [Linking with options](#linking-with-options) |
| A variable-count descriptor binding is refused by the device | `VARIABLE_SIZED_ARRAY` (`VARIABLE_DESCRIPTOR_COUNT` on Vulkan) is legal only on a set's highest-numbered binding, and Slang does not put the unbounded array last. `PARTIALLY_BOUND` with a fixed cap is legal anywhere. | [Projecting to NRI](#projecting-to-nri) |
| A shader using `sample` interpolation is refused | Since Slang 2026.21 the module declares `SampleRateShading`, so the device must enable `sampleRateShading` (2026.14.1 emitted a module spirv-val rejected). | [Projecting to NRI](#projecting-to-nri) |
| `ParameterBlocksUseRegisterSpaces` changes nothing | It is byte-for-byte inert on SPIR-V: a `ParameterBlock` takes a space of its own either way. | [Reflecting](#reflecting) |
| A cook fails a different shader each time with `SLANG_FAIL`, and each passes alone; or ships different bytes with no symptom at all | One global session shared across threads. It sometimes fails as `SLANG_FAIL` on one module instead of crashing, which a per-shader error log blames on the file, and has been measured returning success with different SPIR-V. Give each thread its own global session, or lock. | [Threads](#threads) |
| `vkCreateShaderModule` reports a structure member overlapping the one before it | The shader was compiled by Slang's own release with `-fvk-use-dx-layout`, and a member sits in the padding of a `row_major` matrix's last row. Put the matrix last, or before a member that starts a register. | [Generating C#](#generating-c) |
| Uniform offsets differ between the Vulkan and the D3D12 build of one shader | Offsets are per target: std140 over-aligns a struct member and rounds its size up where D3D packing does neither (byte 32 on Vulkan, 24 on D3D, same source). Reflect against the target you run on; a baked layout belongs to its target. | [Targeting D3D12](#targeting-d3d12) |
| An inline `RayQuery` cannot be told to use opacity micromaps (`RayQuery<flags, RAYQUERY_FLAG_ALLOW_OPACITY_MICROMAPS>`: too many arguments) | `RayQuery` takes ray flags only. SharpSlang's compiler carries Slang's proposed form: `RayQuery<RAY_FLAG_NONE, RayQueryFeatures<RayQueryOpacityMicroMaps>>`, which declares `OpacityMicromapIdKHR` on the SPIR-V entry point and needs shader model 6.9 (`sm_6_9`) for HLSL and DXIL. Slang's own release refuses it; there, ask for micromaps through a ray-tracing pipeline's flag. | [Compiling](#compiling) |
| `FindEntryPoint(name)` finds nothing and `EntryPointCount` is 0 | The function has no `[shader("...")]` attribute, so Slang does not know its stage. Use the overload taking a `SlangStage`. | [Compiling](#compiling) |
| SPIR-V larger than expected, with error E00100 on a session's first compile and nothing after | `slang-glslang` (where `spirv-opt` lives) is missing beside the compiler, so the module is not optimised. `RequireSpirvOptimizer` (on by default) refuses at session creation instead. | [Diagnostics](#diagnostics) |
| `vkCreateShaderModule` fails with nothing useful on an older device | The SPIR-V version defaults to 1.5 when unset; Vulkan 1.1 accepts at most 1.3. Pin `SpirvVersion`. | [Compiling](#compiling) |
| A link option has no effect | Not every option applies at link time, and Slang does not say which: `Optimization` and `FloatingPointMode` do; `VulkanUseEntryPointName`, `Capability` and `Profile` belong in the session or target description. | [Linking with options](#linking-with-options) |
| A function found by name appears to take no parameters | It is overloaded: `FindFunction` returns one function with `IsOverloaded` set and an empty signature. Check `IsOverloaded` before `Parameters`. | [Reading a shader's functions](#reading-a-shaders-functions) |
| `InvalidOperationException` from `Dispose` | Something created from the object is still alive: a module of a session, an entry point of a module, a code blob of a program, a session still using a `SlangFileSystem`. Dispose it first; `using` declarations in creation order do it. | [Lifetime](#lifetime) |
| A DXIL build compiles for an older shader model than expected, or a mesh or ray-tracing stage fails for DXIL | No `Profile` named: SharpSlang sets none, and Slang picks (6.0 for a compute shader). Name `sm_6_5`. | [Targeting D3D12](#targeting-d3d12) |
| `ReadNriProjection` says to rebake | The package was projected against another `SharpNRI.Descs`, whose values the section stores. Rebake with this one. | [Projecting to NRI](#projecting-to-nri) |
| `import slang.neural` fails with `E00104` "is an experimental module" | Slang declares every standard module experimental. Set `SessionOptions.ExperimentalFeatures`. `E00001` "cannot open file" instead means the module folder is not beside the loaded compiler. | [Compiling](#compiling) |
| A second module from source fails with "assert failure: ... The key already exists in Dictionary." | Its path is one the session already loaded a module from. Give each module its own path. | [Compiling](#compiling) |
| Build error `SHARPSLANG011` | The project restores another `Microsoft.Direct3D.DXC` than `SharpSlang.Dxc` copies from, usually through a direct reference of its own. Drop it or match the version. | [Targeting D3D12](#targeting-d3d12) |
| `RenameEntryPoint` throws `InvalidOperationException` on a composite | The composite holds more or fewer than one entry point; Slang itself would wrap it and succeed. Rename the entry point, then compose. | [Tools, editors and pipelines](#tools-editors-and-pipelines) |
| A loader set with `SetSharedLibraryLoader` is never asked for spirv-opt | `RequireSpirvOptimizer` loaded it while the global session was created. Create it with that check off. | [Tools, editors and pipelines](#tools-editors-and-pipelines) || `SlangVersionMismatchException` after a version bump | The previous release is still staged in `runtimes/` (git-ignored). Fetch the pinned payload again. | [The payload has to be the pinned one](#the-payload-has-to-be-the-pinned-one) |
| `SlangVersionMismatchException` naming `SharpSlang.Descs`, or build error `SHARPSLANG005` | A direct `SharpSlang.Descs` reference at another version than `SharpSlang` depends on; NuGet only warns (NU1608). Drop the reference or match the version. | [The two halves](#the-two-halves) |
| A hash over a baked layout differs between platforms | It does not: `ProgramLayout.ToJson` writes `\n` on every platform on purpose, so the layout is portable. The SPIR-V beside it carries the row above. | [Baking and loading](#baking-and-loading) |

Reflection reports what Slang says. Where reflection and the emitted module disagreed, the module
won, and the rows above are what came of it.
