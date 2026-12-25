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
    /// <summary>Derby-LR: a clone of the AAM-36 Scimitar with its radar seeker, so launch, HUD and computer pilots work the game's own way.</summary>
    internal static class DerbyLoadout
    {
        private const string Key = "Mafat_DerbyLR", Name = "Derby-LR";
        private const int Hash = 0x5A4D0007;
        private const string Description = "Heavy long-range air-to-air missile with an active radar seeker, for aircraft up to 120 km away. The first boost brings it up to speed; the second waits until it gets slow or comes close to the target. Same warhead as the AAM-36.";

        private static readonly (DerbySlot slot, string from, string key)[] kinds =
        {
            // Order matters: it is the order of the network indices.
            (DerbySlot.Pylon, "AAM4_single", Key + "_single"),
            (DerbySlot.FrontBay, "AAM4_double_internal", Key + "_bay_front"),
            (DerbySlot.RearBay, "AAM4_double_internal", Key + "_bay_rear")
        };

        internal static bool Disabled;
        private static MissileDefinition? def;
        private static readonly Dictionary<DerbySlot, WeaponMount> mounts = new Dictionary<DerbySlot, WeaponMount>();
        private static Encyclopedia? registered;
        private static int checkedVersion;
        public static bool Is(Missile? m) => m != null && def != null && m.definition == def;
        private static bool Is(WeaponMount? m) => m != null && mounts.ContainsValue(m);

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                if (def != null) __instance.missiles.Remove(def);
                foreach (var m in mounts.Values) __instance.weaponMounts.Remove(m);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Derby-LR] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            FireflyLoadout.CheckFree(Hash, Key, kinds.Select(k => k.key).ToArray());
            if (def == null) Build(enc);
            FireflyLoadout.Add(enc, Name, def!, kinds.Select(k => mounts[k.slot]).ToArray());
            registered = enc;
            checkedVersion = -1;
            CheckCarriers();
        }

        private static void Build(Encyclopedia enc)
        {
            var original = enc.missiles.Single(m => m.jsonKey == "AAM4");
            var like = original.unitPrefab.GetComponent<MeshRenderer>() ?? throw new InvalidOperationException("AAM-36 has no renderer to copy");
            DerbyModel.Load(like);

            var holder = new GameObject("DerbyLR_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                var d = Object.Instantiate(original);
                made.Add(d);
                var i = Object.Instantiate(Encyclopedia.WeaponLookup["AAM4_single"].info);
                made.Add(i);
                var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                d.jsonKey = d.name = flight.name = Key;
                d.unitName = i.weaponName = i.shortName = Name;
                i.name = "info_" + Key;
                Icons.Set(i, "Mafat.icon_derby.png");
                d.description = i.description = Description;
                d.value = Derby.Price;
                d.mass = Derby.MassKg;
                d.length = Derby.LengthM;
                d.radarSize = 0.015f; // the AAM-36 has 0.01
                d.unitPrefab = i.weaponPrefab = flight;
                i.targetRequirements.maxRange = Derby.Reach;
                i.SetCostPerRound(Derby.Price);
                i.SetMassPerRound(Derby.MassKg);

                var missile = flight.GetComponent<Missile>();
                missile.definition = d;
                Set(missile, "info", i);
                Set(missile, "mass", Derby.MassKg);
                Set(missile, "finArea", Derby.FinArea);
                Set(missile, "gLimit", Derby.GLimit);
                Set(missile, "maxTurnRate", Derby.TurnRate);
                var drag = new AnimationCurve(((AnimationCurve)AccessTools.Field(typeof(Missile), "dragCurve").GetValue(missile)).keys);
                var straight = drag.keys[0];
                straight.value = Derby.ZeroLiftDrag;
                drag.MoveKey(0, straight);
                Set(missile, "dragCurve", drag);
                DerbyModel.Motors(missile);
                DerbyModel.Show(flight);
                flight.AddComponent<DerbyBooster>();
                flight.GetComponent<NetworkIdentity>().PrefabHash = Hash;

                foreach (var (slot, from, key) in kinds)
                {
                    var source = Encyclopedia.WeaponLookup[from];
                    var wm = Object.Instantiate(source);
                    made.Add(wm);
                    wm.prefab = Object.Instantiate(source.prefab, holder.transform);
                    wm.name = wm.jsonKey = wm.prefab.name = key;
                    wm.mountName = Name;
                    wm.description = Description;
                    wm.info = i;
                    wm.emptyCost = 0; // the Scimitar's pylon costs $0.02m: the price is 2.5 each, everywhere
                    if (slot == DerbySlot.Pylon)
                    {
                        wm.drag *= 1.5f;
                        wm.RCS *= 1.5f;
                    }
                    DerbyModel.Mount(wm.prefab, i, slot);
                    wm.Initialize();
                    if (wm.ammo != (slot == DerbySlot.Pylon ? 1 : 2)) throw new InvalidOperationException($"{key}: ammo {wm.ammo}");
                    mounts[slot] = wm;
                }
                def = d;
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                mounts.Clear();
                throw;
            }
        }

        private static void Set(Missile m, string field, object value) => AccessTools.Field(typeof(Missile), field).SetValue(m, value);

        public static void CheckCarriers()
        {
            if (registered == null || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            foreach (var (d, a) in Carriers.All(registered))
            {
                int count = 0;
                var sets = a.weaponManager.hardpointSets;
                bool mod = !ModFit.IsBase(d.jsonKey);
                if (mod && (Carriers.IsHelicopter(a) || sets.Any(s => s?.weaponOptions != null && s.weaponOptions.Any(Is)))) continue; // "any": done before
                int pick = mod ? ModFit.Derby(Carriers.Facts(a)) : -1;
                if (mod && pick < 0) Plugin.Log.LogInfo($"[Derby-LR] {d.unitName}: no fitting pylons");
                for (int i = 0; i < sets.Length; i++)
                {
                    var set = sets[i];
                    if (set?.weaponOptions == null) continue;
                    var slot = !mod ? Derby.Slot(d.jsonKey, set.name) : i == pick ? DerbySlot.Pylon : DerbySlot.None;
                    if (slot == DerbySlot.None) continue;
                    bool pylon = slot == DerbySlot.Pylon;
                    if (set.hardpoints.Count != (pylon ? 2 : 1) || set.hardpoints.Any(h => h.transform == null || h.bayDoors?.Length > 0 == pylon))
                    {
                        Plugin.Log.LogWarning($"[Derby-LR] {d.unitName} {set.name}: not as expected, left out");
                        continue;
                    }
                    var mount = mounts[slot];
                    if (!set.weaponOptions.Contains(mount)) set.weaponOptions.Add(mount);
                    count += pylon ? 2 : mount.ammo;
                }
                if (count > 0) Plugin.Log.LogInfo($"[Derby-LR] {d.unitName}: up to {count}");
            }
        }

        /// <summary>About one in four computer aircraft that can carry it takes a pair: both wing pylons, or one bay of the Alkyon.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            // After the Popeye and the Caracal (Priority.Last is 0; Harmony reads -1 as "not set"), so that what they took stays.
            [HarmonyPriority(-2)]
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (Disabled || registered == null || UnityEngine.Random.value >= Derby.AiShare) return;
                var par = definition.aircraftParameters;
                var from = __result?.loadout ?? par.DefaultPlayerLoadout; // null: the game uses the default one
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                if (from == null || from.mounts.Count != sets.Length) return;
                var now = from.mounts;
                var armed = now.Select(Armed).ToArray();
                for (int i = 0; i < sets.Length; i++)
                {
                    if (now[i].MountType != MountType.Weapon) continue;
                    var ours = sets[i].weaponOptions.Find(Is);
                    if (ours == null || (hq != null && hq.restrictedWeapons.Contains(ours.name))) continue;
                    var old = now[i].WeaponMount;
                    if (CaracalLoadout.Is(old) || PopeyeLoadout.Is(old) || (old.info != null && old.info.nuclear)) continue;
                    if (!Pod.AiCanSpare(armed, new[] { i })) continue; // keeps something for its own job
                    var changed = from.Clone();
                    changed.mounts[i] = new Loadout.Mount(ours);
                    __result = new StandardLoadout { Name = __result?.Name ?? "", FuelRatio = __result?.FuelRatio ?? par.DefaultFuelLevel, loadout = changed };
                    return;
                }
            }

            private static bool Armed(Loadout.Mount m)
            {
                if (m.MountType != MountType.Weapon || m.WeaponMount.info == null || m.WeaponMount.info.gun) return false;
                var e = m.WeaponMount.info.effectiveness;
                return Mathf.Max(e.antiAir, e.antiSurface, e.antiRadar) > 0.001f;
            }
        }
    }
}
