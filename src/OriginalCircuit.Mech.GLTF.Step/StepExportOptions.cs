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
    /// Whether to record STEP face ids in <c>primitive.extras</c> for traceability. Default true.
    /// Unmerged primitives carry a single <c>stepFaceId</c>; merged primitives carry a
    /// <c>stepFaceIds</c> array (see <see cref="MergeMaterialParts"/>).
    /// </summary>
    public bool IncludeFaceIds { get; init; } = true;

    /// <summary>
    /// Whether to merge a mesh's parts that share the same (value-equal) material into one
    /// primitive per material, instead of one primitive per STEP face. Default false. Enabling it
    /// greatly reduces the primitive count on large assemblies (e.g. a BGA's ~200 face-primitives
    /// collapse to one per material) at the cost of per-face primitive granularity.
    /// </summary>
    public bool MergeMaterialParts { get; init; }

    /// <summary>
    /// Whether to force <c>doubleSided</c> on every material (defensive against winding bugs, which
    /// render as missing faces). Default false — CAD shells are watertight and consistently wound.
    /// </summary>
    public bool ForceDoubleSided { get; init; }

    /// <summary>
    /// Whether to rebase a mesh whose geometry sits far from the origin: its vertices are shifted to
    /// be centred near the origin and the offset is folded into each placing node's transform. This
    /// preserves 32-bit float precision for assemblies placed far from the world origin. Default false.
    /// </summary>
    public bool RebaseFarFromOrigin { get; init; }

    /// <summary>
    /// The distance (in STEP units, i.e. millimetres) of a mesh's bounding-box centre from the
    /// origin beyond which <see cref="RebaseFarFromOrigin"/> rebases it. Default 100 000 mm (100 m).
    /// </summary>
    public double RebaseThreshold { get; init; } = 100_000.0;

    /// <summary>The policy mapping STEP colours/names to glTF PBR materials.</summary>
    public PbrMaterialPolicy MaterialPolicy { get; init; } = PbrMaterialPolicy.Default;
}
