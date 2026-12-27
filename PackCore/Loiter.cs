using System;
using System.Collections.Generic;

namespace Mafat.Core
{
    /// <summary>LM50_DESIGN.md. Fixed game settings, the same for everyone.</summary>
    public static class Hornet
    {
        public const float Price = 0.3f, MassKg = 50f;
        public const float Reach = 15000f, Endurance = 300f, SearchRadius = 3000f, RadarSearchRadius = 6000f;
        public const float TransitSpeed = 120f, LoiterSpeed = 70f, Height = 500f, RingRadius = 800f;
        public const int MaxPerPlayer = 4, MaxPerAiHelicopter = 2;
        public const float AiPause = 60f; // a computer pilot waits this long before the next one
        public const float DiveSpeed = 180f, ArrivalRadius = 150f, OverheadRadius = 250f, SkipTime = 60f, CruiseAcceleration = 25f, DiveAcceleration = 90f;

        /// <summary>User decision: fixed AA gun, MANPADS, anti-tank and machine-gun positions count, although the game calls them
        /// buildings. Bunkers, towers and all other buildings don't.</summary>
        public static bool IsEmplacement(string? key) => key != null && key.StartsWith("Emplacement", StringComparison.Ordinal);

        public static bool Fits(string aircraft, string set, bool compatibleStore) => aircraft switch
        {
            "AttackHelo1" => set is "Stub Pylons" or "Left Stub Tip Pylon" or "Right Stub Tip Pylon",
            "UtilityHelo1" => set is "Left Fuselage Pylon" or "Right Fuselage Pylon",
            "QuadVTOL1" => set is "Left Sponson Pylon" or "Right Sponson Pylon",
            "AH31_Kukri" => compatibleStore && set is ("Inner Pylons" or "Outer Pylons"),
            "Aryx_LightHelicopter1" => compatibleStore && set is ("Inner Left Pylon" or "Inner Right Pylon" or "Outer Left Pylon" or "Outer Right Pylon"),
            "CAS1" => set is "Inner Fuselage Pylons" or "Outer Fuselage Pylons" or "Inner Wing Pylons" or "Middle Wing Pylons"
                or "Outer Left Wing Pylon" or "Outer Right Wing Pylon",
            "COIN" => set is "Fuselage Pylons" or "Inner Wing Pylons" or "Outer Left Wing Pylon" or "Outer Right Wing Pylon",
            _ => false
        };
    }

    public enum HornetLaunch { Ok, NoPoint, TooFar, TooMany }

    /// <summary>What the game knows about one possible target, as seen by one munition.</summary>
    public record struct Contact
    {
        public float X, Z;
        public bool Enemy, Alive;
        public bool Vehicle, Helicopter; // Vehicle: also a gun or missile emplacement. Everything else is never attacked
        public bool TeamKnows;           // on the team's picture now
        public bool Visible;             // the munition's own camera has line of sight
        public bool Emitting;            // a radar that is switched on
        public bool Remembered;          // marked on the team's map, but nobody sees it now: X, Z are where it was last seen
        public bool Skipped;             // the munition was above it a moment ago and could not see it
    }

    public static class HornetRules
    {
        /// <summary>Only the map point counts; a selected unit has no effect.</summary>
        public static HornetLaunch CheckLaunch(bool hasPoint, float distance, int inTheAir) =>
            !hasPoint ? HornetLaunch.NoPoint : !(distance >= 0 && distance <= Hornet.Reach) ? HornetLaunch.TooFar : inTheAir >= Hornet.MaxPerPlayer ? HornetLaunch.TooMany : HornetLaunch.Ok;

        /// <summary>Inside the search area around the point, and noticed by its camera, by the team (now or earlier) or by a radar's own signal.</summary>
        public static bool IsTarget(in Contact c, float pointX, float pointZ)
        {
            if (!c.Enemy || !c.Alive || !(c.Vehicle || c.Helicopter)) return false;
            if (c.Skipped && !c.Visible) return false;
            float dx = c.X - pointX, dz = c.Z - pointZ, sq = dx * dx + dz * dz;
            if (sq <= Hornet.SearchRadius * Hornet.SearchRadius && (c.Visible || c.TeamKnows || (c.Remembered && c.Vehicle))) return true;
            return c.Emitting && sq <= Hornet.RadarSearchRadius * Hornet.RadarSearchRadius;
        }

