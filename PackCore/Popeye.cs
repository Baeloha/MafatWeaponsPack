using System;

namespace Mafat.Core
{
    /// <summary>Popeye-HE and Popeye-BB: fixed values, the same for everyone.</summary>
    public static class Popeye
    {
        public const float Price = 1.2f, MassKg = 1125f, Reach = 45000f, MinReach = 7500f;
        // From high up it goes farther, in the same proportion as the game's Tusko-B: twice as far from 10,000 m.
        public const float ReachPerMetre = 4.5f, MostReach = 110000f;
        public const float CruiseSpeed = 400f, DiveSpeed = 520f;
        public const float MinCruiseAgl = 6000f;          // climb at least this high above the ground
        public const float DiveAngleDeg = 65f;            // steep terminal dive
        public const float CruiseAcceleration = 45f, DiveAcceleration = 90f;
        public const float Hang = 0.515f;                 // missile middle below the pylon point
        public const float AiShare = 0.25f, AiPause = 20f;
        public const float MaxFlight = 330f;              // 45 km at cruise is about 2 minutes, 110 km a little over 4.5
        public const float HitRadius = 12f;
        public const float BbBlastShare = 0.5f;           // HE keeps the big blast; BB keeps the Auger's pierce

        /// <summary>User decision: Revoker, Vortex, Ifrit, Brawler, one under each wing. Set names are the game's.</summary>
        public static bool Fits(string aircraft, string set) => aircraft switch
        {
            "Fighter1" => set == "Wing Pylons",
            "SmallFighter1" => set == "Inner wing pylons",
            "Multirole1" => set == "Inner Wing Pylons",
            "CAS1" => set == "Inner Wing Pylons",
            _ => false
        };

        /// <summary>How far it goes from this height above the sea. The HUD, the launch and computer pilots all use this.</summary>
        public static float ReachFrom(float height) =>
            Math.Min(Reach + Math.Max(height, 0f) * ReachPerMetre, MostReach);

        public static float Blast(bool bunker, float heBlast) => bunker ? heBlast * BbBlastShare : heBlast;
    }

    public enum PopeyeLaunch { Ok, NoTarget, Friendly, NotSurface, TooClose, TooFar }

    public static class PopeyeRules
    {
        public static bool Surface(bool vehicle, bool ship, bool building) => vehicle || ship || building;

        /// <summary>A selected surface unit, seen now or not: out of contact it goes to the last known place. Neutral units only when the player selected them.</summary>
        public static PopeyeLaunch CheckLaunch(bool unit, bool friendly, bool surface, float distance, float reach)
        {
            if (!unit) return PopeyeLaunch.NoTarget;
            if (friendly) return PopeyeLaunch.Friendly;
            if (!surface) return PopeyeLaunch.NotSurface;
            if (distance < Popeye.MinReach) return PopeyeLaunch.TooClose;
            return !(distance >= 0 && distance <= reach) ? PopeyeLaunch.TooFar : PopeyeLaunch.Ok;
        }

        public static float CruiseHeight(float launchY, float groundY) =>
            Math.Max(launchY, groundY + Popeye.MinCruiseAgl);

        /// <summary>Close enough for a steep dive from the current height above the target.</summary>
        public static bool DiveNow(float groundDistance, float heightAboveTarget)
        {
            float height = Math.Max(heightAboveTarget, 50f);
            float start = height / (float)Math.Tan(Popeye.DiveAngleDeg * Math.PI / 180.0);
            return groundDistance <= start;
        }

        public static bool Hit(float distance) => distance <= Popeye.HitRadius;

        public static bool AiMayLaunch(bool found, float distance, float reach, float sinceLast) =>
            found && distance >= Popeye.MinReach && distance <= reach && sinceLast >= Popeye.AiPause;
    }

    /// <summary>Last known place of the chosen unit. Contact lost: keep flying there.</summary>
    public sealed class PopeyeTrack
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

    /// <summary>Arcade path: climb or hold a high cruise, then a steep dive. Game coordinates.</summary>
    public static class PopeyePath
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
