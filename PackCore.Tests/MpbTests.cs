using System;
using System.Collections.Generic;
using System.Linq;
using Mafat.Core;
using Xunit;

public class MpbTests
{
    [Theory]
    [InlineData("Darkreach", "Inner Weapon Bays (Front)", true, 0, MpbSlot.Stack)]
    [InlineData("Darkreach", "Inner Weapon Bays (Rear)", true, 0, MpbSlot.Stack)]
    [InlineData("Darkreach", "Outer weapon bays", true, 2, MpbSlot.Flat)]
    [InlineData("Darkreach", "Inner Weapon Bays (Combined)", true, 3, MpbSlot.None)]
    [InlineData("FastBomber1", "Forward Weapon Bay", true, 4, MpbSlot.Stack)]
    [InlineData("FastBomber1", "Rear Weapon Bay", true, 4, MpbSlot.Stack)]
    [InlineData("FastBomber1", "Combined Weapon Bays", true, 0, MpbSlot.None)]
    [InlineData("FastBomber1", "Wing Pylons", false, 0, MpbSlot.None)]
    [InlineData("CAS1", "Outer Fuselage Pylons", false, 1, MpbSlot.Pylon)]
    [InlineData("Multirole1", "Inner Wing Pylons", false, 1, MpbSlot.Pylon)]
    [InlineData("Multirole1", "Outer Wing Pylons", false, 0, MpbSlot.None)]
    [InlineData("SomeMod", "Bay", true, 3, MpbSlot.Pair)]
    [InlineData("SomeMod", "Bay", true, 1, MpbSlot.None)]
    [InlineData("SomeMod", "Rack", false, 3, MpbSlot.None)]
    public void WhereverTheAugerFits(string aircraft, string set, bool doors, int augers, MpbSlot want) =>
        Assert.Equal(want, Mpb.Slot(aircraft, set, doors, augers));

    // Reach in the copy of the game's missile physics (mpb-1000/source/flight/glide.py). The HUD must not promise more; from high up it stays lower, for the 50 km from 10,000 m that the user chose.
    [Theory]
    [InlineData(500, 200, 9300)]
    [InlineData(500, 300, 16900)]
    [InlineData(1000, 200, 11800)]
    [InlineData(1000, 250, 15600)]
    [InlineData(1000, 300, 19400)]
    [InlineData(3000, 250, 25900)]
    [InlineData(5000, 200, 32200)]
    [InlineData(5000, 250, 36500)]
    [InlineData(5000, 300, 40300)]
    [InlineData(7500, 250, 50100)]
    [InlineData(10000, 200, 56400)]
    [InlineData(10000, 250, 63500)]
    [InlineData(15000, 200, 51100)]
    public void TheHudRangeCanBeFlown(float height, float speed, float real)
    {
        float shown = Mpb.ReachFrom(height, speed);
        Assert.InRange(shown, Math.Min(real * 0.8f, 45000), Math.Min(real, Mpb.Reach));
    }

    [Fact]
    public void TheHudRangeIsWhatWasDecided()
    {
        Assert.Equal(15000, Mpb.ReachFrom(1000, 250), 0f);
        Assert.Equal(35000, Mpb.ReachFrom(5000, 250), 0f);
        Assert.Equal(50000, Mpb.ReachFrom(10000, 250), 0f);
        Assert.Equal(Mpb.MinReach, Mpb.ReachFrom(-200, 0), 0f);
        Assert.Equal(15000, Mpb.NoEscapeFrom(15000, 0), 0f);
        Assert.Equal(12000, Mpb.NoEscapeFrom(15000, 30), 0f);
        Assert.Equal(0, Mpb.NoEscapeFrom(15000, 400), 0f);
    }

    [Fact]
    public void BombersCarryAStrike()
    {
        Assert.Equal(24, 2 * (2 * Mpb.Count(MpbSlot.Stack) + Mpb.Count(MpbSlot.Flat))); // Darkreach: two hardpoints in each of three sets
        Assert.Equal(8, 2 * Mpb.Count(MpbSlot.Stack));                                  // Alkyon: one hardpoint in each of two sets
    }

    [Theory]
    [InlineData(MpbSlot.Stack)]
    [InlineData(MpbSlot.Flat)]
    [InlineData(MpbSlot.Pair)]
    public void BombsDontTouchInTheBay(MpbSlot slot)
    {
        var at = Enumerable.Range(0, Mpb.Count(slot)).Select(i => Mpb.Place(slot, i)).ToArray();
        for (int i = 0; i < at.Length; i++)
            for (int j = 0; j < i; j++)
            {
                double round = Math.Sqrt(Math.Pow(at[i].x - at[j].x, 2) + Math.Pow(at[i].y - at[j].y, 2));
                Assert.True(round > 2 * Mpb.Radius || Math.Abs(at[i].z - at[j].z) > Mpb.GlideLength, $"{i} {j}");
            }
        for (int i = 1; i < at.Length; i++) Assert.True(at[i].y >= at[i - 1].y); // the lower ones first
    }

    [Fact]
    public void FourTimesThePab250()
    {
        Assert.Equal(4 * 200f, Mpb.Blast);
        Assert.Equal(50000f, Mpb.AiRange(10000, 250));
        Assert.Equal(34375f, Mpb.AiRange(5000, 250), 0);
    }

    private static readonly int[] none = Array.Empty<int>();
    private static MpbAiSlot[] Darkreach(bool combined, bool nuclearOuter = false) => new[]
    {
        new MpbAiSlot(MpbSlot.None, combined, combined, false, new[] { 1, 2 }),
        new MpbAiSlot(MpbSlot.Stack, !combined, !combined, false, new[] { 0 }),
        new MpbAiSlot(MpbSlot.Stack, !combined, !combined, false, new[] { 0 }),
        new MpbAiSlot(MpbSlot.Flat, true, true, nuclearOuter, none)
    };

    [Theory]
    [InlineData(true, new[] { 0, 3 })]
    [InlineData(false, new[] { 3 })]
    public void ComputerBomberFillsItsInnerBays(bool combined, int[] want)
    {
        List<int> load = new(), empty = new();
        Assert.True(MpbRules.AiPlan(Darkreach(combined), load, empty));
        Assert.Equal(new[] { 1, 2 }, load);
        Assert.Equal(want, empty);
    }

    [Fact]
    public void ComputerBomberKeepsNuclearWeapons()
    {
        List<int> load = new(), empty = new();
        Assert.False(MpbRules.AiPlan(Darkreach(true, true), load, empty));
        Assert.Empty(load);
        Assert.Empty(empty);
    }

    [Fact]
    public void ComputerFighterSwapsOnePairAndKeepsAWeapon()
    {
        List<int> load = new(), empty = new();
        var bay = new MpbAiSlot(MpbSlot.None, true, true, false, none);
        var pylons = new MpbAiSlot(MpbSlot.Pylon, true, true, false, none);
        Assert.True(MpbRules.AiPlan(new[] { bay, pylons, pylons }, load, empty));
        Assert.Equal(new[] { 1 }, load);
        Assert.Empty(empty);
        Assert.False(MpbRules.AiPlan(new[] { pylons }, load, empty));                                  // its only weapon
        Assert.False(MpbRules.AiPlan(new[] { bay, pylons with { Keep = true } }, load, empty));        // a Popeye hangs there
        Assert.False(MpbRules.AiPlan(new[] { bay, pylons with { Loaded = false } }, load, empty));
    }
}
