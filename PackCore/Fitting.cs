using System;
using System.Collections.Generic;
using System.Linq;

namespace Mafat.Core
{
    /// <summary>What a pylon or bay of a mod aircraft looks like, before anything of ours is added.</summary>
    /// <param name="Hardpoints">loaded alike: 2 = a pair</param>
    /// <param name="Doors">true = a bay</param>
    /// <param name="Cargo">offers cargo or troops</param>
    /// <param name="Scimitar">offers the AAM-36, in any number</param>
    /// <param name="Auger">offers the GPO-2P</param>
    /// <param name="HeaviestKg">heaviest single bomb or missile it offers, nuclear ones left out</param>
    /// <param name="Side">metres from the aircraft's center line</param>
    /// <param name="Precludes">sets that must stay empty when this one is loaded</param>
    public record struct SlotFacts(string Name, int Hardpoints, bool Doors, bool Cargo, bool Scimitar, bool Auger, float HeaviestKg, float Side, IReadOnlyList<int> Precludes);

    /// <summary>
    /// Which pylons and bays of mod aircraft get our weapons. Mod aircraft can't be listed by name, so this goes by what a slot offers.
    /// The game's own aircraft keep their fixed lists (Pod.Slot, Popeye.Fits, Derby.Slot, Hornet.Fits).
    /// </summary>
    public static class ModFit
    {
        public const float PodPylonKg = 100f;  // the center pylon takes at least one real store
        public const float DerbyKg = 450f;     // holds a GPO-500, so also a 350 kg missile
        public const float Center = 0.3f;

        private static readonly HashSet<string> own = new HashSet<string>
        {
            "AttackHelo1", "CAS1", "COIN", "CargoJet1", "Darkreach", "EW1", "FastBomber1", "Fighter1", "Multirole1", "QuadVTOL1", "SmallFighter1",
            "UCAV1", "UFO", "UtilityHelo1", "VTOLTrainer1", "trainer", "RQ4D_Recon"
        };

        /// <summary>One of the game's own aircraft, or our drone.</summary>
        public static bool IsBase(string aircraft) => own.Contains(aircraft);

        /// <summary>One Popeye under each wing: the innermost pair of pylons that takes an Auger, which weighs nearly the same.</summary>
        /// <returns>index of the set, or -1</returns>
        public static int Popeye(IReadOnlyList<SlotFacts> slots) => Pair(slots, s => s.Auger);

        /// <summary>One Derby-LR under each wing, on pylons that take a Scimitar and a heavy bomb. Those that take an Auger come first.</summary>
        /// <returns>index of the set, or -1</returns>
        public static int Derby(IReadOnlyList<SlotFacts> slots)
        {
            int strong = Pair(slots, s => s.Scimitar && s.Auger);
            return strong >= 0 ? strong : Pair(slots, s => s.Scimitar && s.HeaviestKg >= DerbyKg);
        }

        private static int Pair(IReadOnlyList<SlotFacts> slots, Func<SlotFacts, bool> fits)
        {
            int best = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.Hardpoints != 2 || s.Doors || s.Cargo || !fits(s)) continue;
                if (best < 0 || s.Side < slots[best].Side - 0.05f) best = i;
            }
            return best;
        }

        /// <summary>The Caracal: a station made for a targeting pod, or else the center pylon. Never a bay (user decision).</summary>
        /// <returns>index of the set, or -1</returns>
        public static int Pod(IReadOnlyList<SlotFacts> slots)
        {
            int center = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.Hardpoints != 1 || s.Doors) continue;
                if (ForPod(s.Name)) return i;
                if (!s.Cargo && s.Side <= Center && s.HeaviestKg >= PodPylonKg && (center < 0 || s.HeaviestKg > slots[center].HeaviestKg)) center = i;
            }
            return center;
        }

        private static bool ForPod(string set) =>
            set.Equals("TGP", StringComparison.OrdinalIgnoreCase) || set.IndexOf("targeting pod", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
