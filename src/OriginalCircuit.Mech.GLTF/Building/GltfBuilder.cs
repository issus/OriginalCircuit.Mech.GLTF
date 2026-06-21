using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Builds a <see cref="GltfDocument"/>: accumulates materials, meshes, nodes and scenes, packs all
/// vertex/index data into a single 4-byte-aligned binary buffer, and computes the accessors
/// (including the mandatory POSITION <c>min</c>/<c>max</c> from the narrowed float data).
/// </summary>
/// <remarks>
/// The builder works entirely in glTF's native 32-bit float vertex space; any double→float
/// narrowing (e.g. from STEP geometry) happens before data reaches here, so POSITION
/// <c>min</c>/<c>max</c> computed here equal the extents of the values actually written.
/// </remarks>
public sealed class GltfBuilder
{
    private readonly GltfRoot _root = new();
    private readonly List<byte> _bin = [];
    private readonly List<Accessor> _accessors = [];
    private readonly List<BufferView> _bufferViews = [];
    private readonly List<Mesh> _meshes = [];
    private readonly List<Material> _materials = [];
    private readonly List<Node> _nodes = [];
    private readonly List<Scene> _scenes = [];

    /// <summary>Creates a builder, optionally stamping the generator string into <c>asset.generator</c>.</summary>
    public GltfBuilder(string? generator = null)
    {
        _root.Asset.Generator = generator;
    }

    /// <summary>Adds a PBR material and returns its index.</summary>
    public int AddMaterial(MaterialSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var material = new Material
        {
            Name = spec.Name,
            PbrMetallicRoughness = new PbrMetallicRoughness
            {
                // baseColorFactor is a DIRECT linear copy (no sRGB); metallic/roughness are always
                // written so we never fall back to glTF's rough-metal default.
                BaseColorFactor = (double[])spec.BaseColorFactor.Clone(),
                MetallicFactor = spec.MetallicFactor,
                RoughnessFactor = spec.RoughnessFactor,
            },
            // OPAQUE is the spec default; only emit alphaMode when it differs.
            AlphaMode = spec.AlphaMode == "OPAQUE" ? null : spec.AlphaMode,
            AlphaCutoff = spec.AlphaCutoff,
            DoubleSided = spec.DoubleSided ? true : null,
            EmissiveFactor = spec.EmissiveFactor is null ? null : (double[])spec.EmissiveFactor.Clone(),
        };

        _materials.Add(material);
        return _materials.Count - 1;
    }

    /// <summary>
    /// Adds a triangle mesh and returns its index. <paramref name="positions"/> and
    /// (optional) <paramref name="normals"/> are parallel per-vertex arrays;
    /// <paramref name="indices"/> is a triangle list; <paramref name="parts"/> partition the index
    /// list into primitives (one per material/face). Index width is chosen per mesh
    /// (UNSIGNED_SHORT when the max index ≤ 65535, else UNSIGNED_INT).
    /// </summary>
    public int AddMesh(
        IReadOnlyList<Vector3> positions,
        IReadOnlyList<Vector3>? normals,
        IReadOnlyList<int> indices,
        IReadOnlyList<MeshPartSpec> parts,
        string? name = null)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(indices);
        ArgumentNullException.ThrowIfNull(parts);
        if (positions.Count == 0)
        {
            throw new ArgumentException("A mesh must have at least one vertex.", nameof(positions));
        }

        if (parts.Count == 0)
        {
            throw new ArgumentException("A mesh must have at least one part.", nameof(parts));
        }

        int vertexCount = positions.Count;
        if (normals is not null && normals.Count != vertexCount)
        {
            throw new ArgumentException("normals must be parallel to positions.", nameof(normals));
        }

        int positionAccessor = AddPositions(positions, vertexCount);
        int? normalAccessor = normals is null ? null : AddNormals(normals, vertexCount);
        int indexView = AddIndexBufferView(indices, vertexCount, out int componentType, out int componentSize);

