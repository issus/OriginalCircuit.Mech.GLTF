namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>Options controlling how a STEP scene is exported to glTF.</summary>
public sealed class StepExportOptions
{
    /// <summary>The default options.</summary>
    public static StepExportOptions Default { get; } = new();

    /// <summary>The value written to <c>asset.generator</c>.</summary>
    public string? Generator { get; init; } = "OriginalCircuit.Mech.GLTF.Step";

    /// <summary>
    /// Whether to apply the Z-up-mm → Y-up-m conversion on the root node. Default true. When false,
    /// STEP coordinates (millimetres, Z-up) pass through unchanged.
    /// </summary>
    public bool ApplyAxisConversion { get; init; } = true;

    /// <summary>
    /// Whether to record each part's STEP face id in <c>primitive.extras.stepFaceId</c> for
    /// traceability. Default true.
    /// </summary>
    public bool IncludeFaceIds { get; init; } = true;

    /// <summary>
    /// Whether to force <c>doubleSided</c> on every material (defensive against winding bugs, which
    /// render as missing faces). Default false — CAD shells are watertight and consistently wound.
    /// </summary>
    public bool ForceDoubleSided { get; init; }

    /// <summary>The policy mapping STEP colours/names to glTF PBR materials.</summary>
    public PbrMaterialPolicy MaterialPolicy { get; init; } = PbrMaterialPolicy.Default;
}
