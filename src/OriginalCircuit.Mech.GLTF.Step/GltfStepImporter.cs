using System;
using System.Collections.Generic;
using System.Numerics;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.STEP.Build;
using OriginalCircuit.Mech.STEP.Core;
using OriginalCircuit.Mech.STEP.Geometry;

namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>
/// Imports a glTF mesh into a faceted STEP solid (the reverse of <see cref="StepGltfExporter"/>).
/// This is inherently lossy — glTF is a render mesh and STEP is B-rep — so the result is a faceted
/// <c>MANIFOLD_SOLID_BREP</c>: one planar <c>ADVANCED_FACE</c> per triangle, with welded vertices
/// and shared edges. Triangles only; non-triangle primitives are skipped and required extensions
/// are rejected.
/// </summary>
public sealed class GltfStepImporter
{
    private readonly GltfStepImportOptions _options;

    /// <summary>Creates an importer with the given options (or the defaults).</summary>
    public GltfStepImporter(GltfStepImportOptions? options = null)
    {
        _options = options ?? GltfStepImportOptions.Default;
    }

    /// <summary>Imports a glTF document into a STEP file containing one faceted solid.</summary>
    public StepFile Import(GltfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        GltfRoot root = document.Root;

        if (root.ExtensionsRequired is { Count: > 0 } required)
        {
            throw new NotSupportedException(
                $"glTF requires unsupported extension(s): {string.Join(", ", required)}. Faceted import handles triangles only.");
        }

        var vertices = new List<Vec3>();
        var vertexMap = new Dictionary<(long, long, long), int>();
        var triangles = new List<(int A, int B, int C)>();

        foreach (int rootNode in RootNodes(root))
        {
            Collect(document, rootNode, Matrix4.Identity, vertices, vertexMap, triangles);
        }

        return BuildSolid(vertices, triangles);
    }