        /// <summary>Nearest to the munition, whatever its type. -1 = nothing.</summary>
        public static int Choose(IReadOnlyList<Contact> contacts, float x, float z, float pointX, float pointZ)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (!IsTarget(contacts[i], pointX, pointZ)) continue;
                float dx = contacts[i].X - x, dz = contacts[i].Z - z, sq = dx * dx + dz * dz;
                if (sq >= bestSq) continue;
                bestSq = sq;
                best = i;
            }
            return best;
        }

        /// <summary>Right above a place without seeing the target there: look elsewhere for <see cref="Hornet.SkipTime"/> seconds,
        /// or one hidden vehicle would keep it from all the others.</summary>
        public static bool GiveUp(bool visible, float dx, float dz) =>
            !visible && dx * dx + dz * dz <= Hornet.OverheadRadius * Hornet.OverheadRadius;

        /// <summary>Computer helicopters: detected air defence within reach, one at a time, with a pause.</summary>
        public static bool AiMayLaunch(bool airDefence, bool detected, float distance, int inTheAir, float sinceLast) =>
            airDefence && detected && distance <= Hornet.Reach && inTheAir < Hornet.MaxPerAiHelicopter && sinceLast >= Hornet.AiPause;
    }

    public enum HornetPhase : byte { Transit = 0, Loiter = 1, Approach = 2, Dive = 3, FinalDive = 4 }

    /// <summary>What one munition is doing. Once a dive has started it never goes back.</summary>
    public sealed class HornetTask
    {
        public HornetPhase Phase { get; private set; }
        public float TimeLeft { get; private set; } = Hornet.Endurance;
        public bool Diving => Phase >= HornetPhase.Dive;
        /// <summary>The game warns a pilot when a missile's target is set, so it is set only from here on.</summary>
        public bool TargetIsSet => Phase == HornetPhase.Dive;

        /// <param name="onRing">has reached the circle around the point</param>
        /// <param name="target">a target was chosen</param><param name="visible">the munition itself sees it</param>
        public void Step(float dt, bool onRing, bool target, bool visible)
        {
            if (Diving) return;
            if (Phase == HornetPhase.Transit)
            {
                if (!onRing) return;
                Phase = HornetPhase.Loiter;
            }
            TimeLeft -= dt;
            if (TimeLeft <= 0) { TimeLeft = 0; Phase = HornetPhase.FinalDive; return; }
            if (target && visible) { Phase = HornetPhase.Dive; return; }
            Phase = target ? HornetPhase.Approach : HornetPhase.Loiter;
        }
    }

    /// <summary>Arcade movement in game coordinates. The host moves the Unity rigidbody;
    /// no rocket motor or aerodynamic simulation drives this path.</summary>
    public sealed class HornetPath
    {
        private readonly double angle;
        public HornetPath(uint number) => angle = number * 2.399963229728653;
        public (float x, float z) Entry => (Hornet.RingRadius * (float)Math.Cos(angle), Hornet.RingRadius * (float)Math.Sin(angle));

        /// <summary>x, z relative to the map point. On the circle it aims a little ahead, slightly outside, which holds the radius.</summary>
        public (float x, float y, float z) Patrol(float x, float y, float z, float height, bool circling)
        {
            if (!circling) return Cruise(Entry.x - x, height - y, Entry.z - z, Hornet.TransitSpeed);
            const double ahead = 0.2;
            double a = Math.Atan2(z, x) + ahead, r = Hornet.RingRadius / Math.Cos(ahead);
            return Cruise((float)(r * Math.Cos(a)) - x, height - y, (float)(r * Math.Sin(a)) - z, Hornet.LoiterSpeed);
        }

        /// <summary>Level flight towards a place, climbing or sinking gently to the wanted height.</summary>
        public static (float x, float y, float z) Cruise(float dx, float dy, float dz, float speed)
        {
            float up = OrbitGuidance.Clamp(dy * 0.25f, -20f, speed * 0.5f);
            float level = (float)Math.Sqrt(speed * speed - up * up) / Math.Max((float)Math.Sqrt(dx * dx + dz * dz), 0.01f);
            return (dx * level, up, dz * level);
        }

        /// <summary>Changes a velocity by at most this much, so it turns in a curve.</summary>
        public static (float x, float y, float z) Turn((float x, float y, float z) v, (float x, float y, float z) want, float most)
        {
            float dx = want.x - v.x, dy = want.y - v.y, dz = want.z - v.z;
            float k = Math.Min(1f, most / Math.Max((float)Math.Sqrt(dx * dx + dy * dy + dz * dz), 1e-6f));
            return (v.x + dx * k, v.y + dy * k, v.z + dz * k);
        }

        public static (float x, float y, float z) Move(float dx, float dy, float dz, float speed, float dt)
        {
            float length = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            float scale = speed / Math.Max(length, speed * dt);
            return (dx * scale, dy * scale, dz * scale);
        }
    }

    /// <summary>Flares, by the same rule as the game's heat-seeking missiles (IRSeeker): each flare dazzles a little, and more
    /// when it is well to the side of the helicopter; enough of it and the munition follows the flare.</summary>
    public sealed class FlareRule
    {
        private float dazzle;
        /// <param name="aside">0 = flare in line with the helicopter, 1 = straight to the side</param>
        /// <param name="heat">how clearly the helicopter stands out at this range</param>
        /// <returns>true = lock lost</returns>
        public bool Flare(float aside, float heat, float rejection)
        {
            dazzle += (1f + OrbitGuidance.Clamp(aside, 0f, 1f)) / rejection;
            return dazzle > heat;
        }
        public void Recover(float dt) => dazzle = Math.Max(0f, dazzle - 0.5f * dt);
    }
}
