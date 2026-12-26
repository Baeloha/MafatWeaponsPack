using System;
using System.Collections.Generic;
using System.IO;

namespace Mafat.Core
{
    public enum DroneState : byte { Transit = 0, OnStation = 1, Returning = 2 }

    /// <summary>What a launch should do, decided on the launching player's machine.</summary>
    public enum LaunchChoice { Unit, MapPoint, Blocked, Skip }

    public static class Rules
    {
        /// <summary>A suitable selected unit wins, then the map point, otherwise the launch is blocked. In a salvo (one drone per
        /// selected unit) an unsuitable unit is skipped instead of sending an extra drone to the map point.</summary>
        public static LaunchChoice ChooseLaunch(bool suitableUnit, bool hasMapPoint, bool salvo)
        {
            if (suitableUnit) return LaunchChoice.Unit;
            if (salvo) return LaunchChoice.Skip;
            return hasMapPoint ? LaunchChoice.MapPoint : LaunchChoice.Blocked;
        }

        /// <summary>Ground distance only: height does not matter.</summary>
        public static bool InFootprint(float droneX, float droneZ, float x, float z, float radius)
        {
            float dx = x - droneX, dz = z - droneZ;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>Index of the nearest candidate within range, or -1.</summary>
        public static int Nearest(float x, float z, IReadOnlyList<(float x, float z)> candidates, float range)
        {
            int best = -1;
            float bestSq = range * range;
            for (int i = 0; i < candidates.Count; i++)
            {
                float dx = candidates[i].x - x, dz = candidates[i].z - z, sq = dx * dx + dz * dz;
                if (sq > bestSq) continue;
                bestSq = sq;
                best = i;
            }
            return best;
        }

        /// <summary>The game's own recon reward (TargetDetector.DetectTarget): new contact 5 %, stale position 1 %.</summary>
        public static float ReconReward(bool known, bool accurate, float value, bool cheapMissile)
        {
            if (cheapMissile || value <= 0) return 0;
            float share = !known ? 0.05f : accurate ? 0f : 0.01f;
            return share * (float)Math.Sqrt(value);
        }
    }

    /// <summary>
    /// Steering for the circle. Works on ground coordinates. Each step it gives the direction to aim at; how hard the game's
    /// autopilot turns for a given aim angle is unknown, so that is corrected from the turn rate actually measured.
    /// </summary>
    public sealed class OrbitGuidance
    {
        private const float MaxAim = 0.87f; // 50 deg; the game's autopilot turns no further than 0.9 rad at once
        private float trim, lastCourse;
        private bool hasCourse;
        private int side; // +1 anticlockwise seen from above (x east, z north), -1 clockwise
        private float speedTrim;

        public int Side => side;

        public void Reset() { trim = 0; hasCourse = false; side = 0; speedTrim = 0; }

        /// <param name="dx">drone minus centre, east</param><param name="dz">drone minus centre, north</param>
        /// <param name="vx">velocity east</param><param name="vz">velocity north</param>
        /// <param name="learn">false while evading: the drone is not flying our command</param>
        public (float x, float z) Aim(float dx, float dz, float vx, float vz, float radius, float dt, bool learn)
        {
            float v = Math.Max((float)Math.Sqrt(vx * vx + vz * vz), 1f);
            float d = Math.Max((float)Math.Sqrt(dx * dx + dz * dz), 1f);
            float course = (float)Math.Atan2(vz, vx);
            if (side == 0) side = dx * vz - dz * vx >= 0 ? 1 : -1;

            // Desired course: along the circle, bent inwards when outside it and outwards when inside it.
            float bend = (float)Math.Atan(2.0 * (d - radius) / radius);
            float tangent = (float)Math.Atan2(dz, dx) + side * (float)Math.PI / 2;
            float want = tangent + side * bend;
            float error = Wrap(want - course);
            float curve = d < 2.5f * radius ? side * v / Math.Max(d, radius * 0.5f) * (float)Math.Cos(bend) : 0;
            float rate = curve + 0.5f * error;

            if (learn && hasCourse && dt > 0)
            {
                float measured = Wrap(course - lastCourse) / dt;
                // Only learn when the command isn't already at its limit, so the trim can't run away.
                if (Math.Abs(rate + trim) < MaxAim) trim = Clamp(trim + 0.6f * (rate - measured) * dt, -0.7f, 0.7f);
            }
            lastCourse = course;
            hasCourse = learn;

            float aim = course + Clamp(rate + trim, -MaxAim, MaxAim);
            return ((float)Math.Cos(aim), (float)Math.Sin(aim));
        }

