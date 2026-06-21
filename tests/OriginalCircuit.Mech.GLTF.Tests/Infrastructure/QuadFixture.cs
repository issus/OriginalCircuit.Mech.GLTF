using System.Collections.Generic;
using System.Numerics;

namespace OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

/// <summary>
/// A unit quad (two triangles) split into two primitives with two materials — exercises a mesh
/// with multiple primitives sharing one POSITION/NORMAL pair but distinct index accessors and
/// materials.
/// </summary>
public static class QuadFixture
{
    /// <summary>Builds the two-material quad document.</summary>
    public static GltfDocument Build()
    {
        var positions = new List<Vector3>
        {
            new(0f, 0f, 0f),
            new(1f, 0f, 0f),
            new(1f, 1f, 0f),
            new(0f, 1f, 0f),
        };

        var normals = new List<Vector3>
        {
            new(0f, 0f, 1f),
            new(0f, 0f, 1f),
            new(0f, 0f, 1f),
            new(0f, 0f, 1f),
        };

        // Two triangles: (0,1,2) and (0,2,3).
        var indices = new List<int> { 0, 1, 2, 0, 2, 3 };

        var builder = new GltfBuilder(generator: "OriginalCircuit.Mech.GLTF");
        int red = builder.AddMaterial(new MaterialSpec { BaseColorFactor = [0.8, 0.1, 0.1, 1.0], MetallicFactor = 0.0, RoughnessFactor = 0.5, Name = "Red" });
        int blue = builder.AddMaterial(new MaterialSpec { BaseColorFactor = [0.1, 0.1, 0.8, 1.0], MetallicFactor = 0.0, RoughnessFactor = 0.5, Name = "Blue" });

        var parts = new List<MeshPartSpec>
        {
            new(0, 3, red),
            new(3, 3, blue),
        };

        int mesh = builder.AddMesh(positions, normals, indices, parts, name: "Quad");
        int node = builder.AddNode(mesh: mesh, name: "Quad");
        builder.AddScene([node]);

        return builder.Build();
    }
}
