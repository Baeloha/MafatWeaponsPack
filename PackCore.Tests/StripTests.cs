using Mafat.Core;
using Xunit;

public class StripTests
{
    [Theory]
    [InlineData(299, 0, BombDrop.TooLow)]
    [InlineData(300, 0, BombDrop.Ok)]
    [InlineData(3000, 0, BombDrop.Ok)]
    [InlineData(3001, 0, BombDrop.TooHigh)]
    [InlineData(float.NaN, 0, BombDrop.TooHigh)]
    [InlineData(310, 100, BombDrop.Ok)]
    [InlineData(400, -250, BombDrop.TooLow)] // it would open just above the ground
    [InlineData(1500, -200, BombDrop.Ok)]
    public void Height(float height, float up, BombDrop want) => Assert.Equal(want, ChandelierRules.Check(height, up));

    private static Offer Bomb(string key, float mass, bool nuclear = false) => new(key, true, nuclear, mass);

    [Fact]
    public void Mounts()
    {
        BombMount Fit(bool doors, params Offer[] o) => ChandelierRules.Fit("Fighter1", false, "x", doors, o);
        Assert.Equal(BombMount.Pylon, Fit(false, Bomb("bomb_500_single", 500)));
        Assert.Equal(BombMount.Pylon, Fit(false, Bomb("bomb_250_triple", 250)));
        Assert.Equal(BombMount.Bay, Fit(true, Bomb("bomb_250_internalx2", 250)));
        Assert.Equal(BombMount.None, Fit(true, Bomb("bomb_125_internalx2_line", 125)));   // Vortex outer bays
        Assert.Equal(BombMount.None, Fit(true, Bomb("nuclearBomb1_internal", 400, true)));
        Assert.Equal(BombMount.None, Fit(true, Bomb("bomb_demolition_internal", 10000)));
        Assert.Equal(BombMount.None, Fit(false, new Offer("AAM1_single", false, false, 300)));
        Assert.Equal(BombMount.SixInRows, Fit(true, Bomb("bomb_250_internalx8", 250), Bomb("bomb_500_internalx6", 500)));
        Assert.Equal(BombMount.SixFromEight, Fit(true, Bomb("bomb_500_internalx4_flat", 500), Bomb("bomb_500_internalx8", 500)));
        Assert.Equal(BombMount.SixRotary, Fit(true, Bomb("bomb_500_rotaryx6", 500)));
        Assert.Equal(BombMount.None, ChandelierRules.Fit("CargoJet1", false, "x", true, new[] { Bomb("a", 500) }));
        Assert.Equal(BombMount.None, ChandelierRules.Fit("CAS1", true, "x", false, new[] { Bomb("bomb_500_single", 500) }));
        Assert.True(ChandelierRules.Combined("Inner Weapon Bays (Combined)"));
    }

    [Theory]
    [InlineData(1000, 500, 0, 60, true)]
    [InlineData(1001, 500, 0, 60, false)]
    [InlineData(500, 200, 0, 60, false)]
    [InlineData(500, 3500, 0, 60, false)]
    [InlineData(500, 500, 0, 59, false)]
    public void Computer(float distance, float height, float up, float since, bool want) =>
        Assert.Equal(want, ChandelierRules.AiMayDrop(distance, height, up, since));

    /// <summary>Flies all three flares of one bomb the way the mod does it.</summary>
    private static (float x, float y, float lit, float lowest, float end)[] Drop(float speed, float height, float up, Func<float, float> ground)
    {
        const float dt = 0.02f;
        var result = new (float, float, float, float, float)[Chandelier.Flares];
        float startY = ground(0) + height + up, startUp = up - 9.81f; // after the bomb's second of falling
        for (int i = 0; i < Chandelier.Flares; i++)
        {
            float place = ChandelierRules.Place(i, speed), x = 0, y = startY, t = 0, lit = -1, lowest = float.MaxValue, end = 0, restX = 0, restY = 0;
            var task = new StripTask(ChandelierRules.FlightSpeed(i, speed));
            (float x, float y, float z) v = (speed, startUp, 0);
            while (!task.Over && t < 400)
            {
                float top = Math.Max(ground(x), ground(place));
                for (int k = 1; k < 5; k++) top = Math.Max(top, ground(Math.Min(x + k * 200, Math.Max(place, x))));
                float hold = Math.Max(ground(0) + height, top + Chandelier.SafeHeight);
                v = task.Step(v, place - x, hold - y, 0, y - ground(place), y - top, dt);
                x += v.x * dt; y += v.y * dt; t += dt;
                if (task.TimeLeft > Firefly.BurnTime - 10) lowest = Math.Min(lowest, y - ground(x));
                if (task.Burning && lit < 0) lit = t;
                if (lit >= 0 && t < lit + 15) { restX = x; restY = y; }
                end = y - ground(x);
            }
            Assert.InRange(t - lit, 179.5, 180.5);
            Assert.InRange(x, place - 15, place + 15);
            result[i] = (restX, restY, lit, lowest, end);
        }
        return result;
    }

    [Theory]
    [InlineData(250, 800, 0)]
    [InlineData(100, 300, 0)]   // slow propeller aircraft at the lowest height
    [InlineData(330, 1500, 0)]
    [InlineData(600, 3000, 0)]  // twice the speed of sound
    [InlineData(200, 1500, -200)]
    [InlineData(250, 500, 80)]
    [InlineData(0, 1000, 0)]
    public void LaysAnEvenStrip(float speed, float height, float up)
    {
        var f = Drop(speed, height, up, _ => 0);
        Assert.InRange(f[0].x, 0, 615);
        for (int i = 1; i < 3; i++) Assert.InRange(f[i].x - f[i - 1].x, 980, 1020);
        Assert.InRange(f[0].lit, 0.4f, 0.7f);
        Assert.InRange(f[2].lit, 2f, 12f);
        foreach (var x in f) { Assert.True(x.lowest > 90, $"{x.lowest}"); Assert.InRange(x.end, -40, 60); }
    }

    [Fact]
    public void TheTimesInThePlan()
    {
        var f = Drop(250, 800, 0, _ => 0);
        Assert.InRange(f[1].lit + Chandelier.OpenAfter, 4.5f, 5.5f);
        Assert.InRange(f[2].lit + Chandelier.OpenAfter, 8.5f, 9.5f);
    }

    [Theory]
    [InlineData(250)]
    [InlineData(400)]
    public void ClimbsOverAHill(float speed)
    {
        var f = Drop(speed, 400, 0, x => x > 700 && x < 2700 ? 500 * (float)Math.Sin((x - 700) / 2000 * Math.PI) : 0);
        foreach (var x in f) Assert.True(x.lowest > 100, $"{x.lowest} m above the hill");
    }
}
