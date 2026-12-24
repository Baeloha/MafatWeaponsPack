using System.Collections.Generic;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// Host only: the task of one armed Q-4D. The game's own AI flies, shoots and evades; this only decides which target it is
    /// given, and lets it circle where the game would send it home. When the task is over the drone is a normal Q-4D again.
    /// </summary>
    internal sealed class StrikeBrain : MonoBehaviour
    {
        public static readonly Dictionary<Aircraft, StrikeBrain> All = new Dictionary<Aircraft, StrikeBrain>();

        public Aircraft Drone = null!;
        public GlobalPosition Place { get; private set; } // the target's last known position, or the map point
        public bool Circling { get; private set; }
        public bool Over => over;

        private readonly StrikeTask task = new StrikeTask();
        private readonly Orbit orbit = new Orbit();
        private Unit? target;
        private bool zone, wasCircling, over, airOnly, holdBombs;

        public static void Attach(Aircraft drone, Unit? target, GlobalPosition point, bool airOnly)
        {
            var b = drone.gameObject.AddComponent<StrikeBrain>();
            b.Drone = drone;
            b.target = target;
            b.airOnly = airOnly;
            b.zone = target == null;
            b.Place = b.zone ? ReconBrain.OnGround(point) : point;
            All[drone] = b;
            b.Log(b.zone ? $"launched to map point {point.x:0},{point.z:0}" : $"launched to {target!.unitName}");
        }

        public static bool TryGet(Unit? u, out StrikeBrain brain)
        {
            brain = null!;
            return u is Aircraft a && All.TryGetValue(a, out brain) && brain != null;
        }

        private void OnDestroy() { if (!ReferenceEquals(Drone, null)) All.Remove(Drone); }

        private void Log(string text) => Plugin.Log.LogInfo($"[Strike {Drone.persistentID.Id}] {text}");

        private void End(string why)
        {
            Log(why + ": picks its own targets now");
            Circling = false;
            over = true; // removed in EverySecond, once the game's flight settings are back
        }

        /// <summary>Replaces the game's target choice, every 5 seconds.</summary>
        /// <returns>false: the task is over, the game chooses</returns>
        private bool Choose(List<WeaponStation> stations, out CombatAI.TargetSearchResults result)
        {
            result = new CombatAI.TargetSearchResults(null, null, 0f, false, false);
            var hq = Drone.NetworkHQ;
            holdBombs = false;
            if (over || hq == null) return false;
            return zone ? ChooseInZone(hq, stations, ref result) : ChooseUnit(hq, stations, ref result);
        }

        private bool ChooseUnit(FactionHQ hq, List<WeaponStation> stations, ref CombatAI.TargetSearchResults result)
        {
            bool alive = StrikeWeapon.Target(target, hq, true), ammo = false, contact = false;
            WeaponStation? best = null;
            float bestValue = 0;
            var bestUse = WeaponUse.None;
            if (alive)
            {
                if (hq.TryGetKnownPosition(target!, out var known)) Place = known;
                var track = hq.GetTrackingData(target!.persistentID);
                contact = track != null && hq.IsTargetPositionAccurate(target, 100f); // the game's AI needs the same to shoot
                foreach (var s in stations)
                {
                    bool jammer = s.WeaponInfo.jammer, canJam = jammer && StrikeWeapon.CanJam(target);
                    if (s.Ammo <= 0 || s.Cargo || !(jammer ? canJam : StrikeWeapon.FitsType(s.WeaponInfo, target))) continue;
                    ammo = true;
                    if (track == null) continue;
                    float value = CombatAI.AnalyzeTarget(s, Drone, track, out bool waiting, 0f, -1f, 100f).opportunity;
                    // Enough missiles of the team are on their way: keep the target, the game's AI holds fire by itself.
                    // It also gives nothing for a building with a negative altitude (partly in the ground).
                    var use = Strike.Use(jammer, canJam, value, waiting, target is Building, StrikeWeapon.FitsNow(s.WeaponInfo, target));
                    if (use < bestUse || use == WeaponUse.None || (use == bestUse && value <= bestValue)) continue;
                    bestUse = use;
                    bestValue = value;
                    best = s;
                    // The game's AI holds back missiles in that case, but not glide bombs.
                    holdBombs = use == WeaponUse.Wait && s.WeaponInfo.glideBomb;
                }
            }
            switch (task.Decide(alive, ammo, contact, best != null, Orbit.Distance(Drone, Place), Time.timeSinceLevelLoad))
            {
                case StrikeOrder.Free:
                    End(!alive ? "target destroyed" : !ammo ? "no suitable weapons left" : "target not found");
                    return false;
                case StrikeOrder.Attack:
                    // At least 1: the game steers around threats in proportion to how little a target is worth.
                    result = new CombatAI.TargetSearchResults(target, best, Mathf.Max(bestValue, 1f), false, false);
                    SetCircling(false);
                    return true;
                default:
                    SetCircling(true);
                    return true;
            }
        }

        private bool ChooseInZone(FactionHQ hq, List<WeaponStation> stations, ref CombatAI.TargetSearchResults result)
        {
            if (Orbit.Distance(Drone, Place) < 5000) Place = ReconBrain.OnGround(Place); // the terrain is certainly loaded now
            bool ammo = false, jam = false;
            float best = 0;
            foreach (var s in stations)
            {
                if (s.Ammo <= 0 || s.Cargo) continue;
                bool jammer = s.WeaponInfo.jammer;
                if (!jammer) ammo = true;
                foreach (var track in hq.trackingDatabase.Values)
                {
                    if (!track.TryGetUnit(out var u) || !StrikeWeapon.Target(u, hq, false) || !InZone(track.GetPosition())) continue;
                    if (jammer ? !StrikeWeapon.CanJam(u) : airOnly && !(u is Aircraft)) continue;
                    if (!hq.IsTargetPositionAccurate(u, 1000f)) continue;
                    // The game's own ranking (CombatAI.ChooseHQTarget).
                    float range = Mathf.Max(FastMath.Distance(track.GetPosition(), Drone.GlobalPosition()), 1f);
                    var o = CombatAI.AnalyzeTarget(s, Drone, track, out bool waiting, 0f, range, 100f);
                    float worth = o.opportunity;
                    if (worth <= 0 && !waiting && !jammer && u is Building && StrikeWeapon.FitsType(s.WeaponInfo, u) && StrikeWeapon.FitsNow(s.WeaponInfo, u)) worth = 0.01f;
                    if (worth <= 0) continue;
                    float value = worth * (1f + o.threat) / range;
                    // Jamming only when nothing in the zone can be destroyed.
                    if (result.target != null && (jammer != jam ? jammer : value <= best)) continue;
                    best = value;
                    jam = jammer;
                    result = new CombatAI.TargetSearchResults(u, s, Mathf.Max(worth, 1f), false, false);
                }
            }
            if (!ammo && result.target == null) { End("no weapons left"); return false; }
            SetCircling(result.target == null);
            return true;
        }

        private void SetCircling(bool on)
        {
            if (Circling != on) Log(on ? zone ? "no target near the point: goes there and waits" : "can't attack the target now: goes to its last known position" : "attacks");
            Circling = on;
        }

        private bool InZone(GlobalPosition p) => Rules.InFootprint(Place.x, Place.z, p.x, p.z, Strike.ZoneRadius);

        private bool Allowed(Unit u) =>
            over || (!zone ? ReferenceEquals(u, target) : u != null && Drone.NetworkHQ.TryGetKnownPosition(u, out var p) && InZone(p));

        /// <summary>The target can be jammed and nothing that could destroy it is left.</summary>
        private bool OnlyJamming()
        {
            if (over || zone || target == null || target.disabled || !StrikeWeapon.CanJam(target)) return false;
            foreach (var s in Drone.weaponStations)
                if (s.Ammo > 0 && !s.Cargo && !s.WeaponInfo.jammer && StrikeWeapon.FitsType(s.WeaponInfo, target)) return false;
            return true;
        }

        private bool LowFuel => Drone.GetFuelLevel() < Drone.GetAircraftParameters().lowFuelThreshold;

        // ---- hooks into the game's pilot AI ----

        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.ChooseHQTarget))]
        private static class TargetChoice
        {
            private static bool Prefix(Unit searcher, List<WeaponStation> stationList, ref CombatAI.TargetSearchResults __result)
            {
                if (!TryGet(searcher, out var b) || !b.Choose(stationList, out var chosen)) return true;
                __result = chosen;
                return false;
            }
        }

        /// <summary>When it fires, the game's AI also shoots at other enemies within 1 km of the target.</summary>
        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.LookForMissileTargets))]
        private static class OnlyTheTarget
        {
            private static void Postfix(Aircraft aircraft, Unit currentTarget, List<Unit> outTargets)
            {
                if (TryGet(aircraft, out var b)) outTargets.RemoveAll(u => !ReferenceEquals(u, currentTarget) && !b.Allowed(u));
            }
        }

        /// <summary>The game jams any enemy radar in range, in an order of its own. Once the bombs are used up the chosen target comes first.</summary>
        [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.LookForJammingTargets))]
        private static class JamTheTarget
        {
            private static void Postfix(Aircraft aircraft, WeaponStation weaponStation, List<Unit> outTargets)
            {
                if (!TryGet(aircraft, out var b) || !b.OnlyJamming()) return;
                var u = b.target!;
                // The game's own conditions, except that a neutral target counts too.
                if (!aircraft.NetworkHQ.TryGetKnownPosition(u, out var p) || !FastMath.InRange(p, aircraft.GlobalPosition(), weaponStation.WeaponInfo.targetRequirements.maxRange)) return;
                if (!u.LineOfSight(aircraft.transform.position, 1000f)) return;
                outTargets.Remove(u);
                outTargets.Insert(0, u);
                int jammers = Mathf.Max(weaponStation.Weapons.Count, 1);
                if (outTargets.Count > jammers) outTargets.RemoveRange(jammers, outTargets.Count - jammers);
            }
        }

        /// <summary>The game drops glide bombs again after 10 seconds, even while enough are still falling toward the target.</summary>
        [HarmonyPatch(typeof(AIPilotCombatModes), "FlyToTarget")]
        private static class NoWastedBombs
        {
            private static void Prefix(Aircraft ___aircraft, ref float ___bombLastDropped)
            {
                if (TryGet(___aircraft, out var b) && b.holdBombs && !b.over) ___bombLastDropped = Mathf.Max(___bombLastDropped, Time.timeSinceLevelLoad - 9f);
            }
        }

        /// <summary>While circling, the game's "no target" part must not run: it flies home after 15 seconds.</summary>
        [HarmonyPatch(typeof(AIPilotCombatModes), "ChooseCombatMode")]
        private static class EverySecond
        {
            private static bool Prefix(AIPilotCombatModes __instance, Aircraft ___aircraft, Pilot ___pilot, Airbase ___nearestAirbase,
                Unit ___currentTarget, bool ___allowTargetAssessment, ref float ___aimEffort, ref bool ___aimVelocity)
            {
                if (!TryGet(___aircraft, out var b) || ___aircraft.disabled) return true;
                if (!Waits(b, ___currentTarget, ___allowTargetAssessment))
                {
                    if (b.wasCircling) { b.wasCircling = false; ___aimEffort = 0.25f; ___aimVelocity = false; }
                    if (b.over) { All.Remove(b.Drone); Destroy(b); }
                    return true;
                }
                b.wasCircling = true;
                if (b.LowFuel && ___nearestAirbase != null)
                {
                    b.Log("low fuel: flies home");
                    ___pilot.SwitchState(___pilot.AILandingState);
                }
                else __instance.stateDisplayName = b.zone ? "Strike: Waiting at Point" : "Strike: Searching";
                return false;
            }
        }

        /// <summary>The game's AI matches the height of any target above 10 m, as if it were flying. The altitude of a building is half
        /// its height, so it would approach a radar station at 18 m, behind every hill. Keep the height it uses for other ground targets.</summary>
        [HarmonyPatch(typeof(AIPilotCombatModes), "ChooseCombatMode")]
        private static class StayAboveBuildings
        {
            private static void Prefix(float ___targetHeight, out float __state) => __state = ___targetHeight;

            private static void Postfix(Aircraft ___aircraft, Unit ___currentTarget, ref float ___targetHeight, float __state)
            {
                if (___currentTarget is Building && ___targetHeight < __state && TryGet(___aircraft, out _)) ___targetHeight = __state;
            }
        }

        [HarmonyPatch(typeof(AIPilotCombatModes), "RunAttackMode")]
        private static class EveryStep
        {
            private static bool Prefix(Aircraft ___aircraft, ControlInputs ___controlInputs, List<Missile> ___missileAlerts, Unit ___currentTarget,
                bool ___allowTargetAssessment, ref GlobalPosition ___destination, ref bool ___followTerrain, ref bool ___aimVelocity,
                ref float ___aimEffort, ref float ___targetHeight, ref Vector3 ___aimTargetVel)
            {
                if (!TryGet(___aircraft, out var b) || !Waits(b, ___currentTarget, ___allowTargetAssessment)) return true;
                var c = b.orbit.Fly(b.Drone, b.Place, Strike.CircleRadius, Strike.CircleHeight, Strike.CircleSpeed, ___missileAlerts.Count > 0);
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

        /// <summary>The game's AI finishes an attack it has begun (it blocks new choices meanwhile) before we take over.</summary>
        private static bool Waits(StrikeBrain b, Unit currentTarget, bool mayChoose) => b.Circling && mayChoose && currentTarget == null;
    }
}
