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
        private DragonFlight? flight;
        private bool credited;
        private float born;
        private Unit? prey;

        public override string GetSeekerType() => "Optical";
        public override float GetMinSpeed() => 80f;

        private void Awake() => missile = GetComponent<Missile>();

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            prey = target != null ? target : DragonLaunches.NextMissile;
            // The game's aimpoint is a place far below the hanging pallet. The target is gone: go where it was.
            var place = prey != null ? DragonLaunches.Place(missile.NetworkHQ, prey) : DragonLaunches.NextPlace;
            track.See(place.x, place.y, place.z);
            missile.rb.useGravity = false;
            var here = missile.GlobalPosition();
            flight = new DragonFlight(here.y, HornetSeeker.Ground(here.x, here.z));
            born = Time.timeSinceLevelLoad;
            missile.Arm();
            if (prey != null) missile.SetTarget(prey);
            missile.NetworkseekerMode = Missile.SeekerMode.activeLock;
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            if (flight == null) { missile.Detonate(Vector3.up, false, false); return; }
            float dt = Time.fixedDeltaTime;
            if (!missile.IsTangible() && missile.timeSinceSpawn > 0.5f) missile.SetTangible(true);
            if (Time.timeSinceLevelLoad - born > Dragon.MaxFlight) { missile.Detonate(Vector3.up, true, false); return; }

            Credit();
            Look();
            var here = missile.GlobalPosition();
            track.Y = Mathf.Max(track.Y, HornetSeeker.Ground(track.X, track.Z));
            var v = missile.rb.linearVelocity;
            var next = (v.x, v.y, v.z);
            bool pulling = flight.Pulling;
            var step = flight.Step(ref next, (track.X - here.x, track.Y - here.y, track.Z - here.z), here.y,
                HornetSeeker.Ground(here.x, here.z), missile.timeSinceSpawn, dt);
            if (step != DragonStep.Fly)
            {
                missile.Detonate(-missile.transform.forward, true, false);
                return;
            }
            if (pulling && !flight.Pulling) missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;

            var velocity = new Vector3(next.x, next.y, next.z);
            missile.rb.linearVelocity = velocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (pulling || (missile.timeSinceSpawn > 0.4f && velocity.sqrMagnitude > 400f))
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(velocity), (pulling ? 80f : 90f) * dt));
            missile.SetAimpoint(here + velocity * 10f, Vector3.zero);
        }

        /// <summary>The game counts hits for the plane only while it exists. If it crashed, the pallet would get them: give them to the plane.</summary>
        private void Credit()
        {
            if (credited || missile.timeSinceSpawn < 0.1f) return;
            credited = true;
            if (missile.owner is Missile pallet && pallet != null && pallet.ownerID.IsValid) missile.NetworkownerID = pallet.ownerID;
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
