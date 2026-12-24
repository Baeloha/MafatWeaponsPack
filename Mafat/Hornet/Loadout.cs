using System;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    internal static class HornetLoadout
    {
        private const string Key = "Mafat_LM50", MountKey = "Mafat_LM50_double";
        private const int Hash = 0x5A4D0002;
        private const string Description = "Loitering munition. Set a map point within 15 km. Searches for enemy vehicles and helicopters for five minutes, then dives on the point if no target was found. Four airborne per player.";
        internal static bool Disabled;
        internal static MissileDefinition? Def;
        private static WeaponMount? mount;
        private static Encyclopedia? registered;
        private static int checkedCount;
        public static bool Is(WeaponInfo info) => mount != null && info == mount.info;
        public static bool Is(Missile missile) => Def != null && missile.definition == Def;

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                if (Def != null) __instance.missiles.Remove(Def);
                if (mount != null) __instance.weaponMounts.Remove(mount);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[LM-50] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            if (Encyclopedia.Lookup.ContainsKey(Key) || Encyclopedia.WeaponLookup.ContainsKey(MountKey) ||
                Encyclopedia.Lookup.Values.Any(d => d.unitPrefab != null &&
                    d.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == Hash))
                throw new InvalidOperationException("LM-50 key or network ID is already in use");
            if (Def == null || mount == null) Build(enc);
            enc.missiles.Add(Def!);
            enc.weaponMounts.Add(mount!);
            Encyclopedia.Lookup.Add(Key, Def!);
            Encyclopedia.WeaponLookup.Add(MountKey, mount!);
            foreach (var entry in new INetworkDefinition[] { Def!, mount! })
            {
                entry.LookupIndex = enc.IndexLookup.Count;
                enc.IndexLookup.Add(entry);
            }
            Plugin.Log.LogInfo($"[LM-50] Added missile/mount {enc.IndexLookup.Count - 2}/{enc.IndexLookup.Count - 1}, prefab {Hash:X8}");
            registered = enc;
            checkedCount = -1;
            CheckCarriers();
        }

        private static void Build(Encyclopedia enc)
        {
            var original = enc.missiles.Single(m => m.jsonKey == "AGM1");
            var rack = Encyclopedia.WeaponLookup["AGM1_double_compact"];
            var holder = new GameObject("LM50_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var def = Object.Instantiate(original);
            var info = Object.Instantiate(rack.info);
            var wm = Object.Instantiate(rack);
            try
            {
                var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                def.jsonKey = def.name = flight.name = Key;
                def.unitName = info.weaponName = "LM-50 Hornet";
                info.name = "info_" + Key;
                info.shortName = "LM-50";
                Icons.Set(info, "Mafat.icon_lm50.png");
                def.description = info.description = wm.description = Description;
                def.value = Hornet.Price;
                def.mass = Hornet.MassKg;
                def.radarSize = 0.005f;
                def.unitPrefab = info.weaponPrefab = flight;
                info.targetRequirements.minRange = 0;
                info.targetRequirements.maxRange = Hornet.Reach;
                info.targetRequirements.lineOfSight = false;
                info.maxSpeed = Hornet.DiveSpeed;
                info.fireInterval = 1;
                // Next to nothing: the HUD shows its air-to-ground mode, and computer pilots prefer any other weapon in their normal
                // target choice. HornetLaunches launches this one for them.
                info.effectiveness = new RoleIdentity { antiSurface = 0.0001f };
                info.SetCostPerRound(Hornet.Price);
                info.SetMassPerRound(Hornet.MassKg);
                var missile = flight.GetComponent<Missile>();
                missile.definition = def;
                AccessTools.Field(typeof(Missile), "mass").SetValue(missile, Hornet.MassKg);
                AccessTools.Field(typeof(Missile), "flightSound").SetValue(missile, null);
                foreach (var fx in flight.GetComponentsInChildren<ParticleSystem>(true)) fx.gameObject.SetActive(false);
                flight.GetComponent<NetworkIdentity>().PrefabHash = Hash;
                AccessTools.Field(typeof(Missile), "info").SetValue(missile, info);
                var motors = AccessTools.Field(typeof(Missile), "motors");
                motors.SetValue(missile, Array.CreateInstance(motors.FieldType.GetElementType()!, 0));
                Object.DestroyImmediate(flight.GetComponent<OpticalSeeker>());
                flight.AddComponent<HornetSeeker>();
                missile.seekerMode = Missile.SeekerMode.passive;
                var armor = missile.GetArmorProperties();
                armor.pierceArmor = armor.blastArmor = armor.fireArmor = 0;
                var model = new HornetModel(flight);
                wm.prefab = Object.Instantiate(rack.prefab, holder.transform);
                wm.name = wm.jsonKey = wm.prefab.name = MountKey;
                wm.mountName = "LM-50 Hornet x2";
                wm.info = info;
                wm.emptyCost = 0; // 0.3 per round, nothing for the pod
                model.Mount(wm.prefab, info);
                wm.Initialize();
                Def = def;
                mount = wm;
            }
            catch
            {
                Object.Destroy(holder);
                Object.Destroy(def);
                Object.Destroy(wm);
                Object.Destroy(info);
                throw;
            }
        }

        // Blueprinter appends optional aircraft after AfterLoad. No new network entries here.
        public static void CheckCarriers()
        {
            if (registered == null || mount == null || checkedCount == registered.aircraft.Count) return;
            checkedCount = registered.aircraft.Count;
            AddToCarriers(registered, mount, "LM-50");
        }

        /// <summary>The LM-50's aircraft and pylons; the Firefly uses the same ones.</summary>
        internal static void AddToCarriers(Encyclopedia enc, WeaponMount mount, string name)
        {
            foreach (var d in enc.aircraft)
            {
                if (d == null || d.unitPrefab == null || !d.unitPrefab.TryGetComponent<Aircraft>(out var a) || a.weaponManager == null) continue;
                int count = 0;
                foreach (var set in a.weaponManager.hardpointSets)
                {
                    if (set?.weaponOptions == null || set.weaponOptions.Contains(mount)) continue;
                    bool compatible = set.weaponOptions.Any(m => m != null && !m.missileBay &&
                        m.jsonKey is ("AGM1_double" or "AGM1_double_compact" or "AGM1_quad" or "AGM2_6Pod" or
                            "Aryx_LightHeli1_ATGM1_oct" or "Aryx_LightHeli1_RocketPod1_Double" or "bomb_125_double_kukri" or "bomb_125_single_kukri"));
                    if (!Hornet.Fits(d.jsonKey, set.name, compatible) || set.hardpoints.Count == 0 ||
                        set.hardpoints.Any(h => h.transform == null || h.bayDoors?.Length > 0) ||
                        (set.massLimit > 0 && set.massLimit < mount.mass)) continue;
                    set.weaponOptions.Add(mount);
                    count += set.hardpoints.Count;
                }
                if (count > 0) Plugin.Log.LogInfo($"[{name}] {d.unitName}: {count} external pylons");
            }
        }
    }
}
