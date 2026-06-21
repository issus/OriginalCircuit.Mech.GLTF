using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Serialises a <see cref="GltfDocument"/> to the three glTF 2.0 container forms: binary
/// <c>.glb</c>, JSON <c>.gltf</c> with a base64-embedded buffer, and JSON <c>.gltf</c> with an
/// external <c>.bin</c>. Output is deterministic (stable property order, invariant-culture numbers)
/// and serialised through the source-generated context, so the writer is NativeAOT/trim-safe.
/// </summary>
public static class GltfWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Serialises the document as a binary <c>.glb</c> blob.</summary>
    public static byte[] WriteGlb(GltfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        // The GLB-stored buffer is referenced implicitly by the BIN chunk: it must have no uri.
        if (document.Root.Buffers is { Count: > 0 } buffers)
        {
            buffers[0].Uri = null;
        }

        byte[] json = SerializeRoot(document.Root, indented: false);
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
        EmbedBuffer(document);
        return Utf8NoBom.GetString(SerializeRoot(document.Root, indented));
    }

    /// <summary>Writes the document to a <c>.gltf</c> file with a base64-embedded buffer.</summary>
    public static void WriteGltfEmbeddedFile(GltfDocument document, string path, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(path);
        EmbedBuffer(document);
        File.WriteAllBytes(path, SerializeRoot(document.Root, indented));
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
        if (document.Root.Buffers is { Count: > 0 } buffers)
        {
            buffers[0].Uri = document.Binary.Length > 0 ? binName : null;
        }

        File.WriteAllBytes(gltfPath, SerializeRoot(document.Root, indented));

        if (document.Binary.Length > 0)
        {
            string directory = Path.GetDirectoryName(gltfPath) ?? string.Empty;
            File.WriteAllBytes(Path.Combine(directory, binName), document.Binary);
        }
    }

    private static void EmbedBuffer(GltfDocument document)
    {
        if (document.Root.Buffers is { Count: > 0 } buffers)
        {
            buffers[0].Uri = document.Binary.Length > 0
                ? "data:application/octet-stream;base64," + Convert.ToBase64String(document.Binary)
                : null;
        }
    }

    // Serialises through a Utf8JsonWriter (so we control the encoder and indentation) using the
    // source-generated type info (so no reflection is required — NativeAOT/trim-safe).
    private static byte[] SerializeRoot(GltfRoot root, bool indented)
    {
        using var stream = new MemoryStream();
        var writerOptions = new JsonWriterOptions
        {
            Indented = indented,
            // Relaxed escaping keeps numbers/strings/base64 clean; output is never embedded in HTML.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        using (var writer = new Utf8JsonWriter(stream, writerOptions))
        {
            JsonSerializer.Serialize(writer, root, GltfJsonContext.Default.GltfRoot);
        }

        return stream.ToArray();
    }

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