    /// <summary>Reads a <c>.gltf</c>/<c>.glb</c> file and imports it into a STEP file.</summary>
    public StepFile ImportFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        GltfDocument document = path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
            ? GltfReader.ReadGlbFile(path)
            : GltfReader.ReadGltfFile(path);
        return Import(document);
    }

    /// <summary>Imports a <c>.gltf</c>/<c>.glb</c> file and writes the resulting STEP file to disk.</summary>
    public void ImportToFile(string gltfPath, string stepPath)
    {
        ArgumentNullException.ThrowIfNull(stepPath);
        StepFile file = ImportFile(gltfPath);
        using var stream = System.IO.File.Create(stepPath);
        file.Write(stream);
    }

    private void Collect(
        GltfDocument document,
        int nodeIndex,
        Matrix4 parentWorld,
        List<Vec3> vertices,
        Dictionary<(long, long, long), int> vertexMap,
        List<(int, int, int)> triangles)
    {
        Node node = document.Root.Nodes![nodeIndex];
        Matrix4 world = parentWorld * NodeMatrix(node);

        if (node.Mesh is int meshIndex)
        {
            foreach (MeshPrimitive primitive in document.Root.Meshes![meshIndex].Primitives)
            {
                AddPrimitive(document, primitive, world, vertices, vertexMap, triangles);
            }
        }

        if (node.Children is { } children)
        {
            foreach (int child in children)
            {
                Collect(document, child, world, vertices, vertexMap, triangles);
            }
        }
    }

    private void AddPrimitive(
        GltfDocument document,
        MeshPrimitive primitive,
        Matrix4 world,
        List<Vec3> vertices,
        Dictionary<(long, long, long), int> vertexMap,
        List<(int, int, int)> triangles)
    {
        // Triangles only (mode 4 is the default); skip points/lines/strips/fans.
        if (primitive.Mode is int mode && mode != GltfConstants.Triangles)
        {
            return;
        }

        if (!primitive.Attributes.TryGetValue("POSITION", out int positionAccessor) || primitive.Indices is not int indexAccessor)
        {
            return;
        }

        Vector3[] localPositions = AccessorReader.ReadVector3(document, positionAccessor);
        int[] indices = AccessorReader.ReadIndices(document, indexAccessor);

        // World-transform each vertex once, then convert glTF (Y-up, metres) to STEP (Z-up, mm).
        var stepPositions = new Vec3[localPositions.Length];
        for (int i = 0; i < localPositions.Length; i++)
        {
            Vector3 p = localPositions[i];
            Vec3 worldGltf = world.TransformPoint(new Vec3(p.X, p.Y, p.Z));
            stepPositions[i] = GltfToStep(worldGltf);
        }

        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = MapVertex(stepPositions[indices[t]], vertices, vertexMap);
            int b = MapVertex(stepPositions[indices[t + 1]], vertices, vertexMap);
            int c = MapVertex(stepPositions[indices[t + 2]], vertices, vertexMap);
            if (a != b && b != c && c != a)
            {
                triangles.Add((a, b, c));
            }
        }
    }

    private int MapVertex(Vec3 position, List<Vec3> vertices, Dictionary<(long, long, long), int> vertexMap)
    {
        (long, long, long) key = Quantize(position);
        if (vertexMap.TryGetValue(key, out int index))
        {
            return index;
        }

        index = vertices.Count;
        vertices.Add(position);
        vertexMap[key] = index;
        return index;
    }

    private StepFile BuildSolid(List<Vec3> vertices, List<(int A, int B, int C)> triangles)
    {
        StepBuilder builder = StepBuilder.NewModel(_options.ModelName);
        StepFile file = builder.File;

        // One VERTEX_POINT per welded vertex.
        var vertexIds = new long[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            vertexIds[i] = builder.Vertex(builder.Point(vertices[i]));
        }

        // Shared EDGE_CURVE per undirected vertex pair (keyed low→high).
        var edges = new Dictionary<(int Low, int High), long>();
        var faces = new List<long>(triangles.Count);

        foreach ((int A, int B, int C) tri in triangles)
        {
            Vec3 va = vertices[tri.A];
            Vec3 vb = vertices[tri.B];
            Vec3 vc = vertices[tri.C];

            Vec3 normal = (vb - va).Cross(vc - va);
            if (normal.LengthSquared < 1e-24)
            {
                continue; // degenerate triangle: no usable plane
            }

            long e0 = OrientedEdge(builder, edges, vertexIds, vertices, tri.A, tri.B);
            long e1 = OrientedEdge(builder, edges, vertexIds, vertices, tri.B, tri.C);
            long e2 = OrientedEdge(builder, edges, vertexIds, vertices, tri.C, tri.A);

            long loop = file.AddEntity("EDGE_LOOP", StepValue.Text(string.Empty),
                StepValue.List(StepValue.Ref(e0), StepValue.Ref(e1), StepValue.Ref(e2))).Id;
            long bound = file.AddEntity("FACE_OUTER_BOUND", StepValue.Text(string.Empty), StepValue.Ref(loop), StepValue.Enum("T")).Id;

            long placement = builder.Axis2Placement(builder.Point(va), builder.Direction(normal), builder.Direction(vb - va));
            long plane = builder.Plane(placement);
            long face = file.AddEntity("ADVANCED_FACE", StepValue.Text(string.Empty),
                StepValue.List(StepValue.Ref(bound)), StepValue.Ref(plane), StepValue.Enum("T")).Id;
            faces.Add(face);
        }

        long shell = file.AddEntity("CLOSED_SHELL", StepValue.Text(string.Empty), StepValue.List(faces.ConvertAll(StepValue.Ref))).Id;
        file.AddEntity("MANIFOLD_SOLID_BREP", StepValue.Text(string.Empty), StepValue.Ref(shell));
        return file;
    }

    private static long OrientedEdge(StepBuilder builder, Dictionary<(int, int), long> edges, long[] vertexIds, List<Vec3> vertices, int from, int to)
    {
        int low = Math.Min(from, to);
        int high = Math.Max(from, to);
        if (!edges.TryGetValue((low, high), out long edgeId))
        {
            edgeId = MakeEdge(builder, vertexIds[low], vertexIds[high], vertices[low], vertices[high]);
            edges[(low, high)] = edgeId;
        }

        bool forward = from == low;
        return builder.File.AddEntity("ORIENTED_EDGE", StepValue.Text(string.Empty),
            StepRedeclared.Instance, StepRedeclared.Instance, StepValue.Ref(edgeId), StepValue.Enum(forward ? "T" : "F")).Id;
    }

    private static long MakeEdge(StepBuilder builder, long startVertex, long endVertex, Vec3 start, Vec3 end)
    {
        long direction = builder.Direction(end - start);
        long vector = builder.File.AddEntity("VECTOR", StepValue.Text(string.Empty), StepValue.Ref(direction), StepValue.Real((end - start).Length)).Id;
        long line = builder.File.AddEntity("LINE", StepValue.Text(string.Empty), StepValue.Ref(builder.Point(start)), StepValue.Ref(vector)).Id;
        return builder.File.AddEntity("EDGE_CURVE", StepValue.Text(string.Empty),
            StepValue.Ref(startVertex), StepValue.Ref(endVertex), StepValue.Ref(line), StepValue.Enum("T")).Id;
    }

    private (long, long, long) Quantize(Vec3 p)
    {
        double inv = 1.0 / _options.WeldTolerance;
        return ((long)Math.Round(p.X * inv), (long)Math.Round(p.Y * inv), (long)Math.Round(p.Z * inv));
    }

    // glTF (right-handed, +Y up, metres) -> STEP (right-handed, Z-up, millimetres). The inverse of
    // the export conversion: (x, y, z) -> (1000x, -1000z, 1000y).
    private static Vec3 GltfToStep(Vec3 g) => new(1000.0 * g.X, -1000.0 * g.Z, 1000.0 * g.Y);

    private static IEnumerable<int> RootNodes(GltfRoot root)
    {
        if (root.Scene is int sceneIndex && root.Scenes is { } scenes && sceneIndex >= 0 && sceneIndex < scenes.Count && scenes[sceneIndex].Nodes is { } sceneNodes)
        {
            return sceneNodes;
        }

        if (root.Scenes is { Count: > 0 } all && all[0].Nodes is { } firstSceneNodes)
        {
            return firstSceneNodes;
        }

        // No scene: treat nodes that are not referenced as a child as roots.
        if (root.Nodes is { } nodes)
        {
            var childSet = new HashSet<int>();
            foreach (Node node in nodes)
            {
                if (node.Children is { } children)
                {
                    childSet.UnionWith(children);
                }
            }

            var roots = new List<int>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!childSet.Contains(i))
                {
                    roots.Add(i);
                }
            }

            return roots;
        }

        return [];
    }

    // glTF node transform (column-major matrix, or the TRS triple) as a STEP Matrix4 representing
    // the same linear map.
    private static Matrix4 NodeMatrix(Node node)
    {
        if (node.Matrix is { Length: 16 } m)
        {
            return new Matrix4(
                m[0], m[4], m[8], m[12],
                m[1], m[5], m[9], m[13],
                m[2], m[6], m[10], m[14],
                m[3], m[7], m[11], m[15]);
        }

        Matrix4 transform = Matrix4.Identity;
        if (node.Translation is { Length: 3 } t)
        {
            transform *= Matrix4.Translation(new Vec3(t[0], t[1], t[2]));
        }

        if (node.Rotation is { Length: 4 } q)
        {
            transform *= QuaternionMatrix(q[0], q[1], q[2], q[3]);
        }

        if (node.Scale is { Length: 3 } s)
        {
            transform *= new Matrix4(
                s[0], 0, 0, 0,
                0, s[1], 0, 0,
                0, 0, s[2], 0,
                0, 0, 0, 1);
        }

        return transform;
    }

    private static Matrix4 QuaternionMatrix(double x, double y, double z, double w)
    {
        double xx = x * x, yy = y * y, zz = z * z;
        double xy = x * y, xz = x * z, yz = y * z;
        double wx = w * x, wy = w * y, wz = w * z;

        return new Matrix4(
            1 - (2 * (yy + zz)), 2 * (xy - wz), 2 * (xz + wy), 0,
            2 * (xy + wz), 1 - (2 * (xx + zz)), 2 * (yz - wx), 0,
            2 * (xz - wy), 2 * (yz + wx), 1 - (2 * (xx + yy)), 0,
            0, 0, 0, 1);
    }
}
