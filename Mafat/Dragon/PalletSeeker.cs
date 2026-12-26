using System;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>Host only: fall, open the parachute, hang nose down, drop the six missiles one after another.</summary>
    internal sealed class DragonPalletSeeker : MissileSeeker
    {
        private Aircraft? carrier;
        private Unit[] targets = Array.Empty<Unit>();
        private int next;
        private float born;
        private bool chute, hanging;

        public override string GetSeekerType() => "Pallet";
        public override float GetMinSpeed() => 0f;

        private void Awake() => missile = GetComponent<Missile>();

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            carrier = missile.owner as Aircraft;
            targets = DragonLaunches.Next(carrier);
            if (targets.Length == 0 && target != null) targets = new[] { target };
            born = Time.timeSinceLevelLoad;
            missile.rb.useGravity = true;
            missile.SetTarget(null);
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            float age = Time.timeSinceLevelLoad - born;
            var v = missile.rb.linearVelocity;
            if (!chute)
            {
                missile.rb.useGravity = true;
                if (age >= Dragon.ChuteAfter)
                {
                    chute = true;
                    missile.NetworkseekerMode = Missile.SeekerMode.activeLock;
                    missile.rb.useGravity = false;
                }
            }
            else
            {
                missile.rb.useGravity = false;
                var sink = new Vector3(v.x * 0.92f, -Dragon.PalletSink, v.z * 0.92f);
                missile.rb.linearVelocity = Vector3.Lerp(v, sink, 0.15f);
                var noseDown = Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(missile.transform.forward, Vector3.up).sqrMagnitude > 0.01f
                    ? Vector3.ProjectOnPlane(-missile.transform.up, Vector3.down).normalized : Vector3.forward);
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, noseDown, 50f * Time.fixedDeltaTime));
                hanging = Vector3.Angle(missile.transform.forward, Vector3.down) < 25f;
            }

            if (chute && hanging && next < Dragon.Missiles && age >= Dragon.FirstRelease + next * Dragon.ReleaseEvery)
            {
                if (next == 0) missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                Release(next);
                next++;
            }

            var here = missile.GlobalPosition();
            float ground = HornetSeeker.Ground(here.x, here.z);
            if (next >= Dragon.Missiles && age >= Dragon.FirstRelease + Dragon.Missiles * Dragon.ReleaseEvery + 1.5f)
            {
                missile.Networkdisabled = true;
                Destroy(missile.gameObject, 2f);
            }
            else if (here.y <= ground + 2f)
            {
                missile.Networkdisabled = true;
                Destroy(missile.gameObject, 1f);
            }
        }

        private void Release(int i)
        {
            var prefab = DragonLoadout.MissilePrefab;
            if (prefab == null) { Plugin.Log.LogError("[Dragon] no missile to drop"); return; }
            var map = DragonRules.Assign(Math.Max(targets.Length, 1));
            Unit? prey = targets.Length == 0 ? null : targets[map[i] % targets.Length];
            var socket = i < DragonModel.Sockets.Length ? DragonModel.Sockets[i] : Vector3.zero;
            var pos = missile.transform.TransformPoint(socket);
            var nose = missile.transform.forward;
            if (nose.sqrMagnitude < 0.1f) nose = Vector3.down;
            DragonLaunches.NextMissile = prey;
            try
            {
                NetworkSceneSingleton<Spawner>.i.SpawnMissile(prefab, pos, Quaternion.LookRotation(nose),
                    missile.rb.linearVelocity + nose * 8f, prey, missile);
            }
            catch (Exception e) { Plugin.Log.LogError($"[Dragon] missile {i + 1}: {e}"); }
            finally { DragonLaunches.NextMissile = null; }
            Plugin.Log.LogInfo($"[Dragon {missile.persistentID.Id}] missile {i + 1} of {Dragon.Missiles} at {prey?.unitName ?? "no target"}");
        }

        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class NoSteering { private static bool Prefix(Missile __instance) => !DragonLoadout.Is(__instance); }

        [HarmonyPatch(typeof(Missile), "ApplyAero")]
        private static class NoAero { private static bool Prefix(Missile __instance) => !DragonLoadout.Is(__instance); }
    }
}
