using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Mafat.Core;
using Xunit;

public class DragonTests
{
    [Theory]
    [InlineData("CargoJet1", "Cargo Bay", true)]
    [InlineData("CargoJet1", "Forward Drop Bays", false)]
    [InlineData("CargoJet1", "Rear Drop Bays", false)]
    [InlineData("Aryx_CargoPlane1", "Cargo Bay", true)]
    [InlineData("Aryx_CargoPlane1", "Cargo Bay Rear", true)]
    [InlineData("Aryx_CargoPlane1", "Cargo Bay Front", true)]
    [InlineData("Aryx_CargoPlane1", "Mission Bay", false)]
    [InlineData("Fighter1", "Cargo Bay", false)]
    [InlineData("Darkreach", "Cargo Bay", false)]
    public void CargoBaysOnly(string aircraft, string set, bool allowed) =>
        Assert.Equal(allowed, Dragon.Fits(aircraft, set));

    [Theory]
    [InlineData("CargoJet1", 1, 3)]
    [InlineData("Aryx_CargoPlane1", 1, 2)]
    [InlineData("Aryx_CargoPlane1", 2, 1)]
    public void Load(string aircraft, int bays, int pallets) =>
        Assert.Equal(pallets, Dragon.Pallets(aircraft, bays));

    [Theory]
    [InlineData(0, 62000)]
    [InlineData(1000, 62000)]
    [InlineData(5000, 112222.22f)]
    [InlineData(10000, 175000)]
    [InlineData(18000, 175000)]
    public void RangeGrowsWithHeight(float height, float reach) =>
        Assert.Equal(reach, Dragon.ReachFrom(height), 1);

    [Theory]
    [InlineData(false, false, true, false, false, 2000, DragonDrop.NoTarget)]
    [InlineData(true, false, true, false, false, 999, DragonDrop.TooLow)]
    [InlineData(true, false, true, false, false, 1000, DragonDrop.Ok)]
    [InlineData(true, true, true, false, false, 2000, DragonDrop.Friendly)]
    [InlineData(true, false, false, false, false, 2000, DragonDrop.NotSurface)]
    [InlineData(true, false, true, true, false, 2000, DragonDrop.TooClose)]
    [InlineData(true, false, true, false, true, 2000, DragonDrop.TooFar)]
    public void Drop(bool any, bool friendly, bool surface, bool close, bool far, float height, DragonDrop want) =>
        Assert.Equal(want, DragonRules.Check(any, friendly, surface, close, far, height));

