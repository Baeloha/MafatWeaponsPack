using System;
using System.Collections.Generic;

namespace Mafat.Core
{
    /// <summary>Dragon: a cargo pallet of six cruise missiles. Fixed values, the same for everyone.</summary>
    public static class Dragon
    {
        public const float Price = 6f, PalletKg = 3500f, MissileKg = 450f;
        public const float Blast = 200f, Pierce = 1000f;
        public const float Reach = 175000f, MinReach = 10000f, LowestDrop = 1000f;
        public const float ReachAtLowest = 62000f, ReachAtHigh = 175000f, HighDrop = 10000f;
        public const float ReachPerMetre = (ReachAtHigh - ReachAtLowest) / (HighDrop - LowestDrop);
        public const int Missiles = 6, MaxTargets = 6;
        public const float CruiseSpeed = 340f, DiveSpeed = 480f;
        public const float MinCruiseAgl = 6000f;
        public const float DiveAngleDeg = 65f;
        public const float CruiseAcceleration = 40f, DiveAcceleration = 90f, PullAcceleration = 55f;
        public const float PalletSink = 9f, ChuteAfter = 1.4f, FirstRelease = 3.2f, ReleaseEvery = 1.15f;
        public const float DoorWait = 4f, RailLength = 8f, RailSpeed = 5.5f;
        public const float FloorGap = 0.231f;          // C-75 cargo hardpoint above the bay floor
        public const float McFloorGap = 0.5015f;       // MC-260 1.2.9 Cargo Bay hardpoint above the floor
        public const float PalletFloor = 1.02f;        // pallet origin above its own floor
        public const float Hang = PalletFloor - FloorGap;
        public static float HangOn(string aircraft) => PalletFloor - (aircraft == "Aryx_CargoPlane1" ? McFloorGap : FloorGap);
        public const float Spacing = 5.1f;
        public const float CanopyZ = -2.20f;
        public const float WingFoldDeg = 66f;
        public const float AiShare = 0.25f, AiPause = 25f, AiHeight = 1800f;
        public const float MaxFlight = 720f;
        public const float EngineStart = 0.6f, EngineBurn = 2.5f; // the visible flame and smoke only, seconds after leaving the pallet
        public const float Nozzle = -2f;               // the missile's rear end
        public const float OrderLife = 15f;            // seconds: longer than the ramp wait and the longest way out

        /// <summary>Where a pallet stands on the mount. 0 is the rearmost, which leaves first.</summary>
        public static float PalletZ(int pallets, int fromRear) => Spacing * (fromRear - (pallets - 1) * 0.5f);

        /// <summary>Every pallet is let go at the same place, behind the ramp: the ones further in have a longer way.</summary>
        public static float RailOf(int fromRear) => RailLength + Spacing * fromRear;

        /// <summary>Seconds the ramp must stay open, from the press until the pallet is clear of it.</summary>
        public static float DoorOpenFor(int fromRear) => DoorWait + RailOf(fromRear) / RailSpeed + 1f;
        public const float HitRadius = 14f;
        public const float WingHingeX = 0.086f, WingHingeY = 0.176f, WingHingeZ = 0.165f;

        public static bool Fits(string aircraft, string set) =>
            (aircraft == "CargoJet1" || aircraft == "Aryx_CargoPlane1") &&
            set.IndexOf("Cargo Bay", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>C-75: 3 pallets in its one bay. MC-260: 2 in one bay, or 1 in each of two bays.</summary>
        public static int Pallets(string aircraft, int cargoBays) =>
            aircraft == "CargoJet1" ? 3 : cargoBays >= 2 ? 1 : 2;

        /// <summary>How far a missile goes from this drop height. Lowest drop 1,000 m: 62 km; 10,000 m: 175 km.</summary>
        public static float ReachFrom(float height) =>
            Math.Min(Reach, ReachAtLowest + Math.Max(height - LowestDrop, 0f) * ReachPerMetre);

        public static float CruiseHeight(float dropY, float groundY) =>
            Math.Max(dropY, groundY + MinCruiseAgl);

        public static bool DiveNow(float groundDistance, float heightAboveTarget)
        {
            float height = Math.Max(heightAboveTarget, 50f);
            float start = height / (float)Math.Tan(DiveAngleDeg * Math.PI / 180.0);
            return groundDistance <= start;
        }

        public static bool Hit(float distance) => distance <= HitRadius;
    }

