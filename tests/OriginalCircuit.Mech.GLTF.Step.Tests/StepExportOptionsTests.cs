using System.Collections.Generic;
using System.Text.Json.Nodes;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Tessellation;
using StepMaterial = OriginalCircuit.Mech.STEP.Tessellation.Material;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>Milestone 3 export options: material-part merging and far-from-origin rebasing.</summary>
public sealed class StepExportOptionsTests
{
    // A mesh of N independent triangles (3 vertices each), one part per triangle.
    private static TriangleMesh TriangleStrip(params StepMaterial?[] materials)
    {
        var positions = new List<Vec3>();
        var normals = new List<Vec3>();
        var indices = new List<int>();
        var parts = new List<MeshPart>();
        for (int t = 0; t < materials.Length; t++)
        {
            int b = t * 3;
            positions.Add(new Vec3(t, 0, 0));
            positions.Add(new Vec3(t + 1, 0, 0));
            positions.Add(new Vec3(t, 1, 0));
            for (int k = 0; k < 3; k++)
            {
                normals.Add(new Vec3(0, 0, 1));
                indices.Add(b + k);
            }

            parts.Add(new MeshPart(b, 3, materials[t], 100 + t));
        }

        return new TriangleMesh(positions, normals, indices, parts);
    }

    private static SceneNode Root(TriangleMesh mesh) =>
        new("root", Matrix4.Identity, null, [new SceneNode("Part", Matrix4.Identity, mesh, [])]);

    [Fact]
    public void Merging_collapses_same_material_parts_into_one_primitive()
    {
        var red = new StepMaterial(new Rgba(0.8, 0.1, 0.1));
        TriangleMesh mesh = TriangleStrip(red, new StepMaterial(new Rgba(0.8, 0.1, 0.1)));

        GltfDocument merged = new StepGltfExporter(new StepExportOptions { MergeMaterialParts = true }).Convert(Root(mesh));
        GltfDocument unmerged = new StepGltfExporter(new StepExportOptions { MergeMaterialParts = false }).Convert(Root(mesh));

        Assert.Single(merged.Root.Meshes![0].Primitives);
        Assert.Equal(2, unmerged.Root.Meshes![0].Primitives.Count);

        // The single merged primitive spans both triangles' indices.
        Accessor mergedIndex = merged.Root.Accessors![merged.Root.Meshes![0].Primitives[0].Indices!.Value];
        Assert.Equal(6, mergedIndex.Count);
    }

    [Fact]
    public void Merging_groups_non_adjacent_same_material_parts()
    {
        // Materials A, B, A: should merge to two primitives (A spanning parts 0+2, then B).
        var a = new StepMaterial(new Rgba(0.8, 0.1, 0.1));
        var b = new StepMaterial(new Rgba(0.1, 0.1, 0.8));
        TriangleMesh mesh = TriangleStrip(a, b, new StepMaterial(new Rgba(0.8, 0.1, 0.1)));

        GltfDocument doc = new StepGltfExporter(new StepExportOptions { MergeMaterialParts = true }).Convert(Root(mesh));

        Mesh m = doc.Root.Meshes![0];
        Assert.Equal(2, m.Primitives.Count);
        Assert.Equal(2, doc.Root.Materials!.Count);

        // First primitive = material A, two triangles merged (6 indices); second = material B (3).
        Accessor first = doc.Root.Accessors![m.Primitives[0].Indices!.Value];
        Accessor second = doc.Root.Accessors![m.Primitives[1].Indices!.Value];
        Assert.Equal(0, m.Primitives[0].Material);
        Assert.Equal(6, first.Count);
        Assert.Equal(1, m.Primitives[1].Material);
        Assert.Equal(3, second.Count);
    }

    [Fact]
    public void Merged_primitive_extras_carry_all_face_ids()
    {
        var red = new StepMaterial(new Rgba(0.5, 0.5, 0.5));
        TriangleMesh mesh = TriangleStrip(red, new StepMaterial(new Rgba(0.5, 0.5, 0.5)));

        GltfDocument doc = new StepGltfExporter(new StepExportOptions { MergeMaterialParts = true }).Convert(Root(mesh));

        var array = (JsonArray)doc.Root.Meshes![0].Primitives[0].Extras!["stepFaceIds"]!;
        Assert.Equal(2, array.Count);
        Assert.Equal(100L, array[0]!.GetValue<long>());
        Assert.Equal(101L, array[1]!.GetValue<long>());
    }

    [Fact]
    public void Rebasing_moves_far_geometry_to_the_origin_and_compensates_in_the_node()
    {
        // A triangle ~1 km from the origin in X (beyond the 100 m default threshold).
        var positions = new List<Vec3> { new(1_000_000 - 1, 0, 0), new(1_000_000 + 1, 0, 0), new(1_000_000, 1, 0) };
        var normals = new List<Vec3> { new(0, 0, 1), new(0, 0, 1), new(0, 0, 1) };
        var mesh = new TriangleMesh(positions, normals, [0, 1, 2], [new MeshPart(0, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 1)]);

        GltfDocument doc = new StepGltfExporter(new StepExportOptions { RebaseFarFromOrigin = true }).Convert(Root(mesh));

        // Positions are rebased near the origin (|x| ~ 1, not ~1e6).
        Accessor pos = doc.Root.Accessors![0];
        Assert.True(pos.Max![0] <= 2f, $"rebased max X should be small, was {pos.Max![0]}");
        Assert.True(pos.Min![0] >= -2f, $"rebased min X should be small, was {pos.Min![0]}");

        // The occurrence node's transform carries the ~1e6 offset (column-major translation = m[12]).
        int occurrenceNode = doc.Root.Scenes![doc.Root.Scene!.Value].Nodes![0];
        double[] matrix = doc.Root.Nodes![doc.Root.Nodes![occurrenceNode].Children![0]].Matrix!;
        Assert.Equal(1_000_000.0, matrix[12], 0);
    }

    [Fact]
    public void Without_rebasing_far_geometry_keeps_its_world_coordinates()
    {
        var positions = new List<Vec3> { new(1_000_000 - 1, 0, 0), new(1_000_000 + 1, 0, 0), new(1_000_000, 1, 0) };
        var normals = new List<Vec3> { new(0, 0, 1), new(0, 0, 1), new(0, 0, 1) };
        var mesh = new TriangleMesh(positions, normals, [0, 1, 2], [new MeshPart(0, 3, new StepMaterial(new Rgba(0.5, 0.5, 0.5)), 1)]);

        GltfDocument doc = new StepGltfExporter(new StepExportOptions { RebaseFarFromOrigin = false }).Convert(Root(mesh));

        Accessor pos = doc.Root.Accessors![0];
        Assert.True(pos.Max![0] > 900_000f, "positions should stay near 1e6 without rebasing");
    }
}
