# OriginalCircuit.Mech.GLTF

A pure-managed **C# / .NET 10** library for reading and writing **glTF 2.0** (`.gltf` and `.glb`),
and for translating between glTF and the [`OriginalCircuit.Mech.STEP`](https://github.com/) CAD
tessellation output.

Its primary purpose is to **export** tessellated STEP/CAD models — for example PCB components —
to viewer-ready glTF 2.0 with per-face materials and the assembly node hierarchy, so they can be
shared across the glTF ecosystem. A secondary, lower-priority capability is importing a glTF mesh
back into a faceted STEP solid.

- **Pure managed, zero native dependencies.** No P/Invoke, no native binaries. The writer uses
  only `System.Text.Json` and `System.IO.BinaryWriter` from the BCL.
- **Spec-correct, validator-clean output.** Every emitted file passes the Khronos
  [glTF-Validator](https://github.com/KhronosGroup/glTF-Validator) with zero errors.
- **Deterministic.** Given the same input and options, the writer produces byte-stable output
  (stable ordering, invariant-culture number formatting).
- **MIT licensed.** Builds and runs on Windows, Linux, and macOS.

## Packages

| Package | Purpose |
| --- | --- |
| `OriginalCircuit.Mech.GLTF` | The glTF 2.0 document model, writer (`.gltf`/`.glb`), and reader. Pure glTF — **no** STEP dependency. |
| `OriginalCircuit.Mech.GLTF.Step` | The translation layer. Bridges `OriginalCircuit.Mech.STEP` tessellation output to glTF and back. |

The split keeps the glTF core usable on its own; only the bridge references STEP. See
[CONTRIBUTING.md](CONTRIBUTING.md) for why this boundary matters.

## Quick start

Build a single-triangle glTF and write it as a binary `.glb`:

```csharp
using System.Numerics;
using OriginalCircuit.Mech.GLTF;

var positions = new List<Vector3> { new(0, 0, 0), new(1, 0, 0), new(0, 1, 0) };
var normals   = new List<Vector3> { new(0, 0, 1), new(0, 0, 1), new(0, 0, 1) };
var indices   = new List<int> { 0, 1, 2 };

var builder = new GltfBuilder(generator: "my-app");

// baseColorFactor is LINEAR RGBA; metallic/roughness are set explicitly.
int material = builder.AddMaterial(new MaterialSpec
{
    BaseColorFactor = [1.0, 0.0, 0.0, 1.0],
    MetallicFactor = 0.0,
    RoughnessFactor = 0.5,
    Name = "Red",
});

int mesh = builder.AddMesh(positions, normals, indices, [new MeshPartSpec(0, indices.Count, material)], "Triangle");
int node = builder.AddNode(mesh: mesh, name: "Triangle");
builder.AddScene([node]);

GltfDocument document = builder.Build();

GltfWriter.WriteGlbFile(document, "triangle.glb");                  // binary container
GltfWriter.WriteGltfEmbeddedFile(document, "triangle.gltf");        // JSON + base64-embedded buffer
GltfWriter.WriteGltfExternalFile(document, "triangle.gltf");        // JSON + sibling triangle.bin
```

The builder packs all vertex/index data into one 4-byte-aligned buffer, computes the mandatory
`POSITION` `min`/`max` from the narrowed float data, chooses the index width per mesh
(`UNSIGNED_SHORT` ≤ 65535 vertices, else `UNSIGNED_INT`), and emits explicit PBR metallic/roughness
so colours never fall back to glTF's rough-metal default.

### STEP → glTF

With the `OriginalCircuit.Mech.GLTF.Step` bridge, exporting a tessellated STEP/CAD model is one call:

```csharp
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Schema;

StepModel model = StepModel.Load("component.step");
StepGltf.ExportGlb(model, "component.glb");        // or ExportGltf(model, "component.gltf")
```

The bridge tessellates the model, parents every occurrence under a single Z-up-mm→Y-up-m conversion
root, deduplicates meshes by reference and materials by value, maps each STEP colour to a PBR
material, and records each face's id in `primitive.extras.stepFaceId`. Pass
`new StepExportOptions { MergeMaterialParts = true }` to collapse per-face primitives into one
primitive per material (e.g. a 204-face BGA becomes 3 primitives).

### glTF → STEP (faceted import)

The reverse direction builds a faceted `MANIFOLD_SOLID_BREP` from a glTF mesh (lossy — glTF is a
render mesh, STEP is B-rep):

```csharp
using OriginalCircuit.Mech.GLTF.Step;

new GltfStepImporter().ImportToFile("component.glb", "component.step");
```

It reads each triangle primitive, maps Y-up-metres back to Z-up-millimetres, welds coincident
vertices, and emits one planar face per triangle. Triangles only; required extensions are rejected.

## Example app

[`examples/OriginalCircuit.Mech.GLTF.BlazorViewer`](examples/OriginalCircuit.Mech.GLTF.BlazorViewer)
is a Blazor Web App that ties it together: upload a STEP file, translate it to glTF on the server,
and view the result in the browser with three.js.

```sh
dotnet run --project examples/OriginalCircuit.Mech.GLTF.BlazorViewer
```

## NativeAOT and trimming

The `OriginalCircuit.Mech.GLTF` core serialises through a source-generated `JsonSerializerContext`,
so the reader and writer use no reflection and the project is marked `IsAotCompatible`. It works
under `PublishAot` and `PublishTrimmed` with no trim warnings.

## Building and testing

```sh
dotnet build OriginalCircuit.Mech.GLTF.slnx
dotnet test  OriginalCircuit.Mech.GLTF.slnx
```

The validator gate (a dev/CI tool, not a runtime dependency) needs Node.js. Install it once:

```sh
cd tools/gltf-validate && npm ci
```

With Node and the validator present, the validator-gated tests run for real; otherwise they skip.

## Status

This library is under active development.

- **Milestone 0 — complete.** glTF document model, `.gltf`/`.glb` writer, and the glTF-Validator
  test gate. A hand-built triangle validates with zero errors in all three container forms.
- **Milestone 1 — complete.** Buffer/accessor packing with 4-byte alignment, per-mesh index width,
  multi-primitive meshes, PBR materials, a reader, and write→read→write round-trip tests.
- **Milestone 2 — complete.** The STEP export bridge (`OriginalCircuit.Mech.GLTF.Step`):
  `SceneNode` tree → glTF under a Z-up-mm→Y-up-m conversion root, mesh reference-dedup, material
  value-dedup, per-face `stepFaceId` extras, and a PBR name heuristic. The BGA, connector, and DFN
  STEP fixtures export and validate with zero errors.
- **Milestone 3 — complete.** Output options (material-part merging, far-from-origin rebasing,
  embedded/external buffers, axis/unit toggle) and deterministic snapshot tests.
- **Milestone 4 — complete.** glTF → faceted STEP import, with a STEP → glTF → STEP round-trip that
  recovers the original coordinates.

The core also targets NativeAOT/trimming via source-generated JSON.

## License

MIT — see [LICENSE](LICENSE).
