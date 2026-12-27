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
            if (prey != null) missile.SetTarget(prey);
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            if (!flying || !assigned) { missile.Detonate(Vector3.up, false, false); return; }
            float dt = Time.fixedDeltaTime;
            if (Time.timeSinceLevelLoad - born > Popeye.MaxFlight) { missile.Detonate(Vector3.up, true, false); return; }

            Look();
            var here = missile.GlobalPosition();
            bool gone = Away(missile, out float fromJet, out bool separating);
            if (!missile.IsTangible() && (diving || Release.Clear(gone, fromJet, separating)))
            {
                missile.SetTangible(true);
                missile.Arm();
                Plugin.Log.LogInfo($"[Popeye {missile.persistentID.Id}] armed {missile.timeSinceSpawn:0.0} s after release, {(gone ? "aircraft gone" : $"{fromJet:0} m from the aircraft")}");
            }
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
            if (PopeyeRules.Hit(distance) || PopeyeRules.AtGround(diving, here.y, ground))
            {
                missile.Detonate(-missile.transform.forward, true, false);
                return;
            }

            var want = diving
                ? PopeyePath.Dive(dx, track.Y - here.y, dz, Popeye.DiveSpeed, dt)
                : PopeyePath.Cruise(dx, cruise - here.y, dz, Popeye.CruiseSpeed);
            float acceleration = diving ? Popeye.DiveAcceleration : Popeye.CruiseAcceleration;
            var v = missile.rb.linearVelocity;
            float above = missile.IsTangible() ? float.MaxValue : here.y - HornetSeeker.Ground(here.x, here.z);
            var next = Release.Step((v.x, v.y, v.z), want, acceleration, missile.timeSinceSpawn, gone || diving, fromJet, above, dt);
            var velocity = new Vector3(next.x, next.y, next.z);
            missile.rb.linearVelocity = velocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (missile.timeSinceSpawn > 0.4f && velocity.sqrMagnitude > 400f)
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(velocity), 90f * dt));
            missile.SetAimpoint(here + velocity * 10f, Vector3.zero);
        }

        /// <summary>How far the launching aircraft is, and whether it still exists.</summary>
        internal static bool Away(Missile missile, out float distance, out bool separating)
        {
            distance = float.MaxValue;
            separating = true;
            var from = missile.owner;
            if (from == null || from.disabled) return true;
            var line = missile.transform.position - from.transform.position;
            distance = line.magnitude;
            separating = from.rb == null || Vector3.Dot(line, missile.rb.linearVelocity - from.rb.linearVelocity) > 0f;
            return false;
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
