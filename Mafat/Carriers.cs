using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// The aircraft that can carry our weapons, mod aircraft included. Blueprinter adds those after the game has loaded its lists, and
    /// other mods still add weapons to them until it is done, so they are looked at only then.
    /// </summary>
    internal static class Carriers
    {
        private const string Blueprinter = "com.nikkorap.blueprinter";
        private const float LongestWait = 30f; // if Blueprinter never says that it is done

        private static Func<string?>? state; // null: not installed
        private static bool searched, waiting, late;
        private static Encyclopedia? known; // never asked for with Encyclopedia.i: that would load it too early
        private static int count = -1;
        private static float since;

        /// <summary>Once per frame, before the loadouts look at it.</summary>
        public static void Tick()
        {
            if (!searched) Search();
            if (state == null || late || known == null) return;
            waiting = !(state() is "Ready" or "Failed" or null);
            int now = known.aircraft.Count;
            if (now != count)
            {
                count = now;
                since = Time.realtimeSinceStartup;
            }
            else if (waiting && Time.realtimeSinceStartup - since > LongestWait && known.aircraft.Any(d => d != null && !ModFit.IsBase(d.jsonKey)))
            {
                Plugin.Log.LogWarning($"[Carriers] Blueprinter is still at '{state()}': the mod aircraft are taken as they are");
                late = true;
                waiting = false;
            }
        }

        private static void Search()
        {
            searched = true;
            if (!Chainloader.PluginInfos.TryGetValue(Blueprinter, out var info) || info.Instance == null) return;
            var property = AccessTools.Property(info.Instance.GetType().Assembly.GetType("Blueprinter.Api"), "CurrentState");
            if (property == null)
            {
                Plugin.Log.LogWarning("[Carriers] unknown Blueprinter version: mod aircraft are taken as soon as they appear");
                return;
            }
            state = () => property.GetValue(null)?.ToString();
            waiting = true;
        }

        /// <summary>Changes whenever there is something new to look at.</summary>
        public static int Version(Encyclopedia enc) => enc.aircraft.Count * 2 + (waiting ? 0 : 1);

        public static IEnumerable<(AircraftDefinition definition, Aircraft aircraft)> All(Encyclopedia enc)
        {
            if (!searched) Search(); // the game can load its lists before the first frame
            known = enc;
            foreach (var d in enc.aircraft.ToArray())
            {
                if (d == null || d.unitPrefab == null || (waiting && !ModFit.IsBase(d.jsonKey))) continue;
                if (d.unitPrefab.TryGetComponent<Aircraft>(out var a) && a.weaponManager != null && a.weaponManager.hardpointSets != null) yield return (d, a);
            }
        }

        public static bool IsHelicopter(Aircraft a) =>
            a.pilots != null && a.pilots.Length > 0 && a.pilots[0] != null && a.pilots[0].pilotType is Pilot.PilotType.Helo or Pilot.PilotType.Tiltwing;

        /// <summary>What ModFit needs to know about each hardpoint set, in the aircraft's order.</summary>
        public static SlotFacts[] Facts(Aircraft a)
        {
            try { return Read(a); }
            catch (Exception e) // one odd mod aircraft must not take the weapons from all others
            {
                Plugin.Log.LogError($"[Carriers] {a.name} gets nothing: {e}");
                return a.weaponManager.hardpointSets.Select(s => new SlotFacts("", 0, false, false, false, false, 0, 0, Array.Empty<int>())).ToArray();
            }
        }

        private static SlotFacts[] Read(Aircraft a)
        {
            var scimitar = Encyclopedia.WeaponLookup["AAM4_single"].info;
            var auger = Encyclopedia.WeaponLookup["bomb_penetrator1_mount"].info;
            return a.weaponManager.hardpointSets.Select(set =>
            {
                var options = set?.weaponOptions?.Where(m => m != null).ToList() ?? new List<WeaponMount>();
                bool usable = set?.hardpoints != null && set.hardpoints.Count > 0 && set.hardpoints.All(h => h != null && h.transform != null && h.part != null);
                float heaviest = options.Where(m => m.info != null && !m.info.nuclear).Select(m => RoundKg(m.info)).DefaultIfEmpty(0f).Max();
                return new SlotFacts(set?.name ?? "", usable ? set!.hardpoints.Count : 0,
                    usable && set!.hardpoints.Any(h => h.bayDoors?.Length > 0),
                    options.Any(m => m.Cargo || m.Troops),
                    options.Any(m => Same(m.info, scimitar)), options.Any(m => Same(m.info, auger)), heaviest,
                    usable ? set!.hardpoints.Max(h => Mathf.Abs(a.transform.InverseTransformPoint(h.transform.position).x)) : 0f,
                    set?.precludingHardpointSets?.Select(b => (int)b).ToArray() ?? Array.Empty<int>());
            }).ToArray();
        }

        // Mods hang the game's weapons on mounts of their own, sometimes with a copy of the weapon's data.
        private static bool Same(WeaponInfo? a, WeaponInfo b) =>
            a != null && (a == b || (a.weaponPrefab != null && a.weaponPrefab == b.weaponPrefab));

        /// <summary>0 for anything that is not a bomb or missile.</summary>
        private static float RoundKg(WeaponInfo i) =>
            i.weaponPrefab != null && i.weaponPrefab.TryGetComponent<Missile>(out var m) && m.definition != null ? m.definition.mass : 0f;
    }
}
