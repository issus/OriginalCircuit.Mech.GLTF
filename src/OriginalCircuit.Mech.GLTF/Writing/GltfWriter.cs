using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Serialises a <see cref="GltfDocument"/> to the three glTF 2.0 container forms: binary
/// <c>.glb</c>, JSON <c>.gltf</c> with a base64-embedded buffer, and JSON <c>.gltf</c> with an
/// external <c>.bin</c>. Output is deterministic (stable property order, invariant-culture numbers).
/// </summary>
public static class GltfWriter
{
    /// <summary>Serialises the document as a binary <c>.glb</c> blob.</summary>
    public static byte[] WriteGlb(GltfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        // The GLB-stored buffer is referenced implicitly by the BIN chunk: it must have no uri.
        if (document.Root.Buffers is { Count: > 0 } buffers)
        {
            buffers[0].Uri = null;
        }

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(document.Root, GetOptions(indented: false));
        byte[] bin = document.Binary;

        int jsonChunkLength = AlignedLength(json.Length, 4);
        bool hasBin = bin.Length > 0;
        int binChunkLength = hasBin ? AlignedLength(bin.Length, 4) : 0;

        int totalLength = 12 + 8 + jsonChunkLength + (hasBin ? 8 + binChunkLength : 0);

        using var stream = new MemoryStream(totalLength);
        using (var writer = new BinaryWriter(stream))
        {
            // Header: magic, version, total file length (all little-endian uint32).
            writer.Write(GltfConstants.GlbMagic);
            writer.Write(GltfConstants.GlbVersion);
            writer.Write((uint)totalLength);

            // JSON chunk — first, exactly one, padded to a 4-byte boundary with spaces (0x20).
            writer.Write((uint)jsonChunkLength);
            writer.Write(GltfConstants.GlbChunkJson);
            writer.Write(json);
            WritePadding(writer, jsonChunkLength - json.Length, 0x20);

            // BIN chunk — second, optional, padded to a 4-byte boundary with zeros (0x00).
            if (hasBin)
            {
                writer.Write((uint)binChunkLength);
                writer.Write(GltfConstants.GlbChunkBin);
                writer.Write(bin);
                WritePadding(writer, binChunkLength - bin.Length, 0x00);
            }
        }

        return stream.ToArray();
    }

    /// <summary>Writes the document to a <c>.glb</c> file.</summary>
    public static void WriteGlbFile(GltfDocument document, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        File.WriteAllBytes(path, WriteGlb(document));
    }

    /// <summary>
    /// Serialises the document as a <c>.gltf</c> JSON string with the binary buffer embedded as a
    /// base64 <c>data:</c> URI.
    /// </summary>
    public static string WriteGltfEmbedded(GltfDocument document, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.Root.Buffers is { Count: > 0 })
        {
            document.Root.Buffers[0].Uri = document.Binary.Length > 0
                ? "data:application/octet-stream;base64," + Convert.ToBase64String(document.Binary)
                : null;
        }

        return JsonSerializer.Serialize(document.Root, GetOptions(indented));
    }

    /// <summary>Writes the document to a <c>.gltf</c> file with a base64-embedded buffer.</summary>
    public static void WriteGltfEmbeddedFile(GltfDocument document, string path, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        File.WriteAllText(path, WriteGltfEmbedded(document, indented));
    }

    /// <summary>
    /// Writes the document to a <c>.gltf</c> file plus a sibling external <c>.bin</c> (named after
    /// the <c>.gltf</c>). The buffer's <c>uri</c> is the relative <c>.bin</c> file name.
    /// </summary>
    public static void WriteGltfExternalFile(GltfDocument document, string gltfPath, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(gltfPath);

        string binName = Path.GetFileNameWithoutExtension(gltfPath) + ".bin";
        if (document.Root.Buffers is { Count: > 0 })
        {
            document.Root.Buffers[0].Uri = document.Binary.Length > 0 ? binName : null;
        }

        string json = JsonSerializer.Serialize(document.Root, GetOptions(indented));
        File.WriteAllText(gltfPath, json);

        if (document.Binary.Length > 0)
        {
            string directory = Path.GetDirectoryName(gltfPath) ?? string.Empty;
            File.WriteAllBytes(Path.Combine(directory, binName), document.Binary);
        }
    }

    private static JsonSerializerOptions GetOptions(bool indented) => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Relaxed escaping keeps numbers/strings clean and JSON-valid; we never embed into HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = indented,
    };

    private static int AlignedLength(int length, int alignment)
    {
        int remainder = length % alignment;
        return remainder == 0 ? length : length + (alignment - remainder);
    }

    private static void WritePadding(BinaryWriter writer, int count, byte value)
    {
        for (int i = 0; i < count; i++)
        {
            writer.Write(value);
        }
    }
}
