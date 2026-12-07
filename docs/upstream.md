# Upstream reports

Every Slang defect this repository has found, as report text in Slang's terms, and what became of
it. Nothing here has been posted: filing is the repository owner's decision, made on the exact text.
Where the binding is built around a defect, `AGENTS.md` (Oddities and caveats) says how; the "U"
numbers match.

Each report names the Slang version it was measured against, and the registry's `verified` column
the version each entry was last checked on; line numbers are that version's.

**The index below is the registry**, generated from `docs/upstream.json`, the single source of truth
(`pwsh tools/ci/patch-registry.ps1 -Write`; lint fails when they differ): per defect the area, the
kind, the patch in `patches/` that carries the fix, the test that holds it, the state and the
version last verified. The states are listed in `AGENTS.md` (Patches). A patch reaches only a
payload built from source, which is what a release packs; Slang's own release archive carries none.
<!-- patch-registry:begin (generated from docs/upstream.json by tools/ci/patch-registry.ps1 -Write; do not edit) -->
| # | Defect | Area | Kind | Patch | Test | State | Upstream | Verified |
|---|---|---|---|---|---|---|---|---|
| U1 | `spReflectionType_GetElementCount` / `GetSpecializedElementCount` crash on an array sized by a link-time constant | reflection | Slang defect | `0002-element-count-of-a-specialization-sized-array.patch` | `ProberTests.The_element_count_of_a_specialization_sized_array_is_unknown` | patched |  | v2026.23.1 |
| U2 | `getBindingRangeCount` throws a C++ exception through `extern "C"` for a resource array sized by a link-time constant | reflection | Slang defect | `0003-binding-ranges-of-a-specialization-sized-array.patch` | `ProberTests.A_specialization_sized_resource_array_has_binding_ranges_of_unknown_count` | patched |  | v2026.23.1 |
| U3 | `spReflection_specializeGeneric` access-violates on a mismatched argument list | reflection | Slang defect | `0004-specialize-generic-mismatched-arguments.patch` | `ProberTests.A_mismatched_generic_argument_list_is_refused_with_a_diagnostic` | patched |  | v2026.23.1 |
| U4 | `spReflection_specializeType` on a non-generic type segfaults on Linux (an assert that removes its own check) | reflection | Slang defect | `0001-specialize-type-diagnose-argument-count.patch` | `ProberTests.Specializing_a_non_generic_type_is_refused_with_a_diagnostic` | patched |  | v2026.23.1 |
| U5 | A constant buffer whose block holds only link-time-sized arrays gets no binding, and its SPIR-V fails validation | reflection | Slang defect | `0016-specialization-sized-constant-buffer-binding.patch` | `UnknownSizeTests.A_buffer_with_no_fixed_size_keeps_its_binding` | patched |  | v2026.23.1 |
| U6 | A 64-bit 3/4-component vertex input is given one location; Vulkan requires two | SPIR-V | Slang defect | `0014-wide-vertex-input-two-locations.patch` | `NriValidationTests.A_wide_64_bit_vertex_input_is_given_two_locations` | patched | [#13427](https://github.com/shader-slang/slang/issues/13427) | v2026.23.1 |
| U7 | `sample` interpolation without `SampleRateShading` (reported by others as #12441) | SPIR-V | Slang defect |  | `ModuleAgreementTests.The_sample_interpolation_modifier_declares_SampleRateShading` | fixed upstream in v2026.21 |  | v2026.21 |
| U8 | `float4x4` vertex input with a member `Offset` decoration | SPIR-V | Slang defect |  | `ModuleAgreementTests.A_matrix_vertex_input_carries_no_member_Offset` | fixed upstream in v2026.21 |  | v2026.21 |
| U9 | Without `slang-glslang`, only a session's first optimized SPIR-V compile reports that spirv-opt is missing | diagnostics | Slang defect |  | `ProberTests.Without_the_optimiser_only_a_sessions_first_compile_reports_it` | known issue: Slang reports the missing optimizer as an error by design (#11797), once per session because the failed load is remembered; the binding's RequireSpirvOptimizer default refuses such a session (owner decision, 2026-11-22: the patch made it a warning, against that design) |  | v2026.21 |
| U10 | Windows: Slang looks for its companion libraries by Windows' default search, not in its own directory | loading | not a defect |  | `ProberTests.Without_the_bindings_preload_Slang_does_not_look_beside_itself_on_Windows` | known issue: by design: a host that loads Slang from another directory registers it (AddDllDirectory, as slangpy does; #7535); the binding preloads the companions (owner decision, 2026-11-22) |  | v2026.21 |
| U11 | Two public functions have C++ linkage | API header | Slang defect |  | `NativeExportTests.No_entry_point_is_bound_by_a_C_plus_plus_mangling` | not patchable: the fix gives both functions C linkage, which renames their exported symbols and breaks every C++ binary linked against them; keeping the old mangled export beside a C one needs a second declaration of the same name with another linkage, which C++ does not allow in one program without linker aliasing |  | v2026.21 |
| U12 | `ISession::loadModule*` returns a borrowed reference; the header does not say so | API header | Slang documentation defect | `0007-document-loaded-module-ownership.patch` | `HeaderDocumentationTests.The_header_says_a_loaded_module_is_owned_by_the_session` | patched |  | v2026.23.1 |
| U13 | Releasing a session's last reference from `~Linkage` destroys the global session inside it | lifetime | Slang defect |  | `LifetimeTests.The_global_session_is_never_destroyed_from_inside_the_linkage` | known issue: macOS only and last measured on v2026.14.1; re-measuring needs a Mac; left to Slang (owner decision) |  | v2026.14.1 |
| U14 | `isBinaryModuleUpToDate` answers from the session's file cache | modules | Slang defect |  | `ModuleSerializationTests.The_staleness_check_answers_from_the_sessions_file_cache_not_from_disk` | known issue: only the session that loaded the source answers from its cache, and the fix re-read every dependency on every check, each module load under UseUpToDateBinaryModule included; ask a new session (owner decision, 2026-11-22) |  | v2026.21 |
| U15 | Reflection queries that answer nothing, and facts reflection does not carry | reflection | Slang defect |  | `SecondOpinionTests.The_calls_that_report_nothing_are_pinned_reporting_nothing` | known issue: small reflection gaps, several possibly by design, each answered by another route the binding reads; the one with a clear defect, the parameter block's space offset, is U33 and patched (owner decision: the moderate and large defects patched, the rest known issues) |  | v2026.21 |
| U16 | `linkWithOptions` silently ignores most compiler options | linking | Slang defect |  | `EntryPointNameTests.The_same_option_at_link_time_does_nothing` | known issue: which options a link should apply or refuse is Slang's to design; the binding types the link options that take effect (LinkTimeOptions), and the layout options go to the session or target (owner decision, 2026-11-22) |  | v2026.21 |
| U17 | SPIR-V for `SV_VertexID` differs between x86-64 and aarch64 builds | SPIR-V | Slang defect | `0021-vertex-id-loads-in-source-order.patch` | `SpirvDigestTests.SV_VertexID_builtins_are_numbered_in_source_order` | patched |  | v2026.23.1 |
| U18 | GLSL: a hull shader's patch-constant function returns its struct with a bare `return;` | GLSL | Slang defect | `0009-glsl-patch-constant-function-void.patch` | `TargetValidationTests.A_hull_shaders_patch_constant_function_returns_void_in_glsl` | patched | [#14335](https://github.com/shader-slang/slang/issues/14335) | v2026.23.1 |
| U19 | GLSL: a domain shader's per-vertex input is sized by the patch, which GLSL forbids | GLSL | Slang defect | `0010-glsl-domain-input-unsized.patch` | `TargetValidationTests.A_domain_shaders_patch_input_compiles_as_glsl` | patched | [#14335](https://github.com/shader-slang/slang/issues/14335) | v2026.23.1 |
| U20 | WGSL: a `const` is initialised from an `override` | WGSL | Slang defect | `0012-wgsl-override-not-const.patch` | `TargetValidationTests.A_value_computed_from_a_specialization_constant_is_not_a_wgsl_const` | patched | [#14285](https://github.com/shader-slang/slang/issues/14285) | v2026.23.1 |
| U21 | WGSL: a matrix vertex input is written at one `@location` | WGSL | Slang defect |  | `TargetValidationTests.Wgsl_passes_naga` | known issue: the fix splits a matrix vertex input into one location per column and reassembles it, a varying-legalization feature (the TODO at slang-ir-legalize-varying-params.cpp:880); left to Slang (owner decision) | [#13736](https://github.com/shader-slang/slang/issues/13736) | v2026.21 |
| U22 | WGSL: arrays of textures and samplers are written as `binding_array` with no `enable` | WGSL | Slang defect |  | `TargetValidationTests.Wgsl_passes_naga` | not patchable: binding_array is not in the WGSL specification; naga takes it behind enable wgpu_binding_array and Tint behind requires sized_binding_array, so no one text is valid for both, and choosing a WGSL dialect is a Slang design decision (Slang #13914 proposes one) | [#13708](https://github.com/shader-slang/slang/issues/13708), [#13914](https://github.com/shader-slang/slang/issues/13914) | v2026.21 |
| U23 | An internal error where a diagnostic belongs: double on WGSL and Metal, varyings on CPU and CUDA | diagnostics | Slang defect |  | `TargetValidationTests.A_construct_the_target_cannot_express_ends_in_an_internal_error` | known issue: Slang's maintainers chose the capability system for it (#10232), not a diagnostic at emit; the compile still fails, with an internal error code (owner decision, 2026-11-22) | [#10232](https://github.com/shader-slang/slang/issues/10232) | v2026.21 |
| U24 | C++: the prelude has no vector arithmetic or comparison for `half` | C++ | Slang defect | `0011-cpp-prelude-half-vector-ops.patch` | `TargetValidationTests.Half_vector_arithmetic_and_comparison_compile_as_cpp` | patched | [#14037](https://github.com/shader-slang/slang/issues/14037), [#14194](https://github.com/shader-slang/slang/issues/14194) | v2026.23.1 |
| U25 | WGSL: 64-bit integers are written as `u64`, which WGSL does not have | WGSL | Slang defect |  | `TargetValidationTests.Slang_compute_corpus_wgsl_passes_naga` | not patchable: WGSL has no 64-bit integer; diagnosing u64 breaks the naga users Slang emits it for, and keeping it breaks Tint, so the fix is the WGSL dialect choice Slang #13914 proposes, which is the maintainers' design decision | [#13914](https://github.com/shader-slang/slang/issues/13914) | v2026.21 |
| U26 | Metal: a texture read is called with an overload Metal does not declare | Metal | Slang defect |  | `TargetValidationTests.Metal_compiles_to_air` | known issue: a Metal texture read overload; measured only on the macos-15 runner, the fix needs Metal-side investigation; left to Slang (owner decision) |  | v2026.21 |
| U27 | Metal: an unbounded resource array is written as a flexible array member | Metal | Slang defect |  | `TargetValidationTests.Metal_compiles_to_air` | known issue: unbounded resource arrays need Metal argument buffers, a feature (Slang #11970); left to Slang (owner decision) | [#11970](https://github.com/shader-slang/slang/issues/11970) | v2026.21 |
| U28 | Metal: a matrix vertex input at one `[[attribute]]` | Metal | Slang defect |  | `TargetValidationTests.Metal_compiles_to_air` | known issue: the same matrix-varying feature as U21, for Metal; left to Slang (owner decision) |  | v2026.21 |
| U29 | Metal: an array of device pointers as a kernel input | Metal | Slang defect |  | `TargetValidationTests.Slang_compute_corpus_metal_compiles_to_air` | known issue: device-pointer arrays as kernel inputs need an argument-buffer lowering, a feature; left to Slang (owner decision) |  | v2026.21 |
| U30 | A component type linked a second time ignores the second link's options | linking | Slang defect | `0008-link-with-options-owns-its-options.patch` | `CompositeTests.A_composite_linked_a_second_time_emits_what_its_second_links_options_say` | patched |  | v2026.23.1 |
| U31 | A second module loaded from source at an already-used path ends in an internal assert | diagnostics | Slang defect | `0005-module-path-already-loaded.patch` | `CompilationTests.A_second_module_from_source_at_the_same_path_is_diagnosed_naming_the_path` | patched |  | v2026.23.1 |
| U32 | C++: an append or consume structured buffer ends in an internal error | C++ output | Slang defect | `0020-cpp-append-consume-counter.patch` | `TargetValidationTests.Append_and_consume_buffers_compile_as_cpp` | patched | [#14192](https://github.com/shader-slang/slang/issues/14192) | v2026.23.1 |
| U33 | A top-level parameter block's sub-object range reports space offset 0 | reflection | Slang defect | `0019-parameter-block-space-offset.patch` | `SecondOpinionTests.A_top_level_parameter_blocks_sub_object_range_reports_its_space` | patched |  | v2026.23.1 |
| U34 | GLSL: the tessellation stages declare no `layout(vertices = N) out` or input primitive | GLSL output | Slang defect | `0022-glsl-tessellation-layouts.patch` | `TargetValidationTests.The_tessellation_stages_declare_their_glsl_layouts` | patched |  | v2026.23.1 |
| U35 | GLSL: a hull shader's per-vertex output is indexed with `uint(gl_InvocationID)` | GLSL output | Slang defect | `0023-glsl-hull-output-invocation-id.patch` | `TargetValidationTests.The_hull_shader_compiles_as_glsl` | patched |  | v2026.23.1 |
| U36 | A standard module records its source as a path relative to Slang's build tree, resolved from wherever the module is loaded | modules | Slang defect |  |  | known issue: the stray file is only named among the dependency files, never read: a broken one there leaves the compile unchanged; the fix is in how Slang compiles the standard modules (owner decision: the moderate and large defects patched, the rest known issues) |  | v2026.21 |
| U37 | `-fvk-use-dx-layout` emits an invalid module for a row-major matrix with a member packed into its last row's padding | SPIR-V | Slang defect | `0024-dx-layout-matrix-padding.patch` | `TargetValidationTests.A_member_packed_after_a_row_major_matrix_is_valid_under_dx_layout` | patched |  | v2026.23.1 |
| U38 | Compiling an entry point that calls another entry point ends the process | SPIR-V | Slang defect | `0025-called-entry-point.patch` | `ProberTests.An_entry_point_that_calls_another_compiles` | patched | [#12392](https://github.com/shader-slang/slang/issues/12392) | v2026.23.1 |
| U39 | An inline ray query cannot opt into opacity micromaps | SPIR-V | Slang defect | `0026-ray-query-opacity-micromaps.patch` | `TargetValidationTests.An_inline_ray_query_opts_into_opacity_micromaps` | patched | [#13438](https://github.com/shader-slang/slang/issues/13438), [#14644](https://github.com/shader-slang/slang/issues/14644) | v2026.23.1 |
<!-- patch-registry:end -->

Related upstream items found while checking whether these were known: the layout-query robustness
work [#8964](https://github.com/shader-slang/slang/issues/8964),
[#8965](https://github.com/shader-slang/slang/issues/8965) ("make sure that all the errors we
encounter while calculating layouts are fully propagated to the user rather than crashing or being
asserted on"), [#9045](https://github.com/shader-slang/slang/issues/9045) and
[#9046](https://github.com/shader-slang/slang/issues/9046), all closed 2025-11-25; U1 and U2 are on
paths that work did not reach. [#12360](https://github.com/shader-slang/slang/issues/12360) is an
access violation specializing a generic method through a different path than U3. Searches of the
tracker for the calls in U1-U4 and for U6's construct and VUID found nothing (2026-08-10, v2026.14.1);
repeat them before filing.

Every repro below compiles the shader shown through the ordinary API: `slang_createGlobalSession2`,
`createSession` with one SPIR-V target (unless stated), `loadModuleFromSourceString`,
`findEntryPointByName`, `createCompositeComponentType`, `link`, then `getLayout(0)`.

---

## U1 — Element count of an array sized by a link-time constant crashes

**Observed.** For an array whose length is a specialization constant, both
`spReflectionType_GetElementCount` and `spReflectionType_GetSpecializedElementCount` end the
process: an access violation on Windows (surfacing as a structured exception), an abort on Linux.
`slangc -reflection-json` on the same shader dies the same way (exit `0xC0000409` on Windows,
v2026.14.1), and `slangc -target spirv` compiles it.

**Expected.** `slang.h:2633-2642` documents `TypeReflection::getElementCount`, which forwards to
`spReflectionType_GetSpecializedElementCount`: "Returns `SLANG_UNKNOWN_SIZE` when size depends on
unresolved generic parameters or link-time constants." `slang-deprecated.h:478-479` says
`spReflectionType_GetElementCount` returns zero when the size cannot be statically computed. The
size queries on the same array already return `SLANG_UNKNOWN_SIZE` (`GetSize(UNIFORM)` and the next
field's offset are `0xFFFFFFFFFFFFFFFE`), so only the element-count path is unhandled.

**Cause.** `spReflectionType_GetSpecializedElementCount` (`source/slang/slang-reflection-api.cpp`)
ends with

```cpp
return isUnsized                       ? 0
       : elementCount->isLinkTimeVal() ? SLANG_UNKNOWN_SIZE
                                       : (size_t)getIntVal(elementCount);   // 653-655
```

The length of an array sized by a specialization constant is a `DeclRefIntVal` that is not a
link-time value (`DeclRefIntVal::_isLinkTimeValOverride` checks for `extern`), and `tryFoldIntVal`
does not fold it, so `getIntVal` is reached; `getIntVal` of anything but a `ConstantIntVal` is
`SLANG_UNEXPECTED` (`source/slang/slang-syntax.cpp:898-905`), and the `Slang::InternalError` leaves
the `extern "C"` function. The size and offset paths were fixed by the #9045 work and this one was
not.

**Fix.** Return the value of a `ConstantIntVal` and `SLANG_UNKNOWN_SIZE` for any other length, the
answer a link-time constant already gets. Every count returned before is returned unchanged; only
the lengths that threw now report `SLANG_UNKNOWN_SIZE`. Regression test:
`tools/slang-unit-test/unit-test-specialization-sized-array-reflection.cpp`. Carried as
`patches/0002-element-count-of-a-specialization-sized-array.patch`.

**Measurement.** v2026.21, all four platforms: the call ends the process (non-zero exit; the type
reports `SLANG_TYPE_KIND_ARRAY` before the call); on win-x64 the exception surfaces as a structured
exception. With the fix, both calls return `0xFFFFFFFFFFFFFFFE` (win-x64 with MSVC, linux-x64 with
GCC 13.3, the tag built from source).

**Repro.**

```hlsl
[vk::constant_id(0)] const int kSeCount = 3;
struct SeBlock { float4 seItems[kSeCount]; float seTail; };
ConstantBuffer<SeBlock> seBuffer;

[shader("fragment")]
float4 seFragment() : SV_Target { return seBuffer.seItems[0] + seBuffer.seTail; }
```

```cpp
auto* type  = spReflection_FindTypeByName(layout, "SeBlock");
auto* field = spReflectionType_GetFieldByIndex(type, 0);
auto* array = spReflectionVariable_GetType(field);         // kind == SLANG_TYPE_KIND_ARRAY
spReflectionType_GetSpecializedElementCount(array, layout); // crashes; so does GetElementCount(array)
```

## U2 — `getBindingRangeCount` throws through `extern "C"` for a link-time-sized resource array

**Observed.** A resource array whose length is a specialization constant makes
`spReflectionTypeLayout_getBindingRangeCount` on the global scope throw `Slang::InternalError`
out of the C API. On Windows SEH carries it to the caller as a structured exception; on Linux and
macOS nothing can catch it and the process terminates: SIGABRT, exit 134, "terminate called after
throwing an instance of 'Slang::InternalError'" (linux-x64), "libc++abi: terminating due to uncaught
exception of type Slang::InternalError" (osx-arm64). `slangc -reflection-json` dies on the same
shader (`0xC0000409`, Windows, v2026.14.1); `slangc -target spirv` compiles it.

**Expected.** An error reported through the API (a failure result or a diagnostic), as #8965 set out
for layout queries; or, since the binding-range count of such an array is not known before
specialization, `SLANG_UNKNOWN_SIZE` where a count is asked for.

**Why it matters.** Nothing distinguishes the shader before the call: every query that does not
crash answers exactly as for a fixed-size array (same categories, `DESCRIPTOR_TABLE_SLOT` 1,
stride 0, alignment, `genericParamIndex` -1), so a host cannot guard it. A batch reflection on Linux
loses the process where Windows loses one shader.

**Cause.** `ExtendedTypeLayoutContext::addRangesRec` (`source/slang/slang-reflection-api.cpp`),
which builds the binding ranges every binding-range query reports, multiplies an array element's
ranges by the array's length:

```cpp
if (arrayType->isUnsized())
    elementCount = LayoutSize::infinite();
else if (arrayType->getElementCount()->isLinkTimeVal())
    elementCount = LayoutSize::invalid();
else
    elementCount = LayoutSize::RawValue(getIntVal(arrayType->getElementCount()));   // 2146
```

A length that is a specialization constant is neither a link-time value nor a `ConstantIntVal`, so
`getIntVal` raises `SLANG_UNEXPECTED` (`source/slang/slang-syntax.cpp:898-905`), as in U1. The
array's own layout already treats every length that is not a `ConstantIntVal` as unknown
(`GetElementCount`, `source/slang/slang-type-layout.cpp:3085-3128`).

**Fix.** Take the length of a `ConstantIntVal` and `LayoutSize::invalid()` for any other, as the
link-time case already did, so the binding range is reported with a binding count of
`SLANG_UNKNOWN_SIZE`. A constant length, an unsized array and a link-time length give the ranges
they gave before. Regression test:
`tools/slang-unit-test/unit-test-specialization-sized-resource-array-reflection.cpp`. Carried as
`patches/0003-binding-ranges-of-a-specialization-sized-array.patch`.

**Measurement.** v2026.21, all four platforms, through a child process. With the fix: two binding
ranges, the texture array's binding count `SLANG_UNKNOWN_SIZE` and the sampler's 1 (win-x64 with
MSVC, linux-x64 with GCC 13.3, the tag built from source).

**Repro.**

```hlsl
[vk::constant_id(0)] const int kCascades = 4;

Texture2D    scArray[kCascades];
SamplerState scSampler;

[shader("fragment")]
float4 scFragment() : SV_Target { return scArray[0].Sample(scSampler, 0); }
```

```cpp
auto* scope = spReflection_getGlobalParamsTypeLayout(layout);
spReflectionTypeLayout_getBindingRangeCount(scope);   // throws Slang::InternalError
```

## U3 — `spReflection_specializeGeneric` access-violates on a mismatched argument list

**Observed.** Given a generic with one type parameter, `spReflection_specializeGeneric` with an
integer argument, or with two type arguments, access-violates on Windows and Linux (x86-64 and
aarch64). On macOS (arm64) the same calls report `error[E30060]: expected a type` and
`too many arguments` respectively, and return a **non-null** generic alongside the error.

**Expected.** The macOS behaviour minus the non-null result: a diagnostic and null, on every
platform. The diagnostic path exists; Windows and Linux do not reach it.

**Measurement.** v2026.21, all four platforms, through a child process. The argument structs were
checked first: `SlangReflectionGenericArgType` is a 4-byte enum, `SlangReflectionGenericArg` an
8-byte union, and the same call with a matching argument returns the correct specialization (a
type argument gives `MgWrapper<MgLambert>` with the right layout; a value argument on a value
generic sizes the array).

**Cause.** `Linkage::specializeGeneric` (`source/slang/slang-session.cpp`) takes the declaration
out of the checked application unconditionally:

```cpp
auto specializedDeclRef =
    as<DeclRefExpr>(visitor.checkGenericAppWithCheckedArgs(genericAppExpr))->declRef;   // 808-809
```

On a mismatched argument list, `checkGenericAppWithCheckedArgs` diagnoses it and returns an error
expression, the `GenericAppExpr` itself (`CreateErrorExpr` at the error label of
`CompleteOverloadCandidate`, `source/slang/slang-check-overload.cpp`). `as<DeclRefExpr>` of that is
null and the member access dereferences it: undefined behaviour, which is why macOS returns a
non-null generic where the other platforms access-violate.

**Fix.** Check the cast and return a null `DeclRef`, which `spReflection_specializeGeneric` returns
as null beside the diagnostics the check already produced. A matching argument list takes the same
path as before. Regression test: `tools/slang-unit-test/unit-test-specialize-generic-mismatch.cpp`.
Carried as `patches/0004-specialize-generic-mismatched-arguments.patch`.

With the fix: null with `expected a type` for the integer argument and `too many arguments` for the
two type arguments (win-x64 with MSVC, linux-x64 with GCC 13.3, the tag built from source).

**Repro.**

```hlsl
interface IMgMaterial { float3 shade(float3 albedo); }
struct MgLambert : IMgMaterial { float3 shade(float3 a) { return a; } }
struct MgWrapper<T : IMgMaterial> { T inner; float4 tint; };

[shader("fragment")]
float4 mgFragment() : SV_Target { return 1; }
```

```cpp
auto* declared = spReflection_FindTypeByName(layout, "MgWrapper");
auto* generic  = spReflectionType_GetGenericContainer(declared);

SlangReflectionGenericArgType kind = SLANG_GENERIC_ARG_INT;
SlangReflectionGenericArg arg; arg.intVal = 3;
ISlangBlob* diagnostics = nullptr;
spReflection_specializeGeneric(layout, generic, 1, &kind, &arg, &diagnostics);   // AV on Windows and Linux
```

## U4 — `spReflection_specializeType` on a non-generic type segfaults on Linux

**Observed.** `spReflection_specializeType` given a struct that is not generic, with one type
argument, returns null on Windows and macOS (no diagnostics) and segfaults on Linux (SIGSEGV, exit
139, x86-64 and aarch64).

**Expected.** Null and a diagnostic on every platform.

**Cause.** `Linkage::specializeType` (`source/slang/slang-check-shader.cpp`) asserts that the
parameter count matches and then checks the same condition:

```cpp
SLANG_ASSERT(specializationParams.getCount() == argCount);   // 4087
if (specializationParams.getCount() != argCount)             // 4088
    return nullptr;                                          // 4089
```

In a build without `_DEBUG`, `SLANG_ASSERT(x)` is `SLANG_ASSUME(x)` (`source/core/slang-common.h:371`),
so the compiler may treat the condition as true and remove the check after it. A non-generic type
collects no specialization parameters, the count is 0 against an `argCount` of 1, and the loop
below reads `specializationParams[0]` of an empty list. What happens next is the compiler's: the
GCC 11 build of the release segfaults, the MSVC build returns null, and the same sources built with
GCC 13.3 (Ubuntu 24.04) return a non-null specialized type with no diagnostic. Turning the assert
into a plain check, or keeping only the `if`, makes every build return null.

**Fix.** Remove the assert and report the mismatch with the existing
`mismatch-specialization-arguments` diagnostic (38025) before returning null, so every build returns
null and says why. A call with a matching count is unchanged. Regression test: a second case in
`tools/slang-unit-test/unit-test-specialize-type.cpp`, through `ISession::specializeType` and
`ProgramLayout::specializeType`. Carried as `patches/0001-specialize-type-diagnose-argument-count.patch`.

**Measurement.** v2026.21, all four platforms, through a child process; the GCC 13.3 build of the
tag measured the same way on linux-x64. With the fix: null and `wrong number of specialization
arguments` (win-x64 with MSVC, linux-x64 with GCC 13.3, the tag built from source).

**Repro.**

```hlsl
struct SnBlock { float4 snTint; };
ConstantBuffer<SnBlock> snBuffer;

[shader("fragment")]
float4 snFragment() : SV_Target { return snBuffer.snTint; }
```

```cpp
auto* block = spReflection_FindTypeByName(layout, "SnBlock");   // SLANG_TYPE_KIND_STRUCT
SlangReflectionType* args[] = { block };
ISlangBlob* diagnostics = nullptr;
spReflection_specializeType(layout, block, 1, args, &diagnostics);   // null on Windows/macOS, SIGSEGV on Linux
```

## U5 — A constant buffer whose block holds only link-time-sized arrays gets no binding, and its SPIR-V fails validation

**Observed.** `ConstantBuffer<Block>` with `struct Block { float4 values[kCount]; }`, `kCount` a
specialization constant, reports no binding of any kind: no descriptor range and no parameter
category. The `[[vk::push_constant]]` form reports no push-constant range either. The emitted SPIR-V
declares the buffer's variable with no DescriptorSet or Binding while the shader reads it, and
`spirv-val --target-env vulkan1.3` rejects the module (VUID-StandaloneSpirv-UniformConstant-06677,
"missing DescriptorSet decoration"); with a constant size the buffer is set 0, binding 1.

**Expected.** Either a binding (the descriptor exists whatever the array length), or a compile
error saying the buffer cannot be laid out before specialization. A block that also has a
fixed-size member does get its binding.

**Cause.** The layout of `ConstantBuffer<T>` and `ParameterBlock<T>` (`source/slang/slang-type-layout.cpp`)
allocates the buffer's own binding only when the element type uses ordinary data, which
`_usesResourceKind` decides as `count.compare(0) == std::partial_ordering::greater`. The uniform size of a
block holding only a link-time-sized array is `LayoutSize::invalid()` until specialization, which compares
unordered, so the buffer is treated as empty.

**Fix.** Count a resource whose size compares unordered as used, so the buffer keeps its binding
(`patches/0016-specialization-sized-constant-buffer-binding.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, all four platforms for the reflection; the module with Slang's release
`slangc -target spirv` and `spirv-val` on Windows x64 (2026-11-22).

**Repro.**

```hlsl
[vk::constant_id(0)] const int kCount = 4;
struct Block { float4 values[kCount]; };
ConstantBuffer<Block> gUnsized;

[shader("fragment")]
float4 fragmentMain() : SV_Target { return gUnsized.values[0]; }
```

Reflect `gUnsized`: `spReflectionVariableLayout_GetCategoryCount` reports no category.

## U6 — A 64-bit three- or four-component vertex input takes one location

**Observed.** For a vertex input `float3 position; double4 wide; float2 after;`, Slang decorates
locations 0, 1 and 2. A `double3` or `double4` consumes two locations in Vulkan ("Location
Assignment" in the Vulkan specification's interfaces chapter), so `after` collides with the second
half of `wide`. `vkCreateShaderModule` with validation reports
`VUID-StandaloneSpirv-OpEntryPoint-08721`: "Entry-point has conflicting input location assignment
at location 2, component 0". Reflection reports the same numbering, so a host building vertex input
state from reflection builds the overlapping one. `slangc` alone produces the module.

**Expected.** `after` at location 3.

**Cause.** `DefaultVaryingLayoutRulesImpl::GetVectorLayout` (`source/slang/slang-type-layout.cpp`) gives
every vector one varying slot, with a TODO noting that vectors of `double` may need other handling. The
Vulkan specification ("Location Assignment") and GLSL 4.60 (4.4.1) give a three- or four-component
64-bit vector two consecutive locations.

**Fix.** `GLSLVaryingLayoutRulesImpl`, used for the GLSL and SPIR-V targets, returns two slots for a 64-bit
vector of more than two components (`patches/0014-wide-vertex-input-two-locations.patch`, with a
`SLANG_UNIT_TEST`). Slang issue #13427 reports the same defect.

**Measurement.** v2026.21, `slangc` and the API agree; spirv-val rejects the module. Rechecked with
`slangc` only at v2026.14.1 (2026-08-10), with no other tool in the process:

```
OpEntryPoint Vertex %vertexMain "main" %gl_Position %v_position %v_wide %v_after
OpDecorate %v_position Location 0
OpDecorate %v_wide     Location 1     ; double4: consumes 1 and 2
OpDecorate %v_after    Location 2     ; collides
```

**Repro.**

```hlsl
struct VIn
{
    float3  position : POSITION;
    double4 wide     : TEXCOORD0;
    float2  after    : TEXCOORD1;
};

[shader("vertex")]
float4 vertexMain(VIn v) : SV_Position
{ return float4(v.position, 1) + (float)v.wide.x + float4(v.after, 0, 0); }
```

`slangc -target spirv -entry vertexMain -stage vertex` then `spirv-val --target-env vulkan1.2`.

## U7 — `sample` interpolation without `SampleRateShading` (fixed upstream)

**Status.** Fixed upstream by v2026.21; reported by another user as
[#12441](https://github.com/shader-slang/slang/issues/12441) (opened 2026-08-09), which names the
cause: `_maybeEmitInterpolationModifierDecoration` in `slang-emit-spirv.cpp` wrote
`SpvDecorationSample` without `requireSPIRVCapability`. The fixing pull request is not identified
here. Kept while a test holds the fix: the module of a shader using `sample` must declare
`OpCapability SampleRateShading` (35) beside `OpDecorate ... Sample` (17).

**Observed at v2026.14.1.** `OpCapability Shader` only, `OpDecorate %v_uv Sample`; spirv-val:
"Operand 2 of Decorate requires one of these capabilities: SampleRateShading".

## U8 — `float4x4` vertex input with a member `Offset` (fixed upstream)

**Status.** Fixed upstream by v2026.21; not reported by us; the fixing pull request is not
identified here. Kept while a test holds the fix: no `Input` interface struct in the module carries
`Offset` on a member.

**Observed at v2026.14.1.** A `float4x4` vertex input was wrapped in a `_MatrixStorage` struct
whose member was decorated `Offset 0`, row- and column-major alike. Vulkan SDK 1.4.363's spirv-val
rejects it: `VUID-StandaloneSpirv-Offset-12509`, "the Input interface variable must not have Offset
on any member decoration".

## U9 — Without `slang-glslang`, only a session's first optimized SPIR-V compile reports that spirv-opt is missing

**Observed.** With `slang-glslang` absent from beside `slang-compiler`, a SPIR-V compile at an
optimization level above none loads spirv-opt with the session's diagnostic sink and fails to:

```
error[E00100]: failed to load downstream compiler 'spirv-opt'
note[E99996]: failed to load dynamic library 'slang-glslang'
```

`slangc` then fails the compile and writes no output; through the API, `getEntryPointCode`
returns `SLANG_OK` and unoptimized SPIR-V with that error in its diagnostics. A second such compile
in the same global session is just as unoptimized and reports nothing. At `-O0`, with one module and
no validation, Slang does not load `slang-glslang` at all and the compile is clean.

**Expected.** Every compile that asked for an optimization it did not get reports it, as the first
does.

**Cause.** `Session::getOrLoadDownstreamCompiler` (`source/slang/slang-check.cpp`) remembers the failed
load and reports it on the first attempt only.

**Upstream's design.** Slang loads `slang-glslang` only when a step needs it and treats a missing
optimizer, when optimization was asked for, as an error (#11797, which fixed #11662 in place of the
unmerged #11663). The once-per-session report is the part that is wrong.

**Not patched** (owner decision, 2026-11-22). The patch this repository carried turned the error into
a warning on every compile, which goes against that design. The binding's `RequireSpirvOptimizer`
(on by default) refuses a global session without spirv-opt.

**Measurement.** v2026.21, Windows x64: Slang's release `slangc` without `slang-glslang.dll`, the
default level fails with E00100 and `-O0` succeeds; two compiles in one session through the API
(`ProberTests.Without_the_optimiser_only_a_sessions_first_compile_reports_it`).

**Repro.** Remove `slang-glslang` from beside `slang-compiler`, create one global session, compile two
modules to SPIR-V at the default level, and compare their diagnostics.

## U10 — Windows: Slang looks for its companion libraries by Windows' default search, not in its own directory

Not a defect: recorded because a host has to act on it.

**Observed.** On Windows, an application that loads `slang-compiler.dll` from a directory other than
the executable's (a plugin directory, a package's `runtimes\win-x64\native\`, an interpreter started
elsewhere) does not get `spirv-opt`: `slang-glslang.dll` beside `slang-compiler.dll` is not found, and
neither is `dxcompiler.dll`. On Linux and macOS the same layout works through the libraries' rpaths
(`$ORIGIN/../lib:$ORIGIN`, `@loader_path/../lib` and `@loader_path`).

**Why.** `SharedLibrary::loadWithPlatformPath` (`source/core/slang-platform.cpp`) loads a bare name
with `LoadLibraryExW(name, nullptr, LOAD_LIBRARY_SEARCH_DEFAULT_DIRS)`, then `LoadLibraryW(name)`:
the application directory, the directories registered with `AddDllDirectory`, System32, then PATH.
The comment's "directory that contains the DLL" is the loaded DLL's own, for its dependencies.
This is upstream's design: #7535 moved to `LoadLibraryEx` because slangpy registers Slang's
directory with `AddDllDirectory`, and #8491 kept that.

**Caller's rule.** A host that loads Slang from another directory registers it with `AddDllDirectory`
or loads the companions by full path first. The binding does the second
(`CompanionLibraries.Preload`), and dropped the patch it once carried for this (owner decision,
2026-11-22).

**Measurement.** v2026.21, Windows x64: with the preload turned off, a host started from another
directory fails to load spirv-opt
(`ProberTests.Without_the_bindings_preload_Slang_does_not_look_beside_itself_on_Windows`).

## U11 — Two public functions have C++ linkage

**Observed.** `spReflection_GetSession` (`slang-deprecated.h:1084`) is declared after the
`extern "C"` block closes at line 1080, and `slang_getEmbeddedCoreModule` (`slang.h:6126`) is
declared `SLANG_API` without the `SLANG_EXTERN_C` its neighbours have. Both are exported with C++
mangling (`?spReflection_GetSession@@YAPEAUISession@slang@@PEAUSlangProgramLayout@@@Z` on Windows,
an Itanium name elsewhere), so a C caller or any foreign-function binding cannot reach them
portably: a binding by the MSVC name compiles everywhere and resolves only on Windows.

**Expected.** C linkage like every other `sp*` / `slang_*` function.

**Note.** Changing the linkage changes the exported name for existing C++ callers, which Slang's
contribution guide classes as a breaking change ("pr: breaking change"). Keeping a C++-linkage
forwarder beside a new C-linkage export avoids that.

## U12 — `ISession::loadModule*` returns a borrowed reference

**Observed.** `loadModule`, `loadModuleFromSource`, `loadModuleFromSourceString` and
`loadModuleFromIRBlob` return an `IModule*` that the caller does not own: the session keeps its
modules (`getLoadedModuleCount` / `getLoadedModule` enumerate them), and releasing the returned
pointer over-releases. Every other call that hands out an object does so through an out-parameter
that carries a reference. `slang.h:4640-4656` and `:4779-4785` say nothing about ownership.

**Effect.** A caller following the COM convention releases once too often. glibc aborts
(`free(): corrupted unsorted chunks`); the Windows heap tolerated the same corruption, so the defect
is invisible to a Windows-only host.

**Fix.** A sentence on each of the four declarations: the returned module is owned by the session;
call `addRef` to keep it beyond the session.

## U13 — The last session reference released from `~Linkage` destroys the global session inside it

**Observed.** `ISession` retains its `IGlobalSession`. An `IModule` does not retain its `ISession`,
and neither does a linked component type. Releasing the global session first, then the session,
module, entry point and finally the linked program (a refcount-correct order) destroys the Linkage
in the program's release; the Linkage holds the last reference to the global session and destroys
it from inside `~Linkage`, and a `WitnessTable` is freed twice between the two AST builders. macOS's
allocator reports it:

```
free_small                         "Incorrect checksum for freed object: probably modified after being freed"
Slang::WitnessTable::~WitnessTable()
Slang::Helper<Slang::InheritanceDecl>::destruct(void*)
Slang::ASTBuilder::~ASTBuilder()
Slang::RootASTBuilder::~RootASTBuilder()
Slang::ASTBuilder::~ASTBuilder()
Slang::Linkage::~Linkage()
non-virtual thunk to Slang::Linkage::release()
```

Windows, x86-64 Linux and aarch64 Linux ran the same order without a fault.

**Expected.** Either children retain their session (so the global session is never destroyed
inside a Linkage destructor), or the order requirement documented on `IGlobalSession`.

**Measurement.** v2026.14.1, osx-arm64 (macos-14 runner), refcounts read by `addRef`/`release`:
the session's count is 1 after `loadModule` and 1 after `link`. Not re-measured on v2026.21, where
the host this was found with holds the whole chain itself: reproduce without that before filing.

**Repro.** The shader is any; the order is the repro:

```cpp
// global, session, module, entry, program created as usual, then:
global->release(); session->release(); module->release(); entry->release();
program->release();   // macOS: double free inside ~Linkage
```

## U14 — `isBinaryModuleUpToDate` answers from the session's file cache

**Observed.** In the session that loaded a module from a file and serialized it,
`isBinaryModuleUpToDate(path, blob)` returns true after the source file has been rewritten with
different contents and a later timestamp, and returns true for a path where no file exists and never
did. A fresh session with the same search paths returns false for both. A malformed blob is false
in both.

**Expected.** The answer should not depend on whether this session loaded the module. The
declaration (`slang.h:4790-4801`) documents true when the primary source cannot be located, which
the fresh session does not do for the absent path, and documents nothing about the cache, which is
why the same-session answer for a changed file is true.

**Cause.** `Linkage::isBinaryModuleUpToDate` (`source/slang/slang-session.cpp`) hashes the dependencies
through `Linkage::loadSourceFile`, that is, through the session's `CacheFileSystem` and source manager,
which keep what they read when the module was loaded.

**Contract.** The user guide (`docs/user-guide/10-link-time-specialization.md`) says the check is
against "the current content of the source files", and that it returns false once "the compiler
options or source files have been changed since the module was last compiled". Separately, a module
whose primary source cannot be found at all is accepted as a standalone precompiled module (#11125);
that is not this case, since here the source is found and has changed.

**Not patched** (owner decision, 2026-11-22). The defect is narrow, the session that loaded the source,
and a fix re-reads every dependency from disk on every check, which includes each module load under
`UseUpToDateBinaryModule`. Caller's rule: ask a new session.

**Measurement.** v2026.21, all four platforms.

**Repro.** Load `mslib.slang` with `loadModule("mslib")`, `serialize()` it, rewrite the file, then
call `isBinaryModuleUpToDate` with the file's path and with a path to a file that does not exist,
first on the same session and then on a new one.

## U15 — Reflection queries that answer nothing, and facts reflection does not carry

Each measured on v2026.21; filed, if at all, as one issue listing them.

- `spReflectionTypeLayout_getSubObjectRangeOffset` returns a variable layout with no variable
  behind it (`spReflectionVariableLayout_GetVariable` is null), so a sub-object range has no name;
  the name is reachable only through `getBindingRangeLeafVariable` of the binding range it points at.
- `spReflectionTypeLayout_getSubObjectRangeSpaceOffset` returns 0 for a parameter block in set 1 and
  for one in set 2. Split out as U33 and patched.
- `spReflectionType_getSpecializedTypeArgCount` returns 0 on every path tried, including a type
  written `Wrapper<Lambert>` in source and a type produced by specialization; the arguments are
  readable only from `GetFullName`.
- `spReflection_specializeType` on a generic struct found with `FindTypeByName` returns null with no
  diagnostics; specializing its generic container through `specializeGeneric` works.
- `spReflectionFunction_applySpecializations` returns a function whose parameters are still
  reported as `T`; applying the specialization to each parameter's variable and to the result type
  gives the substituted signature.
- An append and a consume structured buffer each get a counter buffer reported as a binding range
  named `counter`; with both in one shader the two are indistinguishable by name (the module names
  both payloads `elements`). The explicit-counter queries pair them.
- The global constant buffer binding is reported as 0 whether or not loose global uniforms exist.
- `[vk::push_constant]` leaves no trace in reflection: on SPIR-V the block is a push-constant range,
  on DXIL an ordinary constant buffer, and nothing reports that the attribute was there.

## U16 — `linkWithOptions` silently ignores most compiler options

**Observed.** `IComponentType::linkWithOptions` accepts the whole `CompilerOptionName` range.
Measured by diffing the emitted SPIR-V: `Optimization` (None 2,052 bytes, default 1,868, Maximal
1,668) and `FloatingPointMode` (Precise adds 36 bytes) take effect; `DebugInformation`,
`VulkanUseEntryPointName` (which works on the session or the target) and `Capability`
(`spirv_1_6` still emits SPIR-V 1.5) change nothing and report nothing.

**Expected.** A diagnostic for an option that has no effect at link time, or the list of link-time
options documented on `linkWithOptions`.

**Cause.** `TargetProgram::getHLSLToVulkanLayoutOptions` (`source/slang/slang-target-program.h`) returns
the target request's options, built from the session's and the target's option sets only, so every option
they carry is ignored at link time. Capability and Profile are fixed on the target request when the
session creates it.

**Not patched** (owner decision, 2026-11-22). The user guide presents `linkWithOptions` as taking
"additional compiler options when generating code from the linked program", with no option said to be
ignored there, so the silence is a defect; but which options a link should apply, and which it should
refuse, is Slang's to design. The binding types the link options that take effect (`LinkTimeOptions`:
`Optimization`, `FloatingPointMode`). Caller's rule: give the layout options, `VulkanUseEntryPointName`
among them, to the session or the target.

**Measurement.** v2026.21: `VulkanUseEntryPointName` at link time still names the SPIR-V entry point
`main` (`EntryPointNameTests.The_same_option_at_link_time_does_nothing`).

## U17 — SPIR-V for `SV_VertexID` differs between x86-64 and aarch64 builds

**Observed.** The same shader compiled with the same options by the x86-64 and the aarch64 release
builds gives different SPIR-V when it uses `SV_VertexID`, and identical SPIR-V otherwise. Windows
x86-64 and Linux x86-64 agree byte for byte; Linux aarch64 and macOS arm64 agree with each other. The
two modules have the same IDs and compute the same thing: the two builtin inputs `SV_VertexID` is
lowered to, `VertexIndex` and `BaseVertex`, are created in the opposite order, so which ID carries
which `BuiltIn` swaps, the pair swaps places in the `OpEntryPoint` interface list, and the operands of
the `OpISub` computing `VertexIndex - BaseVertex` swap with them.

**Expected.** Output that depends only on the input and options, so content hashes of compiled
shaders agree across a build farm of mixed architectures.

**Cause.** The SPIR-V legalization (`source/slang/slang-ir-glsl-legalize.cpp`) replaces each load of
`SV_VertexID` with `builder.emitSub(type, builder.emitLoad(vertexIndex), builder.emitLoad(baseVertex))`,
and `SV_InstanceID` the same way. C++ leaves the evaluation order of the two arguments unspecified;
the x86-64 builds emit the `BaseVertex` load first and the aarch64 builds the `VertexIndex` load. The
SPIR-V emitter numbers a builtin variable when it first sees it, so the IDs follow.

**Fix.** Emit each load as a statement of its own, in source order
(`patches/0021-vertex-id-loads-in-source-order.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, three of 33 shaders in a corpus (every one that uses `SV_VertexID`, and
no other), on all four platforms, word by word. On win-x64 `BaseVertex` is `%20` and `VertexIndex`
`%22` in `stage-narrowing`; with the patch `VertexIndex` comes first
(`SpirvDigestTests.SV_VertexID_builtins_are_numbered_in_source_order`). That the patched x86-64
module equals the aarch64 one is checked by the digests comparison once CI builds from source.

**Repro.** A reduction, not yet confirmed to reproduce on its own (the three shaders that do are
larger; reduce and confirm before filing):

```hlsl
[shader("vertex")]
float4 vertexMain(uint id : SV_VertexID) : SV_Position { return float4(id, 0, 0, 1); }
```

Compile with `slangc -target spirv` on an x86-64 and an aarch64 machine and compare the bytes.

## U18 — GLSL: a hull shader's patch-constant function returns its struct with a bare `return;`

**Observed.** For a hull shader with `[patchconstantfunc("teConstants")]`, where `teConstants`
returns a struct of `SV_TessFactor` and `SV_InsideTessFactor`, the GLSL target emits the function
as `TePatch_0 teConstants_0(TeControl_0 patch_0[3])`, writes the tessellation levels to
`gl_TessLevelOuter` / `gl_TessLevelInner` inside it, and ends it with `return;`. glslang 16.6.0
(`glslangValidator -V --target-env vulkan1.2 -S tesc`): "ERROR: 0:10: 'return' : non-void function
must return a value". The SPIR-V target compiles the same shader to a module spirv-val accepts.

**Expected.** A `void` function, or a `return` of the struct.

**Cause.** `invokePatchConstantFuncInHullShader` (`source/slang/slang-ir-glsl-legalize.cpp`) rewrites the
patch-constant function's returns to return nothing, then calls `fixUpFuncType(constantFunc)`, which keeps
the declared result type; the entry point beside it gets `fixUpFuncType(entryPoint, builder.getVoidType())`.

**Fix.** Give the patch-constant function a void result type, as the entry point has
(`patches/0009-glsl-patch-constant-function-void.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, Windows x64 (the GLSL target's text does not depend on the host).

**Repro.**

```hlsl
struct TeControl { float3 tePosition : POSITION; };
struct TePatch   { float teEdges[3] : SV_TessFactor; float teInner : SV_InsideTessFactor; };

TePatch teConstants(InputPatch<TeControl, 3> patch)
{
    TePatch c;
    c.teEdges[0] = c.teEdges[1] = c.teEdges[2] = 1;
    c.teInner = 1;
    return c;
}

[shader("hull")] [domain("tri")] [partitioning("integer")] [outputtopology("triangle_cw")]
[outputcontrolpoints(3)] [patchconstantfunc("teConstants")]
TeControl teHull(InputPatch<TeControl, 3> patch, uint i : SV_OutputControlPointID) { return patch[i]; }
```

`slangc -target glsl -entry teHull -stage hull`, then `glslangValidator -V --target-env vulkan1.2 -S tesc`.

## U19 — GLSL: a domain shader's per-vertex input is sized by the patch, which GLSL forbids

**Observed.** For a domain shader taking `const OutputPatch<TeControl, 3> patch`, the GLSL target
declares `layout(location = 0) in vec3 patch_tePosition_0[3];`. glslang 16.6.0 (`-S tese`):
"ERROR: 0:2: '[]' : tessellation input array size must be gl_MaxPatchVertices or implicitly sized".
The SPIR-V target's module for the same shader passes spirv-val.

**Expected.** `in vec3 patch_tePosition_0[];` (implicitly sized), as GLSL 4.50 requires for a
tessellation evaluation input.

**Cause.** `legalizePatchParam` (`source/slang/slang-ir-glsl-legalize.cpp`) turns an `InputPatch` or
`OutputPatch` parameter into a global varying array sized by the patch, for every stage and target.

**Fix.** The GLSL emitter declares a hull or domain shader's array-typed input that is neither a per-patch
input (the `patch` decoration) nor a system value as an unsized array, through a new
`getGlobalParamDeclaredType` hook on the C-like emitter; the IR keeps the patch size, which
legalization and layout use (`patches/0010-glsl-domain-input-unsized.patch`, with a
`SLANG_UNIT_TEST`).

**Measurement.** v2026.21, Windows x64.

**Repro.** U18's `TeControl`, plus:

```hlsl
struct TeOut { float4 teClip : SV_Position; };

[shader("domain")] [domain("tri")]
TeOut teDomain(TePatch c, float3 bary : SV_DomainLocation, const OutputPatch<TeControl, 3> patch)
{ TeOut o; o.teClip = float4(patch[0].tePosition * bary.x, 1); return o; }
```

`slangc -target glsl -entry teDomain -stage domain`, then `glslangValidator -V --target-env vulkan1.2 -S tese`.

## U20 — WGSL: a `const` is initialised from an `override`

**Observed.** A specialization constant used in an expression is emitted as an `override` and the
expression as a `const`: `@id(0) override scCascades_0 : i32 = i32(3);` then, in the function,
`const _S1 : f32 = f32(scCascades_0);`. A `const` declaration takes a const-expression, and an
override is not one. naga 30.0.1: "Unexpected override-expression".

**Expected.** `let _S1 : f32 = f32(scCascades_0);` (or an `override` declaration).

**Cause.** `isStaticConst` (`source/slang/slang-emit-wgsl.cpp`) calls any module-scope instruction a
constant, and a specialization constant is one, emitted as an `override`; a value computed from it is
therefore declared `const`.

**Fix.** `isStaticConst` is false for a module-scope value laid out as a specialization constant, so
values computed from it are declared with `var` (`patches/0012-wgsl-override-not-const.patch`, with a
`SLANG_UNIT_TEST`).

**Measurement.** v2026.21, Windows x64.

**Repro.**

```hlsl
[vk::constant_id(0)] const int   scCascades = 3;
[vk::constant_id(9)] const float scBias     = 0.005;
[SpecializationConstant]  const bool scDebug = false;

[shader("fragment")]
float4 scFragment() : SV_Target { return float4(scCascades, scBias, scDebug ? 1 : 0, 1); }
```

`slangc -target wgsl -entry scFragment -stage fragment`, then `naga <file>.wgsl`.

## U21 — WGSL: a matrix vertex input is written at one `@location`

**Observed.** A `float4x4` vertex input becomes `@location(1) viInstance_0 : mat4x4<f32>` in the
vertex input struct, with the next input at `@location(2)`. WGSL's user-defined inputs and outputs
are numeric scalars and vectors only. naga 30.0.1: "The type [4] cannot be used for user-defined
entry point inputs or outputs. Only numeric scalars and vectors are allowed."

**Expected.** Four `vec4<f32>` inputs at four consecutive locations, reassembled in the body, or a
diagnostic.

**Measurement.** v2026.21, Windows x64.

**Repro.**

```hlsl
struct ViIn { float3 viPosition : POSITION; float4x4 viInstance : INSTANCE; float2 viTexCoord : TEXCOORD0; };

[shader("vertex")]
float4 viVertex(ViIn v) : SV_Position
{ return mul(v.viInstance, float4(v.viPosition, 1)) + float4(v.viTexCoord, 0, 0); }
```

`slangc -target wgsl -entry viVertex -stage vertex`, then `naga <file>.wgsl`. Reduced from the
measured shader (which also takes a `uint4` and `SV_VertexID`); confirm the reduction before filing.

## U22 — WGSL: arrays of textures and samplers are written as `binding_array` with no `enable`

**Observed.** `Texture2D daFixed[4]` becomes
`@binding(0) @group(0) var daFixed_0 : binding_array<texture_2d<f32>, i32(4)>;` (and an unbounded
array `binding_array<texture_2d<f32>>`; a `SamplerState` array the same), with no `enable` directive
in the module. naga 30.0.1: "the `wgpu_binding_array` enable extension is not enabled".

**Expected.** To be confirmed before filing: `binding_array` is naga's (wgpu's) extension, taken
behind `enable wgpu_binding_array;`; whether the WGSL specification or Tint defines it was not
checked here. If neither does, the expected behaviour is a diagnostic, as Slang gives for an array
of buffers (`E56105`, "array of resource types not supported in WGSL").

**Measurement.** v2026.21, Windows x64, naga 30.0.1 only.

**Repro.**

```hlsl
Texture2D    daFixed[4];
SamplerState daSampler;

[shader("fragment")]
float4 daFragment(float2 uv : TEXCOORD0) : SV_Target { return daFixed[1].Sample(daSampler, uv); }
```

`slangc -target wgsl -entry daFragment -stage fragment`, then `naga <file>.wgsl`. Reduced from the
measured shader (which also declares an unbounded array); confirm the reduction before filing.

## U23 — An internal error where a diagnostic belongs

**Observed.** Each of these is a construct the target cannot express, and each ends compilation
with an internal error rather than a diagnostic naming the construct and the target:

- WGSL and Metal, a `double`: measured with a `double4` vertex input, `double` members of a
  constant buffer, and Slang's own `tests/compute/bitcast-64bit.slang`:
  `error[E99997]: Slang compilation aborted due to an exception of class Slang::InternalError
  unexpected: 'double' type emitted`.
- CPU (C++ source) and CUDA, a fragment or vertex entry point:
  `internal error[E99999]: unimplemented feature in Slang compiler: this target doesn't support this
  system-defined varying parameter` (or "user-defined"). The same targets report a hull, geometry or
  mesh stage properly, as `E36107` "uses features that are not available in ... stage".

**Expected.** A diagnostic in the family the targets already use for what they lack (`E36107`,
`E55202`, `E56105`), naming the construct.

**Cause.** The WGSL and Metal emitters reach `SLANG_UNEXPECTED` for a `double` type or literal
(`source/slang/slang-emit-wgsl.cpp`, `source/slang/slang-emit-metal.cpp`); the varying-parameter
legalization for C++ and CUDA reports `Diagnostics::Unimplemented`
(`source/slang/slang-ir-legalize-varying-params.cpp`).

**Upstream's direction.** On #10232 a Slang collaborator (2026-11-04) asked for these to be refused
through the capability system rather than diagnosed at emit, and the triage proposal there adds an
`fp64` capability that Metal and WGSL lack.

**Not patched** (owner decision, 2026-11-22). The patch this repository carried added the late
diagnostics, with two error codes of its own, which is the approach upstream set aside. The compile
fails either way; only the message differs.

**Measurement.** v2026.21, Windows x64, from `getEntryPointCode`; the messages are Slang's.

**Repro.** For WGSL and Metal:

```hlsl
struct WsBlock { float wsLead; double wsWide; };
ConstantBuffer<WsBlock> wsBuffer;

[shader("fragment")]
float4 wsFragment() : SV_Target { return float4((float)wsBuffer.wsWide, wsBuffer.wsLead, 0, 1); }
```

`slangc -target wgsl -entry wsFragment -stage fragment` (or `-target metal`); this reduction is of
a measured shader and is not itself confirmed (confirm before filing). For C++: any fragment shader
of the corpus with `-target cpp`.

## U24 — C++: the prelude has no vector arithmetic or comparison for `half`

**Observed.** Slang's C++ output for half vectors (`Vector<half, 3> + Vector<half, 3>`,
`Vector<half, 2> < Vector<half, 2>`) does not compile against Slang's own prelude: clang 22.1.8:
"invalid operands to binary expression ('Vector<half, 3>' (aka 'Vector<_Float16, 3>') and
'Vector<half, 3>')". `slang-cpp-types-core.h` instantiates `SLANG_FLOAT_VECTOR_OPS` for `float` and
`double` (lines 371-372 at v2026.21) and not for `half`.

**Expected.** `SLANG_FLOAT_VECTOR_OPS(half)`, or a diagnostic for half vectors on the C++ target.

**Cause.** `prelude/slang-cpp-types-core.h` instantiates `SLANG_FLOAT_VECTOR_OPS` for `float` and `double`
(lines 371-372) and not for `half`.

**Fix.** Instantiate `SLANG_FLOAT_VECTOR_OPS(half)` beside the other two where `half` is declared:
`slang-cpp-scalar-intrinsics.h`, which declares it and which the prelude includes first, defines
`SLANG_PRELUDE_HAS_HALF`, and `slang-cpp-types-core.h` tests it, so a host including the types alone
(slang-rhi's CPU backend) builds as before (`patches/0011-cpp-prelude-half-vector-ops.patch`).

**Measurement.** v2026.21, Windows x64, `clang++ -std=c++17 -fsyntax-only` with the prelude
directory at the tag on the include path. Slang's own `tests/compute/half-vector-calc.slang` and
`half-vector-compare.slang` show it.

**Repro.** `slangc tests/compute/half-vector-calc.slang -target cpp -entry computeMain -stage compute`,
then `clang++ -std=c++17 -fsyntax-only -I prelude`.

## U25 — WGSL: 64-bit integers are written as `u64`, which WGSL does not have

**Observed.** Slang's own `tests/compute/byte-address-buffer-64bit.slang` compiles to WGSL using
`u64` (`var _S2 : u32 = u32((tmp64_0 >> (u64(32))));`). WGSL defines no 64-bit integer type. naga
30.0.1 rejects the module, on the conversion: "automatic conversions cannot convert elements of
`u64` to `u32`".

**Expected.** A diagnostic, as for `double` (once U23 is fixed), or a lowering to `vec2<u32>`.

**Measurement.** v2026.21, Windows x64, naga 30.0.1.

**Repro.** `slangc tests/compute/byte-address-buffer-64bit.slang -target wgsl -entry computeMain
-stage compute`, then `naga <file>.wgsl`.

## U26 — Metal: a texture read is called with an overload Metal does not declare

**Observed.** The corpus entry `descriptor-kinds/dkFragment` compiles to Metal, and Apple's
compiler refuses it: "descriptor-kinds.slang:42:434: error: no matching member function for call
to 'read'".

**Expected.** Metal that compiles, or a diagnostic naming the resource kind Metal cannot read that
way.

**Measurement.** v2026.21, `xcrun metal` on the GitHub-hosted macos-15 runner, run 42475073038
(2026-11-08). Reduced repro not taken yet: confirm the resource kind before filing.

## U27 — Metal: an unbounded resource array is written as a flexible array member

**Observed.** `descriptor-arrays/daFragment` and `buffer-arrays/baFragment` declare unbounded
resource arrays. Slang's Metal output declares them as flexible array members, and Apple's compiler
refuses both: "flexible array members are a C99 feature".

**Expected.** An argument-buffer or bounded form Metal accepts, or a diagnostic.

**Measurement.** As U26.

## U28 — Metal: a matrix vertex input at one `[[attribute]]`

**Observed.** `vertex-interface/viVertex` takes a `float4x4` vertex input. Slang writes it as one
`[[attribute(n)]]` of type `matrix<float, 4, 4>`, which Apple's compiler refuses: "type
'matrix<float, int(4), int(4)>' is not valid for attribute 'attribute'". The same input is U21 on
WGSL.

**Expected.** One attribute per column, as the SPIR-V target writes four locations.

**Measurement.** As U26.

## U29 — Metal: an array of device pointers as a kernel input

**Observed.** Slang's own `tests/compute/loop-unroll.slang` compiles to a kernel whose parameter is
`array<device int *, 3>`, which Apple's compiler refuses: "invalid type 'array<device int *,
int(3)>' for input declaration in a kernel function".

**Expected.** The buffers passed as separate kernel parameters or through an argument buffer.

**Measurement.** As U26.

**Not a defect, recorded here so it is not re-investigated:** `tests/compute/rw-texture-simple.slang`
declares more than eight read_write textures, and Apple's compiler refuses it with "number of
textures with read_write access exceeds maximum supported (8)". That is Metal's limit, not Slang's
output.

## U30 — A component type linked a second time ignores the second link's options

**Observed.** `IComponentType::linkWithOptions` called twice on one composite (from
`ISession::createCompositeComponentType`) returns, the second time, a program whose code is the
first link's: `SLANG_OPTIMIZATION_LEVEL_NONE` first and `MAXIMAL` second both emit the same
1,572-byte SPIR-V, where a fresh composite linked at `MAXIMAL` emits 1,188 bytes. No diagnostic.

**Expected.** Each link applies its own options, or the second call is refused.

**Cause.** `ComponentType::linkWithOptions` (`source/slang/slang-linkable.cpp`) links, then loads the
options into the component type the link returned. `ComponentType::link` returns `fillRequirements(this)`,
which returns its argument unchanged when nothing is left to fill
(`source/slang/slang-check-shader.cpp:3153-3171`), so the options go into the caller's own composite, and
the code generated for it is cached there.

**Fix.** When the link returned the caller's component type, compose a component type of its own around
it and load the options into that (`patches/0008-link-with-options-owns-its-options.patch`, with a
`SLANG_UNIT_TEST`).

**Measurement.** v2026.21, Windows, `CompositeTests.Linking_with_options_one_call_at_a_time_emits_what_Link_emits`,
which asserts the wrong answer so a fix fails it. Filed: no.

## U31 — A second module loaded from source at an already-used path ends in an internal assert

**Observed.** In one `ISession`, `loadModuleFromSourceString("first", "shared.slang", src)` succeeds
and `loadModuleFromSourceString("second", "shared.slang", src)` returns null with the diagnostic text
`assert failure: slang-dictionary.h(325): The key already exists in Dictionary.` and no diagnostic
code. `Linkage::loadParsedModule` adds the module to `mapPathToLoadedModule` under the path's
unique identity with `Dictionary::add` (`source/slang/slang-session.cpp:1255`), which asserts on a
key that is already there (`source/core/slang-dictionary.h:322-325`). With another path the second
module loads.

**Expected.** A diagnostic naming the path the session already holds a module for, or both modules
loaded.

**Cause.** `Linkage::loadModuleFromBlob` (`source/slang/slang-session.cpp`) checks only the module's
name against `mapNameToLoadedModules`. A new name at a used path reaches `Linkage::loadParsedModule`,
whose `mapPathToLoadedModule.add` (1261) asserts on the existing key.

**Fix.** Check the path before loading, and diagnose a new error, E38208
`module-path-already-loaded`, naming the path and the module (`patches/0005-module-path-already-loaded.patch`,
with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, win-x64: before, null with the assert text and no code
(`CompilationTests.A_second_module_from_source_at_the_same_path_ends_in_an_internal_assert`, on the release
payload); after, null with E38208 naming `shared.slang`, and a module at another path still loads
(`CompilationTests.A_second_module_from_source_at_the_same_path_is_diagnosed_naming_the_path`). Filed: no.

## U32 — C++: an append or consume structured buffer ends in an internal error

**Observed.** Compiling a shader that declares an `AppendStructuredBuffer` or a
`ConsumeStructuredBuffer` to C++ source ends compilation with `internal error[E99999]:
unimplemented feature in Slang compiler: unexpected IR opcode during code emit`. The same shader
compiles to SPIR-V, DXIL and HLSL.

**Expected.** C++ source for the buffer, or a diagnostic naming the construct and the target, as
the C++ target gives for barriers and atomics (`E36107`).

**Cause.** `lowerAppendConsumeStructuredBuffers`
(`source/slang/slang-ir-lower-append-consume-structured-buffer.cpp`) turns each buffer into an
element buffer and a counter of `Atomic<int>`, and `Append` and `Consume` into an `AtomicInc` or
`AtomicDec` of the counter. The C++ emitter (`source/slang/slang-emit-cpp.cpp`) emits `AtomicAdd`
through the prelude's `_slang_atomic_add_*` helpers and has no case for the other two, which reach
`diagnoseUnhandledInst`.

**Fix.** Emit `AtomicInc` and `AtomicDec` as an add of 1 and of -1 through the same helpers, which
return the prior value, as the HLSL emitter's `InterlockedAdd` does for the two
(`patches/0020-cpp-append-consume-counter.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, Windows x64, from `getEntryPointCode` on the `append-buffers` corpus
shader (`TargetValidationTests.Declared`, the C++ row); with the patch the output compiles with
`clang++ -std=c++17 -fsyntax-only` against the prelude
(`TargetValidationTests.Append_and_consume_buffers_compile_as_cpp`). Split out of U23, where it was
listed with the other internal errors, because it is the emitter's and not the varying-parameter
legalization's. Filed: no.

## U33 — A top-level parameter block's sub-object range reports space offset 0

**Observed.** `spReflectionTypeLayout_getSubObjectRangeSpaceOffset` returns 0 for the sub-object
range of every top-level `ParameterBlock`. With a loose global texture beside two parameter blocks,
the blocks occupy spaces 1 and 2 (their descriptor sets say so), and both ranges report 0.

**Expected.** The space offset of the range, 1 and 2, as the descriptor sets report.

**Cause.** `ExtendedTypeLayoutContext` (`source/slang/slang-reflection-api.cpp`) reads the range's
space offset, the variable's `SubElementRegisterSpace` index, only when `kind`, the resource kind
the group's binding range is reflected as, is `SubElementRegisterSpace`. For a top-level block
`kind` is `RegisterSpace`, so the space is never read and the offset stays 0. This is a regression:
before 6aca3813c (#3302, 2023-11) the condition was `kind == RegisterSpace` and the space was
reported; that change moved it to `SubElementRegisterSpace` while setting `kind = RegisterSpace` for
a block that starts a space. Slang's own consumers read `getSubObjectRangeOffset`, not this.

**Fix.** Read the variable's `SubElementRegisterSpace` index, or its `RegisterSpace` index where the
container starts a space, whatever kind the binding range is reflected as
(`patches/0019-parameter-block-space-offset.patch`, with a `SLANG_UNIT_TEST`).

**Repro.**

```hlsl
struct SoMaterial { float4 tint; Texture2D albedo; };
Texture2D soLoose;
ParameterBlock<SoMaterial> soFirst;
ParameterBlock<SoMaterial> soSecond;
SamplerState soSamp;

[shader("fragment")]
float4 soFragment(float2 uv : TEXCOORD0) : SV_Target
{
    return soLoose.Sample(soSamp, uv) + soFirst.tint + soSecond.tint;
}
```

Through the C API: the global scope's type layout, each sub-object range's
`getSubObjectRangeSpaceOffset`.

**Measurement.** v2026.21, win-x64: 0 and 0 on the release payload
(`SecondOpinionTests.A_top_level_parameter_blocks_sub_object_range_reports_space_0`), 1 and 2 with
the patch (`SecondOpinionTests.A_top_level_parameter_blocks_sub_object_range_reports_its_space`).
Filed: no.

## U34 — GLSL: the tessellation stages declare no `layout(vertices = N) out` or input primitive

**Observed.** The GLSL Slang emits for a hull shader has no `layout(vertices = N) out;`, and for a
domain shader no `layout(triangles) in;` (or `quads`, `isolines`), although the HLSL source carries
`[outputcontrolpoints(3)]` and `[domain("tri")]`. glslang refuses each stage when it is linked on
its own: "At least one shader must specify an output layout(vertices=...)" and "At least one shader
must specify an input layout primitive". The SPIR-V target's modules carry the `OutputVertices`
and `Triangles` execution modes.

**Expected.** Both layouts declared.

**Cause.** `GLSLSourceEmitter::emitEntryPointAttributesImpl` (`source/slang/slang-emit-glsl.cpp`)
declares the geometry stage's layouts and has no case for the hull or the domain stage, so
`OutputControlPointsDecoration` and `DomainDecoration` are not written.

**Fix.** Declare `layout(vertices = N) out;` on the hull stage and the abstract patch on the domain
stage. Spacing and vertex order, which GLSL declares on the evaluation shader, are the hull
shader's attributes in HLSL and unknown to a domain shader compiled alone, so GLSL's defaults
apply (`patches/0022-glsl-tessellation-layouts.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, win-x64, `glslangValidator -V --target-env vulkan1.2`
on the `tessellation` corpus case once U18 and U19 were patched; the layouts' presence is held by
`TargetValidationTests.The_tessellation_stages_declare_their_glsl_layouts`, and the stages'
validity by the U18 and U19 tests, which need all three patches. Found while patching U18 and U19,
whose errors had hidden it. Filed: no.

## U35 — GLSL: a hull shader's per-vertex output is indexed with `uint(gl_InvocationID)`

**Observed.** For a hull shader whose `SV_OutputControlPointID` parameter is a `uint`, as HLSL
declares it, the GLSL target writes the returned control point as
`entryPointParam_teHull_tePosition_0[uint(gl_InvocationID)] = ...;`. GLSL requires a tessellation
control shader's per-vertex output to be indexed with `gl_InvocationID` itself, and glslang refuses
it: "'[]' : tessellation-control per-vertex output l-value must be indexed with gl_InvocationID".
The SPIR-V target's module is valid.

**Expected.** `entryPointParam_teHull_tePosition_0[gl_InvocationID] = ...;`.

**Cause.** `SV_OutputControlPointID` is legalized to `gl_InvocationID`, an `int` in GLSL, behind a
cast to the parameter's `uint`, and the output store is indexed with the cast value
(`source/slang/slang-ir-glsl-legalize.cpp`, the hull branch beside `rewriteReturnToOutputStore`).

**Fix.** At the end of `legalizeEntryPointForGLSL` for a hull shader on a target other than SPIR-V,
re-index each element address of a per-vertex output whose index is `gl_InvocationID` behind an
integer cast with the builtin's own value, which selects the same element
(`patches/0023-glsl-hull-output-invocation-id.patch`, with a `SLANG_UNIT_TEST`).

**Measurement.** v2026.21, win-x64, `glslangValidator -V --target-env vulkan1.2
-S tesc` on the `tessellation` corpus case's hull shader once U18, U19 and U34 were patched, which
had hidden it (`TargetValidationTests.Declared`, the GLSL row); with the patch the hull's GLSL is
valid (`TargetValidationTests.The_hull_shader_compiles_as_glsl`). Filed: no.

## U36 — A standard module records its source as a path relative to Slang's build tree

**Observed.** Each `.slang-module` in `slang-standard-module-2026.21/` records the `.slang` sources it
was compiled from as a path relative to the folder it was built in: `../../../../source/...` in
Slang's release archive, `../../../../../slang/source/...` in a build of the same tag from a
checkout one folder deeper. Slang resolves that path from the folder the module is loaded from,
and when a file exists there it names it among the importing module's dependency files. An
application published five folders below a checkout that holds Slang's sources at the recorded
place (here `tools/consume`'s output under `_build/consume/publish-linux-x64/`) reports
`<checkout>/slang/source/standard-modules/numerics/numerics.slang`, a file outside the shipped
module folder and possibly of another Slang version, instead of the copy beside the module.

**Expected.** A module's recorded sources resolve to the copies shipped beside it, or are recorded
relative to the module folder, so where the application sits does not change what Slang reads.

**Measurement.** v2026.21, linux-x64 under WSL, `import slang.numerics` through
`IModule::getDependencyFilePath` on the source-built payload: from five folders below the
repository root the path names the checkout's file; from the system temp folder it names the copy
beside the module. Slang only names the file: an application published three folders below a
folder holding a deliberately broken `slang/source/standard-modules/numerics/numerics.slang`
compiled `import slang.numerics` to the same 664 bytes of SPIR-V with the file absent, present and
broken, and listed it among the dependency files in the last two (win-x64, the patched build).
A dependency list naming a file outside the module folder is the whole effect; a host that hashes
dependency files, as a staleness check does, reads it. Recorded as a known issue: the fix is in how
the standard modules are compiled. Filed: no.

## U37 — `-fvk-use-dx-layout` emits an invalid module for a row-major matrix with a member packed into its last row's padding

**Observed.** D3D leaves the last row of a constant buffer's matrix unpadded, so the member after a
`row_major float3x3` starts at byte 44. With `-fvk-use-dx-layout` Slang gives the SPIR-V member that
offset, while the matrix it declares (three columns, `MatrixStride 16`) ends at byte 48, and
spirv-val refuses the module: "Structure member 1 at offset 44 overlaps previous member ending at
offset 47". Slang reports success and no diagnostic.

```hlsl
// slangc m.slang -target spirv -entry main -stage compute -fvk-use-dx-layout -o m.spv
// spirv-val --scalar-block-layout --target-env vulkan1.3 m.spv
struct S { row_major float3x3 a; float b; };
ConstantBuffer<S> c;
RWStructuredBuffer<float> o;

[shader("compute")]
[numthreads(1, 1, 1)]
void main() { o[0] = c.a[1][1] + c.b; }
```

**Expected.** A valid module (the matrix as an array of vectors, whose last element is not padded), or
an error naming the member, as dxc gives for the same source and option ("generated SPIR-V is invalid").

**Measurement.** v2026.21 (and slangc 2026.17 of the Vulkan SDK), SPIRV-Tools v2026.4, fifteen member
pairs in a constant buffer and in a structured buffer. Refused: a row-major 3x3, 4x3 and 2x2 matrix
followed by a float, in a constant buffer. Accepted: the same column-major, a 3x4, arrays and nested
structs whose padding is filled the same way, and everything in a structured buffer. The bytes are
right all the same: on an NVIDIA GeForce RTX 4070 SUPER a dispatch reading every component read what
was written, with the validation error reported. A host avoids it by putting such a matrix last, or
before a member that starts a register.

Patched here (0024): the matrix is emitted as an array of row vectors, every offset unchanged. Filed: no.

## U38 — Compiling an entry point that calls another entry point ends the process

**Observed.** A compute entry point that calls another compute entry point ends the process with an
access violation in `getEntryPointCode`, and `slangc` the same way; nothing is diagnosed.

```hlsl
// slangc a.slang -target spirv -entry outerMain -stage compute -o a.spv
RWStructuredBuffer<int> output;

[shader("compute")]
[numthreads(1, 1, 1)]
void innerMain(int id : SV_DispatchThreadID) { output[id] = id; }

[shader("compute")]
[numthreads(1, 1, 1)]
void outerMain(int id : SV_DispatchThreadID) { innerMain(id); }
```

**Expected.** A compiled entry point, as `tests/spirv/nested-entrypoint.slang` expects of the same
source compiled whole, or a diagnostic naming the call.

**Measurement.** v2026.21, win-x64 and linux-x64 (WSL), and slangc 2026.17 of the Vulkan SDK. Through the
API, with both entry points in the program and the caller's code asked for, the process ends for SPIR-V
and for HLSL when the callee takes a system value or a uniform parameter; with none it compiles. With
`slangc -entry outerMain` SPIR-V ends the process with and without a parameter, and HLSL, GLSL, WGSL and
Metal compile. Two faults: for SPIR-V the callee's `[numthreads]` becomes an execution mode on a function
that is no entry point, which spirv-val refuses and spirv-opt reads a null out of; on the other paths
`translateEntryPointInParamToBorrow` asks the callee's parameter for a layout it does not have. Slang
#12392 (open) is this defect, with a fix proposed in #12721; #13730, a callee that reads a module-scope
system value, is another. Found while comparing two compilers over Slang's SPIR-V tests.

Patched here (0025): a function the compile did not select as an entry point loses, at link time, what
makes it one.
Filed: no.

## U39 — An inline ray query cannot opt into opacity micromaps

**Observed.** `RayQuery` takes one generic argument, its ray flags. HLSL's DXR 1.2 spelling of an inline
query that allows opacity micromaps is refused, `RAYQUERY_FLAG_ALLOW_OPACITY_MICROMAPS` is declared and
used nowhere, and no option or attribute makes a SPIR-V entry point declare the `OpacityMicromapIdKHR`
execution mode.

```hlsl
// slangc rq.slang -target spirv -entry main -profile spirv_1_5
RaytracingAccelerationStructure scene;
RWStructuredBuffer<uint> output;

[shader("compute")]
[numthreads(1, 1, 1)]
void main()
{
    RayDesc ray;
    ray.Origin = 0; ray.Direction = float3(0, 0, 1); ray.TMin = 0; ray.TMax = 1000;
    RayQuery<RAY_FLAG_NONE, RAYQUERY_FLAG_ALLOW_OPACITY_MICROMAPS> query;   // error: too many arguments
    query.TraceRayInline(scene, RAY_FLAG_NONE, 0xff, ray);
    output[0] = query.Proceed() ? 1 : 0;
}
```

**Expected.** A way to ask for micromaps on a query: on SPIR-V, `OpExecutionModeId %main
OpacityMicromapIdKHR %true` with `SPV_KHR_opacity_micromap`, which `VK_KHR_opacity_micromap` requires of
every entry point whose ray queries traverse an acceleration structure with micromaps (the traversal is
undefined without it); on HLSL, `RayQuery<flags, RAYQUERY_FLAG_ALLOW_OPACITY_MICROMAPS>` for shader model
6.9. A ray-tracing pipeline is not affected: it opts in through a pipeline flag.

**Measurement.** v2026.23.1, win-x64: the query above is refused with "too many arguments", and the
spelling Slang #14644 proposes with "undefined identifier 'RayQueryFeatures'". Slang #13438 (open)
reports this; #14644 (open, approved by one reviewer) adds `RayQuery<flags, RayQueryFeatures<RayQueryOpacityMicroMaps>>`.
Found by a renderer adding micromaps, which keeps its rays in ray-tracing pipelines until then.

Patched here (0026): #14644, applied to v2026.23.1. The declaration above becomes
`RayQuery<RAY_FLAG_NONE, RayQueryFeatures<RayQueryOpacityMicroMaps>>`; the entry point declares the
execution mode on SPIR-V and GLSL, and HLSL and DXIL need shader model 6.9.
Filed: no (#13438 and #14644 are others').
