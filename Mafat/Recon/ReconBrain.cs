using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// Host only: one drone's task. The game's own pilot AI keeps running (missile evasion, flares, jammer, landing); only its
    /// "choose and attack a target" part is replaced, by <see cref="Decide"/> once a second and <see cref="Steer"/> every physics step.
    /// </summary>
    internal sealed class ReconBrain : MonoBehaviour
    {
        public static readonly Dictionary<Aircraft, ReconBrain> All = new Dictionary<Aircraft, ReconBrain>();
        private static readonly MethodInfo setRadar = AccessTools.Method(typeof(Aircraft), "RpcToggleRadar");
        private static readonly RaycastHit[] hits = new RaycastHit[1];

        public Aircraft Drone = null!;
        public Player? Launcher;
        public DroneState State { get; private set; }
        public GlobalPosition Centre { get; private set; }
        public float Reward;

        private readonly Orbit orbit = new Orbit();
        private Unit? target;
        private bool hadTarget, radarOn, lowFuel;
        private float stationSince = -1;

        public static void Attach(Aircraft drone, Unit? target, GlobalPosition point, Player? launcher)
        {
            var b = drone.gameObject.AddComponent<ReconBrain>();
            b.Drone = drone;
            b.target = target;
            b.hadTarget = target != null;
            b.Centre = target != null ? point : OnGround(point);
            b.Launcher = launcher;
            All[drone] = b;
            Plugin.Log.LogInfo($"[Drone {drone.persistentID.Id}] launched to {(target != null ? target.unitName : "map point")} at {b.Centre.x:0},{b.Centre.z:0}, fuel {drone.GetFuelLevel():P0}");
        }

        public static bool TryGet(Aircraft? a, out ReconBrain brain)
        {
            brain = null!;
            return a != null && All.TryGetValue(a, out brain) && brain != null;
        }

        private void OnDestroy() { if (!ReferenceEquals(Drone, null)) All.Remove(Drone); }

        internal static GlobalPosition OnGround(GlobalPosition p)
        {
            var from = new GlobalPosition(p.x, 9000f, p.z).ToLocalPosition();
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 10000f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore);
            return new GlobalPosition(p.x, n > 0 ? Mathf.Max(hits[0].point.ToGlobalPosition().y, 0f) : 0f, p.z);
        }

        /// <summary>Once a second: is the target still there, where is it, is there fuel?</summary>
        /// <returns>true when it is time to land</returns>
        public bool Decide(Airbase? home)
        {
            var hq = Drone.NetworkHQ;
            if (hq == null) return false;
            if (hadTarget)
            {
                if (target == null || target.disabled) NextTarget(hq);
                else if (hq.TryGetKnownPosition(target, out var known)) Centre = known; // live while the team sees it, else last known
            }
            else if (Distance() < 5000) Centre = OnGround(Centre); // the terrain is certainly loaded now

            if (!lowFuel && Drone.GetFuelLevel() < Drone.GetAircraftParameters().lowFuelThreshold)
            {
                lowFuel = true;
                Plugin.Log.LogInfo($"[Drone {Drone.persistentID.Id}] low fuel, time on station {(stationSince < 0 ? 0 : Time.timeSinceLevelLoad - stationSince):0} s, airbase {(home != null ? "found" : "none: keeps circling")}");
            }
            if (lowFuel && home != null)
            {
                State = DroneState.Returning;
                Radar(false);
                return true;
            }
            return false;
        }

        private void NextTarget(FactionHQ hq)
        {
            var units = new List<Unit>();
            var where = new List<(float, float)>();
            foreach (var t in hq.trackingDatabase.Values)
            {
                if (!t.TryGetUnit(out var u) || u.disabled || u.NetworkHQ == hq || !(u is GroundVehicle || u is Ship)) continue;
                var p = t.GetPosition();
                units.Add(u);
                where.Add((p.x, p.z));
            }
            int i = Rules.Nearest(Centre.x, Centre.z, where, Plugin.NextTargetRange);
            target = i < 0 ? null : units[i];
            hadTarget = i >= 0; // nothing in range: this place becomes a fixed point
            if (i >= 0 && hq.TryGetKnownPosition(units[i], out var known)) Centre = known;
            Plugin.Log.LogInfo($"[Drone {Drone.persistentID.Id}] target destroyed, {(i < 0 ? "nothing in range: keeps circling" : "next: " + units[i].unitName)}");
        }

        private float Distance() => Orbit.Distance(Drone, Centre);

        public FlightCommand Steer(bool evading)
        {
            float distance = Distance(), radius = Plugin.Radius;

            bool station = State == DroneState.OnStation ? distance < radius * 4 : distance < radius * 1.6f;
            if (station != (State == DroneState.OnStation) || State == DroneState.Returning)
            {
                State = station ? DroneState.OnStation : DroneState.Transit;
                if (station && stationSince < 0)
                {
                    stationSince = Time.timeSinceLevelLoad;
                    Plugin.Log.LogInfo($"[Drone {Drone.persistentID.Id}] on station, fuel {Drone.GetFuelLevel():P0}, {Drone.speed:0} m/s");
                }
            }
            Radar(station);

            var c = orbit.Fly(Drone, Centre, radius, Plugin.Height, Plugin.Speed, evading);
            if (distance > radius * 4) return c;
            LogCircle(distance);
            return c;
        }

        private float nextLog, min = float.MaxValue, max;
        private void LogCircle(float distance)
        {
            if (State != DroneState.OnStation) return;
            min = Mathf.Min(min, distance);
            max = Mathf.Max(max, distance);
            if (Time.timeSinceLevelLoad < nextLog) return;
            if (nextLog > 0) Plugin.Log.LogInfo($"[Drone {Drone.persistentID.Id}] circle {min:0}-{max:0} m, {Drone.speed:0} m/s, {Drone.GlobalPosition().y - Centre.y:0} m up, fuel {Drone.GetFuelLevel():P0}");
            nextLog = Time.timeSinceLevelLoad + 60;
            min = float.MaxValue;
            max = 0;
        }

        private void Radar(bool on)
        {
            if (Drone.radar == null) return;
            if (radarOn != on)
            {
                radarOn = on;
                setRadar.Invoke(Drone, new object[] { on });
            }
            Drone.radar.activated = on;
        }

        // ---- the parts of the game's pilot AI that are replaced ----

        [HarmonyPatch(typeof(AIPilotCombatModes), "AssessHQTargets")]
        private static class NoAttackTargets { private static bool Prefix(Aircraft ___aircraft) => !TryGet(___aircraft, out _); }

        [HarmonyPatch(typeof(AIPilotCombatModes), "ManageTarget")]
        private static class NoTargetTracking { private static bool Prefix(Aircraft ___aircraft) => !TryGet(___aircraft, out _); }

        [HarmonyPatch(typeof(AIPilotCombatModes), "ManageAltitude")]
        private static class NoAttackAltitude { private static bool Prefix(Aircraft ___aircraft) => !TryGet(___aircraft, out _); }

        [HarmonyPatch(typeof(AIPilotCombatModes), "ChooseCombatMode")]
        private static class EverySecond
        {
            private static bool Prefix(AIPilotCombatModes __instance, Aircraft ___aircraft, Pilot ___pilot, Airbase ___nearestAirbase)
            {
                if (!TryGet(___aircraft, out var b)) return true;
                if (___aircraft.disabled) { ___pilot.SwitchState(___pilot.parkedState); return false; }
                if (b.Decide(___nearestAirbase)) ___pilot.SwitchState(___pilot.AILandingState);
                else __instance.stateDisplayName = b.State == DroneState.OnStation ? "Recon: On Station" : "Recon: En Route";
                return false;
            }
        }

        [HarmonyPatch(typeof(AIPilotCombatModes), "RunAttackMode")]
        private static class EveryStep
        {
            private static bool Prefix(Aircraft ___aircraft, ControlInputs ___controlInputs, List<Missile> ___missileAlerts, ref GlobalPosition ___destination,
                ref bool ___followTerrain, ref bool ___aimVelocity, ref float ___aimEffort, ref float ___targetHeight, ref Vector3 ___aimTargetVel)
            {
                if (!TryGet(___aircraft, out var b)) return true;
                // RunEvadeMode comes right after this and overrides it while a missile is close.
                var c = b.Steer(___missileAlerts.Count > 0);
                ___destination = c.Destination;
                ___followTerrain = c.FollowTerrain;
                ___aimVelocity = true;
                ___aimEffort = c.Effort;
                ___targetHeight = c.Height;
                ___aimTargetVel = Vector3.zero;
                ___controlInputs.throttle = c.Throttle;
                return false;
            }
        }
    }
}
