using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Mech.GLTF.Schema;

/// <summary>
/// A node in the glTF node hierarchy. A node's local transform is given by <em>either</em>
/// <see cref="Matrix"/> (a column-major 4×4) <em>or</em> the TRS triple
/// (<see cref="Translation"/>/<see cref="Rotation"/>/<see cref="Scale"/>) — never both.
/// See the glTF 2.0 specification, §3.5 (Nodes and Hierarchy).
/// </summary>
public sealed class Node
{
    /// <summary>The user-defined name of this node.</summary>
    public string? Name { get; set; }

    /// <summary>The indices of this node's children.</summary>
    public List<int>? Children { get; set; }

    /// <summary>
    /// A floating-point 4×4 transformation matrix stored in <strong>column-major</strong> order
    /// (16 values). Mutually exclusive with the TRS properties.
    /// </summary>
    public double[]? Matrix { get; set; }

    /// <summary>The node's translation along the X, Y and Z axes.</summary>
    public double[]? Translation { get; set; }

    /// <summary>The node's unit quaternion rotation in the order (x, y, z, w).</summary>
    public double[]? Rotation { get; set; }

    /// <summary>The node's non-uniform scale along the X, Y and Z axes.</summary>
    public double[]? Scale { get; set; }

    /// <summary>The index of the mesh attached to this node.</summary>
    public int? Mesh { get; set; }

    /// <summary>Application-specific data attached to this node.</summary>
    [JsonPropertyName("extras")]
    public JsonNode? Extras { get; set; }
}
