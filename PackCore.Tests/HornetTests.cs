using Mafat.Core;
using Xunit;

public class HornetTests
{
    private static Contact Seen(float x, float z) => new() { X = x, Z = z, Enemy = true, Alive = true, Vehicle = true, Visible = true };

    [Theory]
    [InlineData(false, 0, 0, HornetLaunch.NoPoint)]
    [InlineData(true, 15001, 0, HornetLaunch.TooFar)]
    [InlineData(true, float.NaN, 0, HornetLaunch.TooFar)]
    [InlineData(true, 14999, 4, HornetLaunch.TooMany)]
    [InlineData(true, 15000, 3, HornetLaunch.Ok)]
    public void Launch(bool point, float distance, int air, HornetLaunch want) => Assert.Equal(want, HornetRules.CheckLaunch(point, distance, air));

    [Theory]
    [InlineData("AttackHelo1", "Stub Pylons", false, true)]
    [InlineData("AttackHelo1", "Right Stub Tip Pylon", false, true)]
    [InlineData("AttackHelo1", "Internal Bays", true, false)]
    [InlineData("QuadVTOL1", "Left Sponson Pylon", false, true)]
    [InlineData("UtilityHelo1", "Right Fuselage Pylon", false, true)]
    [InlineData("UtilityHelo1", "Cargo Bay", true, false)]
    [InlineData("AH31_Kukri", "Outer Pylons", false, false)]
    [InlineData("AH31_Kukri", "Outer Pylons", true, true)]
    [InlineData("Aryx_LightHelicopter1", "Outer Right Pylon", false, false)]
    [InlineData("Aryx_LightHelicopter1", "Inner Left Pylon", true, true)]
    [InlineData("Aryx_LightHelicopter1", "Left Internal Bay", true, false)]
    [InlineData("VTOLTrainer1", "Right Fuselage Pylon", true, false)]
    [InlineData("CAS1", "Inner Wing Pylons", false, true)]
    [InlineData("CAS1", "Outer Left Wing Pylon", false, true)]
    [InlineData("CAS1", "Center Pylon", true, false)]
    [InlineData("CAS1", "Internal 35mm Autocannons", true, false)]
    [InlineData("COIN", "Fuselage Pylons", false, true)]
    [InlineData("COIN", "Outer Right Wing Pylon", false, true)]
    [InlineData("COIN", "Ventral Hardpoint", true, false)]
    [InlineData("COIN", "Internal guns", true, false)]
    public void ExternalOnly(string key, string name, bool store, bool allowed) => Assert.Equal(allowed, Hornet.Fits(key, name, store));

    [Theory]
    [InlineData("Emplacement1_23mm", true)]
    [InlineData("Emplacement1_MANPADS", true)]
    [InlineData("Emplacement1_ATGM", true)]
    [InlineData("Emplacement1_MG", true)]
    [InlineData("gabionBunker1", false)]
    [InlineData("pillbox", false)]
    [InlineData("guardTower1", false)]
    [InlineData("radarStation1", false)]
    [InlineData("hangar_med", false)]
    [InlineData(null, false)]
    public void EmplacementsButNoOtherBuildings(string? key, bool want) => Assert.Equal(want, Hornet.IsEmplacement(key));

    [Fact]
    public void TakesTheNearestOfVehiclesAndHelicopters()
    {
        var heli = Seen(500, 0) with { Vehicle = false, Helicopter = true };
        var list = new[] { Seen(900, 0), heli, Seen(-700, 0) };
        Assert.Equal(1, HornetRules.Choose(list, 0, 0, 0, 0));
        Assert.Equal(0, HornetRules.Choose(list, 1000, 0, 0, 0));
    }

    [Fact]
    public void NeverFriendsWrecksShipsOrThingsOutsideTheArea() =>
        Assert.Equal(-1, HornetRules.Choose(new[] { Seen(1, 0) with { Enemy = false }, Seen(1, 0) with { Alive = false },
            Seen(1, 0) with { Vehicle = false }, Seen(3001, 0) }, 0, 0, 0, 0));

    [Fact]
    public void AreaIsAroundThePointNotTheMunition() => Assert.Equal(-1, HornetRules.Choose(new[] { Seen(3500, 0) }, 3400, 0, 0, 0));

