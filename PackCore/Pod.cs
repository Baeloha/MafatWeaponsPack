using System.Collections.Generic;

namespace Mafat.Core
{
    /// <summary>Where an aircraft carries the Caracal: at the center of the body, or below the left one of a pair of wing pylons.</summary>
    public enum PodSlot { None, Center, WingPair }

    /// <summary>What J looks for with the selected weapon.</summary>
    public enum PodSeeks { Nothing, Air, Surface, AirOrSurface, SurfaceRadar, AnyRadar }

    /// <summary>Caracal targeting pod: fixed values and rules.</summary>
    public static class Pod
    {
        public const float MassKg = 200f, Price = 2f;           // millions
        public const float SpotRange = 20000f;                  // surface units, needs line of sight
        public const float AirSpotRange = 75000f;               // aircraft, helicopters and drones, needs line of sight
        public const float LaserRange = 15000f;                 // like the game's own designators
        public const int LaserTargets = 6;
        public const float CyclePause = 5f;                     // after this J starts again from the closest
        public const float FreshContact = 1f;                   // seen by someone this recently: no need to look again
        public const float AiShare = 0.25f;
        public const float Drag = 0.02f, Rcs = 0.003f;

        /// <summary>User decision: outside at the center of the body, never in a bay; the three fighters have no center pylon and take it on
        /// a wing. There it goes on the pair that leaves the Popeye's and the Derby-LR's pylons free. Set names are the game's.</summary>
        public static PodSlot Slot(string aircraft, string set, int hardpoints) => (aircraft, set, hardpoints) switch
        {
            ("CAS1" or "VTOLTrainer1", "Center Pylon", 1) or ("COIN", "Ventral Hardpoint", 1) => PodSlot.Center,
            ("Fighter1", "Wingtip Pylons", 2) or ("SmallFighter1", "Outer wing pylons", 2) or ("Multirole1", "Outer Wing Pylons", 2) => PodSlot.WingPair,
            _ => PodSlot.None
        };

        /// <summary>How far the pod is moved up from the hardpoint. Measured on the game's models: the Brawler's belly is 0.68 m below it.</summary>
        public static float Lift(string aircraft) => aircraft == "CAS1" ? -0.64f : 0f;

        /// <summary>The game's weapon values, 0 to 1. Air-to-ground missiles have an air value too, so the higher one decides.</summary>
        public static PodSeeks Seeks(bool gun, bool jammer, float antiAir, float antiSurface, float antiRadar)
        {
            if (jammer) return PodSeeks.AnyRadar;
            if (gun) return antiAir > 0 || antiSurface > 0 ? PodSeeks.AirOrSurface : PodSeeks.Nothing;
            if (antiRadar > antiAir && antiRadar > antiSurface) return PodSeeks.SurfaceRadar;
            if (antiAir <= 0 && antiSurface <= 0) return PodSeeks.Nothing;
            return antiAir > antiSurface ? PodSeeks.Air : antiSurface > antiAir ? PodSeeks.Surface : PodSeeks.AirOrSurface;
        }

        /// <param name="aircraft">aircraft, helicopter or drone</param><param name="surface">vehicle, ship or building</param>
        public static bool Matches(PodSeeks seeks, bool aircraft, bool surface, bool radarOn) => seeks switch
        {
            PodSeeks.Air => aircraft,
            PodSeeks.Surface => surface,
            PodSeeks.AirOrSurface => aircraft || surface,
            PodSeeks.SurfaceRadar => surface && radarOn,
            PodSeeks.AnyRadar => (aircraft || surface) && radarOn,
            _ => false
        };

        /// <summary>User decision: only what the team sees right now, and known buildings, which don't move.</summary>
        public static bool Known(bool seenNow, bool building) => seenNow || building;

        /// <summary>Does the host look at this unit now? Buildings stay known, so they are reported once.</summary>
        public static bool Spot(bool building, bool known, float secondsSinceSeen) => !known || (!building && secondsSinceSeen >= FreshContact);

        /// <summary>A computer pilot gives up weapons for the pod only if a real one stays: neither guns alone nor nothing at all.</summary>
        /// <param name="armed">for each hardpoint set: does it hold something other than a gun that can be fired at a target?</param>
        /// <param name="emptied">the pod's own set, and those that can't be loaded together with it</param>
        public static bool AiCanSpare(IReadOnlyList<bool> armed, ICollection<int> emptied)
        {
            for (int i = 0; i < armed.Count; i++)
                if (armed[i] && !emptied.Contains(i)) return true;
            return false;
        }
    }

    /// <summary>One press of J: the closest target, the next presses the next closest ones, and from the start again after a pause.</summary>
    public sealed class PodCycle
    {
        private readonly HashSet<uint> shown = new HashSet<uint>();
        private object? weapon;
        private float last = float.NegativeInfinity;

        /// <param name="targets">id and distance of everything that suits the weapon, in any order</param>
        /// <returns>the target's id, or null if there is none</returns>
        public uint? Next(IReadOnlyList<(uint id, float distance)> targets, object selectedWeapon, float now)
        {
            if (now - last > Pod.CyclePause || !Equals(weapon, selectedWeapon)) shown.Clear();
            weapon = selectedWeapon;
            last = now;
            var pick = Closest(targets);
            if (pick == null && shown.Count > 0)
            {
                shown.Clear(); // been through all of them
                pick = Closest(targets);
            }
            if (pick != null) shown.Add(pick.Value);
            return pick;
        }

        private uint? Closest(IReadOnlyList<(uint id, float distance)> targets)
        {
            uint? best = null;
            float at = float.PositiveInfinity;
            foreach (var (id, distance) in targets)
            {
                if (distance >= at || shown.Contains(id)) continue;
                best = id;
                at = distance;
            }
            return best;
        }
    }

    /// <summary>Which way the pod's roll section and ball turn. Degrees.</summary>
    public static class PodGimbal
    {
        public const float Rate = 90f, MaxPitch = 140f;

        /// <param name="x">right</param><param name="y">up</param><param name="z">forward, all as seen from the pod</param>
        /// <param name="roll">current roll, kept when the target is straight ahead</param>
        /// <returns>roll about the forward axis (Unity: positive turns up towards left), and the ball's turn away from forward</returns>
        public static (float roll, float pitch) Aim(float x, float y, float z, float roll)
        {
            double side = System.Math.Sqrt(x * x + y * y);
            if (side < 1e-4 && System.Math.Abs(z) < 1e-4) return (roll, 0f);
            double pitch = System.Math.Atan2(side, z) * 180 / System.Math.PI;
            if (pitch > 0.5) roll = (float)(System.Math.Atan2(x, -y) * 180 / System.Math.PI);
            return (roll, (float)System.Math.Min(pitch, MaxPitch));
        }
    }
}
