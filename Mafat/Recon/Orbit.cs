using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>What the game's autopilot is told each physics step.</summary>
    internal struct FlightCommand
    {
        public GlobalPosition Destination;
        public float Height, Throttle, Effort;
        public bool FollowTerrain;
    }

    /// <summary>Flies a drone to a place and circles above it. Shared by the RQ-4D and the armed Q-4D.</summary>
    internal sealed class Orbit
    {
        private readonly OrbitGuidance guidance = new OrbitGuidance();

        public static float Distance(Aircraft drone, GlobalPosition centre)
        {
            var p = drone.GlobalPosition();
            float dx = p.x - centre.x, dz = p.z - centre.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public FlightCommand Fly(Aircraft drone, GlobalPosition centre, float radius, float above, float speed, bool evading)
        {
            var here = drone.GlobalPosition();
            var v = drone.rb.linearVelocity;
            float distance = Distance(drone, centre), dt = Time.fixedDeltaTime;
            float wanted = OrbitGuidance.WantedSpeed(distance, radius, speed, 300f);
            var c = new FlightCommand { Height = above };
            if (distance > radius * 4)
            {
                guidance.Reset();
                c.Destination = new GlobalPosition(centre.x, here.y, centre.z);
                c.Effort = 0.25f;
                c.FollowTerrain = true;
                c.Throttle = guidance.Throttle(drone.speed, wanted, dt, false);
                return c;
            }
            var aim = guidance.Aim(here.x - centre.x, here.z - centre.z, v.x, v.z, radius, dt, !evading);
            float ground = here.y - drone.radarAlt;
            float height = Mathf.Max(centre.y + above, ground + 500f);
            float climb = Mathf.Clamp((height - here.y) * 0.5f - v.y, -200f, 200f);
            c.Destination = here + new Vector3(aim.x * 1000f, climb, aim.z * 1000f);
            c.Effort = 1.01f; // above 1 the autopilot uses its full turn at any speed
            c.FollowTerrain = false;
            c.Throttle = guidance.Throttle(drone.speed, wanted, dt, !evading);
            return c;
        }
    }
}
