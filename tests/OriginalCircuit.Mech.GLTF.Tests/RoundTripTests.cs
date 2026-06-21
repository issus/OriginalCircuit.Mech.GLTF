using System;
using System.IO;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Write → read → write round-trips. Re-serialising a parsed document must reproduce byte-identical
/// output, which exercises both the reader and the writer's determinism.
/// </summary>
public sealed class RoundTripTests : IDisposable
{
    private readonly string _tempDir;

    public RoundTripTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "oc-gltf-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Glb_round_trips_byte_identically()
    {
        GltfDocument original = QuadFixture.Build();

        byte[] glb1 = GltfWriter.WriteGlb(original);
        GltfDocument parsed = GltfReader.ReadGlb(glb1);
        byte[] glb2 = GltfWriter.WriteGlb(parsed);

        Assert.Equal(glb1, glb2);
        Assert.Equal(original.Binary, parsed.Binary);
    }

    [Fact]
    public void Gltf_embedded_round_trips_byte_identically()
    {
        GltfDocument original = QuadFixture.Build();

        string json1 = GltfWriter.WriteGltfEmbedded(original);
        GltfDocument parsed = GltfReader.ReadGltf(json1);
        string json2 = GltfWriter.WriteGltfEmbedded(parsed);

        Assert.Equal(json1, json2);
        Assert.Equal(original.Binary, parsed.Binary);
    }

    [Fact]
    public void Gltf_external_round_trips_via_files()
    {
        GltfDocument original = QuadFixture.Build();
        string gltfPath = Path.Combine(_tempDir, "quad.gltf");

        GltfWriter.WriteGltfExternalFile(original, gltfPath);
        GltfDocument parsed = GltfReader.ReadGltfFile(gltfPath);

        Assert.Equal(original.Binary, parsed.Binary);
        Assert.Equal(original.Root.Meshes!.Count, parsed.Root.Meshes!.Count);
        Assert.Equal(original.Root.Accessors!.Count, parsed.Root.Accessors!.Count);
    }
}
