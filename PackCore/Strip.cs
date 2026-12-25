using System;
using System.Collections.Generic;
using System.Linq;

namespace Mafat.Core
{
    /// <summary>CHANDELIER_PLAN.md. A bomb that opens after a second and lays three Firefly flares in a line ahead.</summary>
    public static class Chandelier
    {
        public const float Price = 0.5f, MassKg = 150f;
        public const float LowestDrop = 300f, HighestDrop = 3000f;
        public const float OpenAfter = 1f, Spacing = 1000f, Interval = 1f;
        public const int Flares = 3;
        public const float Unfold = 0.5f;             // a flare lights this long after it left the bomb
        public const float SlowestFlight = 220f;      // flares 2 and 3, also from a slow aircraft
        public const float Braking = 80f, LongestBraking = 600f; // fast drops brake harder, so the strip never starts further ahead
        public const float LiftAcceleration = 160f, SafeHeight = 300f;
        public const float AiReach = 1000f;
    }

    public enum BombDrop { Ok, TooLow, TooHigh }
    public enum BombMount { None, Pylon, Bay, SixInRows, SixFromEight, SixRotary }

    /// <summary>One weapon that a pylon or bay already offers.</summary>
    public record struct Offer(string Key, bool Bomb, bool Nuclear, float MassKg);

    public static class ChandelierRules
    {
        /// <param name="up">vertical speed; in a dive the bomb loses height before it opens and its flares can level out</param>
        public static BombDrop Check(float height, float up)
        {
            if (!(height <= Chandelier.HighestDrop)) return BombDrop.TooHigh;
            float sinking = Math.Max(-up, 0f);
            float left = height - sinking * Chandelier.OpenAfter - 5f - sinking * sinking / (2 * Chandelier.LiftAcceleration);
            return height < Chandelier.LowestDrop || left < 100f ? BombDrop.TooLow : BombDrop.Ok;
        }

        /// <summary>Which of our mounts a pylon or bay gets: by the bombs of 250 to 500 kg it already offers.</summary>
        /// <param name="doors">true = a bay</param>
        /// <param name="carriesFirefly">those aircraft never get the bomb, and neither does the C-75 (user decisions)</param>
        public static BombMount Fit(string aircraft, bool carriesFirefly, string set, bool doors, IEnumerable<Offer> offers)
        {
            if (carriesFirefly || aircraft == "CargoJet1") return BombMount.None;
            var fitting = offers.Where(o => o.Bomb && !o.Nuclear && o.MassKg >= 250f && o.MassKg <= 600f).Select(o => o.Key).ToList();
            if (fitting.Count == 0) return BombMount.None;
            if (!doors) return BombMount.Pylon;
            if (fitting.Contains("bomb_500_rotaryx6")) return BombMount.SixRotary;
            if (fitting.Contains("bomb_500_internalx6")) return BombMount.SixInRows;
            if (fitting.Contains("bomb_500_internalx8")) return BombMount.SixFromEight;
            return BombMount.Bay;
        }

        /// <summary>A combined bay is the same space as the front and rear bay: left out when those have the bomb already.</summary>
        public static bool Combined(string set) =>
            set.IndexOf("combined", StringComparison.OrdinalIgnoreCase) >= 0 || set.IndexOf("whole", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>How hard a flare brakes from this speed, and over what distance.</summary>
        public static float BrakingFrom(float speed) => Math.Max(Chandelier.Braking, speed * speed / (2 * Chandelier.LongestBraking));
        public static float BrakingDistance(float speed) => speed * speed / (2 * BrakingFrom(speed));

        /// <summary>Metres ahead of the opened bomb where each flare comes to rest.</summary>
        public static float Place(int flare, float speed) => BrakingDistance(speed) + flare * Chandelier.Spacing;

        public static float FlightSpeed(int flare, float speed) => flare == 0 ? speed : Math.Max(speed, Chandelier.SlowestFlight);

        public static bool AiMayDrop(float distance, float height, float up, float sinceLast) =>
            distance <= Chandelier.AiReach && Check(height, up) == BombDrop.Ok && sinceLast >= Firefly.AiPause;
    }

    /// <summary>One flare of a Chandelier: level flight to its place, burning from the moment it brakes, then it sinks like any Firefly.</summary>
    public sealed class StripTask : IFlare
    {
        private readonly float cruise, braking;
        private float flown, sink = -1;

        /// <param name="cruise">level speed on the way</param>
        public StripTask(float cruise)
        {
            this.cruise = cruise;
            braking = ChandelierRules.BrakingFrom(cruise);
        }

        public bool Burning { get; private set; }
        public float TimeLeft { get; private set; } = Firefly.BurnTime;
        public bool Over => TimeLeft <= 0;

        /// <param name="dx">place minus flare</param>
        /// <param name="dy">height it should hold minus its height</param>
        /// <param name="height">flare above the ground at its place</param>
        /// <param name="clearance">flare above the highest ground just ahead</param>
        /// <returns>the new velocity</returns>
        public (float x, float y, float z) Step((float x, float y, float z) v, float dx, float dy, float dz, float height, float clearance, float dt)
        {
            flown += dt;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            // The highest speed from which it can still stop at its place.
            float speed = Math.Min(cruise, (float)Math.Sqrt(2 * braking * Math.Max(distance - 1f, 0f)));
            if (!Burning && flown >= Chandelier.Unfold && (speed < cruise || distance < 15f || flown > Firefly.MaxFlight)) Burning = true;
            if (Burning) TimeLeft = Math.Max(0f, TimeLeft - dt);

            float k = speed / Math.Max(distance, 0.01f), wantX = dx * k, wantZ = dz * k;
            float ax = wantX - v.x, az = wantZ - v.z;
            float most = Math.Min(1f, braking * 1.5f * dt / Math.Max((float)Math.Sqrt(ax * ax + az * az), 1e-6f));
            float up;
            if (Burning && distance < 15f)
            {
                if (sink < 0) sink = Math.Max(height, 0f) / Math.Max(TimeLeft, 1f); // reaches the ground as it burns out
                up = -sink;
            }
            else up = OrbitGuidance.Clamp(dy, -20f, clearance < Chandelier.SafeHeight ? 250f : 60f);
            float lift = Chandelier.LiftAcceleration * dt;
            return (v.x + ax * most, v.y + OrbitGuidance.Clamp(up - v.y, -lift, lift), v.z + az * most);
        }
    }
}
