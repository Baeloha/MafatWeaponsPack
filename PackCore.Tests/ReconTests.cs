using System;
using Mafat.Core;
using Xunit;

public class CoreTests
{
    [Theory]
    [InlineData(true, true, false, LaunchChoice.Unit)]
    [InlineData(false, true, false, LaunchChoice.MapPoint)]
    [InlineData(false, false, false, LaunchChoice.Blocked)]
    [InlineData(false, true, true, LaunchChoice.Skip)]
    [InlineData(true, false, true, LaunchChoice.Unit)]
    public void Launch(bool unit, bool point, bool salvo, LaunchChoice want) => Assert.Equal(want, Rules.ChooseLaunch(unit, point, salvo));

    [Fact]
    public void FootprintIsGroundDistance()
    {
        Assert.True(Rules.InFootprint(0, 0, 600, 799, 1000));
        Assert.False(Rules.InFootprint(0, 0, 800, 700, 1000));
    }

    [Fact]
    public void NearestWithinRange()
    {
        var c = new[] { (9000f, 0f), (0f, 4000f), (12000f, 0f) };
        Assert.Equal(1, Rules.Nearest(0, 0, c, 10000));
        Assert.Equal(-1, Rules.Nearest(0, 0, c, 3000));
        Assert.Equal(-1, Rules.Nearest(0, 0, Array.Empty<(float, float)>(), 3000));
    }

    [Fact]
    public void Rewards()
    {
        Assert.Equal(0.2f, Rules.ReconReward(false, false, 16, false), 4);
        Assert.Equal(0.04f, Rules.ReconReward(true, false, 16, false), 4);
        Assert.Equal(0f, Rules.ReconReward(true, true, 16, false));
        Assert.Equal(0f, Rules.ReconReward(false, false, 16, true));
    }

    [Fact]
    public void WireRoundTripAndRejectsBad()
    {
        var b = Wire.Drone(new DroneInfo { Id = 77, State = DroneState.OnStation, X = -5, Z = 9, Radius = 500, Footprint = 1000 });
        Assert.True(Wire.TryDrone(b, out var d));
        Assert.Equal((77u, DroneState.OnStation, -5f, 9f, 500f, 1000f), (d.Id, d.State, d.X, d.Z, d.Radius, d.Footprint));
        Assert.False(d.Hornet || d.Strike);
        Assert.True(Wire.TryDrone(Wire.Drone(new DroneInfo { Id = 6, X = 4, Radius = 1, Footprint = 1, Strike = true }), out var s) && s.Strike && s.X == 4);
        Assert.True(Wire.TryDrone(Wire.Drone(new DroneInfo { Id = 5, Radius = 3000, Footprint = 1, Hornet = true, TimeLeft = 271 }), out var h));
        Assert.True(h.Hornet && h.TimeLeft == 271 && h.Radius == 3000);
        Assert.False(Wire.TryDrone(null, out _));
        Assert.False(Wire.TryDrone(new byte[] { 3, 1 }, out _));
        Assert.False(Wire.TryDrone(Wire.Drone(new DroneInfo { X = float.NaN, Radius = 1, Footprint = 1 }), out _));
    }

    // Simplified aircraft: turn rate follows the aim angle with an unknown gain, a lag and a g limit; speed follows throttle.
    [Theory]
    [InlineData(0.4f, 0.5f, 0f)]
    [InlineData(1f, 0.5f, 0f)]
    [InlineData(2.5f, 0.5f, 0f)]
    [InlineData(1f, 1.0f, 0f)]
    [InlineData(1f, 0.5f, 15f)] // target driving at 15 m/s
    public void HoldsTheCircle(float gain, float lag, float targetSpeed)
    {
        var g = new OrbitGuidance();
        const float R = 500, dt = 0.02f;
        float x = -9000, z = 300, course = 0, v = 220, w = 0, cx = 0, worst = 0, sum = 0;
        int n = 0;
        for (int i = 0; i < 300 / dt; i++)
        {
            cx += targetSpeed * dt;
            float d = MathF.Sqrt((x - cx) * (x - cx) + z * z);
            var a = g.Aim(x - cx, z, v * MathF.Cos(course), v * MathF.Sin(course), R, dt, true);
            float aim = OrbitGuidance.Wrap(MathF.Atan2(a.z, a.x) - course);
            float max = 4f * 9.81f * (v / 110) * (v / 110) / v;
            float cmd = Math.Clamp(gain * aim, -max, max);
            w += (cmd - w) * dt / lag;
            course += w * dt;
            float thr = g.Throttle(v, OrbitGuidance.WantedSpeed(d, R, 110, 250), dt, true);
            v += (thr * 7.4f - 0.00033f * v * v) * dt;
            x += v * MathF.Cos(course) * dt;
            z += v * MathF.Sin(course) * dt;
            if (i * dt < 150) continue;
            float e = MathF.Abs(d - R);
            worst = Math.Max(worst, e); sum += e; n++;
        }
        Assert.True(worst < 120, $"worst {worst:0} m, mean {sum / n:0} m");
        Assert.InRange(v, 100, 120);
    }
}
