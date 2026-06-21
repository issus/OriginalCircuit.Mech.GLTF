using System;
using System.Buffers.Binary;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Parses the glTF 2.0 container forms back into a <see cref="GltfDocument"/>: binary <c>.glb</c>,
/// and JSON <c>.gltf</c> with either a base64-embedded or an external buffer. Used for round-trip
/// tests and for the glTF → STEP import direction.
/// </summary>
public static class GltfReader
{
    private const string Base64Prefix = "data:application/octet-stream;base64,";

    /// <summary>Parses a GLB blob into a document.</summary>
    public static GltfDocument ReadGlb(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 12)
        {
            throw new InvalidDataException("GLB is too short to contain a header.");
        }

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0));
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4));
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
        if (magic != GltfConstants.GlbMagic)
        {
            throw new InvalidDataException($"Not a GLB file (bad magic 0x{magic:X8}).");
        }

        if (version != GltfConstants.GlbVersion)
        {
            throw new InvalidDataException($"Unsupported GLB version {version}.");
        }

        if (length > bytes.Length)
        {
            throw new InvalidDataException("GLB header length exceeds the actual byte count.");
        }

        GltfRoot? root = null;
        byte[] binary = [];

        int offset = 12;
        while (offset + 8 <= length)
        {
            int chunkLength = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset)));
            uint chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
            int dataStart = offset + 8;
            if (dataStart + chunkLength > length)
            {
                throw new InvalidDataException("GLB chunk length runs past the end of the file.");
            }

            ReadOnlySpan<byte> data = bytes.AsSpan(dataStart, chunkLength);
            if (chunkType == GltfConstants.GlbChunkJson)
            {
                root = JsonSerializer.Deserialize<GltfRoot>(data, Options)
                    ?? throw new InvalidDataException("GLB JSON chunk deserialised to null.");
            }
            else if (chunkType == GltfConstants.GlbChunkBin)
            {
                binary = data.ToArray();
            }

            offset = dataStart + chunkLength;
        }

        if (root is null)
        {
            throw new InvalidDataException("GLB is missing its JSON chunk.");
        }

        binary = TrimToBufferLength(root, binary);
        return new GltfDocument(root, binary);
    }

    /// <summary>Reads a <c>.glb</c> file into a document.</summary>
    public static GltfDocument ReadGlbFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return ReadGlb(File.ReadAllBytes(path));
    }

    /// <summary>
    /// Parses a <c>.gltf</c> JSON string into a document, resolving the buffer. Embedded base64
    /// buffers are decoded; external buffers are resolved with <paramref name="resolveExternal"/>
    /// (given the buffer's <c>uri</c>).
    /// </summary>
    public static GltfDocument ReadGltf(string json, Func<string, byte[]>? resolveExternal = null)
    {
        ArgumentNullException.ThrowIfNull(json);

        GltfRoot root = JsonSerializer.Deserialize<GltfRoot>(json, Options)
            ?? throw new InvalidDataException("glTF JSON deserialised to null.");

        byte[] binary = [];
        if (root.Buffers is { Count: > 0 } buffers)
        {
            string? uri = buffers[0].Uri;
            if (string.IsNullOrEmpty(uri))
            {
                binary = [];
            }
            else if (uri.StartsWith("data:", StringComparison.Ordinal))
            {
                int comma = uri.IndexOf(',', StringComparison.Ordinal);
                if (comma < 0 || !uri.AsSpan(0, comma).Contains("base64", StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Only base64 data: buffer URIs are supported.");
                }

                binary = Convert.FromBase64String(uri[(comma + 1)..]);
            }
            else
            {
                binary = resolveExternal is null
                    ? throw new InvalidDataException($"External buffer '{uri}' needs a resolver.")
                    : resolveExternal(Uri.UnescapeDataString(uri));
            }

            binary = TrimToBufferLength(root, binary);
        }

        return new GltfDocument(root, binary);
    }

    /// <summary>
    /// Reads a <c>.gltf</c> file into a document, resolving an external <c>.bin</c> relative to the
    /// file's directory.
    /// </summary>
    public static GltfDocument ReadGltfFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
        return ReadGltf(File.ReadAllText(path), uri => File.ReadAllBytes(Path.Combine(directory, uri)));
    }

    private static byte[] TrimToBufferLength(GltfRoot root, byte[] binary)
    {
        // The GLB BIN chunk and external .bin may carry up to 3 trailing pad bytes; the buffer's
        // logical length is authoritative.
        if (root.Buffers is { Count: > 0 } buffers)
        {
            int logical = buffers[0].ByteLength;
            if (logical >= 0 && logical < binary.Length)
            {
                return binary[..logical];
            }
        }

        return binary;
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
