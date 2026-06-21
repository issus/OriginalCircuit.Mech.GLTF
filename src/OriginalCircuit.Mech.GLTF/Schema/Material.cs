using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Mech.GLTF.Schema;

/// <summary>
/// The material appearance of a primitive. glTF uses a metallic-roughness PBR model. Note the
/// spec defaults are rough metal (metallic 1.0 / roughness 1.0), which is wrong for most CAD
/// colours, so exporters set these explicitly. See the glTF 2.0 specification, §3.9 (Materials).
/// </summary>
public sealed class Material
{
    /// <summary>The user-defined name of this material.</summary>
    public string? Name { get; set; }

    /// <summary>The metallic-roughness PBR parameter set.</summary>
    public PbrMetallicRoughness? PbrMetallicRoughness { get; set; }

    /// <summary>The emissive colour (linear RGB). Default [0,0,0].</summary>
    public double[]? EmissiveFactor { get; set; }

    /// <summary>The alpha rendering mode: "OPAQUE" (default), "MASK", or "BLEND".</summary>
    public string? AlphaMode { get; set; }

    /// <summary>The alpha cutoff used by the "MASK" mode. Default 0.5.</summary>
    public double? AlphaCutoff { get; set; }

    /// <summary>Whether the material is rendered from both sides. Default false.</summary>
    public bool? DoubleSided { get; set; }

    /// <summary>Application-specific data attached to this material.</summary>
    [JsonPropertyName("extras")]
    public JsonNode? Extras { get; set; }
}

/// <summary>
/// Metallic-roughness PBR parameters. <see cref="BaseColorFactor"/> is <strong>linear</strong>
/// RGBA (no sRGB encoding). See the glTF 2.0 specification, §3.9.2.
/// </summary>
public sealed class PbrMetallicRoughness
{
    /// <summary>The linear RGBA base colour [r,g,b,a]. Default [1,1,1,1].</summary>
    public double[]? BaseColorFactor { get; set; }

    /// <summary>The metalness of the material in [0,1]. Default 1.0 (set explicitly for CAD).</summary>
    public double? MetallicFactor { get; set; }

    /// <summary>The roughness of the material in [0,1]. Default 1.0 (set explicitly for CAD).</summary>
    public double? RoughnessFactor { get; set; }
}
