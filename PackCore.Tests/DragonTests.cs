using System.Collections.Generic;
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
}
