using System.Collections.Generic;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.Networking;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// The Firefly in the air, on the host only: flight, opening, sinking and what the flare reveals. Other players get the position
    /// from the game's own missile sync, and "burning" from seekerMode (activeSearch; activeLock = a Chandelier's flare on its way); FireflyVisual draws it on every machine.
    /// </summary>
    internal sealed class FireflySeeker : MissileSeeker
    {
        /// <summary>Host only: every Firefly in the air, flying or burning.</summary>
        public static readonly HashSet<FireflySeeker> All = new HashSet<FireflySeeker>();

        private IFlare task = new FlareTask();
        private bool strip;                 // from a Chandelier: level to its place, at the height of the drop
        private float dropHeight, top;
        private Player? launcher;
        private Unit? target;
        private GlobalPosition point;
        private float nextCheck, nextLook, ground, below, clearance = 1000f, reward;
        private bool assigned, flying;
        private Vector3 velocity; // our own: the AGM-48 motor burns for its looks, and its push must not add up

        public Missile Missile => missile;
        public Aircraft? Carrier { get; private set; }
        public GlobalPosition Point => point;
        public IFlare Task => task;

        public override string GetSeekerType() => "Flare";
        public override float GetMinSpeed() => 0f;

        private void Awake() => missile = GetComponent<Missile>();
        private void OnDestroy() => All.Remove(this);

        public void Assign(Aircraft carrier, Player? player, Unit? unit, GlobalPosition at)
        {
            Carrier = carrier;
            launcher = player;
            target = unit;
            point = at;
            assigned = true;
        }

        public void Assign(FireflyLaunches.StripOrder order)
        {
            Carrier = order.Carrier;
            launcher = order.Player;
            point = order.Place;
            dropHeight = order.Height;
            task = new StripTask(order.Cruise);
            strip = assigned = true;
        }

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            if (!assigned) return;
            missile.rb.useGravity = false;
            velocity = missile.startingVelocity;
            flying = true;
            All.Add(this);
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            if (!flying) { End(); return; }
            float dt = Time.fixedDeltaTime;
            var here = missile.GlobalPosition();
            if (Time.timeSinceLevelLoad >= nextCheck)
            {
                nextCheck = Time.timeSinceLevelLoad + 0.25f;
                if (!task.Burning || (strip && task.TimeLeft > Firefly.BurnTime - 10f)) Check(here); // those still fly on for a moment
            }
            bool wasBurning = task.Burning;
            float height = here.y - (strip ? ground : below);
            float wanted = strip ? Mathf.Max(dropHeight, top + Chandelier.SafeHeight) : ground + Firefly.Height;
            var next = task.Step((velocity.x, velocity.y, velocity.z), point.x - here.x, wanted - here.y, point.z - here.z, height, clearance, dt);
            velocity = new Vector3(next.x, next.y, next.z);
            missile.rb.linearVelocity = velocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (task.Burning)
            {
                if (!wasBurning)
                {
                    if (!strip) point = here; // from now on the place that is lit
                    missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                    Plugin.Log.LogInfo($"[Firefly {missile.persistentID.Id}] opened at {here.x:0},{here.z:0}, {height:0} m above the ground, after {missile.timeSinceSpawn:0} s");
                }
                // Upright, so that the canister hangs below its parachute.
                var level = Vector3.ProjectOnPlane(missile.transform.forward, Vector3.up);
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(level.sqrMagnitude > 0.01f ? level : Vector3.forward), 90f * dt));
                if (Time.timeSinceLevelLoad >= nextLook)
                {
                    nextLook = Time.timeSinceLevelLoad + Firefly.LookInterval;
                    Reveal(here);
                }
                if (task.Over) End();
            }
            else if (missile.timeSinceSpawn > 0.4f && velocity.sqrMagnitude > 400f)
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(velocity), 120f * dt));
            missile.SetAimpoint(here + velocity * 10f, Vector3.zero);
        }

        /// <summary>Where the target is as far as the team knows, and the ground below it and ahead.</summary>
        private void Check(GlobalPosition here)
        {
            if (target != null && !target.disabled && missile.NetworkHQ != null && missile.NetworkHQ.TryGetKnownPosition(target, out var known)) point = known;
            ground = HornetSeeker.Ground(point.x, point.z);
            var v = velocity;
            v.y = 0;
            var ahead = v.sqrMagnitude > 1f ? v.normalized : missile.transform.forward;
            below = HornetSeeker.Ground(here.x, here.z);
            top = strip ? Mathf.Max(below, ground) : below;
            float most = strip ? FireflyLaunches.Distance(here, point) : float.MaxValue; // hills behind its place don't matter
            for (int i = 1; i < 5; i++)
            {
                float d = Mathf.Min(i * 200f, most);
                top = Mathf.Max(top, HornetSeeker.Ground(here.x + ahead.x * d, here.z + ahead.z * d));
            }
            clearance = here.y - top;
        }

        private void Reveal(GlobalPosition here)
        {
            var hq = missile.NetworkHQ;
            if (hq == null) return;
            foreach (var u in UnitRegistry.allUnits)
            {
                if (u == null || u.disabled) continue;
                var p = u.GlobalPosition();
                if (!FlareRules.Reveals(HornetSeeker.Enemy(missile, u), u is GroundVehicle || u is Building || u is Ship, u is Aircraft, p.x - here.x, p.z - here.z, p.y, here.y)) continue;
                if (launcher != null && launcher.HQ == hq)
                {
                    bool contact = hq.trackingDatabase.ContainsKey(u.persistentID);
                    reward += Rules.ReconReward(contact, contact && hq.IsTargetPositionAccurate(u, 500f), u.definition.value, false);
                }
                hq.RpcUpdateTrackingInfo(u.persistentID);
            }
            if (reward <= 1f || launcher == null) return; // the game pays in steps of 1 too
            hq.ReportReconAction(launcher, reward);
            reward = 0;
        }

        /// <summary>Burnt out. No detonation: the game's own would play an impact effect.</summary>
        private void End()
        {
            All.Remove(this);
            missile.Networkdisabled = true;
            Destroy(missile.gameObject, 2f);
        }

        private static bool Ours(Missile m) => FireflyLoadout.Is(m) || ChandelierLoadout.Is(m);

        // Seek moves it; the game's steering, lift and collisions would fight that. The same for the Chandelier's second of falling.
        [HarmonyPatch(typeof(Missile), "MotorThrust")]
        private static class NoMotor { private static bool Prefix(Missile __instance) => !FireflyLoadout.Is(__instance) || !__instance.GetComponent<FireflyVisual>().Strip; }

        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class NoSteering { private static bool Prefix(Missile __instance) => !Ours(__instance); }

        [HarmonyPatch(typeof(Missile), "ApplyAero")]
        private static class NoAero { private static bool Prefix(Missile __instance) => !Ours(__instance); }

        [HarmonyPatch(typeof(Missile), "DetectCollisions")]
        private static class NoCollisions { private static bool Prefix(Missile __instance) => !Ours(__instance); }

        [HarmonyPatch(typeof(Missile), nameof(Missile.TakeDamage))]
        private static class NoDamage { private static bool Prefix(Missile __instance) => !Ours(__instance); }
    }
}
