using System;
using System.Collections.Generic;

namespace Mafat.Core
{
    /// <summary>How the bombs hang: one on a pylon, 2 x 2 in a tall bay, two pairs behind each other in a flat bay, or one pair.</summary>
    public enum MpbSlot { None, Pylon, Stack, Flat, Pair }

    /// <summary>MPB-1000 and MPB-1000G (glide kit), the 1-ton bombs: fixed values, the same for everyone.</summary>
    public static class Mpb
    {
        public const float MassKg = 1000f, Price = 0.08f, GlidePrice = 0.50f;
        public const float Blast = 800f, Pierce = 500f;              // 4 x the PAB-250; the GPO-500's pierce, so the Auger stays the bunker buster
        public const float Length = 3.46f, GlideLength = 3.83f, Radius = 0.272f;

        // The plain bomb has twice the GPO-500's mass and fins, so it falls and steers like one.
        public const float FinArea = 1.0f;

        // Glide kit. The wings let it glide much farther than ReachFrom; DragFrom brakes that down for each release, so that the reach
        // climbs fast from 18 km at 1,000 m to 34 km at 3,000 m, and 50 km still takes about 10,000 m. Loft is what the PAB-250LR's seeker calls the climb above the straight line.
        public const float GlideFinArea = 1.5f, Loft = 0.10f;
        public const float Reach = 50000f, MinReach = 1000f;

        public const float FinsOpen = 0.3f;                          // seconds after release
        public const float WingFold = 76f;                           // degrees, back along the body
        public const float Hang = 0.475f;                            // bomb middle below the pylon point
        public const float Side = 0.29f, Layer = 0.30f;              // bays: from the middle to a bomb
        public const float FlatDown = 0.36f, FlatAlong = 1.95f;
        public const float AiShare = 0.25f;

        /// <summary>User decision: wherever the Auger fits, and a bombing strike's worth in the two big bombers.</summary>
        /// <param name="doors">the set is a bay</param>
        /// <param name="augers">the most Augers one of its hardpoints takes, 0 = none</param>
        public static MpbSlot Slot(string aircraft, string set, bool doors, int augers)
        {
            switch (aircraft)
            {
                case "Darkreach":
                    if (set == "Inner Weapon Bays (Front)" || set == "Inner Weapon Bays (Rear)") return MpbSlot.Stack;
                    return set == "Outer weapon bays" ? MpbSlot.Flat : MpbSlot.None; // the combined bays would hold fewer than front and rear
                case "FastBomber1":
                    return set == "Forward Weapon Bay" || set == "Rear Weapon Bay" ? MpbSlot.Stack : MpbSlot.None;
            }
            if (augers <= 0) return MpbSlot.None;
            if (!doors) return augers == 1 ? MpbSlot.Pylon : MpbSlot.None;
            return augers >= 2 ? MpbSlot.Pair : MpbSlot.None;
        }

        public static int Count(MpbSlot slot) => slot switch
        {
            MpbSlot.Pylon => 1,
            MpbSlot.Pair => 2,
            MpbSlot.Stack => 4,
            MpbSlot.Flat => 4,
            _ => 0
        };

        /// <summary>Middle of a bomb from the hardpoint: X right, Y up, Z forward. The lower ones come first. Pylons keep their own X and Z.</summary>
        public static (float x, float y, float z) Place(MpbSlot slot, int i)
        {
            float x = i % 2 == 0 ? Side : -Side;
            return slot switch
            {
                MpbSlot.Pylon => (0, -Hang, 0),
                MpbSlot.Stack => (x, i < 2 ? -Layer : Layer, 0),
                MpbSlot.Flat => (x, -FlatDown, i < 2 ? FlatAlong : -FlatAlong),
                _ => (x, 0, 0)
            };
        }

        // (metres above the target, metres of reach at 250 m/s)
        private static readonly (float h, float y)[] reach = { (0, 10000), (1000, 18000), (2000, 27000), (3000, 34000), (5000, 42000), (10000, 50000) };

        // (metres above the target, drag coefficient flying straight), the PAB-250LR has 0.008. Tuned in a copy of the game's missile physics.
        private static readonly (float h, float y)[] drag =
            { (0, 0.041f), (1000, 0.041f), (2000, 0.031f), (3000, 0.028f), (5000, 0.038f), (7500, 0.060f), (10000, 0.082f), (12500, 0.110f) };

