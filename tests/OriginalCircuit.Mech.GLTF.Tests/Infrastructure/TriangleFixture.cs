using System.Collections.Generic;
using System.Numerics;

namespace OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

/// <summary>
/// A hand-built single-triangle document — the M0 golden fixture. One CCW triangle in the XY
/// plane with a +Z normal and one red dielectric material.
/// </summary>
public static class TriangleFixture
{
    /// <summary>Builds the triangle document.</summary>
    public static GltfDocument Build()
    {
        var positions = new List<Vector3>
        {
            new(0f, 0f, 0f),
            new(1f, 0f, 0f),
            new(0f, 1f, 0f),
        };

        var normals = new List<Vector3>
        {
            new(0f, 0f, 1f),
            new(0f, 0f, 1f),
            new(0f, 0f, 1f),
        };

        var indices = new List<int> { 0, 1, 2 };

        var builder = new GltfBuilder(generator: "OriginalCircuit.Mech.GLTF");
        int material = builder.AddMaterial(new MaterialSpec
        {
            BaseColorFactor = [1.0, 0.0, 0.0, 1.0],
            MetallicFactor = 0.0,
            RoughnessFactor = 0.5,
            Name = "Red",
        });

        var parts = new List<MeshPartSpec> { new(0, indices.Count, material) };
        int mesh = builder.AddMesh(positions, normals, indices, parts, name: "Triangle");
        int node = builder.AddNode(mesh: mesh, name: "Triangle");
        builder.AddScene([node]);

        return builder.Build();
    }
}
