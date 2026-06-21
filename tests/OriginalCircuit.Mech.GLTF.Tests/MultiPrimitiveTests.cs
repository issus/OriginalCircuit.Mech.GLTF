using System;
using System.IO;
using OriginalCircuit.Mech.GLTF.Schema;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Milestone 1: a mesh with multiple primitives (one per material/part). The primitives share one
/// POSITION/NORMAL accessor pair but have distinct index accessors and materials, and the result
/// stays validator-clean.
/// </summary>
public sealed class MultiPrimitiveTests : IDisposable
{
    private readonly string _tempDir;

    public MultiPrimitiveTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "oc-gltf-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Quad_has_two_primitives_sharing_attributes_with_distinct_indices_and_materials()
    {
        GltfDocument doc = QuadFixture.Build();
        Mesh mesh = doc.Root.Meshes![0];

        Assert.Equal(2, mesh.Primitives.Count);
        MeshPrimitive a = mesh.Primitives[0];
        MeshPrimitive b = mesh.Primitives[1];

        // Shared POSITION/NORMAL accessors.
        Assert.Equal(a.Attributes["POSITION"], b.Attributes["POSITION"]);
        Assert.Equal(a.Attributes["NORMAL"], b.Attributes["NORMAL"]);

        // Distinct index accessors and materials.
        Assert.NotEqual(a.Indices, b.Indices);
        Assert.Equal(0, a.Material);
        Assert.Equal(1, b.Material);

        // The second index accessor starts at a 3-index (6-byte) offset into the shared view.
        Accessor secondIndex = doc.Root.Accessors![b.Indices!.Value];
        Assert.Equal(3 * sizeof(ushort), secondIndex.ByteOffset);
        Assert.Equal(GltfConstants.UnsignedShort, secondIndex.ComponentType);
    }

    [SkippableFact]
    public void Quad_glb_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");

        string path = Path.Combine(_tempDir, "quad.glb");
        GltfWriter.WriteGlbFile(QuadFixture.Build(), path);

        ValidationReport report = GltfValidator.Validate(path);
        Assert.True(report.NumErrors == 0, $"glTF-Validator reported {report.NumErrors} error(s):{Environment.NewLine}{report.Describe()}");
    }
}
