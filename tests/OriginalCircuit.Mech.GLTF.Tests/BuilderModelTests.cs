using System.Collections.Generic;
using System.Numerics;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Unit tests for the document model the builder produces: POSITION min/max from narrowed floats,
/// index-width selection per mesh, accessor/buffer-view shape, alignment, and PBR material fields.
/// </summary>
public sealed class BuilderModelTests
{
    [Fact]
    public void Triangle_position_accessor_has_correct_min_max_and_type()
    {
        GltfDocument doc = TriangleFixture.Build();
        Accessor position = doc.Root.Accessors![0];

        Assert.Equal("VEC3", position.Type);
        Assert.Equal(GltfConstants.Float, position.ComponentType);
        Assert.Equal(3, position.Count);
        Assert.Equal(new[] { 0f, 0f, 0f }, position.Min!);
        Assert.Equal(new[] { 1f, 1f, 0f }, position.Max!);
    }

    [Fact]
    public void Position_min_max_are_computed_from_narrowed_floats()
    {
        // 0.1 and 0.2 are not exactly representable as float32; they must round-trip as the
        // narrowed float values (e.g. 0.1 -> 0.10000000149011612), never the double literals.
        var positions = new List<Vector3> { new(0.1f, 0.2f, 0f), new(2f, 0.2f, 0f), new(0.1f, 3f, 0f) };
        var indices = new List<int> { 0, 1, 2 };

        var builder = new GltfBuilder();
        int mesh = builder.AddMesh(positions, null, indices, [new MeshPartSpec(0, 3, null)]);
        GltfDocument doc = builder.Build();

        Accessor position = doc.Root.Accessors![mesh];
        // min/max must be the float values, bit-for-bit, not the double literals.
        Assert.Equal(0.1f, position.Min![0]);
        Assert.Equal(0.2f, position.Min![1]);
        Assert.Equal(2f, position.Max![0]);
        Assert.Equal(3f, position.Max![1]);
    }

    [Fact]
    public void Small_mesh_uses_unsigned_short_indices()
    {
        GltfDocument doc = TriangleFixture.Build();

        // The triangle's index accessor (last accessor): SCALAR / UNSIGNED_SHORT.
        Accessor index = doc.Root.Accessors![^1];
        Assert.Equal("SCALAR", index.Type);
        Assert.Equal(GltfConstants.UnsignedShort, index.ComponentType);
        Assert.Equal(3, index.Count);
    }

    [Fact]
    public void Mesh_with_large_indices_uses_unsigned_int()
    {
        // 65537 vertices so the max index (65536) exceeds the UNSIGNED_SHORT ceiling.
        const int count = 65537;
        var positions = new List<Vector3>(count);
        for (int i = 0; i < count; i++)
        {
            positions.Add(new Vector3(i, 0f, 0f));
        }

        var indices = new List<int> { 0, count - 1, 1 };

        var builder = new GltfBuilder();
        builder.AddMesh(positions, null, indices, [new MeshPartSpec(0, 3, null)]);
        GltfDocument doc = builder.Build();

        Accessor index = doc.Root.Accessors![^1];
        Assert.Equal(GltfConstants.UnsignedInt, index.ComponentType);
    }

    [Fact]
    public void Buffer_byte_length_matches_binary_and_views_are_aligned()
    {
        GltfDocument doc = TriangleFixture.Build();

        Assert.Equal(doc.Binary.Length, doc.Root.Buffers![0].ByteLength);
        foreach (BufferView view in doc.Root.BufferViews!)
        {
            int offset = view.ByteOffset ?? 0;
            Assert.Equal(0, offset % 4);
        }
    }

    [Fact]
    public void Material_is_linear_passthrough_with_explicit_metallic_roughness()
    {
        GltfDocument doc = TriangleFixture.Build();
        Material material = doc.Root.Materials![0];
        PbrMetallicRoughness pbr = material.PbrMetallicRoughness!;

        Assert.Equal("Red", material.Name);
        Assert.Equal(new[] { 1.0, 0.0, 0.0, 1.0 }, pbr.BaseColorFactor!);
        Assert.Equal(0.0, pbr.MetallicFactor);
        Assert.Equal(0.5, pbr.RoughnessFactor);
        // OPAQUE is the default and should be omitted from the JSON.
        Assert.Null(material.AlphaMode);
    }

    [Fact]
    public void Empty_builder_produces_a_valid_buffer_less_document()
    {
        var builder = new GltfBuilder("test");
        builder.AddScene([]);
        GltfDocument doc = builder.Build();

        Assert.Equal("2.0", doc.Root.Asset.Version);
        Assert.Null(doc.Root.Buffers);
        Assert.Null(doc.Root.Accessors);
        Assert.Empty(doc.Binary);
    }
}
