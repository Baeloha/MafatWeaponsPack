using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>Host only: climb or hold high, then a steep dive on the target or its last known place.</summary>
    internal sealed class PopeyeSeeker : MissileSeeker
    {
        private readonly PopeyeTrack track = new PopeyeTrack();
        private bool flying, diving, assigned;
        private float cruise, born;
        private Unit? prey;

        public override string GetSeekerType() => "Optical";
        public override float GetMinSpeed() => 80f;

        private void Awake() => missile = GetComponent<Missile>();

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            prey = target;
            // The game's aimpoint here is only a place far ahead of the jet: it drops the one from the launch.
            var place = target != null ? PopeyeLaunches.Place(missile.NetworkHQ, target) : aimpoint;
            track.See(place.x, place.y, place.z);
            missile.rb.useGravity = false;
            var here = missile.GlobalPosition();
            cruise = PopeyeRules.CruiseHeight(here.y, HornetSeeker.Ground(here.x, here.z));
            flying = assigned = true;
            born = Time.timeSinceLevelLoad;
            missile.Arm();
            if (prey != null) missile.SetTarget(prey);
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            if (!flying || !assigned) { missile.Detonate(Vector3.up, false, false); return; }
            float dt = Time.fixedDeltaTime;
            if (!missile.IsTangible() && missile.timeSinceSpawn > 0.5f) missile.SetTangible(true);
            if (Time.timeSinceLevelLoad - born > Popeye.MaxFlight) { missile.Detonate(Vector3.up, true, false); return; }

            Look();
            var here = missile.GlobalPosition();
            float ground = HornetSeeker.Ground(track.X, track.Z);
            if (track.Y < ground) track.Y = ground;
            float dx = track.X - here.x, dz = track.Z - here.z;
            float groundDistance = Mathf.Sqrt(dx * dx + dz * dz);
            float height = here.y - track.Y;
            if (!diving && PopeyeRules.DiveNow(groundDistance, height))
            {
                diving = true;
                missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
            }

            float distance = Mathf.Sqrt(dx * dx + (track.Y - here.y) * (track.Y - here.y) + dz * dz);
            if (PopeyeRules.Hit(distance) || here.y <= ground + 2f)
            {
                missile.Detonate(-missile.transform.forward, true, false);
                return;
            }

            var want = diving
                ? PopeyePath.Dive(dx, track.Y - here.y, dz, Popeye.DiveSpeed, dt)
                : PopeyePath.Cruise(dx, cruise - here.y, dz, Popeye.CruiseSpeed);
            float change = (diving ? Popeye.DiveAcceleration : Popeye.CruiseAcceleration) * dt;
            var v = missile.rb.linearVelocity;
            var next = PopeyePath.Turn((v.x, v.y, v.z), want, change);
            var velocity = new Vector3(next.x, next.y, next.z);
            missile.rb.linearVelocity = velocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (missile.timeSinceSpawn > 0.4f && velocity.sqrMagnitude > 400f)
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(velocity), 90f * dt));
            missile.SetAimpoint(here + velocity * 10f, Vector3.zero);
        }

        private void Look()
        {
            if (prey == null || prey.disabled)
            {
                track.Miss();
                prey = null;
                missile.SetTarget(null);
                return;
            }
            var hq = missile.NetworkHQ;
            if (hq != null && hq.TryGetKnownPosition(prey, out var known)) track.See(known.x, known.y, known.z);
            else if (prey is Building || prey.NetworkHQ == null) // never spotted, but the map shows these where they are
            {
                var p = prey.GlobalPosition();
                track.See(p.x, p.y, p.z);
            }
            else track.Miss();
        }

        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class NoSteering { private static bool Prefix(Missile __instance) => !PopeyeLoadout.Is(__instance); }

        [HarmonyPatch(typeof(Missile), "ApplyAero")]
        private static class NoAero { private static bool Prefix(Missile __instance) => !PopeyeLoadout.Is(__instance); }
    }
}
