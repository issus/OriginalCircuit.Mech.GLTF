using System;
using OriginalCircuit.Mech.GLTF.TestSupport;
using OriginalCircuit.Mech.GLTF.Tests.Infrastructure;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// The golden gate (Milestone 0): every container form of the hand-built triangle must pass the
/// Khronos glTF-Validator with zero errors. These tests skip only when Node + the validator
/// dependency are not installed; CI installs them so the gate always runs there.
/// </summary>
public sealed class ValidatorGateTests
{
    [SkippableFact]
    public void Glb_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");
        AssertClean(GltfValidator.ValidateGlb(TriangleFixture.Build()));
    }

    [SkippableFact]
    public void Gltf_embedded_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");
        AssertClean(GltfValidator.ValidateGltfEmbedded(TriangleFixture.Build()));
    }

    [SkippableFact]
    public void Gltf_external_triangle_validates_with_zero_errors()
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");
        AssertClean(GltfValidator.ValidateGltfExternal(TriangleFixture.Build()));
    }

    private static void AssertClean(ValidationReport report) =>
        Assert.True(report.NumErrors == 0, $"glTF-Validator reported {report.NumErrors} error(s):{Environment.NewLine}{report.Describe()}");
}
