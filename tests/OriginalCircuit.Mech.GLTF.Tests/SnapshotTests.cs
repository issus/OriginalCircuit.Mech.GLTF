using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Determinism (Milestone 3): the writer must produce byte-stable output for the same input, and
/// a pinned golden snapshot guards the exact compact serialisation.
/// </summary>
public sealed class SnapshotTests
{
    private const string TriangleEmbeddedGltf =
        """{"asset":{"version":"2.0","generator":"OriginalCircuit.Mech.GLTF"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"name":"Triangle","mesh":0}],"meshes":[{"primitives":[{"attributes":{"POSITION":0,"NORMAL":1},"indices":2,"material":0}],"name":"Triangle"}],"materials":[{"name":"Red","pbrMetallicRoughness":{"baseColorFactor":[1,0,0,1],"metallicFactor":0,"roughnessFactor":0.5}}],"accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","max":[1,1,0],"min":[0,0,0]},{"bufferView":1,"componentType":5126,"count":3,"type":"VEC3"},{"bufferView":2,"componentType":5123,"count":3,"type":"SCALAR"}],"bufferViews":[{"buffer":0,"byteLength":36,"target":34962},{"buffer":0,"byteOffset":36,"byteLength":36,"target":34962},{"buffer":0,"byteOffset":72,"byteLength":6,"target":34963}],"buffers":[{"uri":"data:application/octet-stream;base64,AAAAAAAAAAAAAAAAAACAPwAAAAAAAAAAAAAAAAAAgD8AAAAAAAAAAAAAAAAAAIA/AAAAAAAAAAAAAIA/AAAAAAAAAAAAAIA/AAABAAIA","byteLength":78}]}""";

    [Fact]
    public void Triangle_embedded_gltf_matches_the_golden_snapshot()
    {
        string actual = GltfWriter.WriteGltfEmbedded(TriangleFixture.Build(), indented: false);
        Assert.Equal(TriangleEmbeddedGltf, actual);
    }

    [Fact]
    public void Glb_output_is_byte_stable_across_builds()
    {
        byte[] first = GltfWriter.WriteGlb(QuadFixture.Build());
        byte[] second = GltfWriter.WriteGlb(QuadFixture.Build());
        Assert.Equal(first, second);
    }

    [Fact]
    public void Embedded_gltf_output_is_byte_stable_across_builds()
    {
        string first = GltfWriter.WriteGltfEmbedded(QuadFixture.Build());
        string second = GltfWriter.WriteGltfEmbedded(QuadFixture.Build());
        Assert.Equal(first, second);
    }
}
