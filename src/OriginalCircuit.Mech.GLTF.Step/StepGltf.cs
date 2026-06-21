using System;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>
/// One-call helpers for the common STEP → glTF export paths. Each accepts either a loaded
/// <see cref="StepModel"/> (which is tessellated first) or an already-tessellated
/// <see cref="SceneNode"/> scene.
/// </summary>
public static class StepGltf
{
    /// <summary>Converts a STEP model to a glTF document.</summary>
    public static GltfDocument ToGltf(StepModel model, StepExportOptions? options = null) =>
        new StepGltfExporter(options).Convert(model);

    /// <summary>Converts a STEP scene to a glTF document.</summary>
    public static GltfDocument ToGltf(SceneNode scene, StepExportOptions? options = null) =>
        new StepGltfExporter(options).Convert(scene);

    /// <summary>Exports a STEP model to a binary <c>.glb</c> file.</summary>
    public static void ExportGlb(StepModel model, string path, StepExportOptions? options = null) =>
        GltfWriter.WriteGlbFile(ToGltf(model, options), path);

    /// <summary>Exports a STEP scene to a binary <c>.glb</c> file.</summary>
    public static void ExportGlb(SceneNode scene, string path, StepExportOptions? options = null) =>
        GltfWriter.WriteGlbFile(ToGltf(scene, options), path);

    /// <summary>
    /// Exports a STEP model to a <c>.gltf</c> file. When <paramref name="embedded"/> is true the
    /// buffer is base64-embedded; otherwise a sibling <c>.bin</c> is written.
    /// </summary>
    public static void ExportGltf(StepModel model, string path, bool embedded = true, StepExportOptions? options = null) =>
        ExportGltf(ToGltf(model, options), path, embedded);

    /// <summary>
    /// Exports a STEP scene to a <c>.gltf</c> file. When <paramref name="embedded"/> is true the
    /// buffer is base64-embedded; otherwise a sibling <c>.bin</c> is written.
    /// </summary>
    public static void ExportGltf(SceneNode scene, string path, bool embedded = true, StepExportOptions? options = null) =>
        ExportGltf(ToGltf(scene, options), path, embedded);

    private static void ExportGltf(GltfDocument document, string path, bool embedded)
    {
        if (embedded)
        {
            GltfWriter.WriteGltfEmbeddedFile(document, path);
        }
        else
        {
            GltfWriter.WriteGltfExternalFile(document, path);
        }
    }
}
