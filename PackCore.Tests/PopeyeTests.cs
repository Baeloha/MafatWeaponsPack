using Mafat.Core;
using Xunit;

public class PopeyeTests
{
    [Theory]
    [InlineData("Fighter1", "Wing Pylons", true)]
    [InlineData("Fighter1", "Wingtip Pylons", false)]
    [InlineData("Fighter1", "Internal Weapon Bays", false)]
    [InlineData("SmallFighter1", "Inner wing pylons", true)]
    [InlineData("SmallFighter1", "Outer wing pylons", false)]
    [InlineData("SmallFighter1", "Weapon Bays (inner)", false)]
    [InlineData("Multirole1", "Inner Wing Pylons", true)]
    [InlineData("Multirole1", "Outer Wing Pylons", false)]
    [InlineData("Multirole1", "Forward Weapon Bay", false)]
    [InlineData("CAS1", "Inner Wing Pylons", true)]
    [InlineData("CAS1", "Middle Wing Pylons", false)]
    [InlineData("CAS1", "Center Pylon", false)]
    [InlineData("Darkreach", "Wing Pylons", false)]
    [InlineData("AttackHelo1", "Stub Pylons", false)]
    public void WingPylonsOnly(string aircraft, string set, bool allowed) => Assert.Equal(allowed, Popeye.Fits(aircraft, set));

    [Theory]
    [InlineData(false, false, true, 1000, 45000, PopeyeLaunch.NoTarget)]
    [InlineData(true, false, true, 0, 45000, PopeyeLaunch.TooClose)]
    [InlineData(true, false, true, 7499, 45000, PopeyeLaunch.TooClose)]
    [InlineData(true, false, true, 7500, 45000, PopeyeLaunch.Ok)]
    [InlineData(true, true, true, 1000, 45000, PopeyeLaunch.Friendly)]
    [InlineData(true, false, false, 1000, 45000, PopeyeLaunch.NotSurface)]
    [InlineData(true, false, true, 45001, 45000, PopeyeLaunch.TooFar)]
    [InlineData(true, false, true, 60001, 60000, PopeyeLaunch.TooFar)]
    [InlineData(true, false, true, 60000, 60000, PopeyeLaunch.Ok)]
    [InlineData(true, false, true, float.NaN, 45000, PopeyeLaunch.TooFar)]
    [InlineData(true, false, true, 45000, 45000, PopeyeLaunch.Ok)]
    public void Launch(bool unit, bool friendly, bool surface, float distance, float reach, PopeyeLaunch want) =>
        Assert.Equal(want, PopeyeRules.CheckLaunch(unit, friendly, surface, distance, reach));

    [Theory]
    [InlineData(-10, 45000)]
    [InlineData(0, 45000)]
    [InlineData(2000, 54000)]
    [InlineData(5000, 67500)]
    [InlineData(10000, 90000)]
    [InlineData(14000, 108000)]
    [InlineData(15000, 110000)]
    [InlineData(25000, 110000)]
    public void FartherFromHighUp(float height, float reach)
    {
        Assert.Equal(reach, Popeye.ReachFrom(height));
        Assert.True(reach / Popeye.CruiseSpeed + 30 < Popeye.MaxFlight); // it must not run out of time on the way
    }

    [Fact]
    public void ReleasedBelowATargetOnAHillItDoesNotExplode()
    {
        Assert.False(PopeyeRules.AtGround(false, 300, 1200));
        Assert.True(PopeyeRules.AtGround(true, 1201, 1200));
        Assert.False(PopeyeRules.AtGround(true, 1300, 1200));
    }

    [Theory]
    [InlineData(true, 0, false, true)]
    [InlineData(false, 5, true, false)]
    [InlineData(false, 60, false, false)]
    [InlineData(false, 60, true, true)]
    [InlineData(false, 151, false, true)]
    public void SolidAndArmedOnlyClearOfTheJet(bool gone, float distance, bool separating, bool want) =>
        Assert.Equal(want, Release.Clear(gone, distance, separating));