    [Fact]
    public void TeamContactsCountButUnknownHiddenOnesDoNot()
    {
        var hidden = Seen(1000, 0) with { Visible = false };
        Assert.False(HornetRules.IsTarget(hidden, 0, 0));
        Assert.True(HornetRules.IsTarget(hidden with { TeamKnows = true }, 0, 0));
    }

    [Fact]
    public void VehiclesMarkedOnTheMapCountEvenWhenNobodySeesThemNow()
    {
        var marked = Seen(2500, 0) with { Visible = false, Remembered = true };
        Assert.True(HornetRules.IsTarget(marked, 0, 0));
        Assert.False(HornetRules.IsTarget(marked with { X = 3001 }, 0, 0));
        Assert.False(HornetRules.IsTarget(marked with { Vehicle = false, Helicopter = true }, 0, 0)); // long gone
    }

    [Fact]
    public void OneHiddenVehicleDoesNotKeepItFromTheOthers()
    {
        var hidden = Seen(100, 0) with { Visible = false, TeamKnows = true };
        var list = new[] { hidden, Seen(2000, 0) };
        Assert.Equal(0, HornetRules.Choose(list, 0, 0, 0, 0));
        Assert.True(HornetRules.GiveUp(false, 100, 0));
        Assert.False(HornetRules.GiveUp(true, 100, 0));
        Assert.False(HornetRules.GiveUp(false, 251, 0));
        list[0] = hidden with { Skipped = true };
        Assert.Equal(1, HornetRules.Choose(list, 0, 0, 0, 0));
        Assert.True(HornetRules.IsTarget(hidden with { Skipped = true, Visible = true }, 0, 0)); // seen after all
    }

    // Circling 800 m from the point; a vehicle was last seen 2.9 km away in the worst direction.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void GetsAboveAMarkedPlaceFromTheCircle(uint number)
    {
        const float dt = 0.02f;
        var e = new HornetPath(number).Entry;
        float x = e.x, z = e.z, tx = -e.x / 800 * 2900, tz = -e.z / 800 * 2900;
        (float x, float y, float z) v = (e.x / 800 * 70, 0, e.z / 800 * 70);
        for (int i = 0; i * dt < 60; i++)
        {
            if (HornetRules.GiveUp(false, tx - x, tz - z)) return;
            v = HornetPath.Turn(v, HornetPath.Cruise(tx - x, 0, tz - z, Hornet.TransitSpeed), Hornet.CruiseAcceleration * dt);
            x += v.x * dt; z += v.z * dt;
        }
        Assert.Fail("never got there");
    }

    [Fact]
    public void ActiveRadarIsNoticedAtSixKilometresWithoutSight()
    {
        var radar = Seen(6000, 0) with { Visible = false, Emitting = true };
        Assert.True(HornetRules.IsTarget(radar, 0, 0));
        Assert.False(HornetRules.IsTarget(radar with { Emitting = false }, 0, 0));
        Assert.False(HornetRules.IsTarget(radar with { X = 6001 }, 0, 0));
    }

    [Fact]
    public void DivesOnlyWhenItSeesTheTargetAndNeverTurnsBack()
    {
        var t = new HornetTask();
        t.Step(1, false, true, true);
        Assert.Equal(HornetPhase.Transit, t.Phase);
        t.Step(1, true, true, false);
        Assert.Equal(HornetPhase.Approach, t.Phase);
        Assert.False(t.TargetIsSet);
        t.Step(1, true, true, true);
        Assert.True(t.TargetIsSet);
        t.Step(1, true, false, false);
        Assert.Equal(HornetPhase.Dive, t.Phase);
    }

    [Fact]
    public void FiveMinutesOnStationThenThePoint()
    {
        var t = new HornetTask();
        t.Step(170, false, false, false);
        t.Step(299, true, false, false);
        Assert.Equal(HornetPhase.Loiter, t.Phase);
        t.Step(1, true, true, true);
        t.Step(1, true, true, true);
        Assert.Equal(HornetPhase.FinalDive, t.Phase);
        Assert.False(t.TargetIsSet);
    }

