using System.Text.Json.Nodes;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Describes a glTF metallic-roughness PBR material to add to a <see cref="GltfBuilder"/>.
/// <see cref="BaseColorFactor"/> is <strong>linear</strong> RGBA — pass linear colour straight
/// through (no sRGB encoding). <see cref="MetallicFactor"/>/<see cref="RoughnessFactor"/> are
/// always emitted explicitly, because the glTF defaults (1.0/1.0, rough metal) are wrong for most
/// CAD colours.
/// </summary>
public sealed class MaterialSpec
{
    /// <summary>The linear RGBA base colour, four components in [0,1]. Defaults to opaque white.</summary>
    public double[] BaseColorFactor { get; init; } = [1.0, 1.0, 1.0, 1.0];

    /// <summary>The metalness in [0,1]. Default 0.0 (dielectric).</summary>
    public double MetallicFactor { get; init; }

    /// <summary>The roughness in [0,1]. Default 0.5.</summary>
    public double RoughnessFactor { get; init; } = 0.5;

    /// <summary>The material name.</summary>
    public string? Name { get; init; }

    /// <summary>The alpha rendering mode: "OPAQUE" (default), "MASK", or "BLEND".</summary>
    public string AlphaMode { get; init; } = "OPAQUE";

    /// <summary>The alpha cutoff for "MASK" mode. Omitted unless set.</summary>
    public double? AlphaCutoff { get; init; }

    /// <summary>Whether to render both faces. Default false.</summary>
    public bool DoubleSided { get; init; }

    /// <summary>The emissive colour (linear RGB). Omitted unless set; never derived from the base colour.</summary>
    public double[]? EmissiveFactor { get; init; }
}

/// <summary>
/// A contiguous sub-range of a mesh's index buffer that becomes one glTF primitive (typically one
/// STEP face). Each part gets its own index accessor over the shared index buffer view.
/// </summary>
/// <param name="IndexOffset">The offset, in indices, into the mesh's index list.</param>
/// <param name="IndexCount">The number of indices in this part (a multiple of 3).</param>
/// <param name="Material">The glTF material index, or null for the glTF default material.</param>
/// <param name="Extras">Optional application data placed on <c>primitive.extras</c>.</param>
public readonly record struct MeshPartSpec(int IndexOffset, int IndexCount, int? Material, JsonNode? Extras = null);