    [Fact]
    public void SixTargetsOneEach()
    {
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, DragonRules.Assign(6));
    }

    [Fact]
    public void FourTargetsTwoShare()
    {
        Assert.Equal(new[] { 0, 1, 2, 3, 0, 1 }, DragonRules.Assign(4));
    }

    [Fact]
    public void OneTargetAllSix()
    {
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0 }, DragonRules.Assign(1));
    }

    [Fact]
    public void SelectionOrderIsOldestFirst()
    {
        var newestFirst = new List<int> { 3, 2, 1 };
        DragonRules.SelectionOrder(newestFirst);
        Assert.Equal(new[] { 1, 2, 3 }, newestFirst);
    }

    [Fact]
    public void SurfaceTargetsOnly()
    {
        Assert.True(DragonRules.Surface(true, false, false));
        Assert.True(DragonRules.Surface(false, true, false));
        Assert.True(DragonRules.Surface(false, false, true));
        Assert.False(DragonRules.Surface(false, false, false));
    }

        [Fact]
        public void PalletSitsOnTheCargoFloor()
        {
            Assert.Equal(0.789f, Dragon.Hang, 3);
            Assert.Equal(0.5185f, Dragon.HangOn("Aryx_CargoPlane1"), 3);
            Assert.Equal(Dragon.Hang, Dragon.HangOn("CargoJet1"), 3);
            Assert.True(Dragon.ReachFrom(1000) / Dragon.CruiseSpeed + 40 < Dragon.MaxFlight);
            Assert.True(Dragon.Reach / Dragon.CruiseSpeed + 40 < Dragon.MaxFlight);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RearmostLeavesFirstAndAllClearTheRamp(int pallets)
    {
        float middle = 0f;
        for (int i = 0; i < pallets; i++)
        {
            middle += Dragon.PalletZ(pallets, i);
            if (i > 0) Assert.True(Dragon.PalletZ(pallets, i) > Dragon.PalletZ(pallets, i - 1));
            float end = Dragon.PalletZ(pallets, i) - Dragon.RailOf(i);
            Assert.Equal(Dragon.PalletZ(pallets, 0) - Dragon.RailLength, end, 3);
            Assert.True(Dragon.DoorOpenFor(i) > Dragon.DoorWait + Dragon.RailOf(i) / Dragon.RailSpeed);
            Assert.True(Dragon.OrderLife > Dragon.DoorOpenFor(i));
        }
        Assert.Equal(0f, middle, 3);
    }

    [Fact]
    public void PalletsAreLetGoBehindTheBay()
    {
        // From the bay's middle to its rear edge, and the pallet's own half length.
        Assert.True(Dragon.PalletZ(3, 0) - Dragon.RailLength + 2.5f < -20.5f / 2);
        Assert.True(Dragon.PalletZ(2, 0) - Dragon.RailLength + 2.5f < -14.5f / 2);
    }

    [Fact]
    public void EachDropKeepsItsOwnTargets()
    {
        var orders = new DragonOrders<int>();
        orders.Add(10, new[] { 1, 2 });
        orders.Add(12.5f, new[] { 3 });
        Assert.Equal(new[] { 3 }, orders.Latest(12.5f));
        Assert.Equal(new[] { 1, 2 }, orders.Next(16));
        Assert.Equal(new[] { 3 }, orders.Next(18));
        Assert.Empty(orders.Next(18));
    }

    [Fact]
    public void OldDropsAndOtherMissionsAreForgotten()
    {
        var orders = new DragonOrders<int>();
        orders.Add(10, new[] { 1 });
        Assert.Empty(orders.Next(10 + Dragon.OrderLife + 1));
        orders.Add(500, new[] { 2 });
        orders.Add(3, new[] { 4 });
        Assert.Equal(new[] { 4 }, orders.Next(4));
    }

    [Theory]
    [InlineData(true, 20000, 62000, 2000, 30, true)]
    [InlineData(true, 20000, 62000, 900, 30, false)]
    [InlineData(true, 9000, 62000, 2000, 30, false)]
    [InlineData(false, 20000, 62000, 2000, 30, false)]
    [InlineData(true, 20000, 62000, 2000, 10, false)]
    public void Computer(bool found, float distance, float reach, float height, float since, bool want) =>
        Assert.Equal(want, DragonRules.AiMayDrop(found, distance, reach, height, since));

    // --- Bug 1 (0.15.2): the pallet never hung nose down, so no missile left it ---

    private static readonly Vector3 Down = new Vector3(0, -1, 0);

    private static Vector3 Nose(Quaternion q) => Vector3.Transform(Vector3.UnitZ, q);
    private static float FromDown(Quaternion q) => (float)(Math.Acos(Math.Clamp(Vector3.Dot(Nose(q), Down), -1f, 1f)) * 180 / Math.PI);

    // Unity's Quaternion.LookRotation, for vectors at right angles.
    private static Quaternion Look(Vector3 nose, Vector3 up)
    {
        var right = Vector3.Cross(up, nose);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, nose.X, nose.Y, nose.Z, 0, 0, 0, 0, 1));
    }

    // Unity's Quaternion.RotateTowards.
    private static Quaternion Towards(Quaternion from, Quaternion to, float degrees)
    {
        double angle = 2 * Math.Acos(Math.Min(Math.Abs(Quaternion.Dot(from, to)), 1f)) * 180 / Math.PI;
        return angle <= degrees ? to : Quaternion.Slerp(from, to, (float)(degrees / angle));
    }

    /// <summary>The pallet's fall as the game steps it. Returns the time of every release.</summary>
    private static List<float> Fall(Quaternion q, float dt, float chuteAfter = Dragon.ChuteAfter)
    {
        var hang = new DragonHang();
        var releases = new DragonReleases();
        var times = new List<float>();
        for (int i = 1; i * dt < 40; i++)
        {
            float age = i * dt;
            bool hanging = false;
            if (age >= chuteAfter)
            {
                Vector3 nose = Nose(q), up = Vector3.Transform(Vector3.UnitY, q);
                var top = hang.Top((nose.X, nose.Y, nose.Z), (up.X, up.Y, up.Z));
                hanging = FromDown(q) < Dragon.HangAngle;
                q = Towards(q, Look(Down, new Vector3(top.x, 0, top.z)), Dragon.PalletTurn * dt);
            }
            if (releases.Next(age, hanging)) times.Add(age);
            if (releases.Done(age))
            {
                Assert.True(FromDown(q) < 1f);
                return times;
            }
        }
        return times;
    }

    public static IEnumerable<object[]> Attitudes() =>
        from pitch in new[] { -90, -89, -60, -10, 0, 5, 15, 60, 90 }
        from roll in new[] { 0, 3, -20, 90, 180 }
        from heading in new[] { 0, 37, 180, 270 }
        select new object[] { pitch, roll, heading };

    [Theory]
    [MemberData(nameof(Attitudes))]
    public void PalletAlwaysHangsNoseDownAndLetsAllSixGoOneByOne(int pitch, int roll, int heading)
    {
        const float rad = (float)(Math.PI / 180);
        var times = Fall(Quaternion.CreateFromYawPitchRoll(heading * rad, -pitch * rad, roll * rad), 0.02f);
        Assert.Equal(Dragon.Missiles, times.Count);
        for (int i = 1; i < times.Count; i++) Assert.True(times[i] - times[i - 1] >= Dragon.ReleaseEvery - 0.001f);
        if (Math.Abs(pitch) <= 15 && Math.Abs(roll) <= 20) Assert.InRange(times[0], Dragon.FirstRelease, Dragon.FirstRelease + 0.03f);
    }

    [Fact]
    public void LatePalletStillLetsThemGoOneByOne()
    {
        var times = Fall(Quaternion.Identity, 0.02f, 9f);
        Assert.Equal(Dragon.Missiles, times.Count);
        for (int i = 1; i < times.Count; i++) Assert.True(times[i] - times[i - 1] >= Dragon.ReleaseEvery - 0.001f);
    }

    [Fact]
    public void NothingLeavesAPalletThatDoesNotHang()
    {
        var releases = new DragonReleases();
        for (float age = 0; age < 60; age += 0.02f) Assert.False(releases.Next(age, false));
        Assert.False(releases.Done(60));
    }

    // --- Bug 2 (0.15.2): one press dropped all pallets ---

    /// <summary>The game asks in every frame in which the button is down. down[i] = pressed at from, let go at to.</summary>
    private static int Pallets((float from, float to)[] down, Func<float, float> frameLength)
    {
        var trigger = new DragonTrigger();
        int dropped = 0;
        bool was = false;
        for (float t = 100; t < 160; t += frameLength(t))
        {
            bool isDown = down.Any(d => t >= d.from && t < d.to);
            if (isDown && trigger.Pull(!was, 7, t) == DragonPress.Drop && dropped < 3) trigger.Dropped(7, t, dropped++);
            was = isDown;
        }
        return dropped;
    }

    [Fact]
    public void HoldingTheButtonDropsOnePallet() =>
        Assert.Equal(1, Pallets(new[] { (101f, 150f) }, _ => 1 / 60f));

    [Fact]
    public void FreezesWhileHoldingDropNoMore() =>
        Assert.Equal(1, Pallets(new[] { (101f, 150f) }, t => t % 2.5f < 0.02f ? 0.4f : 1 / 60f));

    [Fact]
    public void AFrozenGameDropsOnePerClick() =>
        Assert.Equal(1, Pallets(new[] { (101f, 130f) }, _ => 0.3f));

    [Fact]
    public void ClicksWhileThePalletIsStillInsideDropNoMore() =>
        Assert.Equal(1, Pallets(new[] { (101f, 101.1f), (103.2f, 103.3f), (105.4f, 105.5f) }, _ => 1 / 60f));

    [Fact]
    public void OneClickEachDropsAllThree() =>
        Assert.Equal(3, Pallets(new[] { (101f, 101.1f), (107f, 107.1f), (115f, 115.1f) }, _ => 1 / 60f));

    [Fact]
    public void WaitingEndsWhenThePalletIsOut()
    {
        for (int i = 0; i < 3; i++)
        {
            var trigger = new DragonTrigger();
            trigger.Dropped(7, 50, i);
            Assert.Equal(DragonPress.Wait, trigger.Pull(true, 7, 50 + Dragon.LeavesAfter(i) - 0.1f));
            Assert.Equal(DragonPress.Held, trigger.Pull(false, 7, 50 + Dragon.LeavesAfter(i) + 0.1f));
            Assert.Equal(DragonPress.Drop, trigger.Pull(true, 7, 50 + Dragon.LeavesAfter(i) + 0.1f));
            Assert.Equal(DragonPress.Drop, trigger.Pull(true, 8, 51)); // another plane
            Assert.Equal(DragonPress.Drop, trigger.Pull(true, 7, 3));  // another mission
        }
    }

    // --- From the pallet to the target ---

    [Fact]
    public void DestroyedTargetsGoToTheNextOne()
    {
        Assert.Equal(new[] { 0, 1, 2, 0, 1, 2 }, Enumerable.Range(0, 6).Select(i => DragonRules.Pick(i, new[] { true, true, true })));
        Assert.Equal(new[] { 0, 2, 2, 0, 2, 2 }, Enumerable.Range(0, 6).Select(i => DragonRules.Pick(i, new[] { true, false, true })));
        Assert.Equal(1, DragonRules.Pick(4, new[] { false, false, false })); // its own, for the last known place
        Assert.Equal(-1, DragonRules.Pick(0, new bool[0]));
    }

    /// <summary>Flies one missile. The ground is a hill of this height at the target, 4 km wide, and sea level elsewhere.</summary>
    private static (DragonStep end, float miss, float lowest, float time) Fly(float height, float drift, float bearing, float distance, float hill, float dt)
    {
        double b = bearing * Math.PI / 180;
        double tx = distance * Math.Sin(b), tz = distance * Math.Cos(b), x = 0, y = height, z = 0;
        float Ground(double px, double pz) => (float)Math.Max(0, hill * (1 - Math.Sqrt((px - tx) * (px - tx) + (pz - tz) * (pz - tz)) / 4000));
        var flight = new DragonFlight(height, 0);
        var v = (x: 0f, y: -17f, z: drift);
        float lowest = height, t = 0;
        while (t < Dragon.MaxFlight)
        {
            t += dt;
            var to = ((float)(tx - x), (float)(hill - y), (float)(tz - z));
            var step = flight.Step(ref v, to, (float)y, Ground(x, z), t, dt);
            if (step != DragonStep.Fly) return (step, (float)Math.Sqrt(to.Item1 * to.Item1 + to.Item2 * to.Item2 + to.Item3 * to.Item3), lowest, t);
            x += v.x * dt; y += v.y * dt; z += v.z * dt;
            if (flight.Pulling) lowest = Math.Min(lowest, (float)y);
        }
        return (DragonStep.Ground, float.MaxValue, lowest, t);
    }

    public static IEnumerable<object[]> Flights() =>
        from height in new[] { 915f, 2000f, 5000f, 10000f, 14000f }
        from bearing in new[] { 0f, 90f, 179f, 180f }
        from distance in new[] { 9000f, 10000f, 20000f, 1f } // 1 = the longest from this height
        select new object[] { height, bearing, distance };

    [Theory]
    [MemberData(nameof(Flights))]
    public void EveryMissileReachesItsTarget(float height, float bearing, float distance)
    {
        if (distance < 2f) distance = Dragon.ReachFrom(height);
        foreach (float drift in new[] { 0f, 2f, 5f, 8f, 15f, 30f, 50f, 75f })
            foreach (float hill in new[] { 0f, 400f, 1500f, 2500f })
            {
                var end = Fly(height, drift, bearing, distance, hill, 0.02f);
                Assert.True(end.end == DragonStep.Hit, $"drift {drift}, hill {hill}: {end}");
                Assert.True(height - end.lowest < 600, $"drift {drift}, hill {hill}: {end}");
            }
    }
}
