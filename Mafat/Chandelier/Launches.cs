using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>From the trigger to the falling bomb: one per press, only between 300 and 3,000 m above the ground.</summary>
    internal static class ChandelierLaunches
    {
        private static float lastTrigger = -1, nextMessage;
        private static Aircraft? aiCarrier;

        private static float Up(Aircraft a) => a.rb != null ? a.rb.linearVelocity.y : 0f;

        // The game calls this in every frame while the trigger is held, and drops one round per selected unit.
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire))]
        private static class Trigger
        {
            private static bool Prefix(WeaponStation ___currentWeaponStation, Aircraft ___aircraft)
            {
                var s = ___currentWeaponStation;
                var a = ___aircraft;
                if (s == null || a == null || !ChandelierLoadout.Is(s.WeaponInfo)) return true;
                if (!GameManager.IsLocalAircraft(a)) return false; // computer pilots drop it below, never by the game's own choice
                bool held = Time.unscaledTime - lastTrigger < 0.2f;
                lastTrigger = Time.unscaledTime;
                if (!held && !a.remoteSim && !s.SafetyIsOn(a) && s.Ready()) s.LaunchMount(a, null, a.GlobalPosition());
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class Check
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target)
            {
                if (!ChandelierLoadout.Is(__instance.WeaponInfo)) return true;
                if (!(owner is Aircraft a)) return false;
                target = null; // not aimed, and never an attack on the selected unit
                if (a.Player == null && a.IsServer) return aiCarrier == a;
                if (!GameManager.IsLocalAircraft(a)) return true; // already checked on that player's own game
                var drop = ChandelierRules.Check(a.radarAlt, Up(a));
                if (drop != BombDrop.Ok)
                {
                    if (Time.unscaledTime < nextMessage) return false;
                    nextMessage = Time.unscaledTime + 1;
                    Plugin.Say("Chandelier: " + (drop == BombDrop.TooHigh ? "go below 3,000 m above the ground"
                        : a.radarAlt < Chandelier.LowestDrop ? "climb above 300 m" : "too low for this dive"));
                    return false;
                }
                if (PlayerSettings.graphics.MaxLights == 0) Plugin.Say("Chandelier: your Max Lights graphics setting is None, so the ground stays dark");
                return true;
            }
        }

        private sealed class Clock { public float Last = float.NegativeInfinity; }
        private static readonly ConditionalWeakTable<Aircraft, Clock> clocks = new ConditionalWeakTable<Aircraft, Clock>();

        // Computer pilots, by day and night: when they pass a known enemy vehicle that no flare of their team covers.
        [HarmonyPatch(typeof(Pilot), "SlowCheck_1s")]
        private static class Computer
        {
            private static void Postfix(Pilot __instance)
            {
                var a = __instance.aircraft;
                if (a == null || !a.IsServer || a.Player != null || a.disabled || a.NetworkHQ == null || a.pilots[0] != __instance) return;
                foreach (var s in a.weaponStations)
                {
                    if (!ChandelierLoadout.Is(s.WeaponInfo) || !s.Ready() || s.SafetyIsOn(a)) continue;
                    var clock = clocks.GetValue(a, _ => new Clock());
                    float since = Time.timeSinceLevelLoad - clock.Last;
                    if (!ChandelierRules.AiMayDrop(0, a.radarAlt, Up(a), since)) return;
                    var here = a.GlobalPosition();
                    foreach (var track in a.NetworkHQ.trackingDatabase.Values)
                    {
                        if (!track.TryGetUnit(out var u) || u == null || u.disabled || !(u is GroundVehicle) || !HornetSeeker.Enemy(a, u)) continue;
                        var p = track.GetPosition();
                        if (!ChandelierRules.AiMayDrop(FireflyLaunches.Distance(here, p), a.radarAlt, Up(a), since) || FireflyLaunches.Covered(a.NetworkHQ, p)) continue;
                        clock.Last = Time.timeSinceLevelLoad;
                        aiCarrier = a;
                        try { s.LaunchMount(a, null, here); }
                        finally { aiCarrier = null; }
                        return;
                    }
                    return;
                }
            }
        }
    }
}
