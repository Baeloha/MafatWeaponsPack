using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.Networking;
using UnityEngine;

namespace Mafat
{
    internal static class HornetLaunches
    {
        // MountedMissile forwards the pin to the host, but drops it before SpawnMissile.
        // Keep it with that tube until StartMissile.
        private sealed class Shot
        {
            public Aircraft Carrier = null!;
            public Player? Player;
            public MountedMissile Tube = null!;
            public GlobalPosition Point;
            public float Time;
            public Missile? Round;
        }

        private static readonly List<Shot> shots = new List<Shot>();
        private static float nextMessage;

        private static void Prune() => shots.RemoveAll(s => ReferenceEquals(s.Round, null)
            ? s.Tube == null || s.Time > Time.timeSinceLevelLoad || Time.timeSinceLevelLoad - s.Time > 5
            : s.Round == null || s.Round.disabled);

        private static int Count(Aircraft a)
        {
            Prune();
            int count = 0;
            foreach (var s in shots)
                if (a.Player != null ? s.Player == a.Player : s.Carrier == a && ReferenceEquals(s.Player, null)) count++;
            return count;
        }

        private static float Distance(GlobalPosition a, GlobalPosition b) =>
            Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        /// <summary>Does the team's map show anything near the point that the LM-50 attacks?</summary>
        private static bool AnyTarget(Aircraft a, GlobalPosition at)
        {
            if (a.NetworkHQ == null) return true;
            foreach (var track in a.NetworkHQ.trackingDatabase.Values)
            {
                if (!track.TryGetUnit(out var u) || u == null || u.disabled || !HornetSeeker.Enemy(a, u)) continue;
                if (!HornetSeeker.IsGround(u) && !HornetSeeker.IsHelicopter(u)) continue;
                if (Distance(track.GetPosition(), at) <= (u.HasRadarEmission() ? Hornet.RadarSearchRadius : Hornet.SearchRadius)) return true;
            }
            return false;
        }

        // Never enter the game's selected-unit salvo loop, even with multiple selections.
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire))]
        private static class Trigger
        {
            private static bool Prefix(WeaponManager __instance, Aircraft ___aircraft)
            {
                var s = __instance.currentWeaponStation;
                if (s == null || !HornetLoadout.Is(s.WeaponInfo)) return true;
                if (!___aircraft.remoteSim && s.Ready() && !s.SafetyIsOn(___aircraft))
                    s.LaunchMount(___aircraft, null, default);
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class Pin
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
            {
                if (!HornetLoadout.Is(__instance.WeaponInfo)) return true;
                if (!(owner is Aircraft a)) return false;
                target = null;
                bool local = GameManager.IsLocalAircraft(a);
                if (!local && !a.IsServer) return true; // observer replay
                if (a.Player == null) return a.IsServer && aiCarrier == a && Count(a) < Hornet.MaxPerAiHelicopter;
                if (local) aimpoint = TeamMap.Point.GetValueOrDefault();
                aimpoint.y = 0;
                var reason = HornetRules.CheckLaunch(!local || TeamMap.Point.HasValue, Distance(a.GlobalPosition(), aimpoint), Count(a));
                if (reason == HornetLaunch.Ok)
                {
                    if (local && !AnyTarget(a, aimpoint)) Plugin.Say("LM-50: no enemy vehicle, emplacement or helicopter known within 3 km of the point. It will search there", 6);
                    return true;
                }
                if (local && Time.unscaledTime >= nextMessage)
                {
                    nextMessage = Time.unscaledTime + 1;
                    Plugin.Say(reason == HornetLaunch.NoPoint ? $"LM-50: set a point with {Plugin.MapKey.Value} on the map" :
                        reason == HornetLaunch.TooFar ? "LM-50: point beyond 15 km" : "LM-50: four already airborne");
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.Fire))]
        private static class Remember
        {
            private static void Prefix(MountedMissile __instance, Unit owner, GlobalPosition aimpoint, bool ___fired)
            {
                if (___fired || !HornetLoadout.Is(__instance.info) || !(owner is Aircraft a) ||
                    (!a.IsServer && !GameManager.IsLocalAircraft(a))) return;
                shots.Add(new Shot { Carrier = a, Player = a.Player, Tube = __instance, Point = aimpoint, Time = Time.timeSinceLevelLoad });
            }
        }

        [HarmonyPatch(typeof(Missile), "StartMissile")]
        private static class Depart
        {
            private static void Postfix(Missile __instance, ref float ___hitpoints)
            {
                if (!HornetLoadout.Is(__instance)) return;
                ___hitpoints = 0.001f; // any damage destroys it
                Prune();
                Shot? best = null;
                float distance = float.MaxValue;
                foreach (var shot in shots)
                {
                    if (!ReferenceEquals(shot.Round, null) || shot.Carrier != __instance.owner) continue;
                    float d = (shot.Tube.transform.position - __instance.transform.position).sqrMagnitude;
                    if (d >= distance) continue;
                    distance = d;
                    best = shot;
                }
                if (best != null) best.Round = __instance;
                if (!__instance.IsServer) return;
                if (best == null) Plugin.Log.LogWarning("[LM-50] Spawned without a map point; it will be removed");
                else __instance.GetComponent<HornetSeeker>().Assign(best.Point);
            }
        }

        private sealed class Clock { public float Last = float.NegativeInfinity; }
        private static readonly ConditionalWeakTable<Aircraft, Clock> clocks = new ConditionalWeakTable<Aircraft, Clock>();
        private static Aircraft? aiCarrier;

        // Computer helicopters: the nearest air defence their team has detected.
        [HarmonyPatch(typeof(Pilot), "SlowCheck_1s")]
        private static class Computer
        {
            private static void Postfix(Pilot __instance)
            {
                if (!(__instance.currentState is AIHeloCombatState)) return;
                var a = __instance.aircraft;
                if (a == null || !a.IsServer || a.Player != null || a.disabled || a.NetworkHQ == null || a.pilots[0] != __instance) return;
                foreach (var s in a.weaponStations)
                {
                    if (!HornetLoadout.Is(s.WeaponInfo) || !s.Ready() || s.SafetyIsOn(a)) continue;
                    var clock = clocks.GetValue(a, _ => new Clock());
                    float nearest = float.PositiveInfinity;
                    GlobalPosition pin = default;
                    foreach (var track in a.NetworkHQ.trackingDatabase.Values)
                    {
                        if (!track.TryGetUnit(out var u) || u == null || u.disabled || !(u is GroundVehicle) || !HornetSeeker.Enemy(a, u)) continue;
                        if (!(u.definition.roleIdentity.antiAir > 0.3f || u.definition.typeIdentity.radar > 0)) continue;
                        var p = track.GetPosition();
                        float d = Distance(a.GlobalPosition(), p);
                        if (d >= nearest) continue;
                        nearest = d;
                        pin = p;
                    }
                    bool found = !float.IsInfinity(nearest);
                    if (!HornetRules.AiMayLaunch(found, found, nearest, Count(a), Time.timeSinceLevelLoad - clock.Last)) return;
                    clock.Last = Time.timeSinceLevelLoad;
                    aiCarrier = a;
                    try { s.LaunchMount(a, null, pin); }
                    finally { aiCarrier = null; }
                    return;
                }
            }
        }
    }
}
