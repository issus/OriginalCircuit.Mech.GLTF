using System;
using System.Collections.Generic;
using System.Linq;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Core;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Tessellation;
using StepMaterial = OriginalCircuit.Mech.STEP.Tessellation.Material;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>
/// Milestone 4: glTF → faceted STEP import, including the full STEP → glTF → STEP round-trip that
/// must recover the original millimetre/Z-up coordinates.
/// </summary>
public sealed class GltfStepImportTests
{
    private static SceneNode SingleTriangleScene(Vec3 a, Vec3 b, Vec3 c)
    {
        var positions = new List<Vec3> { a, b, c };
        var normals = new List<Vec3> { new(0, 0, 1), new(0, 0, 1), new(0, 0, 1) };
        var mesh = new TriangleMesh(positions, normals, [0, 1, 2], [new MeshPart(0, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 1)]);
        return new SceneNode("root", Matrix4.Identity, null, [new SceneNode("Part", Matrix4.Identity, mesh, [])]);
    }

    // Re-serialise and re-parse so the test also proves the output is syntactically valid STEP.
    private static StepFile RoundTripParse(StepFile file)
    {
        var writer = new System.IO.StringWriter();
        file.Write(writer);
        return StepFile.Parse(writer.ToString());
    }

    private static List<Vec3> CartesianPoints(StepFile file) =>
        file.Entities
            .Where(e => e.Keyword == "CARTESIAN_POINT")
            .Select(e => (StepList)e.Parameters[1])
            .Select(l => new Vec3(((StepReal)l.Items[0]).Value, ((StepReal)l.Items[1]).Value, ((StepReal)l.Items[2]).Value))
            .ToList();

    [Fact]
    public void Round_trip_recovers_original_millimetre_coordinates()
    {
        // Asymmetric coordinates so the Z-up/Y-up axis mapping is unambiguous.
        Vec3 a = new(1, 2, 3), b = new(10, 2, 3), c = new(1, 20, 3);
        GltfDocument gltf = StepGltf.ToGltf(SingleTriangleScene(a, b, c));

        StepFile step = RoundTripParse(new GltfStepImporter().Import(gltf));
        List<Vec3> points = CartesianPoints(step);

        foreach (Vec3 expected in new[] { a, b, c })
        {
            Assert.Contains(points, p => p.DistanceTo(expected) < 1e-3);
        }
    }

    [Fact]
    public void Import_produces_one_solid_with_a_face_per_triangle()
    {
        // A tetrahedron: four triangular faces over four vertices.
        Vec3 v0 = new(0, 0, 0), v1 = new(10, 0, 0), v2 = new(0, 10, 0), v3 = new(0, 0, 10);
        var positions = new List<Vec3> { v0, v1, v2, v3 };
        var normals = positions.Select(_ => new Vec3(0, 0, 1)).ToList();
        var indices = new List<int> { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 };
        var parts = new List<MeshPart>
        {
            new(0, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 1),
            new(3, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 2),
            new(6, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 3),
            new(9, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 4),
        };
        var mesh = new TriangleMesh(positions, normals, indices, parts);
        var scene = new SceneNode("root", Matrix4.Identity, null, [new SceneNode("Tetra", Matrix4.Identity, mesh, [])]);

        StepFile step = RoundTripParse(new GltfStepImporter().Import(StepGltf.ToGltf(scene)));

        Assert.Single(step.Entities.Where(e => e.Keyword == "MANIFOLD_SOLID_BREP"));
        Assert.Single(step.Entities.Where(e => e.Keyword == "CLOSED_SHELL"));
        Assert.Equal(4, step.Entities.Count(e => e.Keyword == "ADVANCED_FACE"));

        // The four welded corners are all present.
        List<Vec3> points = CartesianPoints(step);
        foreach (Vec3 corner in positions)
        {
            Assert.Contains(points, p => p.DistanceTo(corner) < 1e-3);
        }
    }

    [Fact]
    public void Non_triangle_primitives_are_skipped()
    {
        GltfDocument gltf = StepGltf.ToGltf(SingleTriangleScene(new(0, 0, 0), new(10, 0, 0), new(0, 10, 0)));
        // Force the primitive to POINTS so the importer ignores it.
        gltf.Root.Meshes![0].Primitives[0].Mode = 0;

        StepFile step = new GltfStepImporter().Import(gltf);
        Assert.Empty(step.Entities.Where(e => e.Keyword == "ADVANCED_FACE"));
    }

    [Fact]
    public void Required_extensions_are_rejected()
    {
        GltfDocument gltf = StepGltf.ToGltf(SingleTriangleScene(new(0, 0, 0), new(10, 0, 0), new(0, 10, 0)));
        gltf.Root.ExtensionsRequired = ["KHR_draco_mesh_compression"];

        Assert.Throws<NotSupportedException>(() => new GltfStepImporter().Import(gltf));
    }
}
