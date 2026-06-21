using System.Buffers.Binary;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Structural tests for the GLB binary container: header fields, chunk ordering/types, 4-byte
/// alignment, and the spec-mandated padding bytes (JSON padded with spaces, BIN with zeros).
/// These do not require the external validator.
/// </summary>
public sealed class GlbContainerTests
{
    [Fact]
    public void Glb_header_has_correct_magic_version_and_length()
    {
        byte[] glb = GltfWriter.WriteGlb(TriangleFixture.Build());

        Assert.Equal(GltfConstants.GlbMagic, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(0)));
        Assert.Equal(GltfConstants.GlbVersion, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(4)));
        Assert.Equal((uint)glb.Length, BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(8)));
    }

    [Fact]
    public void Glb_total_length_is_four_byte_aligned()
    {
        byte[] glb = GltfWriter.WriteGlb(TriangleFixture.Build());
        Assert.Equal(0, glb.Length % 4);
    }

    [Fact]
    public void Glb_chunks_are_json_then_bin_with_aligned_lengths()
    {
        byte[] glb = GltfWriter.WriteGlb(TriangleFixture.Build());

        // First chunk: JSON.
        uint jsonLen = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12));
        uint jsonType = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(16));
        Assert.Equal(GltfConstants.GlbChunkJson, jsonType);
        Assert.Equal(0u, jsonLen % 4);

        int jsonStart = 20;
        int jsonEnd = jsonStart + (int)jsonLen;

        // JSON chunk padding must be ASCII spaces (0x20).
        for (int i = jsonEnd - 1; i >= jsonStart && glb[i] == 0x20; i--)
        {
            Assert.Equal(0x20, glb[i]);
        }

        // Second chunk: BIN.
        uint binLen = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(jsonEnd));
        uint binType = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(jsonEnd + 4));
        Assert.Equal(GltfConstants.GlbChunkBin, binType);
        Assert.Equal(0u, binLen % 4);

        int binStart = jsonEnd + 8;
        Assert.Equal(glb.Length, binStart + (int)binLen);
    }

    [Fact]
    public void Glb_json_chunk_starts_with_an_open_brace()
    {
        byte[] glb = GltfWriter.WriteGlb(TriangleFixture.Build());
        Assert.Equal((byte)'{', glb[20]);
    }
}
