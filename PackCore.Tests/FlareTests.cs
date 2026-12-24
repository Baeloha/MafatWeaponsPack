using Mafat.Core;
using Xunit;

public class FlareTests
{
    [Theory]
    [InlineData(false, 0, false, 0, FlareLaunch.NoTarget)]
    [InlineData(true, 9999, true, 100, FlareLaunch.Unit)]
    [InlineData(true, 10001, true, 100, FlareLaunch.TooFar)] // never swapped for the map point
    [InlineData(false, 0, true, 10000, FlareLaunch.MapPoint)]
    [InlineData(false, 0, true, 10001, FlareLaunch.TooFar)]
    [InlineData(true, float.NaN, false, 0, FlareLaunch.TooFar)]
    public void Launch(bool unit, float du, bool point, float dp, FlareLaunch want) => Assert.Equal(want, FlareRules.Choose(unit, du, point, dp));

    [Theory]
    [InlineData(true, true, false, 1499, 0, true)]
    [InlineData(true, true, false, 1501, 0, false)]
    [InlineData(false, true, false, 0, 0, false)]     // own and neutral units
    [InlineData(true, false, true, 100, 899, true)]   // aircraft below the flare
    [InlineData(true, false, true, 100, 901, false)]  // and above it
    [InlineData(true, false, false, 100, 0, false)]   // missiles, scenery, pilots
    public void Reveals(bool enemy, bool surface, bool aircraft, float dx, float height, bool want) =>
        Assert.Equal(want, FlareRules.Reveals(enemy, surface, aircraft, dx, 0, height, 900));

    [Theory]
    [InlineData(10000, 0, 60, true)]
    [InlineData(10001, 0, 60, false)]
    [InlineData(5000, 1, 60, false)]
    [InlineData(5000, 0, 59, false)]
    public void Computer(float distance, int air, float since, bool want) => Assert.Equal(want, FlareRules.AiMayLaunch(distance, air, since));

    // distance, launch height, launch speed, heading in degrees away from the target, height of the hill on the way
    [Theory]
    [InlineData(10000, 50, 60, 0, 0)]
    [InlineData(10000, 50, 0, 180, 0)]
    [InlineData(5000, 3000, 250, 0, 0)]
    [InlineData(3000, 20, 80, 90, 0)]
    [InlineData(800, 20, 80, 0, 0)]
    [InlineData(300, 900, 250, 180, 0)]
    [InlineData(0, 30, 0, 0, 0)]
    [InlineData(8000, 50, 60, 0, 700)]
    public void FliesOpensAndSinks(float distance, float height, float speed, float aside, float hill)
    {
        const float dt = 0.02f;
        float Ground(float at) => at > 1500 && at < 4000 ? hill * (float)Math.Sin((at - 1500) / 2500 * Math.PI) : 0;
        var task = new FlareTask();
        float x = 0, y = height, z = 0, t = 0, lowest = float.MaxValue;
        double a = aside * Math.PI / 180;
        var v = (x: speed * (float)Math.Cos(a), y: 0f, z: speed * (float)Math.Sin(a));
        while (!task.Burning && t < 300)
        {
            float top = 0;
            for (int i = 0; i < 5; i++) top = Math.Max(top, Ground(x + i * 200));
            v = task.Step(v, distance - x, 900 - y, -z, y - Ground(x), y - top, dt);
            x += v.x * dt; y += v.y * dt; z += v.z * dt; t += dt;
            lowest = Math.Min(lowest, y - Ground(x));
        }
        Assert.True(t < 75, $"took {t} s");
        Assert.True(lowest > 10, $"{lowest} m above the ground");
        Assert.InRange(Math.Sqrt((x - distance) * (x - distance) + z * z), 0, 65);
        Assert.InRange(y, 835, 965);
        float openX = x, openZ = z, burn = 0;
        while (!task.Over)
        {
            v = task.Step(v, 0, 0, 0, y, y, dt);
            x += v.x * dt; y += v.y * dt; z += v.z * dt; burn += dt;
        }
        Assert.InRange(burn, 179.5, 180.5);
        Assert.InRange(Math.Sqrt((x - openX) * (x - openX) + (z - openZ) * (z - openZ)), 0, 40);
        Assert.InRange(y, -40, 60);
    }

    [Fact]
    public void AlwaysOpensInTheEnd()
    {
        var task = new FlareTask();
        for (float t = 0; t < 121; t += 0.02f) task.Step((0, 0, 0), 5000, 0, 0, 500, 500, 0.02f); // held in place
        Assert.True(task.Burning);
    }

    [Fact]
    public void MapMessage()
    {
        var sent = new DroneInfo { Id = 7, State = DroneState.OnStation, X = 1, Z = 2, Radius = 1500, Footprint = 1, TimeLeft = 90, Flare = true, Enemy = true };
        Assert.True(Wire.TryDrone(Wire.Drone(sent), out var got));
        Assert.Equal(sent, got);
    }

    // The game's own lights: noon sun 1.5, full moon 0.5 x 0.23 = 0.12.
    [Theory]
    [InlineData(Firefly.Height)]
    [InlineData(Firefly.LowestLight)]
    public void LightsTheWholeCircleWithoutBurningOut(float lamp)
    {
        Assert.InRange(FlareRules.GroundLight(lamp, 0), 0.5f, 1.0f);
        Assert.InRange(FlareRules.GroundLight(lamp, Firefly.Radius), 0.08f, 0.15f);
        Assert.Equal(0f, FlareRules.GroundLight(lamp, Firefly.LightRange));
    }
}
