using System.Text.Json.Serialization;

namespace OriginalCircuit.Mech.GLTF.Schema;

/// <summary>
/// A typed view into a <see cref="BufferView"/>. <see cref="Min"/>/<see cref="Max"/> are stored as
/// <see cref="float"/> so the JSON exactly reflects the narrowed vertex data (mandatory for
/// POSITION). See the glTF 2.0 specification, §3.6.2 (Accessors).
/// </summary>
public sealed class Accessor
{
    /// <summary>The index of the buffer view. When absent, the accessor's data is all zeros.</summary>
    public int? BufferView { get; set; }

    /// <summary>The byte offset into the buffer view. Omit when 0 (the default).</summary>
    public int? ByteOffset { get; set; }

    /// <summary>The datatype of the accessor's components (e.g. 5126 FLOAT, 5123 UNSIGNED_SHORT).</summary>
    public int ComponentType { get; set; }

    /// <summary>Whether integer data is normalized to [0,1]/[-1,1] before use.</summary>
    public bool? Normalized { get; set; }

    /// <summary>The number of elements referenced by this accessor.</summary>
    public int Count { get; set; }

    /// <summary>The element shape: "SCALAR", "VEC2", "VEC3", "VEC4", "MAT2", "MAT3", "MAT4".</summary>
    public string Type { get; set; } = "SCALAR";

    /// <summary>The per-component maximum of the accessor's data. Mandatory for POSITION.</summary>
    public float[]? Max { get; set; }

    /// <summary>The per-component minimum of the accessor's data. Mandatory for POSITION.</summary>
    public float[]? Min { get; set; }

    /// <summary>The user-defined name of this accessor.</summary>
    public string? Name { get; set; }
}

/// <summary>
/// A view into a <see cref="Buffer"/>: a contiguous byte range with an optional GPU target and
/// vertex stride. See the glTF 2.0 specification, §3.6.1 (Buffers and Buffer Views).
/// </summary>
public sealed class BufferView
{
    /// <summary>The index of the buffer.</summary>
    public int Buffer { get; set; }

    /// <summary>The byte offset into the buffer. Omit when 0 (the default).</summary>
    public int? ByteOffset { get; set; }

    /// <summary>The length of the buffer view in bytes.</summary>
    public int ByteLength { get; set; }

    /// <summary>The stride, in bytes, between vertex attributes. Must not be set on index views.</summary>
    public int? ByteStride { get; set; }

    /// <summary>The intended GPU buffer type: 34962 ARRAY_BUFFER or 34963 ELEMENT_ARRAY_BUFFER.</summary>
    public int? Target { get; set; }

    /// <summary>The user-defined name of this buffer view.</summary>
    public string? Name { get; set; }
}

/// <summary>
/// A buffer of binary geometry data. For a GLB-stored buffer, <see cref="Uri"/> is absent and the
/// data is the GLB BIN chunk. See the glTF 2.0 specification, §3.6.1.
/// </summary>
public sealed class Buffer
{
    /// <summary>
    /// The URI of the buffer data: a relative path to an external <c>.bin</c>, a base64
    /// <c>data:</c> URI, or absent (the GLB BIN chunk).
    /// </summary>
    public string? Uri { get; set; }

    /// <summary>The length of the buffer's logical data in bytes.</summary>
    public int ByteLength { get; set; }

    /// <summary>The user-defined name of this buffer.</summary>
    public string? Name { get; set; }
}
