using Mafat.Core;
using Xunit;

public class PodTests
{
    [Theory]
    [InlineData("Fighter1", "Wingtip Pylons", 2, PodSlot.WingPair)]
    [InlineData("Fighter1", "Wing Pylons", 2, PodSlot.None)] // the Popeye's and the Derby-LR's
    [InlineData("SmallFighter1", "Outer wing pylons", 2, PodSlot.WingPair)]
    [InlineData("SmallFighter1", "Inner wing pylons", 2, PodSlot.None)]
    [InlineData("Multirole1", "Outer Wing Pylons", 2, PodSlot.WingPair)]
    [InlineData("Multirole1", "Inner Wing Pylons", 2, PodSlot.None)]
    [InlineData("CAS1", "Center Pylon", 1, PodSlot.Center)]
    [InlineData("VTOLTrainer1", "Center Pylon", 1, PodSlot.Center)]
    [InlineData("COIN", "Ventral Hardpoint", 1, PodSlot.Center)]
    [InlineData("Fighter1", "Internal Weapon Bays", 2, PodSlot.None)]
    [InlineData("SmallFighter1", "Weapon Bays (inner)", 2, PodSlot.None)]
    [InlineData("SmallFighter1", "Weapon Bays (outer)", 2, PodSlot.None)]
    [InlineData("Multirole1", "Rear Weapon Bay", 1, PodSlot.None)]
    [InlineData("Multirole1", "Side Weapon Bays", 2, PodSlot.None)]
    [InlineData("trainer", "Weapon Bay", 1, PodSlot.None)]
    [InlineData("EW1", "Weapon Bay", 1, PodSlot.None)]
    [InlineData("Darkreach", "Inner Weapon Bays (Front)", 2, PodSlot.None)]
    [InlineData("Darkreach", "Outer weapon bays", 2, PodSlot.None)]
    [InlineData("FastBomber1", "Forward Weapon Bay", 1, PodSlot.None)]
    [InlineData("CargoJet1", "Rear Drop Bays", 2, PodSlot.None)]
    [InlineData("AttackHelo1", "Internal Bays", 2, PodSlot.None)]
    [InlineData("CAS1", "Inner Wing Pylons", 2, PodSlot.None)]
    [InlineData("CAS1", "Center Pylon", 2, PodSlot.None)]
    public void Slots(string aircraft, string set, int hardpoints, PodSlot want) => Assert.Equal(want, Pod.Slot(aircraft, set, hardpoints));

    // The game's own values.
    [Theory]
    [InlineData("AAM-29", false, false, 0.94f, 0f, 0f, PodSeeks.Air)]
    [InlineData("AGM-48", false, false, 0.5f, 0.643f, 0f, PodSeeks.Surface)]
    [InlineData("Eyeball Mk.II", false, false, 0f, 0.73f, 0.531f, PodSeeks.Surface)]
    [InlineData("ARAD-116", false, false, 0f, 0f, 1f, PodSeeks.SurfaceRadar)]
    [InlineData("PAB-250", false, false, 0.4f, 0.5f, 0f, PodSeeks.Surface)]
    [InlineData("GUN 57MM", true, false, 0.76f, 0.752f, 0f, PodSeeks.AirOrSurface)]
    [InlineData("LASER 120KW", false, false, 0.01f, 0f, 0f, PodSeeks.Air)]
    [InlineData("JAMMER POD", false, true, 0f, 0f, 0.1f, PodSeeks.AnyRadar)]
    [InlineData("Firefly", false, false, 0f, 0.0001f, 0f, PodSeeks.Surface)]
    [InlineData("Cargo", false, false, 0f, 0f, 0f, PodSeeks.Nothing)]
    public void Weapons(string name, bool gun, bool jammer, float air, float surface, float radar, PodSeeks want)
    {
        Assert.NotEmpty(name);
        Assert.Equal(want, Pod.Seeks(gun, jammer, air, surface, radar));
    }

