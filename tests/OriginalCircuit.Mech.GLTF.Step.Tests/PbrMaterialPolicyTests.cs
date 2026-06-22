using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>The PBR name heuristic and colour mapping.</summary>
public sealed class PbrMaterialPolicyTests
{
    private static readonly PbrMaterialPolicy Policy = PbrMaterialPolicy.Default;

    [Theory]
    [InlineData("Gold Plating")]
    [InlineData("Stainless Steel")]
    [InlineData("Polished Chrome")]
    [InlineData("Anodized Aluminium")]
    [InlineData("Nickel")]
    public void Metal_names_resolve_to_metallic(string name)
    {
        (double metallic, _) = Policy.Resolve(name);
        Assert.Equal(1.0, metallic);
    }

    [Theory]
    [InlineData("ABS Plastic")]
    [InlineData("Epoxy Resin")]
    [InlineData("Black Soldermask")]
    [InlineData("Silicone Rubber")]
    [InlineData("FR4")]
    public void Dielectric_names_resolve_to_non_metallic(string name)
    {
        (double metallic, _) = Policy.Resolve(name);
        Assert.Equal(0.0, metallic);
    }

    [Fact]
    public void Unknown_or_missing_name_defaults_to_generic_dielectric()
    {
        Assert.Equal((0.0, 0.5), Policy.Resolve(null));
        Assert.Equal((0.0, 0.5), Policy.Resolve(""));
        Assert.Equal((0.0, 0.5), Policy.Resolve("Some Vendor Token 1234"));
    }

    [Fact]
    public void Polished_is_smoother_than_brushed()
    {
        (_, double polished) = Policy.Resolve("Polished Steel");
        (_, double brushed) = Policy.Resolve("Brushed Steel");
        Assert.True(polished < brushed, "polished metal should be smoother (lower roughness) than brushed");
    }

    [Fact]
    public void Colour_is_converted_srgb_to_linear_and_metallic_roughness_are_explicit()
    {
        // STEP COLOUR_RGB is an sRGB display colour; glTF baseColorFactor is linear, so the RGB
        // channels are gamma-expanded (alpha is left as-is).
        MaterialSpec spec = Policy.ToMaterialSpec(new Rgba(0.8, 0.1, 0.05, 1.0), name: null, doubleSided: false);

        Assert.Equal(0.6038, spec.BaseColorFactor[0], 3);
        Assert.Equal(0.0100, spec.BaseColorFactor[1], 3);
        Assert.Equal(0.0039, spec.BaseColorFactor[2], 3);
        Assert.Equal(1.0, spec.BaseColorFactor[3]);
        Assert.Equal(0.0, spec.MetallicFactor);
        Assert.Equal(0.5, spec.RoughnessFactor);
        Assert.Equal("OPAQUE", spec.AlphaMode);
    }

    [Fact]
    public void Translucent_colour_selects_blend()
    {
        MaterialSpec spec = Policy.ToMaterialSpec(new Rgba(0.2, 0.4, 0.6, 0.4), name: null, doubleSided: false);
        Assert.Equal("BLEND", spec.AlphaMode);
        Assert.Equal(0.4, spec.BaseColorFactor[3]);
    }

    [Fact]
    public void Out_of_range_components_are_clamped()
    {
        MaterialSpec spec = Policy.ToMaterialSpec(new Rgba(1.5, -0.2, 0.5, 2.0), name: null, doubleSided: false);
        // Channels are clamped to [0,1] before the sRGB→linear expansion (alpha is clamped only).
        Assert.Equal(1.0, spec.BaseColorFactor[0], 3);  // clamp(1.5)=1 -> linear 1
        Assert.Equal(0.0, spec.BaseColorFactor[1], 3);  // clamp(-0.2)=0 -> linear 0
        Assert.Equal(0.2140, spec.BaseColorFactor[2], 3); // srgb 0.5 -> linear 0.214
        Assert.Equal(1.0, spec.BaseColorFactor[3]);     // clamp(2.0)=1
    }
}
