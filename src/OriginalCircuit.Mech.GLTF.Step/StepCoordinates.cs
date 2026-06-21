using OriginalCircuit.Mech.STEP.Geometry;

namespace OriginalCircuit.Mech.GLTF.Step;

/// <summary>
/// The coordinate/units conversion between STEP (right-handed, Z-up, millimetres) and glTF
/// (right-handed, +Y up, metres), and the probe that turns a STEP <see cref="Matrix4"/> into a glTF
/// column-major <c>node.matrix</c>. Both systems are right-handed, so the conversion is a proper
/// rotation + scale (positive determinant) — no handedness flip and no index reversal.
/// </summary>
public static class StepCoordinates
{
    /// <summary>
    /// The glTF column-major 16-float <c>node.matrix</c> for the conversion root: uniform scale
    /// 0.001 (mm→m) composed with a −90° rotation about X (Z-up→Y-up), so STEP (x,y,z) → glTF
    /// (x, z, −y). STEP +Z (up) maps to glTF +Y (up); the determinant is +1e-9 (no winding flip).
    /// </summary>
    public static double[] ZUpMillimetresToYUpMetres() =>
    [
        0.001, 0.0,    0.0,    0.0,
        0.0,   0.0,   -0.001,  0.0,
        0.0,   0.001,  0.0,    0.0,
        0.0,   0.0,    0.0,    1.0,
    ];

    /// <summary>
    /// Recovers the glTF column-major 16-float <c>node.matrix</c> from a STEP <see cref="Matrix4"/>
    /// by probing its geometric action (translation = image of the origin; each column = image of a
    /// basis direction). This is correct regardless of how <see cref="Matrix4"/> stores internally.
    /// </summary>
    public static double[] ProbeColumnMajor(Matrix4 transform)
    {
        Vec3 origin = transform.TransformPoint(Vec3.Zero);
        Vec3 cx = transform.TransformDirection(Vec3.UnitX);
        Vec3 cy = transform.TransformDirection(Vec3.UnitY);
        Vec3 cz = transform.TransformDirection(Vec3.UnitZ);

        return
        [
            cx.X, cx.Y, cx.Z, 0.0,
            cy.X, cy.Y, cy.Z, 0.0,
            cz.X, cz.Y, cz.Z, 0.0,
            origin.X, origin.Y, origin.Z, 1.0,
        ];
    }

    /// <summary>
    /// True when a transform is the identity within <paramref name="epsilon"/>, so its
    /// <c>node.matrix</c> can be omitted from the output.
    /// </summary>
    public static bool IsIdentity(Matrix4 transform, double epsilon = 1e-12)
    {
        double[] m = ProbeColumnMajor(transform);
        ReadOnlySpan<double> identity =
        [
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1,
        ];

        for (int i = 0; i < 16; i++)
        {
            if (Math.Abs(m[i] - identity[i]) > epsilon)
            {
                return false;
            }
        }

        return true;
    }
}
