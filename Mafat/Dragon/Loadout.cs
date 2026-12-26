using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>Dragon: a cargo pallet of six cruise missiles, cloned from the AGM-68, on copies of the cruise-missile bay mounts.</summary>
    internal static class DragonLoadout
    {
        private const string PalletKey = "Mafat_Dragon", MissileKey = "Mafat_DragonMissile";
        private const int PalletHash = 0x5A4D0008, MissileHash = 0x5A4D0009;
        private const string Description = "Cargo pallet of six cruise missiles. Dropped from the cargo bay of a C-75 or MC-260 above 1,000 m. Select up to 6 surface targets: one missile each, and with fewer targets some missiles share. Each missile flies high, then dives. Range grows with the drop height, up to 175 km. If contact is lost it flies to the last known position.";

        private static readonly (int ammo, string from, string key)[] kinds =
        {
            (1, "CruiseMissile1_internal", PalletKey + "_x1"),
            (2, "CruiseMissile1_internalx2", PalletKey + "_x2"),
            (3, "CruiseMissile1_internalx3", PalletKey + "_x3"),
        };

        internal static bool Disabled;
        private static MissileDefinition? palletDef, missileDef;
        private static WeaponInfo? info;
        private static readonly Dictionary<int, WeaponMount> mounts = new Dictionary<int, WeaponMount>();
        private static Encyclopedia? registered;
        private static int checkedVersion;

        public static bool Is(WeaponInfo? i) => info != null && i == info;
        public static bool Is(Missile? m) => m != null && palletDef != null && m.definition == palletDef;
        public static bool IsMissile(Missile? m) => m != null && missileDef != null && m.definition == missileDef;
        public static bool IsOurs(Missile? m) => Is(m) || IsMissile(m);
        public static GameObject? PalletPrefab => registered != null && palletDef != null ? palletDef.unitPrefab : null;
        public static GameObject? MissilePrefab => registered != null && missileDef != null ? missileDef.unitPrefab : null;
        public static WeaponMount? Mount(int ammo) => mounts.TryGetValue(ammo, out var m) ? m : null;

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                if (palletDef != null) __instance.missiles.Remove(palletDef);
                if (missileDef != null) __instance.missiles.Remove(missileDef);
                foreach (var m in mounts.Values) __instance.weaponMounts.Remove(m);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Dragon] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            FireflyLoadout.CheckFree(PalletHash, PalletKey, kinds.Select(k => k.key).ToArray());
            FireflyLoadout.CheckFree(MissileHash, MissileKey);
            if (palletDef == null) Build(enc);
            FireflyLoadout.Add(enc, "Dragon", palletDef!, kinds.Select(k => mounts[k.ammo]).ToArray());
            enc.missiles.Add(missileDef!);
            Encyclopedia.Lookup.Add(missileDef!.jsonKey, missileDef!);
            ((INetworkDefinition)missileDef!).LookupIndex = enc.IndexLookup.Count;
            enc.IndexLookup.Add(missileDef!);
            registered = enc;
            checkedVersion = -1;
            CheckCarriers();
        }

        private static MissileDefinition FindMissile(Encyclopedia enc, params string[] keys)
        {
            foreach (var key in keys)
            {
                var found = enc.missiles.FirstOrDefault(m => m.jsonKey == key);
                if (found != null) return found;
            }
            throw new InvalidOperationException("Missing missile " + keys[0]);
        }

        private static void Build(Encyclopedia enc)
        {
            var original = FindMissile(enc, "AGM_heavy");
            var like = original.unitPrefab.GetComponent<MeshRenderer>() ?? original.unitPrefab.GetComponentInChildren<MeshRenderer>(true)
                ?? throw new InvalidOperationException("AGM-68 has no renderer to copy");
            DragonModel.Load(like);

            var holder = new GameObject("Dragon_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                palletDef = MakeRound(original, holder, made, PalletKey, "Dragon", PalletHash, Dragon.PalletKg, Dragon.Price, 0f, 0f, false, true);
                missileDef = MakeRound(original, holder, made, MissileKey, "Dragon missile", MissileHash, Dragon.MissileKg, 1f, Dragon.Blast, Dragon.Pierce, true, false);
                info = palletDef.unitPrefab.GetComponent<Missile>().GetWeaponInfo();

                var built = new Dictionary<int, WeaponMount>();
                foreach (var (ammo, from, key) in kinds)
                {
                    var source = Encyclopedia.WeaponLookup[from];
                    var wm = Object.Instantiate(source);
                    made.Add(wm);
                    wm.prefab = Object.Instantiate(source.prefab, holder.transform);
                    wm.name = wm.jsonKey = wm.prefab.name = key;
                    wm.mountName = ammo > 1 ? $"Dragon x{ammo}" : "Dragon";
                    wm.description = Description;
                    wm.info = info;
                    wm.emptyCost = 0;
                    wm.emptyMass = 0;
                    wm.Cargo = false;
                    wm.missileBay = true;
                    wm.sortWeapons = false;
                    Mount(wm.prefab, info!, ammo);
                    wm.Initialize();
                    if (wm.ammo != ammo) throw new InvalidOperationException($"{key}: ammo {wm.ammo}");
                    built[ammo] = wm;
                }
                foreach (var kv in built) mounts[kv.Key] = kv.Value;
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                palletDef = missileDef = null;
                info = null;
                mounts.Clear();
                throw;
            }
        }

        private static MissileDefinition MakeRound(MissileDefinition original, GameObject holder, List<Object> made,
            string key, string name, int hash, float mass, float price, float blast, float pierce, bool armed, bool pallet)
        {
            var d = Object.Instantiate(original);
            made.Add(d);
            var i = Object.Instantiate(original.unitPrefab.GetComponent<Missile>().GetWeaponInfo());
            made.Add(i);
            var flight = Object.Instantiate(original.unitPrefab, holder.transform);
            d.jsonKey = d.name = flight.name = key;
            d.unitName = i.weaponName = i.shortName = name;
            i.name = "info_" + key;
            if (pallet) Icons.Set(i, "Mafat.icon_dragon.png");
            d.description = i.description = Description;
            d.value = price;
            d.mass = mass;
            d.radarSize = pallet ? 0.2f : 0.04f;
            d.unitPrefab = i.weaponPrefab = flight;
            i.targetRequirements.minRange = Dragon.MinReach;
            i.targetRequirements.maxRange = Dragon.Reach;
            i.targetRequirements.lineOfSight = false;
            i.targetRequirements.maxSpeed = 80f;
            i.maxSpeed = Dragon.DiveSpeed;
            i.fireInterval = 2f;
            i.bomb = i.glideBomb = false;
            i.missile = true;
            i.laserGuided = false;
            i.overHorizon = true;
            i.cargo = i.mountedUnit = false;
            i.pierceDamage = pierce;
            i.blastDamage = blast;
            i.effectiveness = new RoleIdentity { antiSurface = 0.0001f };
            i.SetCostPerRound(price);
            i.SetMassPerRound(mass);
            var missile = flight.GetComponent<Missile>();
            missile.definition = d;
            AccessTools.Field(typeof(Missile), "mass").SetValue(missile, mass);
            AccessTools.Field(typeof(Missile), "info").SetValue(missile, i);
            AccessTools.Field(typeof(Missile), "blastYield").SetValue(missile, blast);
            AccessTools.Field(typeof(Missile), "pierceDamage").SetValue(missile, pierce);
            AccessTools.Field(typeof(Missile), "impactFuse").SetValue(missile, armed);
            var motors = AccessTools.Field(typeof(Missile), "motors");
            motors.SetValue(missile, Array.CreateInstance(motors.FieldType.GetElementType()!, 0));
            flight.GetComponent<NetworkIdentity>().PrefabHash = hash;
            foreach (var seeker in flight.GetComponents<MissileSeeker>())
                Object.DestroyImmediate(seeker);
            if (pallet)
            {
                var s = flight.AddComponent<DragonPalletSeeker>();
                s.triggerMissileWarning = false;
                DragonModel.ShowPallet(flight, true);
            }
            else
            {
                flight.AddComponent<DragonSeeker>();
                DragonModel.ShowMissile(flight, false);
            }
            missile.seekerMode = Missile.SeekerMode.passive;
            return d;
        }

        private static readonly AccessTools.FieldRef<MountedMissile, MountedMissile.RailDirection> railDir =
            AccessTools.FieldRefAccess<MountedMissile, MountedMissile.RailDirection>("railDirection");
        private static readonly AccessTools.FieldRef<MountedMissile, float> railLength =
            AccessTools.FieldRefAccess<MountedMissile, float>("railLength");
        private static readonly AccessTools.FieldRef<MountedMissile, float> railSpeed =
            AccessTools.FieldRefAccess<MountedMissile, float>("railSpeed");
        private static readonly AccessTools.FieldRef<MountedMissile, float> railDelay =
            AccessTools.FieldRefAccess<MountedMissile, float>("railDelay");

        private static void Mount(GameObject root, WeaponInfo weapon, int ammo)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (rounds.Length != ammo) throw new InvalidOperationException($"Expected {ammo} Dragon pallets, found {rounds.Length}");
            for (int i = 0; i < rounds.Length; i++)
            {
                var round = rounds[i];
                round.info = weapon;
                round.transform.localPosition = new Vector3(0f, Dragon.Hang, Dragon.PalletZ(ammo, i));
                round.transform.localRotation = Quaternion.identity;
                round.priority = i; // the lowest leaves first: the rearmost
                railDir(round) = MountedMissile.RailDirection.Backward;
                railLength(round) = Dragon.RailOf(i);
                railSpeed(round) = Dragon.RailSpeed;
                railDelay(round) = Dragon.DoorWait;
                DragonModel.ShowPallet(round.gameObject, true);
            }
        }

        public static void CheckCarriers()
        {
            if (registered == null || mounts.Count == 0 || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            foreach (var (d, a) in Carriers.All(registered))
            {
                var sets = a.weaponManager.hardpointSets;
                if (sets.Any(s => s?.weaponOptions != null && s.weaponOptions.Any(m => m != null && Is(m.info)))) continue;
                int bays = sets.Count(s => s != null && Dragon.Fits(d.jsonKey, s.name));
                if (bays == 0) continue;
                int perBay = Dragon.Pallets(d.jsonKey, bays);
                var mount = Mount(perBay);
                if (mount == null) continue;
                int added = 0;
                foreach (var set in sets)
                {
                    if (set?.weaponOptions == null || !Dragon.Fits(d.jsonKey, set.name) || set.hardpoints.Count == 0) continue;
                    if (set.massLimit > 0 && set.massLimit < mount.mass)
                    {
                        Plugin.Log.LogWarning($"[Dragon] {d.unitName} {set.name}: mass limit {set.massLimit} kg is below {mount.mass}");
                        continue;
                    }
                    if (!set.weaponOptions.Contains(mount)) set.weaponOptions.Add(mount);
                    added++;
                }
                if (added > 0) Plugin.Log.LogInfo($"[Dragon] {d.unitName}: {added} cargo bay(s), {perBay} pallet(s) each");
            }
        }

        [HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.AttachToHardpoint))]
        private static class Sit
        {
            // Before the game notes the place: a rearmed pallet goes back to that one.
            private static void Prefix(MountedMissile __instance, Aircraft aircraft)
            {
                if (!Is(__instance.info) || aircraft == null || aircraft.definition == null) return;
                var at = __instance.transform.localPosition;
                at.y = Dragon.HangOn(aircraft.definition.jsonKey);
                __instance.transform.localPosition = at;
            }
        }

        /// <summary>The MC-260 closes its ramp after 5 s, before the pallet is out: hold it open.</summary>
        [HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.Fire))]
        private static class Ramp
        {
            private static readonly AccessTools.FieldRef<Weapon, Hardpoint> hardpoint =
                AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");

            private static void Postfix(MountedMissile __instance, Unit owner)
            {
                if (!Is(__instance.info)) return;
                DragonLaunches.Leaving(owner, __instance.priority);
                var at = hardpoint(__instance);
                if (at?.bayDoors == null) return;
                float open = Mathf.Max(Dragon.DoorOpenFor(__instance.priority), at.doorOpenDuration);
                foreach (var door in at.bayDoors)
                    if (door != null) door.OpenDoor(open);
            }
        }

        /// <summary>
        /// No standard loadout fits: the game picks for every slot at random among what is not cargo.
        /// In the cargo bay that is only the Dragon, so without this all of them would carry it.
        /// </summary>
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons))]
        private static class ComputerRandom
        {
            private static void Postfix(WeaponManager __instance, Loadout __result)
            {
                if (__result == null || registered == null) return;
                var sets = __instance.hardpointSets;
                bool take = UnityEngine.Random.value < Dragon.AiShare;
                for (int i = 0; i < sets.Length && i < __result.mounts.Count; i++)
                {
                    var ours = sets[i].weaponOptions.Find(m => m != null && Is(m.info));
                    if (ours == null || __result.mounts[i].WeaponMount != ours) continue;
                    if (take) Clear(sets, i, __result);
                    else __result.mounts[i] = Loadout.Mount.Empty;
                }
            }
        }

        /// <summary>Empties the slots that can't be used together with this one.</summary>
        private static void Clear(HardpointSet[] sets, int i, Loadout loadout)
        {
            for (int j = 0; j < sets.Length; j++)
                if (j != i && sets[i].precludingHardpointSets != null && sets[i].precludingHardpointSets.Contains((byte)j))
                    loadout.mounts[j] = Loadout.Mount.Empty;
        }

        /// <summary>About one in four computer C-75s and MC-260s takes Dragons in the cargo bay.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            [HarmonyPriority(-3)]
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (Disabled || registered == null || UnityEngine.Random.value >= Dragon.AiShare) return;
                var par = definition.aircraftParameters;
                var from = __result?.loadout ?? par.DefaultPlayerLoadout;
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                if (from == null || from.mounts.Count != sets.Length) return;
                var changed = from.Clone();
                bool any = false;
                for (int i = 0; i < sets.Length; i++)
                {
                    var ours = sets[i].weaponOptions.Find(m => m != null && Is(m.info));
                    if (ours == null || (hq != null && hq.restrictedWeapons.Contains(ours.name))) continue;
                    Clear(sets, i, changed);
                    changed.mounts[i] = new Loadout.Mount(ours);
                    any = true;
                }
                if (!any) return;
                __result = new StandardLoadout { Name = __result?.Name ?? "", FuelRatio = __result?.FuelRatio ?? par.DefaultFuelLevel, loadout = changed };
            }
        }
    }
}
