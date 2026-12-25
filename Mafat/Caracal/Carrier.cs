using System;
using System.Collections.Generic;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.Jobs;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mafat
{
    /// <summary>On an aircraft in the world that carries a Caracal, on every player's machine: gives it the six-target laser.</summary>
    internal sealed class CaracalCarrier : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<LaserDesignator, int> maxTargets = AccessTools.FieldRefAccess<LaserDesignator, int>("maxTargets");
        private static readonly AccessTools.FieldRef<LaserDesignator, float> laserRange = AccessTools.FieldRefAccess<LaserDesignator, float>("range");
        private static readonly AccessTools.FieldRef<LaserDesignator, UnitPart> laserPart = AccessTools.FieldRefAccess<LaserDesignator, UnitPart>("unitPart");
        private static readonly AccessTools.FieldRef<LaserDesignator, Aircraft> laserAircraft = AccessTools.FieldRefAccess<LaserDesignator, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<SystemIcons, bool> iconOn = AccessTools.FieldRefAccess<SystemIcons, bool>("hasDesignator");
        private static readonly AccessTools.FieldRef<SystemIcons, Aircraft> iconAircraft = AccessTools.FieldRefAccess<SystemIcons, Aircraft>("aircraft");
        private static readonly System.Reflection.MethodInfo iconRefresh = AccessTools.Method(typeof(SystemIcons), "OnLaserDesignator");
        private static readonly AccessTools.FieldRef<TargetScreenUI, LaserDesignator> screenLaser = AccessTools.FieldRefAccess<TargetScreenUI, LaserDesignator>("laserDesignator");

        private Aircraft aircraft = null!;
        private CaracalPod? pod;
        private UnitPart? part;
        private LaserDesignator? upgraded, own;
        private int before;
        private int hudTries;

        /// <summary>The pod is on the aircraft and the part that holds it has not been shot off.</summary>
        public bool Works => pod != null && part != null && !part.IsDetached() && !aircraft.disabled;

        public static bool Has(Aircraft? a) => a != null && a.TryGetComponent<CaracalCarrier>(out var c) && c.Works;

        /// <summary>The pod appears with the aircraft's weapons. A Caracal has no weapon station: nothing here can be fired.</summary>
        [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
        private static class Spawn
        {
            private static void Postfix(Hardpoint __instance, GameObject? __result, Aircraft aircraft, Loadout.Mount mount, HardpointSet hardpointSet)
            {
                if (__result == null || !CaracalLoadout.Is(mount.WeaponMount) || !__result.TryGetComponent<CaracalPod>(out var pod)) return;
                try
                {
                    bool first = hardpointSet.hardpoints.IndexOf(__instance) == 0; // a pair of pylons is loaded alike: one pod
                    pod.Attach(aircraft, first);
                    if (!first || !aircraft.networked) return; // the preview in the hangar only shows it
                    if (!aircraft.TryGetComponent<CaracalCarrier>(out var c)) c = aircraft.gameObject.AddComponent<CaracalCarrier>();
                    c.Take(aircraft, pod, __instance.part);
                }
                catch (Exception e) { Plugin.Log.LogError("[Caracal] " + e); }
            }
        }

        private void Take(Aircraft a, CaracalPod p, UnitPart holder)
        {
            aircraft = a;
            pod = p; // a rearm puts the new pod on before the old one is gone
            if (part != null) part.OnDetach -= Detached;
            part = holder;
            part.OnDetach += Detached;
            p.Carrier = this;
            hudTries = 0;
            var laser = a.GetLaserDesignator();
            if (laser == null)
            {
                var go = new GameObject("Caracal_Laser");
                go.SetActive(false); // its Awake needs the fields
                go.transform.SetParent(holder.transform, false);
                go.transform.position = p.Ball.position;
                own = go.AddComponent<LaserDesignator>();
                maxTargets(own) = Pod.LaserTargets;
                laserRange(own) = Pod.LaserRange;
                laserPart(own) = holder;
                laserAircraft(own) = a;
                go.SetActive(true);
            }
            else if (laser != own && laser != upgraded)
            {
                upgraded = laser;
                before = maxTargets(laser);
            }
            if (upgraded != null) maxTargets(upgraded) = Math.Max(before, Pod.LaserTargets);
            enabled = own != null;
        }

        private void Detached(UnitPart _)
        {
            if (pod is CaracalPod p) Lost(p);
        }

        public void Lost(CaracalPod p)
        {
            if (!ReferenceEquals(pod, p)) return;
            pod = null;
            if (part != null) part.OnDetach -= Detached;
            part = null;
            if (upgraded != null) maxTargets(upgraded) = before;
            if (own != null) Destroy(own.gameObject); // the aircraft keeps the dead reference, as after damage in the game itself
            own = null;
        }

        private float next;

        /// <summary>The player's HUD is built before the weapons: tell it about a laser the aircraft doesn't have by itself.</summary>
        private void Update()
        {
            if (own == null || ++hudTries > 3000 || !GameManager.IsLocalAircraft(aircraft)) { enabled = false; return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            bool done = false;
            foreach (var icons in FindObjectsByType<SystemIcons>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (iconAircraft(icons) != aircraft) continue;
                done = true;
                if (iconOn(icons)) continue;
                var refresh = (Action)Delegate.CreateDelegate(typeof(Action), icons, iconRefresh);
                own.OnLasedTargetsChanged += refresh; // the game takes it off again itself
                iconOn(icons) = true;
                refresh();
            }
            foreach (var screen in FindObjectsByType<TargetScreenUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (screenLaser(screen) == null) screenLaser(screen) = own;
            if (done && hudTries > 600) enabled = false; // the target screen can come later than the icons
        }

        /// <summary>On the host: the aircraft's lookout also checks surface units up to 20 km and aircraft up to 75 km away. They go through the game's own
        /// line-of-sight check, reward and team sharing.</summary>
        [HarmonyPatch(typeof(TargetDetector), "VisualCheck")]
        private static class Spotting
        {
            private static readonly List<Unit> near = new List<Unit>(256);
            private static readonly AccessTools.FieldRef<float> gridSize = AccessTools.StaticFieldRefAccess<float>(AccessTools.Field(typeof(BattlefieldGrid), "gridSize"));

            private static void Postfix(TargetDetector __instance, Unit ___attachedUnit)
            {
                if (!(___attachedUnit is Aircraft a) || !a.IsServer || a.NetworkHQ == null || !Has(a)) return;
                var hq = a.NetworkHQ;
                var here = a.GlobalPosition();
                var requests = DetectorManager.GetLoSRequests();
                foreach (var u in UnitRegistry.allAircraft)
                    if (u != null && u.NetworkHQ != null) Look(__instance, u, hq, here, Pod.AirSpotRange, requests);
                BattlefieldGrid.GetUnitsInRangeNonAlloc(here, Pod.SpotRange + gridSize(), near); // the game's search leaves out the outermost squares
                foreach (var u in near)
                    if (u != null && CaracalPick.Surface(u)) Look(__instance, u, hq, here, Pod.SpotRange, requests);
                near.Clear();
            }

            private static void Look(TargetDetector lookout, Unit u, FactionHQ hq, GlobalPosition here, float range, List<DetectionRequest> requests)
            {
                if (u.disabled || ReferenceEquals(u.NetworkHQ, hq)) return;
                var at = u.GlobalPosition();
                if (!FastMath.InRange(here, at, range)) return;
                var seen = hq.GetTrackingData(u.persistentID);
                if (!Pod.Spot(u is Building, seen != null, seen == null ? 0 : Time.timeSinceLevelLoad - seen.lastSpottedTime)) return;
                if (FastMath.InRange(here, at, lookout.GetVisualRange()) && lookout.InVisualRange(u)) return; // asked for already
                requests.Add(new DetectionRequest(lookout, u, null, 0f, 0f));
            }
        }
    }
}
