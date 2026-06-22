using System;
using System.Collections.Generic;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>
/// A name-heuristic rule: if a material name contains <see cref="Token"/> (case-insensitive
/// substring), the material takes the given <see cref="Metallic"/>/<see cref="Roughness"/>.
/// </summary>
/// <param name="Token">The lowercase token to look for in the material name.</param>
/// <param name="Metallic">The metallic factor to apply.</param>
/// <param name="Roughness">The roughness factor to apply.</param>
public sealed record MaterialNameRule(string Token, double Metallic, double Roughness);

/// <summary>
/// Maps a STEP <see cref="Material"/> (a linear colour plus an optional name) to a glTF PBR
/// metallic-roughness <see cref="MaterialSpec"/>. The base colour is copied through unchanged
/// (both sides are linear); <see cref="MaterialSpec.MetallicFactor"/>/<see cref="MaterialSpec.RoughnessFactor"/>
/// are always set explicitly. The metal-vs-dielectric decision is a data-driven, overridable name
/// heuristic; it defaults to dielectric when the name is absent or unrecognised.
/// </summary>
/// <remarks>
/// STEP material names are the only metal-vs-dielectric signal, and the current STEP tessellator
/// does not populate them (colour only), so today every material resolves to the dielectric
/// default. The heuristic is forward-looking for when STEP carries the raw colour/style token.
/// Override <see cref="Rules"/>, the defaults, or <see cref="Resolve"/> to customise.
/// </remarks>
public class PbrMaterialPolicy
{
    /// <summary>
    /// The built-in name heuristic from the translation reference. Ordered most-specific first:
    /// metal finishes, then base metals, then dielectric specifics, then dielectric families.
    /// </summary>
    /// <remarks>Declared before <see cref="Default"/> so its static initialiser runs first.</remarks>
    public static readonly IReadOnlyList<MaterialNameRule> DefaultRules =
    [
        // Polished/mirror metal finishes (metallic, very low roughness).
        new("chrome", 1.0, 0.1),
        new("mirror", 1.0, 0.1),
        new("polish", 1.0, 0.1),

        // Brushed/plated/anodised metal finishes (metallic, mid-low roughness).
        new("brushed", 1.0, 0.35),
        new("satin", 1.0, 0.35),
        new("anodiz", 1.0, 0.35),
        new("plating", 1.0, 0.35),
        new("plated", 1.0, 0.35),

        // Base metals (metallic, moderate roughness).
        new("stainless", 1.0, 0.3),
        new("steel", 1.0, 0.3),
        new("gold", 1.0, 0.3),
        new("silver", 1.0, 0.3),
        new("alumin", 1.0, 0.3),
        new("copper", 1.0, 0.3),
        new("brass", 1.0, 0.3),
        new("bronze", 1.0, 0.3),
        new("nickel", 1.0, 0.3),
        new("titanium", 1.0, 0.3),
        new("platinum", 1.0, 0.3),
        new("iron", 1.0, 0.3),
        new("zinc", 1.0, 0.3),
        new("metal", 1.0, 0.3),

        // Dielectric specifics.
        new("rubber", 0.0, 0.7),
        new("silicone", 0.0, 0.7),
        new("glass", 0.0, 0.1),
        new("ceramic", 0.0, 0.4),
        new("paint", 0.0, 0.3),

        // Dielectric families (matte plastics/resins; default-ish roughness).
        new("plastic", 0.0, 0.55),
        new("resin", 0.0, 0.55),
        new("acetal", 0.0, 0.55),
        new("nylon", 0.0, 0.55),
        new("ptfe", 0.0, 0.55),
        new("teflon", 0.0, 0.55),
        new("pvc", 0.0, 0.55),
        new("epoxy", 0.0, 0.55),
        new("soldermask", 0.0, 0.55),
        new("fr4", 0.0, 0.55),
        new("pcb", 0.0, 0.55),
        new("paper", 0.0, 0.6),
        new("wood", 0.0, 0.6),
    ];

    /// <summary>The default policy (generic-plastic default + the built-in name rules).</summary>
    public static PbrMaterialPolicy Default { get; } = new();

    /// <summary>The metallic factor for an unknown/unnamed material. Default 0.0 (dielectric).</summary>
    public double DefaultMetallic { get; init; }

    /// <summary>The roughness factor for an unknown/unnamed material. Default 0.5 (generic plastic).</summary>
    public double DefaultRoughness { get; init; } = 0.5;

    /// <summary>The ordered name rules; the first whose token matches wins.</summary>
    public IReadOnlyList<MaterialNameRule> Rules { get; init; } = DefaultRules;

    /// <summary>Builds the glTF material spec for a STEP colour/name.</summary>
    public virtual MaterialSpec ToMaterialSpec(Rgba color, string? name, bool doubleSided)
    {
        (double metallic, double roughness) = Resolve(name);
        double alpha = Clamp(color.A);

        return new MaterialSpec
        {
            // STEP COLOUR_RGB carries the model's *display* colour — the sRGB value a CAD user
            // picked — whereas glTF baseColorFactor is linear. Convert, or every material renders
            // too bright and desaturated (a dark 0.2 grey body would read as a glowing ~0.2 linear
            // instead of ~0.03, and golds wash toward white as their channels bunch together).
            BaseColorFactor = [SrgbToLinear(color.R), SrgbToLinear(color.G), SrgbToLinear(color.B), alpha],
            MetallicFactor = metallic,
            RoughnessFactor = roughness,
            Name = name,
            // STEP alpha is 1.0 today (OPAQUE); BLEND is used only once transparency is plumbed.
            AlphaMode = alpha < 1.0 ? "BLEND" : "OPAQUE",
            DoubleSided = doubleSided,
        };
    }

    /// <summary>Resolves the metallic/roughness pair for a material name via the rule table.</summary>
    public virtual (double Metallic, double Roughness) Resolve(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (MaterialNameRule rule in Rules)
            {
                if (name.Contains(rule.Token, StringComparison.OrdinalIgnoreCase))
                {
                    return (rule.Metallic, rule.Roughness);
                }
            }
        }

        return (DefaultMetallic, DefaultRoughness);
    }

    private static double Clamp(double value) => value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value;

    /// <summary>Converts one sRGB channel (0..1) to linear, per the IEC 61966-2-1 transfer function.</summary>
    private static double SrgbToLinear(double c)
    {
        c = Clamp(c);
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