    [Theory]
    [InlineData(true, true, 14000, 1, 61, true)]
    [InlineData(false, true, 14000, 0, 61, false)]
    [InlineData(true, false, 14000, 0, 61, false)]
    [InlineData(true, true, 16000, 0, 61, false)]
    [InlineData(true, true, 14000, 2, 61, false)]
    [InlineData(true, true, 14000, 0, 30, false)]
    public void ComputerPilots(bool ad, bool detected, float distance, int air, float since, bool want) =>
        Assert.Equal(want, HornetRules.AiMayLaunch(ad, detected, distance, air, since));

    [Fact]
    public void SpreadsAroundTheRing()
    {
        for (uint i = 100; i < 103; i++)
        {
            var (a, b) = (new HornetPath(i).Entry, new HornetPath(i + 1).Entry);
            Assert.False(Rules.InFootprint(a.x, a.z, b.x, b.z, 700));
        }
    }

    [Fact]
    public void EnoughFlaresBreakTheLock()
    {
        var f = new FlareRule();
        Assert.False(f.Flare(1, 1.5f, 3));
        Assert.False(f.Flare(1, 1.5f, 3));
        Assert.True(f.Flare(1, 1.5f, 3));
        var slow = new FlareRule();
        for (int i = 0; i < 10; i++) { Assert.False(slow.Flare(1, 1.5f, 3)); slow.Recover(2); }
    }

    // The same steps as HornetSeeker.Seek, from a hovering helicopter 20 km away.
    [Theory]
    [InlineData(0.01f, 80)]
    [InlineData(0.02f, 80)]
    [InlineData(0.04f, 500)]
    public void ReachesTheRingAndHoldsIt(float dt, float startHeight)
    {
        var path = new HornetPath(7);
        var task = new HornetTask();
        float x = -20000, y = startHeight, z = 0, arrival = 0;
        (float x, float y, float z) v = (0, 0, 0);
        for (int i = 0; i * dt < 540; i++)
        {
            var p = path.Entry;
            if (arrival == 0 && Rules.InFootprint(x, z, p.x, p.z, Hornet.ArrivalRadius)) arrival = i * dt;
            task.Step(dt, arrival > 0, false, false);
            if (task.Diving)
            {
                Assert.InRange(arrival, 150, 215);
                Assert.InRange(i * dt - arrival, 299.5f, 300.5f);
                return;
            }
            v = HornetPath.Turn(v, path.Patrol(x, y, z, Hornet.Height, task.Phase == HornetPhase.Loiter), Hornet.CruiseAcceleration * dt);
            x += v.x * dt; y += v.y * dt; z += v.z * dt;
            Assert.True(y > 75, $"sank to {y:0} m");
            if (arrival == 0 || i * dt < arrival + 60) continue;
            Assert.InRange(MathF.Sqrt(x * x + z * z), 780, 820);
            Assert.InRange(y, 495, 505);
            Assert.InRange(MathF.Sqrt(v.x * v.x + v.z * v.z), 67, 73);
        }
        Assert.Fail("Never finished patrol");
    }

    // From the circle, flying sideways to the target. Same lead as HornetSeeker.Aim.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 15)]
    [InlineData(50, 0)]
    [InlineData(100, 40)]
    [InlineData(100, -70)]
    public void DiveHits(float height, float speed)
    {
        const float dt = 0.02f;
        float x = -Hornet.RingRadius, y = Hornet.Height, z = 0, best = 1e9f;
        (float x, float y, float z) v = (0, 0, -Hornet.LoiterSpeed);
        for (int i = 0; i < 3000 && y > 0; i++)
        {
            float dx = speed * dt * i - x, dy = height - y, dz = -z;
            float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            best = Math.Min(best, d);
            if (best < 3) return;
            v = HornetPath.Turn(v, HornetPath.Move(dx + speed * Math.Min(d / Hornet.DiveSpeed, 8), dy, dz, Hornet.DiveSpeed, dt), Hornet.DiveAcceleration * dt);
            x += v.x * dt; y += v.y * dt; z += v.z * dt;
        }
        Assert.Fail($"missed by {best:0.0} m");
    }
}
