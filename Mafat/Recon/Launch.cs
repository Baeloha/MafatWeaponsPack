using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// From trigger to tasked drone. The launching player's game picks the unit or map point; the game itself sends both to the
    /// host (target + aim point of CmdLaunchMissile); the host hands them to the drone when it leaves the bay.
    /// </summary>
    internal static class Launch
    {
        private sealed class Pending
        {
            public MountedUnit Mount = null!;
            public Unit? Target;
            public GlobalPosition Point;
            public Player? Player;
            public StrikeChoice Strike; // armed Q-4D only
            public float Time;
        }

        private static readonly List<Pending> pending = new List<Pending>();
        private static float nextMessage;

        public static bool Suitable(Unit? u) =>
            u != null && !u.disabled && !(u is Aircraft) && !(u is Missile) && !(u is PilotDismounted) && !(u is Scenery);

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class PickTarget
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
            {
                if (Airframe.Info == null || !ReferenceEquals(__instance.WeaponInfo, Airframe.Info) || !(owner is Aircraft carrier)) return true;
                if (carrier.Player == null) return !carrier.IsServer; // computer pilots don't use it
                if (!GameManager.IsLocalAircraft(carrier)) return true; // already picked on the launching player's game
                switch (Rules.ChooseLaunch(Suitable(target), TeamMap.Point != null, __instance.SalvoInProgress))
                {
                    case LaunchChoice.Unit:
                        aimpoint = carrier.NetworkHQ != null && carrier.NetworkHQ.TryGetKnownPosition(target!, out var known) ? known : target!.GlobalPosition();
                        return true;
                    case LaunchChoice.MapPoint:
                        target = null;
                        aimpoint = TeamMap.Point!.Value;
                        return true;
                    case LaunchChoice.Blocked:
                        if (Time.unscaledTime >= nextMessage)
                        {
                            nextMessage = Time.unscaledTime + 2;
                            Plugin.Say($"RQ-4D: select a ground target or set a map point ({Plugin.MapKey.Value} on the map)");
                        }
                        return false;
                    default:
                        return false;
                }
            }
        }

        [HarmonyPatch(typeof(MountedUnit), nameof(MountedUnit.Fire))]
        private static class Remember
        {
            private static void Prefix(MountedUnit __instance, Unit owner, Unit? target, GlobalPosition aimpoint, bool ___fired)
            {
                bool recon = Airframe.Def != null && ReferenceEquals(__instance.definition, Airframe.Def), armed = StrikeWeapon.Is(__instance.info);
                if (___fired || !(recon || armed)) return;
                if (!(owner is Aircraft carrier) || !carrier.IsServer) return;
                pending.RemoveAll(p => p.Mount == null || Time.timeSinceLevelLoad - p.Time > 15 || p.Time > Time.timeSinceLevelLoad);
                // Free armed drones are remembered too, so that they can't take the task of another one leaving next to them.
                var strike = carrier.Player == null ? StrikeChoice.Free : Strike.ReadLaunch(target != null, aimpoint.y);
                pending.Add(new Pending { Mount = __instance, Target = armed || Suitable(target) ? target : null, Point = aimpoint, Player = carrier.Player, Strike = strike, Time = Time.timeSinceLevelLoad });
            }
        }

        [HarmonyPatch(typeof(Spawner), nameof(Spawner.SpawnAircraft))]
        private static class Assign
        {
            private static void Postfix(Aircraft __result, GameObject prefab, GlobalPosition globalPosition)
            {
                if (__result == null || pending.Count == 0) return;
                // Several can leave the bays together: take the launch whose bay this one appeared at.
                Pending? best = null;
                float bestDistance = 50f;
                foreach (var p in pending)
                {
                    if (p.Mount == null || !ReferenceEquals(p.Mount.definition.unitPrefab, prefab)) continue;
                    float d = FastMath.Distance(p.Mount.transform.GlobalPosition(), globalPosition);
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = p;
                }
                if (best == null)
                {
                    if (Airframe.IsRecon(__result)) Plugin.Log.LogWarning("[Launch] RQ-4D spawned without a task");
                    return;
                }
                pending.Remove(best);
                if (Airframe.IsRecon(__result)) ReconBrain.Attach(__result, best.Target, best.Point, best.Player);
                else if (best.Strike == StrikeChoice.MapPoint || (best.Strike == StrikeChoice.Unit && best.Target != null)) StrikeBrain.Attach(__result, best.Target, best.Point, StrikeWeapon.AirOnly(best.Mount.info));
            }
        }
    }
}
