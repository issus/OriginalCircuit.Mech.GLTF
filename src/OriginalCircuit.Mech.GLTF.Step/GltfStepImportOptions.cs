namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>Options controlling how a glTF mesh is imported into a faceted STEP solid.</summary>
public sealed class GltfStepImportOptions
{
    /// <summary>The default options.</summary>
    public static GltfStepImportOptions Default { get; } = new();

    /// <summary>The product/model name written into the STEP header.</summary>
    public string? ModelName { get; init; }

    /// <summary>
    /// The grid size (in STEP units, i.e. millimetres) used to weld coincident vertices so adjacent
    /// triangles share edges and the result is a manifold shell. Default 1e-6 mm.
    /// </summary>
    public double WeldTolerance { get; init; } = 1e-6;
}
