using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.Networking;
using UnityEngine;

namespace Mafat
{
    /// <summary>Selected unit or map point, from the trigger to the missile. The game sends both to the host.</summary>
    internal static class FireflyLaunches
    {
        private sealed class Shot
        {
            public Aircraft Carrier = null!;
            public Player? Player;
            public MountedMissile Tube = null!;
            public Unit? Target;
            public GlobalPosition Point;
            public float Time;
        }

        private static readonly List<Shot> shots = new List<Shot>(); // host: left the trigger, not yet in the air
        private static float nextMessage;

        /// <summary>Host, only while a Chandelier drops its flares: where the flare being spawned goes.</summary>
        internal sealed class StripOrder
        {
            public Aircraft? Carrier;
            public Player? Player;
            public GlobalPosition Place;
            public float Height, Cruise;
        }
        internal static StripOrder? Strip;

        internal static float Distance(GlobalPosition a, GlobalPosition b) =>
            Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        private static void Say(string text)
        {
            if (Time.unscaledTime < nextMessage) return;
            nextMessage = Time.unscaledTime + 1;
            Plugin.Say("Firefly: " + text);
        }

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class Pick
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
            {
                if (!FireflyLoadout.Is(__instance.WeaponInfo)) return true;
                if (!(owner is Aircraft a)) return false;
                if (a.Player == null && a.IsServer) return aiCarrier == a; // never by the game's own choice
                if (!GameManager.IsLocalAircraft(a)) return true;          // already picked on the launching player's game
                var here = a.GlobalPosition();
                bool unit = target != null && !target.disabled;
                GlobalPosition at = default, point = TeamMap.Point.GetValueOrDefault();
                if (unit && (a.NetworkHQ == null || !a.NetworkHQ.TryGetKnownPosition(target!, out at))) at = target!.GlobalPosition();
                switch (FlareRules.Choose(unit, Distance(here, at), TeamMap.Point.HasValue, Distance(here, point)))
                {
                    case FlareLaunch.Unit:
                        aimpoint = at;
                        break;
                    case FlareLaunch.MapPoint:
                        target = null;
                        aimpoint = point;
                        break;
                    case FlareLaunch.TooFar:
                        Say((unit ? target!.unitName : "map point") + " is beyond 10 km");
                        return false;
                    default:
                        Say($"select a unit, or set a point with {Plugin.MapKey.Value} on the map");
                        return false;
                }
                if (PlayerSettings.graphics.MaxLights == 0) Say("your Max Lights graphics setting is None, so the ground stays dark");
                return true;
            }
        }

        [HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.Fire))]
        private static class Remember
        {
            private static void Prefix(MountedMissile __instance, Unit owner, ref Unit? target, GlobalPosition aimpoint, bool ___fired)
            {
                if (___fired || !FireflyLoadout.Is(__instance.info) || !(owner is Aircraft a) || !a.IsServer) return;
                shots.RemoveAll(s => s.Tube == null || s.Time > Time.timeSinceLevelLoad || Time.timeSinceLevelLoad - s.Time > 5);
                shots.Add(new Shot { Carrier = a, Player = a.Player, Tube = __instance, Target = target, Point = aimpoint, Time = Time.timeSinceLevelLoad });
                target = null; // the missile itself never has a target, or the game would treat it as an attack
            }
        }

        [HarmonyPatch(typeof(Missile), "StartMissile")]
        private static class Depart
        {
            private static void Postfix(Missile __instance)
            {
                if (!FireflyLoadout.Is(__instance) || !__instance.IsServer) return;
                if (Strip != null)
                {
                    __instance.GetComponent<FireflySeeker>().Assign(Strip);
                    __instance.NetworkseekerMode = Missile.SeekerMode.activeLock; // tells every machine: a flare without a missile around it
                    return;
                }
                Shot? best = null;
                float distance = float.MaxValue;
                foreach (var s in shots)
                {
                    if (s.Tube == null || s.Carrier != __instance.owner) continue;
                    float d = (s.Tube.transform.position - __instance.transform.position).sqrMagnitude;
                    if (d >= distance) continue;
                    distance = d;
                    best = s;
                }
                if (best == null) { Plugin.Log.LogWarning("[Firefly] Spawned without a place to go; it will be removed"); return; }
                shots.Remove(best);
                __instance.GetComponent<FireflySeeker>().Assign(best.Carrier, best.Player, best.Target, best.Point);
            }
        }

        private sealed class Clock { public float Last = float.NegativeInfinity; }
        private static readonly ConditionalWeakTable<Aircraft, Clock> clocks = new ConditionalWeakTable<Aircraft, Clock>();
        private static Aircraft? aiCarrier;

        private static int InTheAir(Aircraft a)
        {
            int n = 0;
            foreach (var s in shots) if (s.Carrier == a && Time.timeSinceLevelLoad - s.Time < 5) n++;
            foreach (var f in FireflySeeker.All) if (f != null && f.Carrier == a) n++;
            return n;
        }

        internal static bool Covered(FactionHQ hq, GlobalPosition p)
        {
            foreach (var s in shots)
                if (s.Carrier != null && s.Carrier.NetworkHQ == hq && Time.timeSinceLevelLoad - s.Time < 5 && FlareRules.Covers(s.Point.x, s.Point.z, p.x, p.z)) return true;
            foreach (var f in FireflySeeker.All)
                if (f != null && f.Missile.NetworkHQ == hq && FlareRules.Covers(f.Point.x, f.Point.z, p.x, p.z)) return true;
            return false;
        }

        // Computer pilots, by day and night: the nearest known enemy vehicle that no flare of their team covers.
        [HarmonyPatch(typeof(Pilot), "SlowCheck_1s")]
        private static class Computer
        {
            private static void Postfix(Pilot __instance)
            {
                if (!(__instance.currentState is AIHeloCombatState || __instance.currentState is AIPilotCombatModes)) return;
                var a = __instance.aircraft;
                if (a == null || !a.IsServer || a.Player != null || a.disabled || a.NetworkHQ == null || a.pilots[0] != __instance) return;
                foreach (var s in a.weaponStations)
                {
                    if (!FireflyLoadout.Is(s.WeaponInfo) || !s.Ready() || s.SafetyIsOn(a)) continue;
                    var clock = clocks.GetValue(a, _ => new Clock());
                    if (!FlareRules.AiMayLaunch(0, InTheAir(a), Time.timeSinceLevelLoad - clock.Last)) return;
                    float nearest = float.PositiveInfinity;
                    GlobalPosition at = default;
                    foreach (var track in a.NetworkHQ.trackingDatabase.Values)
                    {
                        if (!track.TryGetUnit(out var u) || u == null || u.disabled || !(u is GroundVehicle) || !HornetSeeker.Enemy(a, u)) continue;
                        var p = track.GetPosition();
                        float d = Distance(a.GlobalPosition(), p);
                        if (d >= nearest || Covered(a.NetworkHQ, p)) continue;
                        nearest = d;
                        at = p;
                    }
                    if (!FlareRules.AiMayLaunch(nearest, 0, Firefly.AiPause)) return;
                    clock.Last = Time.timeSinceLevelLoad;
                    aiCarrier = a;
                    try { s.LaunchMount(a, null, at); }
                    finally { aiCarrier = null; }
                    return;
                }
            }
        }
    }
}
