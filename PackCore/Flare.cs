using System;

namespace Mafat.Core
{
    /// <summary>FIREFLY_PLAN.md. Fixed game settings, the same for everyone.</summary>
    public static class Firefly
    {
        public const float Price = 0.2f, MassKg = 50f, Reach = 10000f;
        public const float Height = 900f, BurnTime = 180f, Radius = 1500f;
        public const float Speed = 220f, SlowSpeed = 70f, Acceleration = 80f, Clearance = 150f, OpenDistance = 60f;
        public const float MaxFlight = 120f;       // opens where it is, rather than fly on for ever
        public const float LookInterval = 2f;      // the game forgets a contact after 4 s
        // Measured against the game's own lights (sun 1.5, full moon 0.12): about half of daylight in the middle, about a full moon at the edge.
        public const float LightRange = 3500f, LightIntensity = 625000f, LowestLight = 800f;
        public const float NightVisionShare = 0.25f; // night vision makes the picture 11 times brighter and would burn out
        public const float AiPause = 60f, AiCarrierShare = 0.25f;
    }

    public enum FlareLaunch { Unit, MapPoint, NoTarget, TooFar }

    public static class FlareRules
    {
        /// <summary>A selected unit is never replaced by the map point: beyond reach, the launch is blocked.</summary>
        public static FlareLaunch Choose(bool unit, float unitDistance, bool point, float pointDistance)
        {
            if (!unit && !point) return FlareLaunch.NoTarget;
            float d = unit ? unitDistance : pointDistance;
            return !(d >= 0 && d <= Firefly.Reach) ? FlareLaunch.TooFar : unit ? FlareLaunch.Unit : FlareLaunch.MapPoint;
        }

        /// <summary>Everything of the enemy in the circle, whatever is in between. Aircraft only below the flare.</summary>
        public static bool Reveals(bool enemy, bool surface, bool aircraft, float dx, float dz, float height, float flareHeight) =>
            enemy && (surface || (aircraft && height < flareHeight)) && dx * dx + dz * dz <= Firefly.Radius * Firefly.Radius;

        /// <summary>Is this place already lit, or about to be, by a flare of the same team?</summary>
        public static bool Covers(float flareX, float flareZ, float x, float z) => Rules.InFootprint(flareX, flareZ, x, z, Firefly.Radius);

        /// <summary>Light on flat ground, on the game's scale. The same falloff as the game's renderer (URP).</summary>
        public static float GroundLight(float lampHeight, float distance)
        {
            float d2 = lampHeight * lampHeight + distance * distance, k = d2 / (Firefly.LightRange * Firefly.LightRange);
            float window = Math.Max(0f, 1f - k * k);
            return Firefly.LightIntensity / d2 * window * window * lampHeight / (float)Math.Sqrt(d2);
        }

        public static bool AiMayLaunch(float distance, int inTheAir, float sinceLast) =>
            distance <= Firefly.Reach && inTheAir == 0 && sinceLast >= Firefly.AiPause;
    }

    public interface IFlare
    {
        bool Burning { get; }
        float TimeLeft { get; }
        bool Over { get; }
        (float x, float y, float z) Step((float x, float y, float z) v, float dx, float dy, float dz, float height, float clearance, float dt);
    }

    /// <summary>One missile: flies to a point above the target, then burns while it sinks. Game coordinates.</summary>
    public sealed class FlareTask : IFlare
    {
        private float flown, sink;

        public bool Burning { get; private set; }
        public float TimeLeft { get; private set; } = Firefly.BurnTime;
        public bool Over => TimeLeft <= 0;

        /// <param name="dx">opening point minus missile</param>
        /// <param name="height">missile above the ground below it</param>
        /// <param name="clearance">missile above the highest ground just ahead</param>
        /// <returns>the new velocity</returns>
        public (float x, float y, float z) Step((float x, float y, float z) v, float dx, float dy, float dz, float height, float clearance, float dt)
        {
            if (!Burning)
            {
                flown += dt;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (distance > Firefly.OpenDistance && flown < Firefly.MaxFlight)
                {
                    // Slower on the last stretch, or it would circle a point it can't turn into.
                    float speed = OrbitGuidance.Clamp(distance * 0.25f, Firefly.SlowSpeed, Firefly.Speed);
                    var want = clearance < Firefly.Clearance ? HornetPath.Cruise(dx, 4f * speed, dz, speed) : HornetPath.Move(dx, dy, dz, speed, dt);
                    return HornetPath.Turn(v, want, Firefly.Acceleration * dt);
                }
                Burning = true;
                sink = Math.Max(height, 0f) / Firefly.BurnTime; // reaches the ground as it burns out
            }
            TimeLeft = Math.Max(0f, TimeLeft - dt);
            return HornetPath.Turn(v, (0f, -sink, 0f), Firefly.Acceleration * dt);
        }
    }
}
