using System.Collections.Generic;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Tessellation;
using StepMaterial = OriginalCircuit.Mech.STEP.Tessellation.Material;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>
/// Translation behaviour on hand-built STEP scenes: the conversion root, mesh reference-dedup,
/// material value-dedup, face-id extras, occurrence transforms, and the empty-scene case.
/// </summary>
public sealed class StepGltfExporterTests
{
    private static TriangleMesh QuadMesh(StepMaterial partA, StepMaterial partB)
    {
        var positions = new List<Vec3> { new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0) };
        var normals = new List<Vec3> { new(0, 0, 1), new(0, 0, 1), new(0, 0, 1), new(0, 0, 1) };
        var indices = new List<int> { 0, 1, 2, 0, 2, 3 };
        var parts = new List<MeshPart> { new(0, 3, partA, 101), new(3, 3, partB, 202) };
        return new TriangleMesh(positions, normals, indices, parts);
    }

    private static SceneNode Root(params SceneNode[] children) => new("root", Matrix4.Identity, null, children);

    private static GltfDocument Convert(SceneNode root, StepExportOptions? options = null) =>
        new StepGltfExporter(options).Convert(root);

    private static Node RootNodeOf(GltfDocument doc)
    {
        int rootIndex = doc.Root.Scenes![doc.Root.Scene!.Value].Nodes![0];
        return doc.Root.Nodes![rootIndex];
    }

    [Fact]
    public void Conversion_root_carries_the_axis_unit_matrix_and_parents_the_occurrence()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.8, 0.1, 0.1)), new StepMaterial(new Rgba(0.8, 0.1, 0.1)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])));

        Node root = RootNodeOf(doc);
        Assert.Equal(StepCoordinates.ZUpMillimetresToYUpMetres(), root.Matrix);
        Assert.Single(root.Children!);

        // The occurrence sits at identity, so its node omits the matrix and references mesh 0.
        Node occurrence = doc.Root.Nodes![root.Children![0]];
        Assert.Null(occurrence.Matrix);
        Assert.Equal(0, occurrence.Mesh);
        Assert.Equal("Part", occurrence.Name);
    }

    [Fact]
    public void Meshes_are_deduplicated_by_reference()
    {
        TriangleMesh shared = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        GltfDocument doc = Convert(Root(
            new SceneNode("A", Matrix4.Identity, shared, []),
            new SceneNode("B", Matrix4.Translation(new Vec3(10, 0, 0)), shared, [])));

        Assert.Single(doc.Root.Meshes!);
        Node root = RootNodeOf(doc);
        foreach (int childIndex in root.Children!)
        {
            Assert.Equal(0, doc.Root.Nodes![childIndex].Mesh);
        }
    }

    [Fact]
    public void Materials_are_deduplicated_by_value_not_reference()
    {
        // Two DISTINCT Material instances with identical colour+name must collapse to one material.
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.2, 0.4, 0.6)), new StepMaterial(new Rgba(0.2, 0.4, 0.6)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])));

        Assert.Single(doc.Root.Materials!);
        Mesh m = doc.Root.Meshes![0];
        Assert.Equal(0, m.Primitives[0].Material);
        Assert.Equal(0, m.Primitives[1].Material);
    }

    [Fact]
    public void Distinct_colours_produce_distinct_materials()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.8, 0.1, 0.1)), new StepMaterial(new Rgba(0.1, 0.1, 0.8)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])));

        Assert.Equal(2, doc.Root.Materials!.Count);
        Mesh m = doc.Root.Meshes![0];
        Assert.NotEqual(m.Primitives[0].Material, m.Primitives[1].Material);
    }

    [Fact]
    public void Base_colour_is_converted_srgb_to_linear()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.8, 0.1, 0.1)), new StepMaterial(new Rgba(0.8, 0.1, 0.1)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])));

        // STEP's sRGB display colour is gamma-expanded to glTF's linear baseColorFactor.
        double[] baseColor = doc.Root.Materials![0].PbrMetallicRoughness!.BaseColorFactor!;
        Assert.Equal(0.6038, baseColor[0], 3);
        Assert.Equal(0.0100, baseColor[1], 3);
        Assert.Equal(0.0100, baseColor[2], 3);
        Assert.Equal(1.0, baseColor[3]);
    }

    [Fact]
    public void Source_face_ids_are_recorded_in_primitive_extras_by_default()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])));

        System.Text.Json.Nodes.JsonNode extrasA = doc.Root.Meshes![0].Primitives[0].Extras!;
        System.Text.Json.Nodes.JsonNode extrasB = doc.Root.Meshes![0].Primitives[1].Extras!;
        Assert.Equal(101L, extrasA["stepFaceId"]!.GetValue<long>());
        Assert.Equal(202L, extrasB["stepFaceId"]!.GetValue<long>());
    }

    [Fact]
    public void Face_ids_can_be_disabled()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])), new StepExportOptions { IncludeFaceIds = false });

        Assert.Null(doc.Root.Meshes![0].Primitives[0].Extras);
    }

    [Fact]
    public void Occurrence_world_transform_becomes_the_node_matrix()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        var transform = Matrix4.Translation(new Vec3(5, 6, 7));
        GltfDocument doc = Convert(Root(new SceneNode("Part", transform, mesh, [])));

        Node occurrence = doc.Root.Nodes![RootNodeOf(doc).Children![0]];
        Assert.Equal(StepCoordinates.ProbeColumnMajor(transform), occurrence.Matrix);
    }

    [Fact]
    public void Axis_conversion_can_be_disabled()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        GltfDocument doc = Convert(Root(new SceneNode("Part", Matrix4.Identity, mesh, [])), new StepExportOptions { ApplyAxisConversion = false });

        Assert.Null(RootNodeOf(doc).Matrix);
    }

    [Fact]
    public void Empty_scene_produces_a_valid_buffer_less_document()
    {
        GltfDocument doc = Convert(Root());

        Assert.Null(doc.Root.Nodes);
        Assert.Null(doc.Root.Buffers);
        Assert.Null(doc.Root.Meshes);
        Assert.NotNull(doc.Root.Scenes);
        Assert.Equal("2.0", doc.Root.Asset.Version);
    }

    [Fact]
    public void Nodes_with_null_mesh_are_skipped()
    {
        TriangleMesh mesh = QuadMesh(new StepMaterial(new Rgba(0.5, 0.5, 0.5)), new StepMaterial(new Rgba(0.5, 0.5, 0.5)));
        GltfDocument doc = Convert(Root(
            new SceneNode("Empty", Matrix4.Identity, null, []),
            new SceneNode("Part", Matrix4.Identity, mesh, [])));

        // Only the meshable occurrence becomes a child of the conversion root.
        Assert.Single(RootNodeOf(doc).Children!);
    }
}
