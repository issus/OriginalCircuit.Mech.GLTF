using System.Linq;
using Microsoft.Extensions.Caching.Memory;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Core;
using OriginalCircuit.Mech.STEP.Schema;

namespace OriginalCircuit.Mech.GLTF.BlazorViewer.Services;

/// <summary>
/// Translates an uploaded STEP file into a binary glTF (<c>.glb</c>) using
/// <c>OriginalCircuit.Mech.GLTF.Step</c>, and caches the result so the browser can fetch it from the
/// <c>/models/{id}.glb</c> endpoint. The conversion is CPU-bound (tessellation), so callers should
/// invoke it off the UI thread.
/// </summary>
public sealed class StepConversionService(IMemoryCache cache)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>Parses STEP bytes, converts to a <c>.glb</c>, caches it, and returns the result + stats.</summary>
    public ConversionResult Convert(byte[] stepBytes, bool mergeMaterialParts)
    {
        var model = new StepModel(StepFile.ParseBytes(stepBytes));
        var options = new StepExportOptions { MergeMaterialParts = mergeMaterialParts };
        GltfDocument document = StepGltf.ToGltf(model, options);
        byte[] glb = GltfWriter.WriteGlb(document);

        string id = Guid.NewGuid().ToString("N");
        cache.Set(id, glb, new MemoryCacheEntryOptions { SlidingExpiration = Lifetime });

        int primitives = document.Root.Meshes?.Sum(m => m.Primitives.Count) ?? 0;
        return new ConversionResult(
            id,
            glb.LongLength,
            document.Root.Meshes?.Count ?? 0,
            document.Root.Nodes?.Count ?? 0,
            document.Root.Materials?.Count ?? 0,
            primitives);
    }

    /// <summary>Returns the cached <c>.glb</c> bytes for a model id, or null if absent/expired.</summary>
    public byte[]? GetGlb(string id) => cache.TryGetValue(id, out byte[]? glb) ? glb : null;
}

/// <summary>The outcome of a STEP → glTF conversion: the cache id and a few summary statistics.</summary>
/// <param name="Id">The id used to fetch the model from <c>/models/{id}.glb</c>.</param>
/// <param name="GlbBytes">The size of the produced <c>.glb</c> in bytes.</param>
/// <param name="Meshes">The number of glTF meshes.</param>
/// <param name="Nodes">The number of glTF nodes.</param>
/// <param name="Materials">The number of glTF materials.</param>
/// <param name="Primitives">The total number of mesh primitives.</param>
public sealed record ConversionResult(string Id, long GlbBytes, int Meshes, int Nodes, int Materials, int Primitives);
