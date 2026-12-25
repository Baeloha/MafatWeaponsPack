using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>The Caracal targeting pod as a loadout item. It is no weapon: a mount with a picture and a text, but nothing to fire.</summary>
    internal static class CaracalLoadout
    {
        private const string Key = "Mafat_Caracal";
        private static readonly string description = $"Targeting pod, {Pod.MassKg:0} kg, ${Pod.Price:0}m. Press J in flight, with the map closed, to select the closest known enemy that your selected weapon can hurt; press it again for the next one. Finds aircraft up to {Pod.AirSpotRange / 1000:0} km and vehicles, ships and buildings up to {Pod.SpotRange / 1000:0} km away and shows them to your team. Its laser marks 6 targets at once within 15 km. All of it needs a clear line of sight.";
        internal static bool Disabled;

        // Order matters: it is the order of the network indices. Mass and price count for every hardpoint, and a pair of pylons holds one pod.
        private static readonly (PodSlot slot, string key, int share)[] kinds = { (PodSlot.Center, Key, 1), (PodSlot.WingPair, Key + "_wing", 2) };
        private static readonly Dictionary<PodSlot, WeaponMount> mounts = new Dictionary<PodSlot, WeaponMount>();
        private static Encyclopedia? registered;
        private static int checkedVersion;

        public static bool Is(WeaponMount? m) => m != null && mounts.ContainsValue(m);

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                foreach (var m in mounts.Values) __instance.weaponMounts.Remove(m);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Caracal] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            if (kinds.Any(k => Encyclopedia.WeaponLookup.ContainsKey(k.key))) throw new InvalidOperationException(Key + ": key is already in use");
            if (mounts.Count == 0) Build();
            int first = enc.IndexLookup.Count;
            foreach (var (slot, key, _) in kinds)
            {
                var m = mounts[slot];
                enc.weaponMounts.Add(m);
                Encyclopedia.WeaponLookup.Add(key, m);
                ((INetworkDefinition)m).LookupIndex = enc.IndexLookup.Count;
                enc.IndexLookup.Add(m);
            }
            Plugin.Log.LogInfo($"[Caracal] Added mounts {first}-{enc.IndexLookup.Count - 1}");
            registered = enc;
            checkedVersion = -1;
            CheckCarriers();
        }

        private static void Build()
        {
            var like = Encyclopedia.WeaponLookup["AGM1_double_compact"].prefab.transform.Find("pylon").GetComponent<MeshRenderer>();
            var holder = new GameObject("Caracal_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                var info = ScriptableObject.CreateInstance<WeaponInfo>();
                made.Add(info);
                info.name = "info_" + Key;
                info.weaponName = info.shortName = "Caracal";
                info.description = description;
                info.energy = true; // the loadout screen says "Laser" for it
                info.targetRequirements.maxRange = Pod.LaserRange;
                Icons.Set(info, "Mafat.icon_caracal.png");
                var prefab = new GameObject(Key) { layer = like.gameObject.layer };
                prefab.transform.SetParent(holder.transform, false);
                CaracalModel.Build(prefab, like);
                var built = new List<(PodSlot, WeaponMount)>();
                foreach (var (slot, key, share) in kinds)
                {
                    var m = ScriptableObject.CreateInstance<WeaponMount>();
                    made.Add(m);
                    m.name = m.jsonKey = key;
                    m.mountName = "Caracal targeting pod";
                    m.description = description;
                    m.prefab = prefab;
                    m.info = info;
                    m.emptyMass = m.mass = Pod.MassKg / share;
                    m.emptyCost = Pod.Price / share;
                    m.emptyDrag = m.drag = Pod.Drag / share;
                    m.emptyRCS = m.RCS = Pod.Rcs / share;
                    built.Add((slot, m));
                }
                foreach (var (slot, m) in built) mounts[slot] = m;
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                throw;
            }
        }

        /// <summary>Mod aircraft are added after AfterLoad, and the game's own list may be read again.</summary>
        public static void CheckCarriers()
        {
            if (registered == null || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            foreach (var (d, a) in Carriers.All(registered))
            {
                var sets = a.weaponManager.hardpointSets;
                if (sets.Any(s => s?.weaponOptions != null && s.weaponOptions.Any(Is))) continue; // done before
                bool own = ModFit.IsBase(d.jsonKey);
                int i = own ? Array.FindIndex(sets, s => s?.hardpoints != null && Pod.Slot(d.jsonKey, s.name, s.hardpoints.Count) != PodSlot.None)
                    : Carriers.IsHelicopter(a) ? -1 : ModFit.Pod(Carriers.Facts(a));
                if (i < 0 || sets[i].weaponOptions == null || sets[i].hardpoints.Any(h => h.transform == null || h.part == null))
                {
                    if (!own) Plugin.Log.LogInfo($"[Caracal] {d.unitName}: no center pylon");
                    continue;
                }
                sets[i].weaponOptions.Add(mounts[own ? Pod.Slot(d.jsonKey, sets[i].name, sets[i].hardpoints.Count) : PodSlot.Center]);
                Plugin.Log.LogInfo($"[Caracal] {d.unitName}: {sets[i].name}");
            }
        }

        /// <summary>User decision: about one in four computer pilots carries it in place of the weapons there.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            [HarmonyPriority(Priority.Last)] // after the Firefly's and the Chandelier's swap
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (Disabled || registered == null || UnityEngine.Random.value >= Pod.AiShare) return;
                // Fighters have no fixed loadouts: the game gives their computer pilots the default one.
                var par = definition.aircraftParameters;
                var from = __result?.loadout ?? par.DefaultPlayerLoadout;
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                if (from == null || from.mounts.Count != sets.Length) return;
                var now = from.mounts;
                var armed = now.Select(Armed).ToArray();
                for (int i = 0; i < sets.Length; i++)
                {
                    var ours = sets[i].weaponOptions.Find(Is);
                    if (ours == null || (hq != null && hq.restrictedWeapons.Contains(ours.name))) continue;
                    var emptied = new List<int> { i };
                    for (int j = 0; j < sets.Length; j++)
                        if (j != i && now[j].MountType != MountType.Empty && (Excludes(sets[i], j) || Excludes(sets[j], i))) emptied.Add(j);
                    if (emptied.Any(j => now[j].MountType == MountType.Cargo || Nuclear(now[j])) || !Pod.AiCanSpare(armed, emptied)) continue;
                    var changed = from.Clone(); // the original belongs to the aircraft type
                    foreach (int j in emptied) changed.mounts[j] = Loadout.Mount.Empty;
                    changed.mounts[i] = new Loadout.Mount(ours);
                    __result = new StandardLoadout { Name = __result?.Name ?? "", FuelRatio = __result?.FuelRatio ?? par.DefaultFuelLevel, loadout = changed };
                    return;
                }
            }

            private static bool Excludes(HardpointSet set, int other) => set.precludingHardpointSets != null && set.precludingHardpointSets.Contains((byte)other);
            private static bool Nuclear(Loadout.Mount m) => m.WeaponMount != null && m.WeaponMount.info != null && m.WeaponMount.info.nuclear;

            private static bool Armed(Loadout.Mount m)
            {
                if (m.MountType != MountType.Weapon || m.WeaponMount.info == null || m.WeaponMount.info.gun) return false;
                var e = m.WeaponMount.info.effectiveness;
                return Mathf.Max(e.antiAir, e.antiSurface, e.antiRadar) > 0.001f; // not the flares
            }
        }
    }
}