        var mesh = new Mesh { Name = name };
        foreach (MeshPartSpec part in parts)
        {
            ValidatePart(part, indices.Count);

            int byteOffset = part.IndexOffset * componentSize;
            int indexAccessor = AddAccessor(new Accessor
            {
                BufferView = indexView,
                ByteOffset = byteOffset == 0 ? null : byteOffset,
                ComponentType = componentType,
                Count = part.IndexCount,
                Type = "SCALAR",
            });

            var attributes = new Dictionary<string, int> { ["POSITION"] = positionAccessor };
            if (normalAccessor is int n)
            {
                attributes["NORMAL"] = n;
            }

            mesh.Primitives.Add(new MeshPrimitive
            {
                Attributes = attributes,
                Indices = indexAccessor,
                Material = part.Material,
                Extras = part.Extras,
            });
        }

        _meshes.Add(mesh);
        return _meshes.Count - 1;
    }

    /// <summary>Adds a node and returns its index. Pass a column-major 16-float matrix or null (identity).</summary>
    public int AddNode(
        int? mesh = null,
        double[]? matrix = null,
        string? name = null,
        IReadOnlyList<int>? children = null,
        JsonNode? extras = null)
    {
        if (matrix is { Length: not 16 })
        {
            throw new ArgumentException("A node matrix must have exactly 16 elements.", nameof(matrix));
        }

        _nodes.Add(new Node
        {
            Name = name,
            Mesh = mesh,
            Matrix = matrix is null ? null : (double[])matrix.Clone(),
            Children = children is null ? null : [.. children],
            Extras = extras,
        });
        return _nodes.Count - 1;
    }

    /// <summary>Adds a scene referencing the given root nodes and returns its index.</summary>
    public int AddScene(IReadOnlyList<int> nodes, bool makeDefault = true)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        _scenes.Add(new Scene { Nodes = nodes.Count == 0 ? null : [.. nodes] });
        int index = _scenes.Count - 1;
        if (makeDefault)
        {
            _root.Scene = index;
        }

        return index;
    }

    /// <summary>Assembles the accumulated state into an immutable <see cref="GltfDocument"/>.</summary>
    public GltfDocument Build()
    {
        _root.Scenes = _scenes.Count > 0 ? _scenes : null;
        _root.Nodes = _nodes.Count > 0 ? _nodes : null;
        _root.Meshes = _meshes.Count > 0 ? _meshes : null;
        _root.Materials = _materials.Count > 0 ? _materials : null;
        _root.Accessors = _accessors.Count > 0 ? _accessors : null;
        _root.BufferViews = _bufferViews.Count > 0 ? _bufferViews : null;

        byte[] binary = [.. _bin];
        _root.Buffers = binary.Length > 0 ? [new Schema.Buffer { ByteLength = binary.Length }] : null;

        return new GltfDocument(_root, binary);
    }

    private int AddPositions(IReadOnlyList<Vector3> positions, int vertexCount)
    {
        var bytes = new byte[vertexCount * 3 * sizeof(float)];
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity, minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity, maxZ = float.NegativeInfinity;

        for (int i = 0; i < vertexCount; i++)
        {
            Vector3 p = positions[i];
            if (!IsFinite(p))
            {
                throw new ArgumentException($"Position {i} is not finite: {p}.", nameof(positions));
            }

            WriteVec3(bytes, i * 12, p);

            if (p.X < minX) { minX = p.X; }
            if (p.Y < minY) { minY = p.Y; }
            if (p.Z < minZ) { minZ = p.Z; }
            if (p.X > maxX) { maxX = p.X; }
            if (p.Y > maxY) { maxY = p.Y; }
            if (p.Z > maxZ) { maxZ = p.Z; }
        }

        int view = AddBufferView(bytes, GltfConstants.ArrayBuffer);
        return AddAccessor(new Accessor
        {
            BufferView = view,
            ComponentType = GltfConstants.Float,
            Count = vertexCount,
            Type = "VEC3",
            // min/max are taken from the float values just written, as the spec requires.
            Min = [minX, minY, minZ],
            Max = [maxX, maxY, maxZ],
        });
    }

    private int AddNormals(IReadOnlyList<Vector3> normals, int vertexCount)
    {
        var bytes = new byte[vertexCount * 3 * sizeof(float)];
        for (int i = 0; i < vertexCount; i++)
        {
            Vector3 normal = normals[i];
            if (!IsFinite(normal))
            {
                throw new ArgumentException($"Normal {i} is not finite: {normal}.", nameof(normals));
            }

            // Re-normalise to unit length after narrowing; the validator warns on non-unit normals.
            double length = Math.Sqrt(((double)normal.X * normal.X) + ((double)normal.Y * normal.Y) + ((double)normal.Z * normal.Z));
            if (length > 1e-12)
            {
                normal = new Vector3((float)(normal.X / length), (float)(normal.Y / length), (float)(normal.Z / length));
            }

            WriteVec3(bytes, i * 12, normal);
        }

        int view = AddBufferView(bytes, GltfConstants.ArrayBuffer);
        return AddAccessor(new Accessor
        {
            BufferView = view,
            ComponentType = GltfConstants.Float,
            Count = vertexCount,
            Type = "VEC3",
        });
    }

    private int AddIndexBufferView(IReadOnlyList<int> indices, int vertexCount, out int componentType, out int componentSize)
    {
        int maxIndex = 0;
        for (int i = 0; i < indices.Count; i++)
        {
            int index = indices[i];
            if (index < 0 || index >= vertexCount)
            {
                throw new ArgumentException($"Index {i} ({index}) is out of range [0, {vertexCount}).", nameof(indices));
            }

            if (index > maxIndex)
            {
                maxIndex = index;
            }
        }

        bool useUint = maxIndex > GltfConstants.MaxUnsignedShortIndex;
        componentType = useUint ? GltfConstants.UnsignedInt : GltfConstants.UnsignedShort;
        componentSize = useUint ? sizeof(uint) : sizeof(ushort);

        var bytes = new byte[indices.Count * componentSize];
        if (useUint)
        {
            for (int i = 0; i < indices.Count; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), (uint)indices[i]);
            }
        }
        else
        {
            for (int i = 0; i < indices.Count; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), (ushort)indices[i]);
            }
        }

        return AddBufferView(bytes, GltfConstants.ElementArrayBuffer);
    }

    private static void ValidatePart(MeshPartSpec part, int indexCount)
    {
        if (part.IndexOffset < 0 || part.IndexCount < 0 || part.IndexOffset + part.IndexCount > indexCount)
        {
            throw new ArgumentException(
                $"Part range [{part.IndexOffset}, {part.IndexOffset + part.IndexCount}) is outside the index list of length {indexCount}.");
        }

        if (part.IndexCount % 3 != 0)
        {
            throw new ArgumentException($"Part index count {part.IndexCount} is not a multiple of 3 (triangles).");
        }
    }

    /// <summary>Appends a 4-byte-aligned buffer view holding <paramref name="data"/> and returns its index.</summary>
    private int AddBufferView(byte[] data, int target)
    {
        AlignBinaryTo(4);
        int offset = _bin.Count;
        _bin.AddRange(data);

        _bufferViews.Add(new BufferView
        {
            Buffer = 0,
            ByteOffset = offset == 0 ? null : offset,
            ByteLength = data.Length,
            Target = target,
        });
        return _bufferViews.Count - 1;
    }

    private int AddAccessor(Accessor accessor)
    {
        _accessors.Add(accessor);
        return _accessors.Count - 1;
    }

    private void AlignBinaryTo(int alignment)
    {
        int remainder = _bin.Count % alignment;
        if (remainder != 0)
        {
            for (int i = remainder; i < alignment; i++)
            {
                _bin.Add(0);
            }
        }
    }

    private static void WriteVec3(byte[] destination, int offset, Vector3 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination.AsSpan(offset), value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination.AsSpan(offset + 4), value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(destination.AsSpan(offset + 8), value.Z);
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