    // The jet flies straight on. The same steps as PopeyeSeeker.Seek.
    [Theory]
    [InlineData(150, 300)]
    [InlineData(250, 40)]
    [InlineData(300, 3000)]
    [InlineData(400, 3000)]
    [InlineData(450, 8000)]
    [InlineData(600, 8000)]
    public void NeverComesBackUpIntoTheJet(float speed, float height)
    {
        const float dt = 0.02f;
        float x = 0, y = height - 1.5f, jet = 0;
        (float x, float y, float z) v = (speed, 0, 0);
        bool armed = false;
        for (int i = 0; i * dt < 30; i++)
        {
            float t = i * dt, dx = x - jet, dy = y - height, distance = MathF.Sqrt(dx * dx + dy * dy);
            bool separating = dx * (v.x - speed) + dy * v.y > 0;
            if (Release.Clear(false, distance, separating))
            {
                armed = true;
                Assert.True(distance > 50);
                break;
            }
            Assert.True(y > 20, $"sank to {y:0} m");
            if (t > 1 && MathF.Abs(dx) < 15) Assert.True(dy < -3, $"{dy:0.0} m under the jet at {t:0.0} s");
            var want = PopeyePath.Cruise(45000 - x, PopeyeRules.CruiseHeight(height, 0) - y, 0, Popeye.CruiseSpeed);
            v = Release.Step(v, want, Popeye.CruiseAcceleration, t, false, distance, y, dt);
            x += v.x * dt; y += v.y * dt; jet += speed * dt;
        }
        Assert.True(armed, "never armed");
    }

    [Fact]
    public void SurfaceTargetsOnly()
    {
        Assert.True(PopeyeRules.Surface(true, false, false));
        Assert.True(PopeyeRules.Surface(false, true, false));
        Assert.True(PopeyeRules.Surface(false, false, true));
        Assert.False(PopeyeRules.Surface(false, false, false));
    }

    [Fact]
    public void CruiseIsHighAndFortyFiveKmTakesAboutTwoMinutes()
    {
        Assert.Equal(7000f, PopeyeRules.CruiseHeight(2000f, 1000f));
        Assert.Equal(9000f, PopeyeRules.CruiseHeight(9000f, 1000f));
        Assert.InRange(Popeye.Reach / Popeye.CruiseSpeed, 110f, 120f);
        Assert.True(Popeye.Blast(true, 400f) < Popeye.Blast(false, 400f));
    }

    [Fact]
    public void DiveStartsWhenASteepDropCanReach()
    {
        Assert.False(PopeyeRules.DiveNow(20000f, 6000f));
        Assert.True(PopeyeRules.DiveNow(2000f, 6000f));
        Assert.True(PopeyeRules.Hit(10f));
        Assert.False(PopeyeRules.Hit(20f));
    }

    [Fact]
    public void LostContactKeepsTheLastPlace()
    {
        var t = new PopeyeTrack();
        t.See(10, 20, 30);
        t.Miss();
        Assert.True(t.Lost);
        Assert.Equal(10, t.X);
        Assert.Equal(20, t.Y);
        Assert.Equal(30, t.Z);
        t.See(11, 21, 31);
        Assert.False(t.Lost);
        Assert.Equal(11, t.X);
    }

    [Theory]
    [InlineData(true, 20000, 45000, 20, true)]
    [InlineData(true, 55000, 60000, 20, true)]
    [InlineData(false, 20000, 45000, 20, false)]
    [InlineData(true, 7499, 45000, 30, false)]
    [InlineData(true, 7500, 45000, 30, true)]
    [InlineData(true, 45001, 45000, 30, false)]
    [InlineData(true, 10000, 45000, 10, false)]
    public void Computer(bool found, float distance, float reach, float since, bool want) =>
        Assert.Equal(want, PopeyeRules.AiMayLaunch(found, distance, reach, since));
}
