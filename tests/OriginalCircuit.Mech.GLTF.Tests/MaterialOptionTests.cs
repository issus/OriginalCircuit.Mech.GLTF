using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF.Tests;

/// <summary>
/// Material field emission: metallic/roughness are always explicit; OPAQUE/false defaults are
/// omitted; BLEND, doubleSided, alphaCutoff and emissive are emitted when set.
/// </summary>
public sealed class MaterialOptionTests
{
    private static Material BuildSingleMaterial(MaterialSpec spec)
    {
        var builder = new GltfBuilder();
        builder.AddMaterial(spec);
        return builder.Build().Root.Materials![0];
    }

    [Fact]
    public void Metallic_and_roughness_are_always_emitted_even_at_zero()
    {
        Material m = BuildSingleMaterial(new MaterialSpec { MetallicFactor = 0.0, RoughnessFactor = 0.0 });

        Assert.Equal(0.0, m.PbrMetallicRoughness!.MetallicFactor);
        Assert.Equal(0.0, m.PbrMetallicRoughness!.RoughnessFactor);
    }

    [Fact]
    public void Opaque_default_is_omitted()
    {
        Material m = BuildSingleMaterial(new MaterialSpec { AlphaMode = "OPAQUE" });
        Assert.Null(m.AlphaMode);
        Assert.Null(m.DoubleSided);
    }

    [Fact]
    public void Blend_doubleSided_cutoff_and_emissive_are_emitted_when_set()
    {
        Material m = BuildSingleMaterial(new MaterialSpec
        {
            AlphaMode = "BLEND",
            AlphaCutoff = 0.25,
            DoubleSided = true,
            EmissiveFactor = [0.0, 0.5, 0.0],
            BaseColorFactor = [0.2, 0.4, 0.6, 0.5],
        });

        Assert.Equal("BLEND", m.AlphaMode);
        Assert.Equal(0.25, m.AlphaCutoff);
        Assert.True(m.DoubleSided);
        Assert.Equal(new[] { 0.0, 0.5, 0.0 }, m.EmissiveFactor!);
        Assert.Equal(new[] { 0.2, 0.4, 0.6, 0.5 }, m.PbrMetallicRoughness!.BaseColorFactor!);
    }
}
