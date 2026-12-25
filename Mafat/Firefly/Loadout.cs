using System;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>The Firefly as a loadout item: a copy of the AGM-48 and its double rack.</summary>
    internal static class FireflyLoadout
    {
        private const string Key = "Mafat_Firefly", MountKey = "Mafat_Firefly_double";
        private const int Hash = 0x5A4D0003;
        private const string Description = "Illumination missile. Flies to the selected unit, or to your map point, within 10 km and opens 900 m above it. The flare burns for 3 minutes under its parachute, lights the ground and shows your team every enemy on the surface within 1.5 km. It does no damage.";
        internal static bool Disabled;
        private static MissileDefinition? def;
        private static WeaponMount? mount;
        private static Encyclopedia? registered;
        private static int checkedVersion;
        public static bool Is(WeaponInfo info) => mount != null && info == mount.info;
        public static bool Is(Missile missile) => def != null && missile.definition == def;
        public static GameObject? Prefab => registered != null && def != null ? def.unitPrefab : null;
        public static bool CarriedBy(Aircraft a) => a.weaponManager.hardpointSets.Any(s => s?.weaponOptions != null && s.weaponOptions.Contains(mount!));

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                if (def != null) __instance.missiles.Remove(def);
                if (mount != null) __instance.weaponMounts.Remove(mount);
                ChandelierLoadout.Forget(__instance);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Firefly] Registration failed: " + e); return; }
                if (ChandelierLoadout.Disabled) return;
                try { ChandelierLoadout.Register(__instance); } // drops Fireflies, so always after them
                catch (Exception e) { Plugin.Log.LogError("[Chandelier] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            CheckFree(Hash, Key, MountKey);
            if (def == null || mount == null) Build(enc);
            Add(enc, "Firefly", def!, mount!);
            registered = enc;
            checkedVersion = -1;
            CheckCarriers();
        }

        internal static void CheckFree(int hash, string key, params string[] mounts)
        {
            if (Encyclopedia.Lookup.ContainsKey(key) || mounts.Any(Encyclopedia.WeaponLookup.ContainsKey) ||
                Encyclopedia.Lookup.Values.Any(d => d.unitPrefab != null &&
                    d.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == hash))
                throw new InvalidOperationException(key + ": key or network ID is already in use");
        }

        internal static void Add(Encyclopedia enc, string name, MissileDefinition def, params WeaponMount[] mounts)
        {
            int first = enc.IndexLookup.Count;
            void Index(INetworkDefinition entry)
            {
                entry.LookupIndex = enc.IndexLookup.Count;
                enc.IndexLookup.Add(entry);
            }
            enc.missiles.Add(def);
            Encyclopedia.Lookup.Add(def.jsonKey, def);
            Index(def);
            foreach (var m in mounts)
            {
                enc.weaponMounts.Add(m);
                Encyclopedia.WeaponLookup.Add(m.jsonKey, m);
                Index(m);
            }
            Plugin.Log.LogInfo($"[{name}] Added weapon and mounts {first}-{enc.IndexLookup.Count - 1}, prefab {def.unitPrefab.GetComponent<NetworkIdentity>().PrefabHash:X8}");
        }

        private static void Build(Encyclopedia enc)
        {
            var original = enc.missiles.Single(m => m.jsonKey == "AGM1");
            var rack = Encyclopedia.WeaponLookup["AGM1_double_compact"];
            var holder = new GameObject("Firefly_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var d = Object.Instantiate(original);
            var info = Object.Instantiate(rack.info);
            var wm = Object.Instantiate(rack);
            try
            {
                var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                d.jsonKey = d.name = flight.name = Key;
                d.unitName = info.weaponName = info.shortName = "Firefly";
                info.name = "info_" + Key;
                Icons.Set(info, "Mafat.icon_firefly.png");
                d.description = info.description = wm.description = Description;
                d.value = Firefly.Price;
                d.mass = Firefly.MassKg;
                d.typeIdentity = default; // no type: air defence and computer pilots never choose it as a target
                d.roleIdentity = default;
                d.radarSize = 0.0001f;
                d.unitPrefab = info.weaponPrefab = flight;
                info.targetRequirements.minRange = 0;
                info.targetRequirements.maxRange = Firefly.Reach;
                info.targetRequirements.lineOfSight = false;
                info.maxSpeed = Firefly.Speed;
                info.fireInterval = 1;
                info.pierceDamage = info.blastDamage = info.pK = 0;
                // Next to nothing, like the LM-50: the HUD shows its air-to-ground mode, computer pilots prefer any other weapon.
                info.effectiveness = new RoleIdentity { antiSurface = 0.0001f };
                info.SetCostPerRound(Firefly.Price);
                info.SetMassPerRound(Firefly.MassKg);
                var missile = flight.GetComponent<Missile>();
                missile.definition = d;
                foreach (var (field, value) in new (string, object)[] { ("mass", Firefly.MassKg), ("info", info), ("blastYield", 0f), ("pierceDamage", 0f), ("impactFuse", false) })
                    AccessTools.Field(typeof(Missile), field).SetValue(missile, value);
                flight.GetComponent<NetworkIdentity>().PrefabHash = Hash;
                Object.DestroyImmediate(flight.GetComponent<OpticalSeeker>());
                flight.AddComponent<FireflySeeker>().triggerMissileWarning = false;
                missile.seekerMode = Missile.SeekerMode.passive;
                var model = new FireflyModel(flight);
                wm.prefab = Object.Instantiate(rack.prefab, holder.transform);
                wm.name = wm.jsonKey = wm.prefab.name = MountKey;
                wm.mountName = "Firefly x2";
                wm.info = info;
                wm.emptyCost = 0;
                model.Mount(wm.prefab, info);
                wm.Initialize();
                def = d;
                mount = wm;
            }
            catch
            {
                Object.Destroy(holder);
                Object.Destroy(d);
                Object.Destroy(wm);
                Object.Destroy(info);
                throw;
            }
        }

        public static void CheckCarriers()
        {
            if (registered == null || mount == null || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            HornetLoadout.AddToCarriers(registered, mount, "Firefly"); // user decision: the same aircraft and pylons
        }

        /// <summary>Computer aircraft fly fixed loadouts without our weapons: some get Fireflies in place of one of their weapons.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (__result?.loadout == null || UnityEngine.Random.value >= Firefly.AiCarrierShare) return;
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                int best = -1;
                WeaponMount? ours = null;
                for (int i = 0; i < sets.Length && i < __result.loadout.mounts.Count; i++)
                {
                    if (__result.loadout.mounts[i].MountType != MountType.Weapon) continue;
                    // No aircraft offers both.
                    var option = sets[i].weaponOptions.Find(m => m != null && ((!Disabled && Is(m.info)) || (!ChandelierLoadout.Disabled && ChandelierLoadout.Is(m.info))) && !hq.restrictedWeapons.Contains(m.name));
                    if (option == null || (best >= 0 && sets[i].hardpoints.Count >= sets[best].hardpoints.Count)) continue;
                    best = i;
                    ours = option;
                }
                if (ours == null) return;
                var changed = __result.loadout.Clone(); // the original belongs to the aircraft type
                changed.mounts[best] = new Loadout.Mount(ours);
                __result = new StandardLoadout { Name = __result.Name, FuelRatio = __result.FuelRatio, loadout = changed };
            }
        }
    }
}
