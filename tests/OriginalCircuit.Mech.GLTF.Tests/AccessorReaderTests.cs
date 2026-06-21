using System.Numerics;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>Decoding vertex/index data back out of a built document's accessors and buffer.</summary>
public sealed class AccessorReaderTests
{
    [Fact]
    public void Reads_position_vectors_back_from_the_triangle()
    {
        GltfDocument doc = TriangleFixture.Build();

        Vector3[] positions = AccessorReader.ReadVector3(doc, 0);

        Assert.Equal(3, positions.Length);
        Assert.Equal(new Vector3(0, 0, 0), positions[0]);
        Assert.Equal(new Vector3(1, 0, 0), positions[1]);
        Assert.Equal(new Vector3(0, 1, 0), positions[2]);
    }

    [Fact]
    public void Reads_unsigned_short_indices()
    {
        GltfDocument doc = TriangleFixture.Build();

        // The triangle's index accessor is the last one.
        int indexAccessor = doc.Root.Accessors!.Count - 1;
        int[] indices = AccessorReader.ReadIndices(doc, indexAccessor);

        Assert.Equal([0, 1, 2], indices);
    }

    [Fact]
    public void Reads_unsigned_int_indices_from_a_large_mesh()
    {
        const int count = 65537;
        var positions = new System.Collections.Generic.List<Vector3>(count);
        for (int i = 0; i < count; i++)
        {
            positions.Add(new Vector3(i, 0f, 0f));
        }

        var builder = new GltfBuilder();
        builder.AddMesh(positions, null, [0, count - 1, 1], [new MeshPartSpec(0, 3, null)]);
        GltfDocument doc = builder.Build();

        int[] indices = AccessorReader.ReadIndices(doc, doc.Root.Accessors!.Count - 1);
        Assert.Equal([0, count - 1, 1], indices);
    }
}
