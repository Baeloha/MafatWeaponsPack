using System;
using Mafat.Core;
using Xunit;

public class StrikeTests
{
    [Theory]
    [InlineData(true, true, true, StrikeChoice.Unit)]
    [InlineData(true, false, true, StrikeChoice.Blocked)] // never swapped for the map point
    [InlineData(true, false, false, StrikeChoice.Blocked)]
    [InlineData(false, false, true, StrikeChoice.MapPoint)]
    [InlineData(false, false, false, StrikeChoice.Free)]
    public void Launch(bool unit, bool suits, bool point, StrikeChoice want) => Assert.Equal(want, Strike.ChooseLaunch(unit, suits, point));

    [Fact]
    public void HostReadsTheTask()
    {
        Assert.Equal(StrikeChoice.Unit, Strike.ReadLaunch(true, 340));
        Assert.Equal(StrikeChoice.MapPoint, Strike.ReadLaunch(false, 0));
        Assert.Equal(StrikeChoice.Free, Strike.ReadLaunch(false, Strike.FreeHeight));
        Assert.Equal(StrikeChoice.Free, Strike.ReadLaunch(false, 2000)); // the game's own aim point
    }

    [Fact]
    public void WeaponsFit()
    {
        Assert.False(Strike.FitsType(0, 3, 1));      // air-to-air against a truck
        Assert.True(Strike.FitsType(0.6f, 7, 6));    // AGM-48 against a tank
        Assert.False(Strike.FitsType(0.6f, 7, 8));   // against a hardened shelter
        Assert.True(Strike.FitsNow(40, 50, 100, 0, 100000));
        Assert.False(Strike.FitsNow(200, 50, 100, 0, 100000)); // AGM-48 against a jet
        Assert.False(Strike.FitsNow(0, 935, 0.5f, 2, 100000)); // air-to-air against a parked aircraft
        Assert.True(Strike.FitsNow(0, 50, 18.3f, 0, 100000));  // AGM-48 against the Radar Station
        Assert.True(Strike.FitsNow(0, 50, -9.6f, 0, 100000));  // a building standing partly in the ground
    }

    [Fact]
    public void JammerOnlyOnSurfaceRadars()
    {
        Assert.True(Strike.CanJam(false, true));
        Assert.False(Strike.CanJam(false, false)); // a tank, or a radar that is off
        Assert.False(Strike.CanJam(true, true));   // a jet with its radar on
    }

    [Fact]
    public void BombsBeforeJammerBeforeWaiting()
    {
        var bomb = Strike.Use(false, false, 0.6f, false, false, true);
        var jam = Strike.Use(true, true, 0.3f, false, false, true);
        var falling = Strike.Use(false, false, float.MinValue, true, true, true);
        Assert.Equal(WeaponUse.Fire, bomb);
        Assert.Equal(WeaponUse.Jam, jam);
        Assert.Equal(WeaponUse.Wait, falling);
        Assert.True(bomb > jam && jam > falling && falling > WeaponUse.None);
        Assert.Equal(WeaponUse.None, Strike.Use(true, false, 0, false, true, true));  // jammer against a bunker
        Assert.Equal(WeaponUse.None, Strike.Use(false, false, 0, false, false, true));
        Assert.Equal(WeaponUse.None, Strike.Use(false, false, 0, true, true, false)); // too fast for the bomb
        Assert.Equal(WeaponUse.Fire, Strike.Use(false, false, 0, false, true, true)); // a building partly in the ground
    }

    [Fact]
    public void AttacksUntilDestroyedOrEmpty()
    {
        var t = new StrikeTask();
        Assert.Equal(StrikeOrder.Attack, t.Decide(true, true, true, true, 30000, 0));
        Assert.Equal(StrikeOrder.Attack, t.Decide(true, true, true, true, 500, 100));
        Assert.Equal(StrikeOrder.Free, t.Decide(true, false, true, true, 500, 105));
        Assert.Equal(StrikeOrder.Free, t.Decide(false, true, false, false, 500, 105));
    }

    [Fact]
    public void SearchesTwoMinutesFromArrival()
    {
        var t = new StrikeTask();
        Assert.Equal(StrikeOrder.Attack, t.Decide(true, true, false, true, 20000, 0)); // flies on to the last position
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, false, true, 3900, 300));
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, false, true, 1000, 419));
        Assert.Equal(StrikeOrder.Free, t.Decide(true, true, false, true, 1000, 420));
    }

    [Fact]
    public void FindingItAgainResetsTheClock()
    {
        var t = new StrikeTask();
        t.Decide(true, true, false, true, 1000, 0);
        Assert.Equal(StrikeOrder.Attack, t.Decide(true, true, true, true, 1000, 100));
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, false, true, 1000, 200));
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, false, true, 1000, 319));
        Assert.Equal(StrikeOrder.Free, t.Decide(true, true, false, true, 1000, 320));
    }

    [Fact]
    public void NeverAttacksWhatItsWeaponsCannotHitNow()
    {
        var t = new StrikeTask();
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, true, false, 9000, 0));
        Assert.Equal(StrikeOrder.Circle, t.Decide(true, true, true, false, 1000, 10));
        Assert.Equal(StrikeOrder.Free, t.Decide(true, true, true, false, 9000, 130));
    }

    // Same simplified aircraft as the RQ-4D test, at the armed drone's wider and faster circle.
    [Theory]
    [InlineData(0.4f, 0.5f)]
    [InlineData(1f, 1f)]
    [InlineData(2.5f, 0.5f)]
    public void HoldsTheWiderCircle(float gain, float lag)
    {
        var g = new OrbitGuidance();
        const float R = Strike.CircleRadius, dt = 0.02f;
        float x = -9000, z = 300, course = 0, v = 220, w = 0, worst = 0;
        for (int i = 0; i < 300 / dt; i++)
        {
            float d = MathF.Sqrt(x * x + z * z);
            var a = g.Aim(x, z, v * MathF.Cos(course), v * MathF.Sin(course), R, dt, true);
            float aim = OrbitGuidance.Wrap(MathF.Atan2(a.z, a.x) - course);
            float max = 4f * 9.81f * (v / 110) * (v / 110) / v;
            w += (Math.Clamp(gain * aim, -max, max) - w) * dt / lag;
            course += w * dt;
            float thr = g.Throttle(v, OrbitGuidance.WantedSpeed(d, R, Strike.CircleSpeed, 300), dt, true);
            v += (thr * 7.4f - 0.00020f * v * v) * dt;
            x += v * MathF.Cos(course) * dt;
            z += v * MathF.Sin(course) * dt;
            if (i * dt >= 150) worst = Math.Max(worst, MathF.Abs(d - R));
        }
        Assert.True(worst < 200, $"worst {worst:0} m");
        Assert.InRange(v, 135, 165);
    }
}
