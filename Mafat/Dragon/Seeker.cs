using System;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>Host only: pull up from the drop, climb, then a steep dive on the target or its last known place.</summary>
    internal sealed class DragonSeeker : MissileSeeker
    {
        private readonly DragonTrack track = new DragonTrack();
        private bool flying, diving, assigned, pulling = true;
        private float cruise, born;
        private Unit? prey;

        public override string GetSeekerType() => "Optical";
        public override float GetMinSpeed() => 80f;

        private void Awake() => missile = GetComponent<Missile>();

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            prey = target ?? DragonLaunches.NextMissile;
            var place = prey != null ? DragonLaunches.Place(missile.NetworkHQ, prey) : aimpoint;
            track.See(place.x, place.y, place.z);
            missile.rb.useGravity = false;
            var here = missile.GlobalPosition();
            cruise = Dragon.CruiseHeight(here.y, HornetSeeker.Ground(here.x, here.z));
            flying = assigned = true;
            born = Time.timeSinceLevelLoad;
            missile.Arm();
            if (prey != null) missile.SetTarget(prey);
            missile.NetworkseekerMode = Missile.SeekerMode.activeLock;
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            if (!flying || !assigned) { missile.Detonate(Vector3.up, false, false); return; }
            float dt = Time.fixedDeltaTime;
            if (!missile.IsTangible() && missile.timeSinceSpawn > 0.5f) missile.SetTangible(true);
            if (Time.timeSinceLevelLoad - born > Dragon.MaxFlight) { missile.Detonate(Vector3.up, true, false); return; }

            Look();
            var here = missile.GlobalPosition();
            float ground = HornetSeeker.Ground(track.X, track.Z);
            if (track.Y < ground) track.Y = ground;
            float dx = track.X - here.x, dz = track.Z - here.z;
            float groundDistance = Mathf.Sqrt(dx * dx + dz * dz);
            float height = here.y - track.Y;
            var v = missile.rb.linearVelocity;

            if (pulling)
            {
                var level = new Vector3(dx, 0f, dz);
                if (level.sqrMagnitude < 1f) level = Vector3.ProjectOnPlane(missile.transform.forward, Vector3.up);
                if (level.sqrMagnitude < 0.1f) level = Vector3.forward;
                var wantPull = (level.normalized * Dragon.CruiseSpeed + Vector3.up * 40f);
                var nextPull = Vector3.RotateTowards(v.sqrMagnitude > 1f ? v : Vector3.down * 20f, wantPull, Dragon.PullAcceleration * dt / Math.Max(v.magnitude, 20f), Dragon.PullAcceleration * dt);
                if (nextPull.sqrMagnitude < 400f) nextPull = nextPull.normalized * 80f;
                missile.rb.linearVelocity = nextPull;
                missile.rb.angularVelocity = Vector3.zero;
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(nextPull), 80f * dt));
                if (nextPull.y > -5f && Vector3.Angle(nextPull, Vector3.up) > 50f && missile.timeSinceSpawn > 1.2f)
                {
                    pulling = false;
                    missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                }
                if (here.y <= HornetSeeker.Ground(here.x, here.z) + 2f) { missile.Detonate(-missile.transform.forward, true, false); return; }
                missile.SetAimpoint(here + nextPull * 10f, Vector3.zero);
                return;
            }

            if (!diving && Dragon.DiveNow(groundDistance, height))
                diving = true;

            float distance = Mathf.Sqrt(dx * dx + (track.Y - here.y) * (track.Y - here.y) + dz * dz);
            if (Dragon.Hit(distance) || here.y <= ground + 2f)
            {
                missile.Detonate(-missile.transform.forward, true, false);
                return;
            }

            var want = diving
                ? DragonPath.Dive(dx, track.Y - here.y, dz, Dragon.DiveSpeed, dt)
                : DragonPath.Cruise(dx, cruise - here.y, dz, Dragon.CruiseSpeed);
            float change = (diving ? Dragon.DiveAcceleration : Dragon.CruiseAcceleration) * dt;
            var next = DragonPath.Turn((v.x, v.y, v.z), want, change);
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
            else if (prey is Building || prey.NetworkHQ == null)
            {
                var p = prey.GlobalPosition();
                track.See(p.x, p.y, p.z);
            }
            else track.Miss();
        }

        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class NoSteering { private static bool Prefix(Missile __instance) => !DragonLoadout.IsMissile(__instance); }

        [HarmonyPatch(typeof(Missile), "ApplyAero")]
        private static class NoAero { private static bool Prefix(Missile __instance) => !DragonLoadout.IsMissile(__instance); }
    }
}
