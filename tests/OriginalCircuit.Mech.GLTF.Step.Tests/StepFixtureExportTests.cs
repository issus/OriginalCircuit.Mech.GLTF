using System;
using System.IO;
using System.Linq;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.GLTF.TestSupport;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>
/// End-to-end Milestone 2 gate: load a real STEP fixture, tessellate, export to glTF, and require
/// the Khronos glTF-Validator to report zero errors — plus basic structural sanity.
/// </summary>
public sealed class StepFixtureExportTests
{
    public static TheoryData<string> Fixtures =>
    [
        "bga-micron-96ball.step",
        "connector-molex-734150963.step",
        "dfn-assembly-ad-dfn12.step",
    ];

    private static string FixturePath(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [SkippableTheory]
    [MemberData(nameof(Fixtures))]
    public void Fixture_exports_to_validator_clean_glb(string fixture)
    {
        Skip.IfNot(GltfValidator.IsAvailable, "Node.js + gltf-validator are not installed.");

        GltfDocument doc = StepGltf.ToGltf(StepModel.Load(FixturePath(fixture)));

        ValidationReport report = GltfValidator.ValidateGlb(doc);
        Assert.True(
            report.NumErrors == 0,
            $"{fixture}: glTF-Validator reported {report.NumErrors} error(s), {report.NumWarnings} warning(s):{System.Environment.NewLine}{report.Describe()}");
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Fixture_produces_geometry_under_the_conversion_root(string fixture)
    {
        GltfDocument doc = StepGltf.ToGltf(StepModel.Load(FixturePath(fixture)));

        // Real geometry: at least one mesh, accessors, and a packed buffer.
        Assert.NotNull(doc.Root.Meshes);
        Assert.NotEmpty(doc.Root.Meshes!);
        Assert.NotEmpty(doc.Binary);

        // The scene's single root node carries the Z-up-mm -> Y-up-m conversion matrix.
        int rootIndex = doc.Root.Scenes![doc.Root.Scene!.Value].Nodes![0];
        Assert.Equal(StepCoordinates.ZUpMillimetresToYUpMetres(), doc.Root.Nodes![rootIndex].Matrix);

        // Every emitted primitive references POSITION; counts are sane.
        int primitives = doc.Root.Meshes!.Sum(m => m.Primitives.Count);
        Assert.True(primitives > 0);
        Assert.All(doc.Root.Meshes!, m => Assert.All(m.Primitives, p => Assert.True(p.Attributes.ContainsKey("POSITION"))));
    }
}
