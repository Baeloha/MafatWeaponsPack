using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mafat.Core;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace Mafat
{
    /// <summary>One pallet per press, above 1,000 m, at up to 6 selected surface targets.</summary>
    internal static class DragonLaunches
    {
        private static float nextMessage;
        private static readonly DragonTrigger trigger = new DragonTrigger();
        private static Aircraft? aiCarrier;
        private static readonly Dictionary<uint, DragonOrders<Unit>> orders = new Dictionary<uint, DragonOrders<Unit>>();
        internal static Unit? NextMissile;
        internal static GlobalPosition NextPlace;

        private static void Say(string text)
        {
            if (Time.unscaledTime < nextMessage) return;
            nextMessage = Time.unscaledTime + 1;
            Plugin.Say("Dragon: " + text);
        }

        internal static bool Surface(Unit u) => DragonRules.Surface(u is GroundVehicle, u is Ship, u is Building);

        internal static bool Friendly(Aircraft a, Unit u) =>
            a.NetworkHQ != null && u.NetworkHQ != null && a.NetworkHQ == u.NetworkHQ;

        internal static float Distance(Aircraft a, GlobalPosition at)
        {
            var here = a.GlobalPosition();
            float dx = at.x - here.x, dy = at.y - here.y, dz = at.z - here.z;
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        internal static GlobalPosition Place(FactionHQ? hq, Unit u) =>
            hq != null && hq.TryGetKnownPosition(u, out var known) ? known : u.GlobalPosition();

        /// <summary>Host: the targets of the pallet that just left. The ones of a later press stay for the next pallet.</summary>
        internal static Unit[] Next(Aircraft? a) =>
            a != null && orders.TryGetValue(a.persistentID.Id, out var drops) ? drops.Next(Time.timeSinceLevelLoad) : System.Array.Empty<Unit>();

        private static Unit[] Latest(Aircraft a) =>
            orders.TryGetValue(a.persistentID.Id, out var drops) ? drops.Latest(Time.timeSinceLevelLoad) : System.Array.Empty<Unit>();

        internal static void Remember(Aircraft a, IList<Unit> targets)
        {
            var keep = new List<Unit>();
            foreach (var u in targets)
            {
                if (u == null || u.disabled || keep.Count >= Dragon.MaxTargets) continue;
                if (!Surface(u) || Friendly(a, u)) continue;
                keep.Add(u);
            }
            if (!orders.TryGetValue(a.persistentID.Id, out var drops)) orders[a.persistentID.Id] = drops = new DragonOrders<Unit>();
            drops.Add(Time.timeSinceLevelLoad, keep.ToArray());
        }

        internal static void Receive(INetworkPlayer from, byte[] data)
        {
            if (!Wire.TryDragon(data, out var id, out var ids)) return;
            if (!from.TryGetPlayer<Player>(out var p) || p == null) return;
            Aircraft? found = null;
            foreach (var a in UnitRegistry.allUnits.OfType<Aircraft>())
                if (a.persistentID.Id == id) { found = a; break; }
            if (found == null || found.Player != p) return;
            var list = new List<Unit>();
            foreach (var tid in ids)
                if (UnitRegistry.TryGetUnit(new PersistentID { Id = tid }, out var u) && u != null) list.Add(u);
            Remember(found, list);
        }

        private static List<Unit> Selected(WeaponManager wm, Aircraft a)
        {
            var raw = wm.GetTargetList();
            var list = new List<Unit>();
            if (raw != null)
                for (int i = raw.Count - 1; i >= 0; i--) // newest is first: reverse to selection order
                    if (raw[i] != null && !raw[i].disabled) list.Add(raw[i]);
            // A tank and a jet selected: attack the tank. Only unfit ones: keep them, for the message.
            if (list.Any(u => Surface(u) && !Friendly(a, u))) list.RemoveAll(u => !Surface(u) || Friendly(a, u));
            if (list.Count > Dragon.MaxTargets) list.RemoveRange(Dragon.MaxTargets, list.Count - Dragon.MaxTargets);
            return list;
        }

        /// <summary>May this pallet go? "about" is the unit the message is about.</summary>
        private static DragonDrop Judge(Aircraft a, List<Unit> targets, out Unit? about)
        {
            about = targets.Count > 0 ? targets[0] : null;
            float reach = Dragon.ReachFrom(a.GlobalPosition().y);
            bool close = false, far = false;
            foreach (var u in targets)
            {
                float d = Distance(a, Place(a.NetworkHQ, u));
                if (d >= Dragon.MinReach && d <= reach) continue;
                about = u;
                close = d < Dragon.MinReach;
                far = !close;
                break;
            }
            return DragonRules.Check(about != null, about != null && Friendly(a, about), about == null || Surface(about), close, far, a.radarAlt);
        }

        private static void Tell(Aircraft a, Unit? about, DragonDrop drop)
        {
            float d = about != null ? Distance(a, Place(a.NetworkHQ, about)) : 0;
            float reach = Dragon.ReachFrom(a.GlobalPosition().y);
            Say(drop == DragonDrop.TooLow ? "climb above 1,000 m" :
                drop == DragonDrop.NoTarget ? "select a surface target" :
                drop == DragonDrop.Friendly ? "that unit is friendly" :
                drop == DragonDrop.NotSurface ? "surface targets only" :
                drop == DragonDrop.TooClose ? $"{about!.unitName} is {UnitConverter.DistanceReading(d)} away, the minimum is {UnitConverter.DistanceReading(Dragon.MinReach)}" :
                $"{about!.unitName} is {UnitConverter.DistanceReading(d)} away, the reach from this height is {UnitConverter.DistanceReading(reach)}");
        }

        private static void Send(Aircraft a, List<Unit> targets)
        {
            Remember(a, targets);
            if (a.IsServer) return;
            var ids = targets.Select(u => u.persistentID.Id).ToArray();
            Net.SendToHost(Wire.Dragon(a.persistentID.Id, ids));
        }

        [HarmonyPatch(typeof(Missile), nameof(Missile.CalcRange))]
        private static class HudRange
        {
            private static bool Prefix(Missile __instance, float launchAltitude, ref float noEscapeDistance, ref float __result)
            {
                if (!DragonLoadout.IsOurs(__instance)) return true;
                __result = noEscapeDistance = Dragon.ReachFrom(launchAltitude);
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire))]
        private static class Trigger
        {
            private static bool Prefix(WeaponManager __instance, Aircraft ___aircraft)
            {
                var s = __instance.currentWeaponStation;
                var a = ___aircraft;
                if (s == null || a == null || !DragonLoadout.Is(s.WeaponInfo)) return true;
                if (!GameManager.IsLocalAircraft(a)) return false;
                // The game calls this in every frame while the button is down.
                var press = trigger.Pull(GameManager.playerInput.GetButtonDown("Fire"), a.persistentID.Id, Time.timeSinceLevelLoad);
                if (press == DragonPress.Wait) Say("the pallet is still on its way out");
                if (press != DragonPress.Drop || a.remoteSim || s.SafetyIsOn(a) || !s.Ready()) return false;
                var targets = Selected(__instance, a);
                var drop = Judge(a, targets, out var about);
                if (drop != DragonDrop.Ok) { Tell(a, about, drop); return false; }
                Send(a, targets);
                s.LaunchMount(a, targets[0], Place(a.NetworkHQ, targets[0]));
                return false;
            }
        }

        /// <summary>A pallet of this player's plane starts moving: no other one until it is out.</summary>
        internal static void Leaving(Unit owner, int fromRear)
        {
            if (owner is Aircraft a && GameManager.IsLocalAircraft(a)) trigger.Dropped(a.persistentID.Id, Time.timeSinceLevelLoad, fromRear);
        }

        [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
        private static class Check
        {
            private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
            {
                if (!DragonLoadout.Is(__instance.WeaponInfo)) return true;
                if (!(owner is Aircraft a)) return false;
                if (a.Player == null && a.IsServer) return aiCarrier == a;
                if (!GameManager.IsLocalAircraft(a)) return true;
                var targets = Latest(a).ToList();
                if (targets.Count == 0 && target != null) targets.Add(target);
                var drop = Judge(a, targets, out var about);
                if (drop != DragonDrop.Ok) { Tell(a, about, drop); return false; }
                if (targets.Count > 0)
                {
                    target = targets[0];
                    aimpoint = Place(a.NetworkHQ, targets[0]);
                }
                return true;
            }
        }

        private sealed class Clock { public float Last = float.NegativeInfinity; }
        private static readonly ConditionalWeakTable<Aircraft, Clock> clocks = new ConditionalWeakTable<Aircraft, Clock>();

        [HarmonyPatch(typeof(Pilot), "SlowCheck_1s")]
        private static class Computer
        {
            private static void Postfix(Pilot __instance)
            {
                var a = __instance.aircraft;
                if (a == null || !a.IsServer || a.Player != null || a.disabled || a.NetworkHQ == null || a.pilots[0] != __instance) return;
                foreach (var s in a.weaponStations)
                {
                    if (!DragonLoadout.Is(s.WeaponInfo) || !s.Ready() || s.SafetyIsOn(a)) continue;
                    var clock = clocks.GetValue(a, _ => new Clock());
                    float since = Time.timeSinceLevelLoad - clock.Last;
                    var found = new List<(Unit u, GlobalPosition at, float d)>();
                    foreach (var track in a.NetworkHQ.trackingDatabase.Values)
                    {
                        if (!track.TryGetUnit(out var u) || u == null || u.disabled || !Surface(u) || !HornetSeeker.Enemy(a, u)) continue;
                        if (!track.Observed() && !(u is Building)) continue;
                        var p = track.GetPosition();
                        found.Add((u, p, Distance(a, p)));
                    }
                    found.Sort((x, y) => x.d.CompareTo(y.d));
                    var pick = found.Where(x => x.d >= Dragon.MinReach && x.d <= Dragon.ReachFrom(a.GlobalPosition().y)).Take(Dragon.MaxTargets).ToList();
                    float nearest = pick.Count > 0 ? pick[0].d : 0;
                    if (!DragonRules.AiMayDrop(pick.Count > 0, nearest, Dragon.ReachFrom(a.GlobalPosition().y), a.radarAlt, since)) return;
                    clock.Last = Time.timeSinceLevelLoad;
                    Remember(a, pick.Select(x => x.u).ToList());
                    aiCarrier = a;
                    try { s.LaunchMount(a, pick[0].u, pick[0].at); }
                    finally { aiCarrier = null; }
                    return;
                }
            }
        }

        /// <summary>The game sends only planes with real cargo on a transport flight. With Dragons on board: the same, or they fly low or go home.</summary>
        [HarmonyPatch(typeof(AIPilotCombatModes), "AssessHQTargets")]
        private static class GoUp
        {
            private static bool Prefix(Pilot ___pilot, Aircraft ___aircraft, bool ___allowTargetAssessment)
            {
                if (!___allowTargetAssessment || ___pilot == null || ___aircraft == null) return true;
                if (!___aircraft.weaponStations.Any(s => s.Ammo > 0 && DragonLoadout.Is(s.WeaponInfo))) return true;
                ___pilot.AITransportState ??= new AIPilotTransportState(___aircraft);
                ___pilot.SwitchState(___pilot.AITransportState);
                return false;
            }
        }

        /// <summary>Computer C-75s with only Dragons have no cargo job: keep them flying high enough to drop.</summary>
        [HarmonyPatch(typeof(AIPilotTransportState), "ChooseMission")]
        private static class StayUp
        {
            private static readonly AccessTools.FieldRef<PilotBaseState, Aircraft> plane =
                AccessTools.FieldRefAccess<PilotBaseState, Aircraft>("aircraft");
            private static readonly AccessTools.FieldRef<AIPilotTransportState, WeaponStation> cargo =
                AccessTools.FieldRefAccess<AIPilotTransportState, WeaponStation>("cargoWeaponStation");

            private static bool Prefix(AIPilotTransportState __instance)
            {
                var a = plane(__instance);
                if (a == null) return true;
                WeaponStation? dragon = null, real = null;
                foreach (var s in a.weaponStations)
                {
                    if (s.Ammo <= 0) continue;
                    if (DragonLoadout.Is(s.WeaponInfo)) dragon = s;
                    else if (s.WeaponInfo != null && (s.WeaponInfo.cargo || s.WeaponInfo.mountedUnit)) real = s;
                }
                if (dragon == null || real != null) return true;
                cargo(__instance) = dragon;
                a.weaponManager.currentWeaponStation = dragon;
                AccessTools.Method(typeof(AIPilotTransportState), "SwitchTransportMode")
                    ?.Invoke(__instance, new object[] { AIPilotTransportState.TransportMode.AirdropCargo });
                return false;
            }
        }

        [HarmonyPatch(typeof(AIPilotTransportState), "AirdropCargo")]
        private static class HighDrop
        {
            private static readonly AccessTools.FieldRef<PilotBaseState, Aircraft> plane =
                AccessTools.FieldRefAccess<PilotBaseState, Aircraft>("aircraft");
            private static readonly AccessTools.FieldRef<AIPilotTransportState, WeaponStation> cargo =
                AccessTools.FieldRefAccess<AIPilotTransportState, WeaponStation>("cargoWeaponStation");
            private static readonly AccessTools.FieldRef<AIPilotTransportState, float> alt =
                AccessTools.FieldRefAccess<AIPilotTransportState, float>("targetAlt");

            private static bool Prefix(AIPilotTransportState __instance, bool enterMode, bool checkMode, Pilot ___pilot, ref GlobalPosition ___destination)
            {
                var station = cargo(__instance);
                if (station == null || !DragonLoadout.Is(station.WeaponInfo)) return true;
                var a = plane(__instance);
                if (a == null) return true;
                alt(__instance) = Dragon.AiHeight;
                if (enterMode || !checkMode || a.NetworkHQ == null) return false;
                var par = a.GetAircraftParameters();
                if (a.GetFuelLevel() >= par.lowFuelThreshold && a.NetworkHQ.TryGetNearestGroundEnemy(a.GlobalPosition(), out var enemy))
                    ___destination = enemy.lastKnownPosition;
                else if (a.GetFuelLevel() >= par.lowFuelThreshold && MissionPosition.TryGetClosestObjectivePosition(a, out var objective))
                    ___destination = objective.Position;
                else
                {
                    ___pilot.SwitchState(___pilot.AILandingState); // nothing to attack, or no fuel left for it
                    return false;
                }
                var inputs = a.GetInputs(); // the skipped cargo run also worked the throttle
                inputs.throttle = Mathf.Clamp01(0.5f - (a.speed - par.maxSpeed) * 0.1f);
                inputs.customAxis1 = 1f;
                return false; // our SlowCheck drops; the cargo run would fire at 200 m
            }
        }
    }
}
