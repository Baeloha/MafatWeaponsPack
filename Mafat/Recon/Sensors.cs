using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Jobs;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>The recon drone's camera and radar use the game's own detection (line of sight, sharing with the team).</summary>
    internal static class Sensors
    {
        private static readonly List<Unit> near = new List<Unit>(128);
        private static readonly AccessTools.FieldRef<float> gridSize = AccessTools.StaticFieldRefAccess<float>(AccessTools.Field(typeof(BattlefieldGrid), "gridSize"));

        /// <summary>Replaces "seen from as far as the unit's size allows" with "everything inside the footprint". The request
        /// then goes through the game's line-of-sight check and team sharing like any other.</summary>
        [HarmonyPatch(typeof(TargetDetector), "VisualCheck")]
        private static class Footprint
        {
            private static bool Prefix(TargetDetector __instance, Unit ___attachedUnit)
            {
                if (!Airframe.IsRecon(___attachedUnit)) return true;
                var hq = ___attachedUnit.NetworkHQ;
                var here = ___attachedUnit.GlobalPosition();
                var requests = DetectorManager.GetLoSRequests();
                // The game's search leaves out the outermost squares to the east and north: ask for one square more.
                BattlefieldGrid.GetUnitsInRangeNonAlloc(here, Plugin.Footprint + gridSize(), near);
                foreach (var u in near)
                {
                    if (u == null || u.disabled || u is Scenery || ReferenceEquals(u.NetworkHQ, hq)) continue;
                    var p = u.GlobalPosition();
                    if (Rules.InFootprint(here.x, here.z, p.x, p.z, Plugin.Footprint)) requests.Add(new DetectionRequest(__instance, u, null, 0f, 0f));
                }
                near.Clear();
                return false;
            }
        }

        /// <summary>The radar starts silent; the game switches every radar on when its aircraft appears.</summary>
        [HarmonyPatch(typeof(TargetDetector), "TargetDetector_OnInitialize")]
        private static class StartSilent
        {
            private static void Postfix(TargetDetector __instance, Unit ___attachedUnit)
            {
                if (__instance is Radar && Airframe.IsRecon(___attachedUnit)) __instance.activated = false;
            }
        }

        /// <summary>The game pays recon rewards to the player flying the detecting aircraft. Nobody flies the drone, so pay its launcher.</summary>
        [HarmonyPatch(typeof(TargetDetector), nameof(TargetDetector.DetectTarget))]
        private static class PayLauncher
        {
            private static void Prefix(Unit target, Unit ___attachedUnit)
            {
                if (!ReconBrain.TryGet(___attachedUnit as Aircraft, out var b)) return;
                var player = b.Launcher;
                if (player == null || player.HQ == null || player.HQ != b.Drone.NetworkHQ) return; // left, or changed sides
                if (target.NetworkHQ == null || target.NetworkHQ == player.HQ) return;
                bool known = player.HQ.trackingDatabase.ContainsKey(target.persistentID);
                b.Reward += Rules.ReconReward(known, known && player.HQ.IsTargetPositionAccurate(target, 500f), target.definition.value,
                    target is Missile && target.definition.value < 25f);
                if (b.Reward <= 1f) return;
                player.HQ.ReportReconAction(player, b.Reward);
                b.Reward = 0;
            }
        }
    }
}