    [Fact]
    public void Matching()
    {
        Assert.True(Pod.Matches(PodSeeks.Air, true, false, false));
        Assert.False(Pod.Matches(PodSeeks.Air, false, true, true));
        Assert.False(Pod.Matches(PodSeeks.Surface, true, false, true));
        Assert.True(Pod.Matches(PodSeeks.AirOrSurface, false, true, false));
        Assert.False(Pod.Matches(PodSeeks.SurfaceRadar, false, true, false));
        Assert.False(Pod.Matches(PodSeeks.SurfaceRadar, true, false, true));
        Assert.True(Pod.Matches(PodSeeks.AnyRadar, true, false, true));
        Assert.False(Pod.Matches(PodSeeks.Nothing, true, true, true));
        Assert.False(Pod.Known(false, false));
        Assert.True(Pod.Known(false, true));
    }

    private static readonly (uint, float)[] three = { (7, 9000f), (5, 3000f), (6, 5000f) };

    [Fact]
    public void EachPressGoesFurtherThenStartsAgain()
    {
        var c = new PodCycle();
        Assert.Equal(5u, c.Next(three, "a", 100));
        Assert.Equal(6u, c.Next(three, "a", 102));
        Assert.Equal(7u, c.Next(three, "a", 106)); // the pause counts from the last press
        Assert.Equal(5u, c.Next(three, "a", 107));
    }

    [Fact]
    public void PauseOrOtherWeaponStartsFromTheClosest()
    {
        var c = new PodCycle();
        c.Next(three, "a", 100);
        Assert.Equal(5u, c.Next(three, "a", 105.1f));
        Assert.Equal(6u, c.Next(three, "a", 106));
        Assert.Equal(5u, c.Next(three, "b", 107));
    }

    [Fact]
    public void ATargetThatComesCloserIsNotSkipped()
    {
        var c = new PodCycle();
        c.Next(three, "a", 100);
        Assert.Equal(8u, c.Next(new[] { (5u, 3000f), (8u, 2000f), (6u, 5000f) }, "a", 101));
        Assert.Equal(6u, c.Next(new[] { (6u, 5000f) }, "a", 102));
        Assert.Equal(6u, c.Next(new[] { (6u, 5000f) }, "a", 103)); // the only one left
        Assert.Null(c.Next(System.Array.Empty<(uint, float)>(), "a", 104));
    }

    [Theory]
    [InlineData(false, false, 0f, true)]
    [InlineData(false, true, 0.5f, false)]
    [InlineData(false, true, 2f, true)]
    [InlineData(true, false, 0f, true)]
    [InlineData(true, true, 500f, false)]
    public void Spotting(bool building, bool known, float since, bool want) => Assert.Equal(want, Pod.Spot(building, known, since));

    [Fact]
    public void SpotsAircraftFurtherThanGroundUnits() => Assert.Equal((75000f, 20000f), (Pod.AirSpotRange, Pod.SpotRange));

    [Fact]
    public void ComputerPilotsKeepAWeapon()
    {
        Assert.True(Pod.AiCanSpare(new[] { false, true, true }, new[] { 1 }));
        Assert.False(Pod.AiCanSpare(new[] { false, true, false }, new[] { 1 }));
        Assert.True(Pod.AiCanSpare(new[] { true, false }, new[] { 1 }));
        Assert.False(Pod.AiCanSpare(new[] { true, false, true }, new[] { 1, 0, 2 }));
    }

    // Turning the ball by pitch (down is positive) and then the section by roll must look at the target.
    [Theory]
    [InlineData(0, -1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(-1, 0, 1)]
    [InlineData(0.3f, 0.8f, 2)]
    [InlineData(-0.5f, -0.4f, -0.3f)]
    public void GimbalLooksAtTheTarget(float x, float y, float z)
    {
        var (roll, pitch) = PodGimbal.Aim(x, y, z, 0);
        double r = roll * System.Math.PI / 180, p = pitch * System.Math.PI / 180, n = System.Math.Sqrt(x * x + y * y + z * z);
        double dy = -System.Math.Sin(p), dz = System.Math.Cos(p);          // Unity: rotation about X by p moves forward down
        double dx = -System.Math.Sin(r) * dy; dy = System.Math.Cos(r) * dy; // then about Z by r
        Assert.Equal(x / n, dx, 3);
        Assert.Equal(y / n, dy, 3);
        Assert.Equal(z / n, dz, 3);
    }

    [Fact]
    public void GimbalAhead()
    {
        Assert.Equal((33f, 0f), PodGimbal.Aim(0, 0, 5, 33));
        Assert.Equal(PodGimbal.MaxPitch, PodGimbal.Aim(0, -0.01f, -5, 0).pitch);
    }
}
