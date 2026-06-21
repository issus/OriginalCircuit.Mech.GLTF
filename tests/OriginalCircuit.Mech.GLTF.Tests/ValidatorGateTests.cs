using System;
using System.IO;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// The golden gate (Milestone 0): every container form of the hand-built triangle must pass the
/// Khronos glTF-Validator with zero errors. These tests skip only when Node + the validator
/// dependency are not installed; CI installs them so the gate always runs there.
/// </summary>
public sealed class ValidatorGateTests : IDisposable
{
    private readonly string _tempDir;

    public ValidatorGateTests()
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
            // Best-effort cleanup of scratch output.
        }
    }

    [SkippableFact]
    public void Glb_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");

        string path = Path.Combine(_tempDir, "triangle.glb");
        GltfWriter.WriteGlbFile(TriangleFixture.Build(), path);

        ValidationReport report = GltfValidator.Validate(path);
        Assert.True(report.NumErrors == 0, $"glTF-Validator reported {report.NumErrors} error(s):{Environment.NewLine}{report.Describe()}");
    }

    [SkippableFact]
    public void Gltf_embedded_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");

        string path = Path.Combine(_tempDir, "triangle.embedded.gltf");
        GltfWriter.WriteGltfEmbeddedFile(TriangleFixture.Build(), path);

        ValidationReport report = GltfValidator.Validate(path);
        Assert.True(report.NumErrors == 0, $"glTF-Validator reported {report.NumErrors} error(s):{Environment.NewLine}{report.Describe()}");
    }

    [SkippableFact]
    public void Gltf_external_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");

        string path = Path.Combine(_tempDir, "triangle.external.gltf");
        GltfWriter.WriteGltfExternalFile(TriangleFixture.Build(), path);

        ValidationReport report = GltfValidator.Validate(path);
        Assert.True(report.NumErrors == 0, $"glTF-Validator reported {report.NumErrors} error(s):{Environment.NewLine}{report.Describe()}");
    }
}
