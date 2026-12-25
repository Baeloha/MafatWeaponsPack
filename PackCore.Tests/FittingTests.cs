using Mafat.Core;
using Xunit;

/// <summary>Slots of the mod aircraft as read from their files. Only what the rules look at.</summary>
public class FittingTests
{
    private static SlotFacts Pylons(string name, float heaviest, bool scimitar = false, bool auger = false, float side = 2f, int hardpoints = 2) =>
        new(name, hardpoints, false, false, scimitar, auger, heaviest, side, []);
    private static SlotFacts Bay(string name, float heaviest, int hardpoints = 1, float side = 0f, bool cargo = false, params int[] precludes) =>
        new(name, hardpoints, true, cargo, true, false, heaviest, side, precludes);
    private static SlotFacts Single(string name, float heaviest, float side = 0f) => new(name, 1, false, false, false, false, heaviest, side, []);

    private static readonly SlotFacts[] Eclipse =
    [
        new("Internal Cannon", 1, true, false, false, false, 0, 0.8f, []), Single("Centreline Pylon", 1000), Bay("Forward Weapon Bay", 500, precludes: 1),
        Bay("Rear Weapon Bay", 500, precludes: 1), Bay("Heater Bays", 100, 2, 0.8f), Pylons("Wing Glove Pylons", 1000, true, true, 2f),
        Pylons("Wing Pylons", 250, true, false, 5f), Single("Tail Hook", 0)
    ];
    private static readonly SlotFacts[] Huntsman =
    [
        Bay("Heater Wide", 160, 2, 0.9f), Bay("Heater Long", 160, 2, 1f), Bay("Forward Bays", 500, precludes: 4), Bay("Rear Bays", 500, precludes: 4),
        Bay("Whole Bay", 1000, precludes: [2, 3]), Pylons("Inner Wing Pylons", 1000, true, true, 2.5f), Pylons("Outer Wing Pylons", 500, true, false, 4f),
        Single("Hades Missiles Defence", 0), Single("Tail Hook", 0)
    ];
    private static readonly SlotFacts[] Buccaneer =
    [
        Bay("Weapon Bay", 1000), Pylons("Inner Wing Pylons", 1000, false, true, 2f), Pylons("Middle Wing Pylons", 500, false, false, 3f),
        Single("Outer Left Wing Pylon", 250, 4f), Single("Outer Right Wing Pylon", 250, 4f), Single("Tail Hook", 0)
    ];
    private static readonly SlotFacts[] Chimera =
    [
        Bay("Cargo Bay", 1000, cargo: true, precludes: [2, 3, 5, 6]), Pylons("Wing Pylons", 1000, side: 8f), Bay("Bomb Bays", 500, 2, 0.9f, false, 0, 3, 5, 6),
        Bay("Vertical Bay", 0, precludes: [0, 2, 5, 6]), Single("Dorsal Mount", 0), Single("Front Turret", 0, 2f), Pylons("Extended Wing Pylons", 0, side: 10f)
    ];
    private static readonly SlotFacts[] Viper =
    [
        Single("Internal Cannon", 0, 0.5f), Single("Centreline Pylon", 900), Pylons("Inner Wing Pylons", 1000, false, true, 1.8f),
        Pylons("Mid Wing Pylons", 900, true, false, 2.7f), Pylons("Outer Wing Pylons", 250, true, false, 3.8f), Single("TGP", 0, 0.8f)
    ];
    private static readonly SlotFacts[] StrikeRaptor =
    [
        Bay("Left Bay", 500, side: 0.5f, precludes: 1), Bay("Outer L Bay", 500, side: 0.7f, precludes: 0),
        Bay("Inner L Bay", 200, side: 0.2f, precludes: 0), Pylons("Inner Wing Pylons", 1000, true, true, 3f), Pylons("Outer Wing Pylons", 1000, true, true, 5f)
    ];

    private static readonly SlotFacts[] Evictor =
    [
        Bay("Forward Weapon Bay", 700, precludes: 2), Bay("Rear Weapon Bay", 500, precludes: 2), Bay("Combined Weapon Bays", 1000, precludes: [0, 1]),
        Pylons("Glove Pylons", 1000, false, true, 1.5f), Pylons("Inner Wing Pylons", 1000, true, true, 3f), Pylons("Middle Wing Pylons", 1000, true, true, 4f),
        Single("Outer Left Wing Pylon", 500, 5f), Single("Outer Right Wing Pylon", 500, 5f), Bay("Heater Bays", 10, 2, 0.5f)
    ];
    private static readonly SlotFacts[] Trident =
    [
        Bay("Forward Weapon Bay", 1000, precludes: 2), Bay("Rear Weapon Bay", 1000, precludes: 2), Bay("Combined Weapon Bays", 1000, precludes: [0, 1]),
        Pylons("Inner Pylons", 2500), Pylons("Outer Pylons", 2500, side: 4f)
    ];

