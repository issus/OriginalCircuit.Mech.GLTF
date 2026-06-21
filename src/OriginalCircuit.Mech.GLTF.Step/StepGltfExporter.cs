using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>
/// Converts a STEP tessellation <see cref="SceneNode"/> tree into a glTF <see cref="GltfDocument"/>.
/// </summary>
/// <remarks>
/// The STEP tree is flat: a root with identity transform and a null mesh, whose children are placed
/// occurrences carrying absolute world transforms. The exporter emits a single glTF conversion
/// <em>root node</em> (carrying the Z-up-mm → Y-up-m transform) that parents one node per
/// occurrence. Meshes are deduplicated by reference (the tessellator caches one mesh per
/// representation); materials by value (STEP makes a fresh <see cref="Material"/> per face).
/// </remarks>
public sealed class StepGltfExporter
{
    private readonly StepExportOptions _options;

    /// <summary>Creates an exporter with the given options (or the defaults).</summary>
    public StepGltfExporter(StepExportOptions? options = null)
    {
        _options = options ?? StepExportOptions.Default;
    }

    /// <summary>Tessellates a STEP model and converts the resulting scene to a glTF document.</summary>
    public GltfDocument Convert(StepModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Convert(new Tessellator(model).TessellateScene());
    }

    /// <summary>Converts a STEP scene tree to a glTF document.</summary>
    public GltfDocument Convert(SceneNode root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var builder = new GltfBuilder(_options.Generator);
        var meshIndices = new Dictionary<TriangleMesh, int>(ReferenceEqualityComparer.Instance);
        var materialIndices = new Dictionary<MaterialKey, int>();

        // A node carrying a mesh directly is treated as a lone occurrence; otherwise its children are.
        IReadOnlyList<SceneNode> occurrences = root.Mesh is not null ? [root] : root.Children;

        var childNodes = new List<int>();
        foreach (SceneNode occurrence in occurrences)
        {
            if (occurrence.Mesh is not { } mesh)
            {
                continue; // transform-only / empty node: skipped
            }

            int meshIndex = GetOrAddMesh(builder, mesh, meshIndices, materialIndices);
            double[]? matrix = StepCoordinates.IsIdentity(occurrence.Transform)
                ? null
                : StepCoordinates.ProbeColumnMajor(occurrence.Transform);

            childNodes.Add(builder.AddNode(mesh: meshIndex, matrix: matrix, name: occurrence.Name));
        }

        if (childNodes.Count == 0)
        {
            // No meshable geometry: still emit a valid (empty) scene.
            builder.AddScene([]);
            return builder.Build();
        }

        double[]? rootMatrix = _options.ApplyAxisConversion ? StepCoordinates.ZUpMillimetresToYUpMetres() : null;
        int rootNode = builder.AddNode(matrix: rootMatrix, name: root.Name ?? "root", children: childNodes);
        builder.AddScene([rootNode]);

        return builder.Build();
    }

    private int GetOrAddMesh(
        GltfBuilder builder,
        TriangleMesh mesh,
        Dictionary<TriangleMesh, int> meshIndices,
        Dictionary<MaterialKey, int> materialIndices)
    {
        if (meshIndices.TryGetValue(mesh, out int existing))
        {
            return existing;
        }

        var positions = new List<Vector3>(mesh.Positions.Count);
        foreach (Vec3 p in mesh.Positions)
        {
            positions.Add(new Vector3((float)p.X, (float)p.Y, (float)p.Z));
        }

        List<Vector3>? normals = null;
        if (mesh.Normals.Count == mesh.Positions.Count && mesh.Normals.Count > 0)
        {
            normals = new List<Vector3>(mesh.Normals.Count);
            foreach (Vec3 n in mesh.Normals)
            {
                normals.Add(new Vector3((float)n.X, (float)n.Y, (float)n.Z));
            }
        }

        var parts = new List<MeshPartSpec>(mesh.Parts.Count);
        foreach (MeshPart part in mesh.Parts)
        {
            int? material = part.Material is null ? null : GetOrAddMaterial(builder, part.Material, materialIndices);
            JsonNode? extras = _options.IncludeFaceIds
                ? new JsonObject { ["stepFaceId"] = part.SourceFaceId }
                : null;

            parts.Add(new MeshPartSpec(part.IndexOffset, part.IndexCount, material, extras));
        }

        int index = builder.AddMesh(positions, normals, mesh.Indices, parts);
        meshIndices[mesh] = index;
        return index;
    }

    private int GetOrAddMaterial(GltfBuilder builder, Material material, Dictionary<MaterialKey, int> materialIndices)
    {
        var key = new MaterialKey(material.Color.R, material.Color.G, material.Color.B, material.Color.A, material.Name);
        if (materialIndices.TryGetValue(key, out int existing))
        {
            return existing;
        }

        int index = builder.AddMaterial(_options.MaterialPolicy.ToMaterialSpec(material.Color, material.Name, _options.ForceDoubleSided));
        materialIndices[key] = index;
        return index;
    }

    /// <summary>Value-equality key for material deduplication: colour components plus the name.</summary>
    private readonly record struct MaterialKey(double R, double G, double B, double A, string? Name);
}