        // (metres above the target, share of the drag to take off for every m/s below 250)
        private static readonly (float h, float y)[] slow = { (3000, 0.0080f), (5000, 0.0065f), (10000, 0.0040f) };

        /// <summary>
        /// How far the glide kit gets when released this high above the target at this speed, a little on the safe side: MAX on the HUD.
        /// Speed counts less from higher up, so that climbing always pays, also when the aircraft slows down on the way.
        /// </summary>
        public static float ReachFrom(float height, float speed)
        {
            float faster = 60f * (Math.Min(speed, 300f) - 250f) + 70f * Math.Min(0, speed - 200f);
            float m = Line(reach, height) + faster * Math.Max(0, 1 - Math.Max(0, height) / 10000f);
            return Math.Max(MinReach, Math.Min(Reach, m));
        }

        /// <summary>The drag coefficient that goes with it, chosen once at the release.</summary>
        public static float DragFrom(float height, float speed)
        {
            float off = Line(slow, height) * Math.Max(0, 250f - speed);
            // Computer pilots drop from farther than the HUD shows when they are low and very fast.
            off += 0.004f * Math.Max(0, 1 - Math.Max(0, height) / 3000f) * Math.Max(0, Math.Min(speed, 500f) - 350f);
            return Math.Max(0.005f, Line(drag, height) * (1 - off));
        }

        private static float Line((float h, float y)[] points, float h)
        {
            if (h <= points[0].h) return points[0].y;
            for (int i = 1; i < points.Length; i++)
            {
                var (a, b) = (points[i - 1], points[i]);
                if (h <= b.h) return a.y + (b.y - a.y) * (h - a.h) / (b.h - a.h);
            }
            return points[points.Length - 1].y;
        }

        /// <summary>The same against a target that drives away at this speed: the bomb averages at least 150 m/s on its way.</summary>
        public static float NoEscapeFrom(float reach, float targetSpeed) => reach * Math.Max(0, 1 - Math.Max(0, targetSpeed) / 150f);

        /// <summary>From how far a computer pilot of the game drops a glide bomb.</summary>
        public static float AiRange(float height, float speed) => Math.Min((height + speed * speed * 0.03f) / 0.2f, Reach);
    }

    /// <param name="Offer">what the set takes of ours</param>
    /// <param name="Loaded">something hangs there now</param>
    /// <param name="Armed">that can be fired at a target and is not a gun</param>
    /// <param name="Keep">nuclear, cargo, or another weapon of the pack</param>
    /// <param name="Precludes">sets that must stay empty when this one is loaded</param>
    public record struct MpbAiSlot(MpbSlot Offer, bool Loaded, bool Armed, bool Keep, IReadOnlyList<int> Precludes);

    public static class MpbRules
    {
        /// <summary>
        /// Which sets a computer pilot loads with the bombs and which it leaves empty for them. A bomber fills its tall bays and leaves the flat ones
        /// empty: 16 t in the Darkreach, whose own loads end at 20 t. Any other aircraft swaps one set and keeps a weapon for its own job.
        /// </summary>
        /// <returns>false: leave the loadout alone</returns>
        public static bool AiPlan(IReadOnlyList<MpbAiSlot> slots, List<int> load, List<int> empty)
        {
            load.Clear();
            empty.Clear();
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Offer == MpbSlot.Stack) load.Add(i);
            if (load.Count > 0)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (!slots[i].Loaded) continue;
                    bool swapped = load.Contains(i), inTheWay = slots[i].Offer == MpbSlot.Flat;
                    foreach (int l in load) inTheWay |= Contains(slots[l].Precludes, i) || Contains(slots[i].Precludes, l);
                    if ((swapped || inTheWay) && slots[i].Keep)
                    {
                        load.Clear();
                        empty.Clear();
                        return false;
                    }
                    if (inTheWay && !swapped) empty.Add(i);
                }
                return true;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Offer == MpbSlot.None || !slots[i].Loaded || slots[i].Keep) continue;
                for (int j = 0; j < slots.Count; j++)
                {
                    if (j == i || !slots[j].Armed) continue;
                    load.Add(i);
                    return true;
                }
            }
            return false;
        }

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            foreach (int v in list)
                if (v == value) return true;
            return false;
        }
    }
}
