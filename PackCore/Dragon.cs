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
        public const float SteepSpeed = 120f, SteepFall = 0.3f; // pull-up: no faster than this while more than 17 degrees nose down
        public const float HangAngle = 25f, PalletTurn = 50f; // degrees from nose down that count as hanging, and degrees per second
        public const float EmptyStay = ReleaseEvery + 1.5f; // seconds the empty pallet hangs on after the last missile
        public const float OrderLife = 15f;            // seconds: longer than the ramp wait and the longest way out

        /// <summary>Where a pallet stands on the mount. 0 is the rearmost, which leaves first.</summary>
        public static float PalletZ(int pallets, int fromRear) => Spacing * (fromRear - (pallets - 1) * 0.5f);

        /// <summary>Every pallet is let go at the same place, behind the ramp: the ones further in have a longer way.</summary>
        public static float RailOf(int fromRear) => RailLength + Spacing * fromRear;

        /// <summary>Seconds from the press until the pallet is let go behind the ramp.</summary>
        public static float LeavesAfter(int fromRear) => DoorWait + RailOf(fromRear) / RailSpeed;

        /// <summary>Seconds the ramp must stay open, from the press until the pallet is clear of it.</summary>
        public static float DoorOpenFor(int fromRear) => LeavesAfter(fromRear) + 1f;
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

        /// <summary>The target of this missile. Already destroyed: the next one in the list that is still there. None left: its own, for the last known place.</summary>
        public static int Pick(int missile, bool[] alive)
        {
            if (alive.Length == 0) return -1;
            int own = Assign(alive.Length)[missile];
            for (int i = 0; i < alive.Length; i++)
                if (alive[(own + i) % alive.Length]) return (own + i) % alive.Length;
            return own;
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

    public enum DragonPress { Drop, Held, Wait }

    /// <summary>
    /// One click, one pallet. Only the frame in which the button goes down counts, however long it is held or the game freezes.
    /// A pallet needs 5 to 8 s to leave the plane: until then more clicks do nothing.
    /// </summary>
    public sealed class DragonTrigger
    {
        private uint plane;
        private float from, until;

        public DragonPress Pull(bool wentDown, uint aircraft, float now) =>
            !wentDown ? DragonPress.Held :
            aircraft == plane && now >= from && now < until ? DragonPress.Wait : DragonPress.Drop; // now < from: another mission

        public void Dropped(uint aircraft, float now, int fromRear)
        {
            plane = aircraft;
            from = now;
            until = now + Dragon.LeavesAfter(fromRear);
        }
    }

    /// <summary>
    /// How the pallet hangs: nose down, with its top towards where the nose pointed when the parachute opened. Worked out once and
    /// then kept: worked out again on every step it turned along with the pallet, which then never came down.
    /// </summary>
    public sealed class DragonHang
    {
        private (float x, float z)? top;

        public (float x, float z) Top((float x, float y, float z) nose, (float x, float y, float z) up)
        {
            if (top == null)
            {
                float x = nose.x, z = nose.z;
                if (x * x + z * z < 0.01f) (x, z) = nose.y < 0 ? (up.x, up.z) : (-up.x, -up.z); // already upright
                float length = (float)Math.Sqrt(x * x + z * z);
                top = length < 1e-4f ? (0f, 1f) : (x / length, z / length);
            }
            return top.Value;
        }
    }

    /// <summary>Lets the missiles go one after another, never two together, however late the pallet hangs right.</summary>
    public sealed class DragonReleases
    {
        private float last;
        public int Out { get; private set; }

        public bool Next(float age, bool hanging)
        {
            if (!hanging || Out >= Dragon.Missiles || age < Dragon.FirstRelease) return false;
            if (Out > 0 && age - last < Dragon.ReleaseEvery) return false;
            last = age;
            Out++;
            return true;
        }

        public bool Done(float age) => Out >= Dragon.Missiles && age - last >= Dragon.EmptyStay;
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

    public enum DragonStep { Fly, Hit, Ground }

    /// <summary>One missile from the pallet to its target: pull-up, climb and cruise, steep dive.</summary>
    public sealed class DragonFlight
    {
        private readonly float cruise;
        public bool Pulling { get; private set; } = true;
        public bool Diving { get; private set; }

        public DragonFlight(float dropY, float groundY) => cruise = Dragon.CruiseHeight(dropY, groundY);

        /// <param name="v">velocity, changed to the next one</param>
        /// <param name="to">the target's place seen from the missile</param>
        /// <param name="ground">height of the ground below the missile, not below the target: that one can be a mountain</param>
        public DragonStep Step(ref (float x, float y, float z) v, (float x, float y, float z) to, float height, float ground, float age, float dt)
        {
            if (Pulling)
            {
                v = DragonPath.PullUp(v, to.x, to.z, dt);
                if (DragonPath.Level(v) && age > 1.2f) Pulling = false;
                return height <= ground + 2f ? DragonStep.Ground : DragonStep.Fly;
            }
            if (!Diving && Dragon.DiveNow((float)Math.Sqrt(to.x * to.x + to.z * to.z), -to.y)) Diving = true;
            if (Dragon.Hit((float)Math.Sqrt(to.x * to.x + to.y * to.y + to.z * to.z))) return DragonStep.Hit;
            if (height <= ground + 2f) return DragonStep.Ground;
            var want = Diving
                ? DragonPath.Dive(to.x, to.y, to.z, Dragon.DiveSpeed, dt)
                : DragonPath.Cruise(to.x, cruise - height, to.z, Dragon.CruiseSpeed);
            v = DragonPath.Turn(v, want, (Diving ? Dragon.DiveAcceleration : Dragon.CruiseAcceleration) * dt);
            return DragonStep.Fly;
        }
    }

    public static class DragonPath
    {
        /// <summary>
        /// From falling to slightly climbing towards the target, in a curve. It holds its speed down while it still points
        /// steeply at the ground: faster, the curve is so wide that a missile with its target behind it lost up to 3 km.
        /// </summary>
        public static (float x, float y, float z) PullUp((float x, float y, float z) v, float dx, float dz, float dt)
        {
            float level = Length(dx, 0f, dz);
            if (level < 1f) { dx = v.x; dz = v.z; level = Length(dx, 0f, dz); }
            if (level < 0.3f) { dx = 0f; dz = 1f; level = 1f; }
            var want = (x: dx / level * Dragon.CruiseSpeed, y: 40f, z: dz / level * Dragon.CruiseSpeed);
            float speed = Length(v.x, v.y, v.z), full = Length(want.x, want.y, want.z);
            if (speed <= 1f) { v = (0f, -20f, 0f); speed = 20f; }
            float most = v.y < -Dragon.SteepFall * speed ? Math.Max(Dragon.SteepSpeed, speed) : full;
            float change = Dragon.PullAcceleration * dt, turn = change / Math.Max(speed, 20f);
            float next = speed + OrbitGuidance.Clamp(Math.Min(most, full) - speed, -change, change);
            if (next < 20f) next = 80f;

            // Both as directions, then turned in the plane they span.
            (float x, float y, float z) a = (v.x / speed, v.y / speed, v.z / speed), b = (want.x / full, want.y / full, want.z / full);
            float dot = OrbitGuidance.Clamp(a.x * b.x + a.y * b.y + a.z * b.z, -1f, 1f);
            float angle = (float)Math.Acos(dot);
            if (angle <= turn) return (b.x * next, b.y * next, b.z * next);
            (float x, float y, float z) side = (b.x - a.x * dot, b.y - a.y * dot, b.z - a.z * dot);
            float size = Length(side.x, side.y, side.z);
            if (size < 1e-4f) { side = (-a.x * a.y, 1f - a.y * a.y, -a.z * a.y); size = Math.Max(Length(side.x, side.y, side.z), 1e-6f); } // exactly behind: up and over
            float along = (float)Math.Cos(turn) * next, across = (float)Math.Sin(turn) * next / size;
            return (a.x * along + side.x * across, a.y * along + side.y * across, a.z * along + side.z * across);
        }

        /// <summary>The pull-up is over: no longer falling, and not pointing at the sky either.</summary>
        public static bool Level((float x, float y, float z) v) => v.y > -5f && v.y < 0.643f * Length(v.x, v.y, v.z);

        private static float Length(float x, float y, float z) => (float)Math.Sqrt(x * x + y * y + z * z);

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
