# Blazor STEP → glTF viewer

A small ASP.NET Core **Blazor Web App** (interactive server) that demonstrates the
`OriginalCircuit.Mech.GLTF` libraries end to end: upload a STEP file, translate it to glTF on the
server, and view the result in the browser with [three.js](https://threejs.org/).

## How it works

1. **Upload** — an `<InputFile>` streams the `.step`/`.stp` file to the server over the Blazor circuit.
2. **Translate** — [`StepConversionService`](Services/StepConversionService.cs) parses it with
   `OriginalCircuit.Mech.STEP` (`StepModel`/`Tessellator`) and converts it to a binary `.glb` with
   `OriginalCircuit.Mech.GLTF.Step` (`StepGltf.ToGltf` + `GltfWriter.WriteGlb`). The bytes are cached
   in memory under a GUID.
3. **Serve** — a minimal endpoint, `GET /models/{id}.glb`, returns the cached bytes as
   `model/gltf-binary`. Serving over plain HTTP avoids the SignalR message-size limits that passing
   the bytes through JS interop would hit.
4. **Render** — [`wwwroot/js/viewer.js`](wwwroot/js/viewer.js) loads that URL with three.js
   `GLTFLoader`, lights it with an environment map, and lets you orbit with `OrbitControls`.

The **Merge material parts** checkbox toggles `StepExportOptions.MergeMaterialParts`, which collapses
the per-face primitives into one primitive per material (much smaller files for large parts).

## Running

```sh
dotnet run --project examples/OriginalCircuit.Mech.GLTF.BlazorViewer
```

Then open the printed URL (e.g. `https://localhost:5001`) and choose a STEP file. Sample fixtures
live in the sibling `OriginalCircuit.Mech.STEP` repository under
`tests/OriginalCircuit.Mech.STEP.Core.Tests/Fixtures` (e.g. `bga-micron-96ball.step`).

## Requirements

- .NET 10 SDK.
- The sibling `OriginalCircuit.Mech.STEP` repository checked out next to this one (the bridge
  references it by project path until the STEP NuGet packages publish).
- Internet access at runtime: three.js is loaded as ES modules from a CDN via the import map in
  [`Components/App.razor`](Components/App.razor). Point the import map at a local copy to run offline.
