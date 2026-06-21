namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// glTF 2.0 magic numbers, verified against the Khronos specification (§3.6.2.2 component types,
/// §3.6.1.2 buffer-view targets, §3.7.2.1 primitive modes, and the GLB binary container format).
/// </summary>
public static class GltfConstants
{
    // accessor.componentType
    /// <summary>Signed byte (5120).</summary>
    public const int Byte = 5120;
    /// <summary>Unsigned byte (5121).</summary>
    public const int UnsignedByte = 5121;
    /// <summary>Signed short (5122).</summary>
    public const int Short = 5122;
    /// <summary>Unsigned short (5123) — a valid index type.</summary>
    public const int UnsignedShort = 5123;
    /// <summary>Unsigned int (5125) — index accessors only.</summary>
    public const int UnsignedInt = 5125;
    /// <summary>32-bit float (5126).</summary>
    public const int Float = 5126;

    // bufferView.target
    /// <summary>ARRAY_BUFFER (34962) — vertex attributes.</summary>
    public const int ArrayBuffer = 34962;
    /// <summary>ELEMENT_ARRAY_BUFFER (34963) — vertex indices.</summary>
    public const int ElementArrayBuffer = 34963;

    // primitive.mode
    /// <summary>TRIANGLES (4) — the default primitive mode.</summary>
    public const int Triangles = 4;

    // GLB container
    /// <summary>GLB magic, little-endian "glTF" (0x46546C67).</summary>
    public const uint GlbMagic = 0x46546C67;
    /// <summary>GLB container version (2).</summary>
    public const uint GlbVersion = 2;
    /// <summary>GLB JSON chunk type, "JSON" (0x4E4F534A).</summary>
    public const uint GlbChunkJson = 0x4E4F534A;
    /// <summary>GLB BIN chunk type, "BIN\0" (0x004E4942).</summary>
    public const uint GlbChunkBin = 0x004E4942;

    /// <summary>The largest vertex index representable as UNSIGNED_SHORT.</summary>
    public const int MaxUnsignedShortIndex = 65535;
}
