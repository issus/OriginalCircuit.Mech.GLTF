using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// A complete glTF document: the JSON <see cref="Root"/> object together with the single packed
/// binary <see cref="Binary"/> buffer it references. <see cref="GltfWriter"/> serialises this to
/// <c>.glb</c> (the binary becomes the BIN chunk) or <c>.gltf</c> (external or base64-embedded
/// buffer).
/// </summary>
public sealed class GltfDocument
{
    /// <summary>Creates a document from a root object and its logical binary buffer.</summary>
    public GltfDocument(GltfRoot root, byte[] binary)
    {
        Root = root;
        Binary = binary;
    }

    /// <summary>The glTF JSON root object.</summary>
    public GltfRoot Root { get; }

    /// <summary>
    /// The logical bytes of buffer 0 (positions, normals and indices, each buffer-view aligned to
    /// a 4-byte boundary). May be empty for a geometry-less document.
    /// </summary>
    public byte[] Binary { get; }
}
