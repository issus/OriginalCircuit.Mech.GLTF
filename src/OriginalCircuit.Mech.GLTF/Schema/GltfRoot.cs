using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Mech.GLTF.Schema;

/// <summary>
/// The top-level glTF 2.0 document object (the root of the JSON). Properties are emitted in
/// declaration order; collections and optional scalars are omitted from the JSON when null, which
/// keeps the output minimal and deterministic. See the glTF 2.0 specification, §3 (Concepts).
/// </summary>
public sealed class GltfRoot
{
    /// <summary>Metadata about the asset. Required by the spec.</summary>
    public Asset Asset { get; set; } = new();

    /// <summary>Names of glTF extensions used in this document.</summary>
    public List<string>? ExtensionsUsed { get; set; }

    /// <summary>Names of glTF extensions required to load this document.</summary>
    public List<string>? ExtensionsRequired { get; set; }

    /// <summary>The index of the default scene in <see cref="Scenes"/>.</summary>
    public int? Scene { get; set; }

    /// <summary>The scenes.</summary>
    public List<Scene>? Scenes { get; set; }

    /// <summary>The nodes referenced by scenes.</summary>
    public List<Node>? Nodes { get; set; }

    /// <summary>The meshes.</summary>
    public List<Mesh>? Meshes { get; set; }

    /// <summary>The materials.</summary>
    public List<Material>? Materials { get; set; }

    /// <summary>The accessors that describe typed views into buffer data.</summary>
    public List<Accessor>? Accessors { get; set; }

    /// <summary>The buffer views.</summary>
    public List<BufferView>? BufferViews { get; set; }

    /// <summary>The buffers backing the geometry.</summary>
    public List<Buffer>? Buffers { get; set; }
}

/// <summary>
/// Metadata about a glTF asset. <see cref="Version"/> is mandatory and must be "2.0".
/// </summary>
public sealed class Asset
{
    /// <summary>The glTF version that this asset targets. Must be "2.0".</summary>
    public string Version { get; set; } = "2.0";

    /// <summary>The tool that generated this glTF model.</summary>
    public string? Generator { get; set; }

    /// <summary>A copyright message suitable for display to credit the content creator.</summary>
    public string? Copyright { get; set; }

    /// <summary>The minimum glTF version that this asset targets.</summary>
    public string? MinVersion { get; set; }
}

/// <summary>The root nodes of a scene.</summary>
public sealed class Scene
{
    /// <summary>The indices of each root node.</summary>
    public List<int>? Nodes { get; set; }

    /// <summary>The user-defined name of this scene.</summary>
    public string? Name { get; set; }

    /// <summary>Application-specific data attached to this scene.</summary>
    [JsonPropertyName("extras")]
    public JsonNode? Extras { get; set; }
}
