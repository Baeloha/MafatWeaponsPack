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
        private GlobalPosition[] places = Array.Empty<GlobalPosition>();
        private readonly DragonHang hang = new DragonHang();
        private readonly DragonReleases releases = new DragonReleases();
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
            places = new GlobalPosition[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) places[i] = DragonLaunches.Place(missile.NetworkHQ, targets[i]);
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
                Vector3 nose = missile.transform.forward, up = missile.transform.up;
                var top = hang.Top((nose.x, nose.y, nose.z), (up.x, up.y, up.z));
                var noseDown = Quaternion.LookRotation(Vector3.down, new Vector3(top.x, 0f, top.z));
                missile.rb.angularVelocity = Vector3.zero;
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, noseDown, Dragon.PalletTurn * Time.fixedDeltaTime));
                hanging = Vector3.Angle(nose, Vector3.down) < Dragon.HangAngle;
            }

            if (releases.Next(age, chute && hanging))
            {
                if (releases.Out == 1) missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                Release(releases.Out - 1);
            }

            var here = missile.GlobalPosition();
            float ground = HornetSeeker.Ground(here.x, here.z);
            if (releases.Done(age))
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
            var alive = new bool[targets.Length];
            for (int t = 0; t < targets.Length; t++)
            {
                alive[t] = targets[t] != null && !targets[t].disabled;
                if (alive[t]) places[t] = DragonLaunches.Place(missile.NetworkHQ, targets[t]);
            }
            int pick = DragonRules.Pick(i, alive);
            Unit? prey = pick >= 0 && alive[pick] ? targets[pick] : null;
            var socket = i < DragonModel.Sockets.Length ? DragonModel.Sockets[i] : Vector3.zero;
            var pos = missile.transform.TransformPoint(socket);
            var nose = missile.transform.forward;
            if (nose.sqrMagnitude < 0.1f) nose = Vector3.down;
            DragonLaunches.NextMissile = prey;
            DragonLaunches.NextPlace = pick >= 0 ? places[pick] : missile.GlobalPosition();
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