    private static readonly SlotFacts[] Shrike =
    [
        Pylons("Internal Guns", 0, side: 0.4f), Bay("Weapon Bay", 250, precludes: 4) with { Scimitar = false }, Pylons("Inner Wing Pylons", 500, side: 1.8f),
        Pylons("Outer Wing Pylons", 250, side: 2.8f), new("Centreline Pylon", 1, false, false, false, true, 1000, 0, [1]), Single("Tail Hook", 0)
    ];
    private static readonly SlotFacts[] Ternion =
    [
        Single("Internal Cannon", 0), Bay("Combined Weapon Bay", 2500, precludes: [2, 3]), Bay("Forward Weapon Bay", 650), Bay("Rear Weapon Bay", 650),
        Pylons("Front Fuselage Pylons", 600, true, false, 1.84f), Pylons("Rear Fuselage Pylons", 600, true, false, 1.76f),
        Pylons("Inner Wing Pylons", 2500, true, true, 3.2f), Pylons("Middle Wing Pylons", 1000, true, true, 4.6f), Pylons("Outer Wing Pylons", 500, true, false, 5.9f)
    ];
    private static readonly SlotFacts[] Kr33 =
    [
        Single("Internal Cannon", 0, 1.6f), new("CenterLine Pylon", 1, false, false, false, true, 1000, 0, []), Pylons("Inner Wing Pylons", 650, true, false, 2.5f),
        Pylons("Middle Wing Pylons", 500, true, false, 3.7f), Pylons("Outer Wing Pylons", 250, side: 4.9f), Pylons("Wingtip", 200, true, false, 6.3f)
    ];
    private static readonly SlotFacts[] Cavalier =
    [
        Pylons("Internal Guns", 0, side: 2.6f), Single("Centreline Pylon", 500), Single("Inner Left Pylon", 250, 2.6f), Single("Inner Right Pylon", 250, 2.6f),
        Single("Outer Left Pylon", 250, 4.2f), Single("Outer Right Pylon", 250, 4.2f), Pylons("Wingtip Pylons", 60, side: 5.8f)
    ];

    [Fact]
    public void ShrikeTernionKr33AndCavalier()
    {
        Assert.Equal((-1, -1), (ModFit.Popeye(Shrike), ModFit.Derby(Shrike)));
        Assert.Equal("Centreline Pylon", PodSet(Shrike));
        Assert.Equal((6, 6), (ModFit.Popeye(Ternion), ModFit.Derby(Ternion)));
        Assert.Null(PodSet(Ternion));
        Assert.Equal((-1, 2), (ModFit.Popeye(Kr33), ModFit.Derby(Kr33)));
        Assert.Equal("CenterLine Pylon", PodSet(Kr33));
        Assert.Equal((-1, -1), (ModFit.Popeye(Cavalier), ModFit.Derby(Cavalier)));
        Assert.Equal("Centreline Pylon", PodSet(Cavalier));
    }

    [Fact]
    public void EvictorAndTrident()
    {
        Assert.Equal(3, ModFit.Popeye(Evictor));
        Assert.Equal(4, ModFit.Derby(Evictor));
        Assert.Null(PodSet(Evictor));
        Assert.Equal(-1, ModFit.Popeye(Trident));
        Assert.Equal(-1, ModFit.Derby(Trident));
        Assert.Null(PodSet(Trident));
    }

    [Fact]
    public void PopeyeOnOnePairOfStrongPylons()
    {
        Assert.Equal(5, ModFit.Popeye(Eclipse));
        Assert.Equal(5, ModFit.Popeye(Huntsman));
        Assert.Equal(1, ModFit.Popeye(Buccaneer));
        Assert.Equal(-1, ModFit.Popeye(Chimera));
        Assert.Equal(2, ModFit.Popeye(Viper));
        Assert.Equal(3, ModFit.Popeye(StrikeRaptor));
    }

    [Fact]
    public void DerbyOnlyWhereAScimitarGoes()
    {
        Assert.Equal(5, ModFit.Derby(Eclipse));
        Assert.Equal(5, ModFit.Derby(Huntsman));
        Assert.Equal(-1, ModFit.Derby(Buccaneer));
        Assert.Equal(-1, ModFit.Derby(Chimera));
        Assert.Equal(3, ModFit.Derby(Viper));
        Assert.Equal(3, ModFit.Derby(StrikeRaptor));
    }

    private static string? PodSet(SlotFacts[] slots) => ModFit.Pod(slots) is >= 0 and var i ? slots[i].Name : null;

    [Fact]
    public void PodNeverInABay()
    {
        Assert.Equal("Centreline Pylon", PodSet(Eclipse)); // it has bays too
        Assert.Null(PodSet(Huntsman));
        Assert.Null(PodSet(Buccaneer));
        Assert.Null(PodSet(Chimera));
        Assert.Null(PodSet(StrikeRaptor));
        Assert.Null(PodSet([Bay("Whole Bay", 500), Bay("Targeting pod bay", 500)]));
    }

    [Fact]
    public void PodOnItsOwnStationOrTheCenterPylon()
    {
        Assert.Equal("TGP", PodSet(Viper));
        Assert.Equal("Centreline Pylon", PodSet(Viper[..5]));
        Assert.Null(PodSet([Single("Tail Hook", 0), Single("Left Pylon", 500, 1.2f), Pylons("Wing Pylons", 1000)]));
    }

    [Fact]
    public void BrokenSlotsGetNothing()
    {
        Assert.Equal(-1, ModFit.Popeye([]));
        Assert.Null(PodSet([]));
        Assert.Null(PodSet([Single("Center", 500) with { Hardpoints = 0 }]));
    }

    [Theory]
    [InlineData("Fighter1", true)]
    [InlineData("RQ4D_Recon", true)]
    [InlineData("NukeOps_Huntsmen", false)]
    [InlineData("P_Trisurface1", false)]
    public void KnowsTheGamesOwnAircraft(string key, bool own) => Assert.Equal(own, ModFit.IsBase(key));

    [Fact]
    public void WholeBayIsCombinedForTheChandelierToo() => Assert.True(ChandelierRules.Combined("Whole Bay"));
}
