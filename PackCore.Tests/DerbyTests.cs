using Mafat.Core;
using Xunit;

public class DerbyTests
{
    [Theory]
    [InlineData("Fighter1", "Wing Pylons", DerbySlot.Pylon)]
    [InlineData("Fighter1", "Wingtip Pylons", DerbySlot.None)]
    [InlineData("Fighter1", "Internal Weapon Bays", DerbySlot.None)]
    [InlineData("SmallFighter1", "Inner wing pylons", DerbySlot.Pylon)]
    [InlineData("SmallFighter1", "Outer wing pylons", DerbySlot.None)]
    [InlineData("SmallFighter1", "Weapon Bays (inner)", DerbySlot.None)]
    [InlineData("Multirole1", "Inner Wing Pylons", DerbySlot.Pylon)]
    [InlineData("Multirole1", "Outer Wing Pylons", DerbySlot.None)]
    [InlineData("Multirole1", "Forward Weapon Bay", DerbySlot.None)]
    [InlineData("FastBomber1", "Forward Weapon Bay", DerbySlot.FrontBay)]
    [InlineData("FastBomber1", "Rear Weapon Bay", DerbySlot.RearBay)]
    [InlineData("FastBomber1", "Combined Weapon Bays", DerbySlot.None)]
    [InlineData("CAS1", "Inner Wing Pylons", DerbySlot.None)]
    [InlineData("Darkreach", "Forward Weapon Bay", DerbySlot.None)]
    public void OnlyTheChosenSlots(string aircraft, string set, DerbySlot want) => Assert.Equal(want, Derby.Slot(aircraft, set));

    [Theory]
    [InlineData(0, true, 5000, 300, false)]          // the first boost is still burning
    [InlineData(1, true, 80000, 1400, false)]        // fast and far away: coast
    [InlineData(1, true, 80000, 999, true)]          // getting slow
    [InlineData(1, true, 29999, 1500, true)]         // close
    [InlineData(1, false, 0, 1500, false)]           // no target: distance means nothing
    [InlineData(1, false, 0, 900, true)]
    [InlineData(2, true, 1000, 500, false)]          // both used up
    public void SecondBoostWaitsForItsMoment(int stage, bool target, float distance, float speed, bool want) =>
        Assert.Equal(want, DerbyRules.SecondBoost(stage, target, distance, speed));

    [Fact]
    public void ATinyBitBetterThanTheScimitar()
    {
        // AAM-36: 200 kg, fins 0.5, 30 g, 20 deg/s, 1500 m/s, 100 km, 135 kg when burnt out.
        Assert.Equal(1.2f, Derby.Reach / 100000f, 3);
        Assert.InRange(Derby.TopSpeed / 1500f, 1.01f, 1.05f);
        Assert.InRange(Derby.GLimit / 30f, 1.05f, 1.15f);
        Assert.InRange(Derby.TurnRate / 20f, 1.05f, 1.15f);
        float empty = Derby.MassKg - Derby.FirstFuelKg - Derby.SecondFuelKg;
        Assert.InRange(Derby.FinArea / Derby.MassKg / (0.5f / 200f), 1.02f, 1.15f);
        Assert.InRange(Derby.FinArea / empty / (0.5f / 135f), 1.02f, 1.15f);
    }
}
