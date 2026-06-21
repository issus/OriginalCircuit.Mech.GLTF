# Contributing to OriginalCircuit.Mech.GLTF

Thanks for your interest in improving the library. A few rules keep this codebase healthy; please
read these before opening a pull request.

## The two-project boundary (do not blur it)

The repository ships as two packages with a deliberate dependency boundary:

- **`OriginalCircuit.Mech.GLTF`** is a standalone glTF 2.0 library: the document model, the
  writer (`.gltf`/`.glb`), and the reader. It must **never** reference any
  `OriginalCircuit.Mech.STEP.*` package, directly or transitively. It depends only on the .NET BCL.
- **`OriginalCircuit.Mech.GLTF.Step`** is the translation layer. It is the *only* project that
  references both `OriginalCircuit.Mech.GLTF` and the STEP tessellation contract
  (`OriginalCircuit.Mech.STEP.Tessellation`/`.Geometry`).

This mirrors the STEP repository's Core-vs-Schema split: a consumer who only wants to read or write
glTF should be able to take the core package without pulling in a CAD kernel. If you find yourself
wanting to reference STEP from the core, the code belongs in the bridge instead.

## Zero native dependencies

The library is **pure managed**. No P/Invoke, no native binaries, no native NuGet assets. The
writer uses only `System.Text.Json` and `System.IO.BinaryWriter`. Before adding *any* NuGet
dependency:

1. Confirm it is 100% managed with no native or third-party transitive assets.
2. Confirm its license is MIT-compatible.
3. Prefer a small hand-rolled implementation, and note the decision in the PR.

Test-only tooling (xUnit, the Node-based validator) is exempt — it never ships in the library.

## The glTF-Validator gate is the golden test

Every `.gltf`/`.glb` the library emits must pass the Khronos
[glTF-Validator](https://github.com/KhronosGroup/glTF-Validator) with **zero errors**. This is the
primary backstop for the hand-rolled writer; keep it green for every fixture.

The validator is a dev/CI tool (Node + the pure-JS Khronos validator). It is **not** a runtime or
library dependency and does not violate the zero-native rule. To run it locally:

```sh
cd tools/gltf-validate && npm ci      # once
dotnet test OriginalCircuit.Mech.GLTF.slnx
```

When Node and the validator are installed the validator-gated tests run for real; otherwise they
skip (so the suite stays green on machines without Node). CI installs the validator, so the gate
always runs there.

## Determinism

Output must be byte-stable for the same input and options: stable property/array ordering and
invariant-culture number formatting (no locale decimal commas). This is what makes snapshot tests
reliable. `InvariantGlobalization` and `Deterministic` are enabled solution-wide.

## Faithful data, no invention

glTF vertex attributes are 32-bit float; STEP geometry is double. Narrow faithfully, recompute
`POSITION` `min`/`max` from the **narrowed** floats, re-normalise normals, and guard against
NaN/Inf (the validator rejects them). Never fabricate normals, UVs, or materials the source did not
provide.

## Code style and tests

- Target **.NET 10**, `nullable` enabled, analyzers on, `.editorconfig` enforced.
- Public API gets XML doc comments.
- Write the test alongside (or before) the code. Beyond the validator gate, unit-test the
  error-prone bits directly: `POSITION` `min`/`max` equal the narrowed extents, index-width
  selection, GLB chunk padding/alignment, the STEP Z-up→Y-up conversion, and write→read round-trips.
- `dotnet build` and `dotnet test` must both be green before every commit.

## Commit messages

Use concise, imperative subjects ("Add GLB binary writer", "Map STEP materials to PBR"). Keep one
logical change per commit; do not bundle an unrelated refactor into a feature commit. Add a body
only when the change needs explanation.