        /// <summary>Slows down on the way in so the drone reaches the circle at station speed.</summary>
        public static float WantedSpeed(float distance, float radius, float station, float transit) =>
            Clamp(station + Math.Max(0, distance - 2.5f * radius) * 0.04f, station, Math.Max(station, transit));

        public float Throttle(float speed, float wanted, float dt, bool learn)
        {
            float e = wanted - speed;
            if (learn && Math.Abs(e) < 25) speedTrim = Clamp(speedTrim + 0.004f * e * dt, -0.4f, 0.6f);
            return Clamp(0.4f + speedTrim + 0.03f * e, 0f, 1f);
        }

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        public static float Wrap(float a)
        {
            while (a > Math.PI) a -= 2 * (float)Math.PI;
            while (a < -Math.PI) a += 2 * (float)Math.PI;
            return a;
        }
    }

    public enum MsgKind : byte { Hello = 1, HelloReply = 2, Drone = 3, Dragon = 4 }

    /// <summary>One drone for the team's map.</summary>
    public struct DroneInfo
    {
        public uint Id;
        public DroneState State;
        public float X, Z, Radius, Footprint;
        public bool Hornet;     // an LM-50: the circle is its search area, no footprint
        public float TimeLeft;  // LM-50 and Firefly, seconds
        public bool Strike;     // an armed Q-4D: a line to X, Z instead of a circle
        public bool Flare;      // a Firefly: OnStation = burning, the circle is the lit area
        public bool Enemy;      // someone else's Firefly (every player sees burning ones)
    }

    public static class Wire
    {
        public const byte Version = 10;

        public static byte[] Hello(bool reply) => new[] { (byte)(reply ? MsgKind.HelloReply : MsgKind.Hello), Version };

        public static byte[] Drone(DroneInfo d)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((byte)MsgKind.Drone);
            w.Write(d.Id);
            w.Write((byte)d.State);
            w.Write(d.X); w.Write(d.Z); w.Write(d.Radius); w.Write(d.Footprint);
            w.Write(d.Hornet); w.Write(d.TimeLeft); w.Write(d.Strike); w.Write(d.Flare); w.Write(d.Enemy);
            return ms.ToArray();
        }

        /// <summary>The player's Dragon targets, oldest first, at most 6. The host's own list is not the remote player's.</summary>
        public static byte[] Dragon(uint aircraft, uint[] ids)
        {
            int n = Math.Min(ids.Length, 6);
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((byte)MsgKind.Dragon);
            w.Write(aircraft);
            w.Write((byte)n);
            for (int i = 0; i < n; i++) w.Write(ids[i]);
            return ms.ToArray();
        }

        public static bool TryDragon(byte[]? b, out uint aircraft, out uint[] ids)
        {
            aircraft = 0;
            ids = Array.Empty<uint>();
            if (b == null || b.Length < 6 || b[0] != (byte)MsgKind.Dragon) return false;
            int n = b[5];
            if (n > 6 || b.Length != 6 + 4 * n) return false;
            aircraft = BitConverter.ToUInt32(b, 1);
            ids = new uint[n];
            for (int i = 0; i < n; i++) ids[i] = BitConverter.ToUInt32(b, 6 + 4 * i);
            return aircraft != 0;
        }

        public static bool TryDrone(byte[]? b, out DroneInfo d)
        {
            d = default;
            if (b == null || b.Length != 30 || b[0] != (byte)MsgKind.Drone || b[5] > 2) return false;
            d.Id = BitConverter.ToUInt32(b, 1);
            d.State = (DroneState)b[5];
            d.X = BitConverter.ToSingle(b, 6);
            d.Z = BitConverter.ToSingle(b, 10);
            d.Radius = BitConverter.ToSingle(b, 14);
            d.Footprint = BitConverter.ToSingle(b, 18);
            d.Hornet = b[22] != 0;
            d.TimeLeft = BitConverter.ToSingle(b, 23);
            d.Strike = b[27] != 0;
            d.Flare = b[28] != 0;
            d.Enemy = b[29] != 0;
            return Finite(d.TimeLeft) && Finite(d.X) && Finite(d.Z) && d.Radius > 0 && d.Radius < 50000 && d.Footprint > 0 && d.Footprint < 50000;
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    }
}
