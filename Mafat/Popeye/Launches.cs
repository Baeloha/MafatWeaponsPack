using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>A selected surface target within reach. No line of sight, no contact needed, no map point.</summary>
    internal static class PopeyeLaunches
    {
        private static float nextMessage;
        private static Aircraft? aiCarrier;

        private static void Say(string text)
        {
            if (Time.unscaledTime < nextMessage) return;
            nextMessage = Time.unscaledTime + 1;
            Plugin.Say("Popeye: " + text);
        }

        internal static bool Surface(Unit u) => PopeyeRules.Surface(u is GroundVehicle, u is Ship, u is Building);

        internal static bool Friendly(Aircraft a, Unit u) =>
            a.NetworkHQ != null && u.NetworkHQ != null && a.NetworkHQ == u.NetworkHQ;

        internal static float Distance(Aircraft a, Unit u, GlobalPosition at)
        {
            var here = a.GlobalPosition();
            float dx = at.x - here.x, dy = at.y - here.y, dz = at.z - here.z;
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Live while the team sees it, else where it was last seen. Never spotted (neutral units): where the map shows it.</summary>
        internal static GlobalPosition Place(FactionHQ? hq, Unit u) =>
            hq != null && hq.TryGetKnownPosition(u, out var known) ? known : u.GlobalPosition();

        // The game works the range out from the motor, and ours has none: without this the HUD says OUT OF RANGE much too early.
        [HarmonyPatch(typeof(Missile), nameof(Missile.CalcRange))]
        private static class HudRange
        {
            private static bool Prefix(Missile __instance, float launchAltitude, ref float noEscapeDistance, ref float __result)
            {
                if (!PopeyeLoadout.Is(__instance)) return true;
                __result = noEscapeDistance = Popeye.ReachFrom(launchAltitude);
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire))]
        private static class Trigger
        {
            private static bool Prefix(WeaponManager __instance, Aircraft ___aircraft)
            {
                var s = __instance.currentWeaponStation;
                if (s == null || !PopeyeLoadout.Is(s.WeaponInfo)) return true;
                if (!GameManager.IsLocalAircraft(___aircraft)) return false; // computer pilots launch below
                var list = __instance.GetTargetList();
                if (list == null || list.Count == 0)
                {
                    Say("select a surface target");
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class Pick
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
            {
                if (!PopeyeLoadout.Is(__instance.WeaponInfo)) return true;
                if (!(owner is Aircraft a)) return false;
                if (a.Player == null && a.IsServer) return aiCarrier == a;
                if (!GameManager.IsLocalAircraft(a)) return true;
                bool unit = target != null && !target.disabled;
                GlobalPosition at = unit ? Place(a.NetworkHQ, target!) : default;
                float distance = unit ? Distance(a, target!, at) : 0, reach = Popeye.ReachFrom(a.GlobalPosition().y);
                var reason = PopeyeRules.CheckLaunch(unit, unit && Friendly(a, target!), unit && Surface(target!), distance, reach);
                if (reason == PopeyeLaunch.Ok)
                {
                    aimpoint = at;
                    return true;
                }
                Say(reason == PopeyeLaunch.NoTarget ? "select a surface target" :
                    reason == PopeyeLaunch.Friendly ? "that unit is friendly" :
                    reason == PopeyeLaunch.NotSurface ? "surface targets only" :
                    reason == PopeyeLaunch.TooClose ? $"{target!.unitName} is {UnitConverter.DistanceReading(distance)} away, the minimum is {UnitConverter.DistanceReading(Popeye.MinReach)}" :
                    $"{target!.unitName} is {UnitConverter.DistanceReading(distance)} away, the reach from this height is {UnitConverter.DistanceReading(reach)}");
                return false;
            }
        }

        private sealed class Clock { public float Last = float.NegativeInfinity; }
        private static readonly ConditionalWeakTable<Aircraft, Clock> clocks = new ConditionalWeakTable<Aircraft, Clock>();

        [HarmonyPatch(typeof(Pilot), "SlowCheck_1s")]
        private static class Computer
        {
            private static void Postfix(Pilot __instance)
            {
                if (!(__instance.currentState is AIPilotCombatModes)) return;
                var a = __instance.aircraft;
                if (a == null || !a.IsServer || a.Player != null || a.disabled || a.NetworkHQ == null || a.pilots[0] != __instance) return;
                foreach (var s in a.weaponStations)
                {
                    if (!PopeyeLoadout.Is(s.WeaponInfo) || !s.Ready() || s.SafetyIsOn(a)) continue;
                    var clock = clocks.GetValue(a, _ => new Clock());
                    if (Time.timeSinceLevelLoad - clock.Last < Popeye.AiPause) return;
                    Unit? best = null;
                    GlobalPosition at = default;
                    float nearest = float.PositiveInfinity;
                    foreach (var track in a.NetworkHQ.trackingDatabase.Values)
                    {
                        if (!track.TryGetUnit(out var u) || u == null || u.disabled || !Surface(u) || !HornetSeeker.Enemy(a, u)) continue;
                        if (!track.Observed() && !(u is Building)) continue;
                        var p = track.GetPosition();
                        float d = Distance(a, u, p);
                        if (d < Popeye.MinReach || d >= nearest) continue;
                        nearest = d;
                        best = u;
                        at = p;
                    }
                    if (!PopeyeRules.AiMayLaunch(best != null, nearest, Popeye.ReachFrom(a.GlobalPosition().y), Time.timeSinceLevelLoad - clock.Last)) return;
                    clock.Last = Time.timeSinceLevelLoad;
                    aiCarrier = a;
                    try { s.LaunchMount(a, best, at); }
                    finally { aiCarrier = null; }
                    return;
                }
            }
        }
    }
}
