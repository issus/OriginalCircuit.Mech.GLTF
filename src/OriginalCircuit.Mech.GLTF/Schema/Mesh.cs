using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Mech.GLTF.Schema;

/// <summary>A set of primitives to be rendered. See the glTF 2.0 specification, §3.7 (Meshes).</summary>
public sealed class Mesh
{
    /// <summary>The primitives, each defining geometry to be rendered. Required, non-empty.</summary>
    public List<MeshPrimitive> Primitives { get; set; } = [];

    /// <summary>The user-defined name of this mesh.</summary>
    public string? Name { get; set; }

    /// <summary>Application-specific data attached to this mesh.</summary>
    [JsonPropertyName("extras")]
    public JsonNode? Extras { get; set; }
}

/// <summary>
/// Geometry to be rendered with the given material. <see cref="Attributes"/> maps glTF attribute
/// semantics (e.g. "POSITION", "NORMAL") to accessor indices. <see cref="Mode"/> is omitted when
/// it equals the default (TRIANGLES, 4). See the glTF 2.0 specification, §3.7.2.
/// </summary>
public sealed class MeshPrimitive
{
    /// <summary>
    /// A map of attribute semantic (uppercase, e.g. "POSITION") to the accessor index holding
    /// that data. Keys are emitted verbatim (no camel-casing).
    /// </summary>
    public Dictionary<string, int> Attributes { get; set; } = [];

    /// <summary>The index of the accessor that contains the vertex indices.</summary>
    public int? Indices { get; set; }

    /// <summary>The index of the material applied to this primitive.</summary>
    public int? Material { get; set; }

    /// <summary>The topology type of primitives to render. Omit for the default, 4 (TRIANGLES).</summary>
    public int? Mode { get; set; }

    /// <summary>Application-specific data attached to this primitive (e.g. the STEP face id).</summary>
    [JsonPropertyName("extras")]
    public JsonNode? Extras { get; set; }
}