    public enum DragonDrop { Ok, TooLow, NoTarget, Friendly, NotSurface, TooClose, TooFar }

    public static class DragonRules
    {
        public static bool Surface(bool vehicle, bool ship, bool building) => vehicle || ship || building;

        public static DragonDrop Check(bool anyTarget, bool friendly, bool surface, bool tooClose, bool tooFar, float height)
        {
            if (!(height >= Dragon.LowestDrop)) return DragonDrop.TooLow;
            if (!anyTarget) return DragonDrop.NoTarget;
            if (friendly) return DragonDrop.Friendly;
            if (!surface) return DragonDrop.NotSurface;
            if (tooClose) return DragonDrop.TooClose;
            if (tooFar) return DragonDrop.TooFar;
            return DragonDrop.Ok;
        }

        /// <summary>
        /// Up to 6 targets, in the order the player selected them. Each missile takes the next target;
        /// with fewer than 6, later missiles share from the start of that list.
        /// </summary>
        public static int[] Assign(int targets)
        {
            int n = Math.Max(0, Math.Min(targets, Dragon.MaxTargets));
            var map = new int[Dragon.Missiles];
            if (n == 0) return map;
            for (int i = 0; i < Dragon.Missiles; i++) map[i] = i % n;
            return map;
        }

        /// <summary>The game stores the newest selected unit first. Selection order is the reverse of that list.</summary>
        public static void SelectionOrder<T>(IList<T> newestFirst)
        {
            for (int i = 0, j = newestFirst.Count - 1; i < j; i++, j--)
            {
                var t = newestFirst[i];
                newestFirst[i] = newestFirst[j];
                newestFirst[j] = t;
            }
        }

        public static bool AiMayDrop(bool found, float distance, float reach, float height, float sinceLast) =>
            found && height >= Dragon.LowestDrop && distance >= Dragon.MinReach && distance <= reach && sinceLast >= Dragon.AiPause;
    }

    /// <summary>The targets of each drop, oldest drop first. A pallet needs 5 to 8 s to leave: the next one may already be ordered.</summary>
    public sealed class DragonOrders<T>
    {
        private readonly List<(float at, T[] targets)> drops = new List<(float, T[])>();

        public void Add(float now, T[] targets)
        {
            Forget(now);
            drops.Add((now, targets));
        }

        /// <summary>The newest drop, left in the list.</summary>
        public T[] Latest(float now)
        {
            Forget(now);
            return drops.Count == 0 ? Array.Empty<T>() : drops[drops.Count - 1].targets;
        }

        /// <summary>The oldest drop, taken out: pallets leave in the order they were ordered.</summary>
        public T[] Next(float now)
        {
            Forget(now);
            if (drops.Count == 0) return Array.Empty<T>();
            var first = drops[0].targets;
            drops.RemoveAt(0);
            return first;
        }

        // Too old: that pallet never came out. From the future: another mission.
        private void Forget(float now) => drops.RemoveAll(d => now - d.at > Dragon.OrderLife || d.at > now);
    }

    /// <summary>Last known place of one chosen unit. Contact lost: keep flying there.</summary>
    public sealed class DragonTrack
    {
        public float X, Y, Z;
        public bool Lost { get; private set; }

        public void See(float x, float y, float z)
        {
            X = x; Y = y; Z = z;
            Lost = false;
        }

        public void Miss() => Lost = true;
    }

    public static class DragonPath
    {
        public static (float x, float y, float z) Cruise(float dx, float dy, float dz, float speed)
        {
            float up = OrbitGuidance.Clamp(dy * 0.35f, -25f, speed * 0.55f);
            float horiz = (float)Math.Sqrt(dx * dx + dz * dz);
            float level = (float)Math.Sqrt(Math.Max(speed * speed - up * up, 1f)) / Math.Max(horiz, 0.01f);
            return (dx * level, up, dz * level);
        }

        public static (float x, float y, float z) Dive(float dx, float dy, float dz, float speed, float dt) =>
            HornetPath.Move(dx, dy, dz, speed, dt);

        public static (float x, float y, float z) Turn((float x, float y, float z) v, (float x, float y, float z) want, float most) =>
            HornetPath.Turn(v, want, most);
    }
}
