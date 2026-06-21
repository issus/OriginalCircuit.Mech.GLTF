using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Geometry;

namespace OriginalCircuit.Mech.GLTF.Step.Tests;

/// <summary>
/// The highest-risk piece of the bridge: the Z-up-mm → Y-up-m conversion sign, and the
/// Matrix4 → glTF column-major probe.
/// </summary>
public sealed class StepCoordinatesTests
{
    // Applies a glTF column-major 16-float matrix to a point (x,y,z,1).
    private static (double X, double Y, double Z) Apply(double[] m, double x, double y, double z)
    {
        double tx = (m[0] * x) + (m[4] * y) + (m[8] * z) + m[12];
        double ty = (m[1] * x) + (m[5] * y) + (m[9] * z) + m[13];
        double tz = (m[2] * x) + (m[6] * y) + (m[10] * z) + m[14];
        return (tx, ty, tz);
    }

    [Fact]
    public void Step_up_axis_maps_to_gltf_up_axis()
    {
        double[] m = StepCoordinates.ZUpMillimetresToYUpMetres();

        // STEP (0,0,1000) mm = 1 m up in Z -> glTF (0,1,0) = 1 m up in Y.
        (double X, double Y, double Z) up = Apply(m, 0, 0, 1000);
        Assert.Equal(0.0, up.X, 9);
        Assert.Equal(1.0, up.Y, 9);
        Assert.Equal(0.0, up.Z, 9);

        // STEP (0,1000,0) -> glTF (0,0,-1).
        (double X, double Y, double Z) y = Apply(m, 0, 1000, 0);
        Assert.Equal(0.0, y.X, 9);
        Assert.Equal(0.0, y.Y, 9);
        Assert.Equal(-1.0, y.Z, 9);

        // STEP +X stays +X (scaled to metres).
        (double X, double Y, double Z) x = Apply(m, 1000, 0, 0);
        Assert.Equal(1.0, x.X, 9);
        Assert.Equal(0.0, x.Y, 9);
        Assert.Equal(0.0, x.Z, 9);
    }

    [Fact]
    public void Conversion_has_positive_determinant_so_winding_is_preserved()
    {
        double[] m = StepCoordinates.ZUpMillimetresToYUpMetres();

        // 3x3 linear part columns (column-major): c0=(m0,m1,m2), c1=(m4,m5,m6), c2=(m8,m9,m10).
        double det =
            (m[0] * ((m[5] * m[10]) - (m[6] * m[9])))
            - (m[4] * ((m[1] * m[10]) - (m[2] * m[9])))
            + (m[8] * ((m[1] * m[6]) - (m[2] * m[5])));

        Assert.True(det > 0, $"determinant must be positive (no winding flip); was {det}");
        Assert.Equal(1e-9, det, 15);
    }

    [Fact]
    public void Probe_reconstructs_a_transforms_action()
    {
        // 90 degrees about Z, then translate: x->+y, y->-x.
        var transform = Matrix4.FromFrame(
            new Vec3(10, 20, 30),
            xAxis: new Vec3(0, 1, 0),
            yAxis: new Vec3(-1, 0, 0),
            zAxis: new Vec3(0, 0, 1));

        double[] m = StepCoordinates.ProbeColumnMajor(transform);

        // Compare the column-major matrix action to Matrix4.TransformPoint at several points.
        foreach (Vec3 p in new[] { new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(2, 3, 4), Vec3.Zero })
        {
            Vec3 expected = transform.TransformPoint(p);
            (double X, double Y, double Z) actual = Apply(m, p.X, p.Y, p.Z);
            Assert.Equal(expected.X, actual.X, 9);
            Assert.Equal(expected.Y, actual.Y, 9);
            Assert.Equal(expected.Z, actual.Z, 9);
        }
    }

    [Fact]
    public void Identity_is_detected_and_non_identity_is_not()
    {
        Assert.True(StepCoordinates.IsIdentity(Matrix4.Identity));
        Assert.False(StepCoordinates.IsIdentity(Matrix4.Translation(new Vec3(0, 0, 1))));
    }
}
