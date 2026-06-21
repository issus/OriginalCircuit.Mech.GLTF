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
        var meshEntries = new Dictionary<TriangleMesh, MeshEntry>(ReferenceEqualityComparer.Instance);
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

            MeshEntry entry = GetOrAddMesh(builder, mesh, meshEntries, materialIndices);

            // If the mesh was rebased to the origin, fold the offset into the placing transform so
            // the world position is unchanged: T' = T * Translate(offset).
            Matrix4 transform = entry.HasOffset
                ? occurrence.Transform * Matrix4.Translation(entry.Offset)
                : occurrence.Transform;

            double[]? matrix = StepCoordinates.IsIdentity(transform) ? null : StepCoordinates.ProbeColumnMajor(transform);
            childNodes.Add(builder.AddNode(mesh: entry.Index, matrix: matrix, name: occurrence.Name));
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

    private MeshEntry GetOrAddMesh(
        GltfBuilder builder,
        TriangleMesh mesh,
        Dictionary<TriangleMesh, MeshEntry> meshEntries,
        Dictionary<MaterialKey, int> materialIndices)
    {
        if (meshEntries.TryGetValue(mesh, out MeshEntry existing))
        {
            return existing;
        }

        Vec3 offset = _options.RebaseFarFromOrigin ? ComputeRebaseOffset(mesh) : Vec3.Zero;

        var positions = new List<Vector3>(mesh.Positions.Count);
        foreach (Vec3 p in mesh.Positions)
        {
            positions.Add(new Vector3((float)(p.X - offset.X), (float)(p.Y - offset.Y), (float)(p.Z - offset.Z)));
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

        // Resolve the glTF material index for each part first (this fixes material ordering).
        var partMaterials = new int?[mesh.Parts.Count];
        for (int i = 0; i < mesh.Parts.Count; i++)
        {
            Material? material = mesh.Parts[i].Material;
            partMaterials[i] = material is null ? null : GetOrAddMaterial(builder, material, materialIndices);
        }

        (IReadOnlyList<int> indices, List<MeshPartSpec> parts) = _options.MergeMaterialParts
            ? BuildMergedParts(mesh, partMaterials)
            : BuildPerFaceParts(mesh, partMaterials);

        int index = builder.AddMesh(positions, normals, indices, parts);
        var entry = new MeshEntry(index, offset);
        meshEntries[mesh] = entry;
        return entry;
    }

    private (IReadOnlyList<int> Indices, List<MeshPartSpec> Parts) BuildPerFaceParts(TriangleMesh mesh, int?[] partMaterials)
    {
        var parts = new List<MeshPartSpec>(mesh.Parts.Count);
        for (int i = 0; i < mesh.Parts.Count; i++)
        {
            MeshPart part = mesh.Parts[i];
            JsonNode? extras = _options.IncludeFaceIds ? new JsonObject { ["stepFaceId"] = part.SourceFaceId } : null;
            parts.Add(new MeshPartSpec(part.IndexOffset, part.IndexCount, partMaterials[i], extras));
        }

        return (mesh.Indices, parts);
    }

    private (IReadOnlyList<int> Indices, List<MeshPartSpec> Parts) BuildMergedParts(TriangleMesh mesh, int?[] partMaterials)
    {
        // Group parts by material index, preserving first-seen order for deterministic output.
        // A null material is keyed as the -1 sentinel (real material indices are non-negative).
        const int noMaterial = -1;
        var order = new List<int>();
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < mesh.Parts.Count; i++)
        {
            int key = partMaterials[i] ?? noMaterial;
            if (!groups.TryGetValue(key, out List<int>? list))
            {
                list = [];
                groups[key] = list;
                order.Add(key);
            }

            list.Add(i);
        }

        var indices = new List<int>(mesh.Indices.Count);
        var parts = new List<MeshPartSpec>(order.Count);
        foreach (int key in order)
        {
            int start = indices.Count;
            JsonArray? faceIds = _options.IncludeFaceIds ? new JsonArray() : null;
            foreach (int partIndex in groups[key])
            {
                MeshPart part = mesh.Parts[partIndex];
                for (int k = part.IndexOffset; k < part.IndexOffset + part.IndexCount; k++)
                {
                    indices.Add(mesh.Indices[k]);
                }

                // JsonValue.Create(long) (not the generic Add<T>) keeps this reflection-free.
                faceIds?.Add(JsonValue.Create(part.SourceFaceId));
            }

            JsonNode? extras = faceIds is null ? null : new JsonObject { ["stepFaceIds"] = faceIds };
            parts.Add(new MeshPartSpec(start, indices.Count - start, key == noMaterial ? null : key, extras));
        }

        return (indices, parts);
    }

    private Vec3 ComputeRebaseOffset(TriangleMesh mesh)
    {
        if (mesh.Positions.Count == 0)
        {
            return Vec3.Zero;
        }

        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        foreach (Vec3 p in mesh.Positions)
        {
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
        }

        var centre = new Vec3((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2);
        return centre.Length > _options.RebaseThreshold ? centre : Vec3.Zero;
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

    /// <summary>A deduplicated mesh's glTF index plus any rebase offset applied to its vertices.</summary>
    private readonly record struct MeshEntry(int Index, Vec3 Offset)
    {
        public bool HasOffset => Offset.X != 0.0 || Offset.Y != 0.0 || Offset.Z != 0.0;
    }

    /// <summary>Value-equality key for material deduplication: colour components plus the name.</summary>
    private readonly record struct MaterialKey(double R, double G, double B, double A, string? Name);
}
