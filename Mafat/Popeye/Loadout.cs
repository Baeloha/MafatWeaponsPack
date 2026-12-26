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
    /// <summary>Popeye-HE and Popeye-BB: clones of the AGM-68, hung on copies of the Auger's pylon mount.</summary>
    internal static class PopeyeLoadout
    {
        internal sealed class Kind
        {
            public string Key = "", MountKey = "", Name = "", Icon = "", Description = "";
            public int Hash;
            public bool Bunker;
            public MissileDefinition? Def;
            public WeaponInfo? Info;
            public WeaponMount? Mount;
        }

        // Order matters: it is the order of the network indices.
        internal static readonly Kind[] Kinds =
        {
            new Kind
            {
                Key = "Mafat_PopeyeHE", MountKey = "Mafat_PopeyeHE_mount", Name = "Popeye-HE", Icon = "Mafat.icon_popeye_he.png",
                Hash = 0x5A4D0005, Bunker = false,
                Description = "Long-range strike missile with a large blast warhead, about as strong as a GPO-500. Fire and forget at a surface target within 45 km at sea level. The range grows with height, to 90 km from 10,000 m. Minimum range 7.5 km. No line of sight needed. Climbs high, then dives steeply. If contact is lost it flies to the last known position."
            },
            new Kind
            {
                Key = "Mafat_PopeyeBB", MountKey = "Mafat_PopeyeBB_mount", Name = "Popeye-BB", Icon = "Mafat.icon_popeye_bb.png",
                Hash = 0x5A4D0006, Bunker = true,
                Description = "Long-range bunker-busting missile, with the Auger's penetration and a smaller blast than Popeye-HE. Fire and forget at a surface target within 45 km at sea level. The range grows with height, to 90 km from 10,000 m. Minimum range 7.5 km. No line of sight needed. Climbs high, then dives steeply. If contact is lost it flies to the last known position."
            }
        };

        internal static bool Disabled;
        private static Encyclopedia? registered;
        private static int checkedVersion;

        public static bool Is(WeaponInfo? info) => info != null && Kinds.Any(k => k.Info == info);
        public static bool Is(Missile missile) => Kinds.Any(k => k.Def != null && missile.definition == k.Def);
        public static bool Is(WeaponMount? mount) => mount != null && Kinds.Any(k => k.Mount == mount);
        public static Kind? Of(WeaponInfo info) => Kinds.FirstOrDefault(k => k.Info == info);
        public static Kind? Of(Missile missile) => Kinds.FirstOrDefault(k => k.Def != null && missile.definition == k.Def);

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                foreach (var k in Kinds)
                {
                    if (k.Def != null) __instance.missiles.Remove(k.Def);
                    if (k.Mount != null) __instance.weaponMounts.Remove(k.Mount);
                }
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Popeye] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            foreach (var k in Kinds) FireflyLoadout.CheckFree(k.Hash, k.Key, k.MountKey);
            if (Kinds[0].Def == null) Build(enc);
            foreach (var k in Kinds) FireflyLoadout.Add(enc, k.Name, k.Def!, k.Mount!);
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
            var pylon = Encyclopedia.WeaponLookup["bomb_penetrator1_mount"];
            var heBomb = Encyclopedia.WeaponLookup["bomb_500_single"].info;
            var bbBomb = pylon.info;
            var heRound = FindMissile(enc, "bomb500", "bomb_500").unitPrefab.GetComponent<Missile>();
            var bbRound = FindMissile(enc, "bomb_penetrator1").unitPrefab.GetComponent<Missile>();
            var like = original.unitPrefab.GetComponent<MeshRenderer>() ?? original.unitPrefab.GetComponentInChildren<MeshRenderer>(true)
                ?? throw new InvalidOperationException("AGM-68 has no renderer to copy");
            PopeyeModel.Load(like);

            var holder = new GameObject("Popeye_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                float heBlast = BlastYield(heRound), hePierce = Pierce(heRound);
                float bbPierce = Pierce(bbRound);
                foreach (var k in Kinds)
                {
                    var d = Object.Instantiate(original);
                    made.Add(d);
                    var i = Object.Instantiate(original.unitPrefab.GetComponent<Missile>().GetWeaponInfo());
                    made.Add(i);
                    var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                    d.jsonKey = d.name = flight.name = k.Key;
                    d.unitName = i.weaponName = i.shortName = k.Name;
                    i.name = "info_" + k.Key;
                    Icons.Set(i, k.Icon);
                    d.description = i.description = k.Description;
                    d.value = Popeye.Price;
                    d.mass = Popeye.MassKg;
                    d.radarSize = 0.05f;
                    d.unitPrefab = i.weaponPrefab = flight;
                    i.targetRequirements.minRange = Popeye.MinReach; // the HUD says TOO CLOSE below it
                    i.targetRequirements.maxRange = Popeye.Reach;
                    i.targetRequirements.lineOfSight = false;
                    i.targetRequirements.maxSpeed = 80f;
                    i.maxSpeed = Popeye.DiveSpeed;
                    i.fireInterval = 1;
                    i.bomb = i.glideBomb = false;
                    i.missile = true;
                    i.laserGuided = false;
                    i.overHorizon = true;
                    i.pierceDamage = k.Bunker ? bbBomb.pierceDamage : heBomb.pierceDamage;
                    i.blastDamage = Popeye.Blast(k.Bunker, heBomb.blastDamage);
                    i.armorTierEffectiveness = k.Bunker ? bbBomb.armorTierEffectiveness : heBomb.armorTierEffectiveness;
                    i.pK = heBomb.pK;
                    // Next to nothing: computer pilots fire it from our own launch, like the other custom rounds.
                    i.effectiveness = new RoleIdentity { antiSurface = 0.0001f };
                    i.SetCostPerRound(Popeye.Price);
                    i.SetMassPerRound(Popeye.MassKg);
                    var missile = flight.GetComponent<Missile>();
                    missile.definition = d;
                    AccessTools.Field(typeof(Missile), "mass").SetValue(missile, Popeye.MassKg);
                    AccessTools.Field(typeof(Missile), "info").SetValue(missile, i);
                    AccessTools.Field(typeof(Missile), "blastYield").SetValue(missile, Popeye.Blast(k.Bunker, heBlast));
                    AccessTools.Field(typeof(Missile), "pierceDamage").SetValue(missile, k.Bunker ? bbPierce : hePierce);
                    AccessTools.Field(typeof(Missile), "impactFuse").SetValue(missile, true);
                    var motors = AccessTools.Field(typeof(Missile), "motors");
                    motors.SetValue(missile, Array.CreateInstance(motors.FieldType.GetElementType()!, 0));
                    flight.GetComponent<NetworkIdentity>().PrefabHash = k.Hash;
                    var optical = flight.GetComponent<OpticalSeeker>();
                    if (optical != null) Object.DestroyImmediate(optical);
                    var bombSeeker = flight.GetComponent<OpticalSeekerBomb>();
                    if (bombSeeker != null) Object.DestroyImmediate(bombSeeker);
                    flight.AddComponent<PopeyeSeeker>();
                    missile.seekerMode = Missile.SeekerMode.passive;
                    PopeyeModel.Show(flight, k.Bunker);

                    var wm = Object.Instantiate(pylon);
                    made.Add(wm);
                    wm.prefab = Object.Instantiate(pylon.prefab, holder.transform);
                    wm.name = wm.jsonKey = wm.prefab.name = k.MountKey;
                    wm.mountName = k.Name;
                    wm.description = k.Description;
                    wm.info = i;
                    wm.emptyCost = 0;
                    wm.emptyMass = 0; // the round weighs 1,125 kg; an own weight here would count twice and stay after the launch
                    PopeyeModel.Mount(wm.prefab, i, k.Bunker);
                    wm.Initialize();
                    if (wm.ammo != 1) throw new InvalidOperationException(k.MountKey + ": ammo " + wm.ammo);
                    k.Def = d;
                    k.Info = i;
                    k.Mount = wm;
                }
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                foreach (var k in Kinds) { k.Def = null; k.Info = null; k.Mount = null; }
                throw;
            }
        }

        private static float BlastYield(Missile m) => (float)AccessTools.Field(typeof(Missile), "blastYield").GetValue(m);
        private static float Pierce(Missile m) => (float)AccessTools.Field(typeof(Missile), "pierceDamage").GetValue(m);

        public static void CheckCarriers()
        {
            if (registered == null || Kinds[0].Mount == null || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            foreach (var (d, a) in Carriers.All(registered))
            {
                int count = 0;
                var sets = a.weaponManager.hardpointSets;
                bool mod = !ModFit.IsBase(d.jsonKey);
                if (mod && (Carriers.IsHelicopter(a) || sets.Any(s => s?.weaponOptions != null && s.weaponOptions.Any(Is)))) continue; // "any": done before
                int pick = mod ? ModFit.Popeye(Carriers.Facts(a)) : -1;
                if (mod && pick < 0) Plugin.Log.LogInfo($"[Popeye] {d.unitName}: no fitting pylons");
                for (int i = 0; i < sets.Length; i++)
                {
                    var set = sets[i];
                    if (set?.weaponOptions == null || !(mod ? i == pick : Popeye.Fits(d.jsonKey, set.name))) continue;
                    if (set.hardpoints.Count != 2 || set.hardpoints.Any(h => h.transform == null || h.bayDoors?.Length > 0)) continue;
                    foreach (var k in Kinds)
                    {
                        if (set.weaponOptions.Contains(k.Mount!)) continue;
                        if (set.massLimit > 0 && set.massLimit < k.Mount!.mass)
                        {
                            Plugin.Log.LogWarning($"[Popeye] {d.unitName} {set.name}: mass limit {set.massLimit} kg is below {Popeye.MassKg}");
                            continue;
                        }
                        set.weaponOptions.Add(k.Mount!);
                    }
                    count += set.hardpoints.Count;
                }
                if (count > 0) Plugin.Log.LogInfo($"[Popeye] {d.unitName}: {count} wing pylons");
            }
        }

        /// <summary>About one in four computer jets that can carry it takes a pair, HE or BB.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (Disabled || registered == null || UnityEngine.Random.value >= Popeye.AiShare) return;
                var par = definition.aircraftParameters;
                var from = __result?.loadout ?? par.DefaultPlayerLoadout;
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                if (from == null || from.mounts.Count != sets.Length) return;
                var now = from.mounts;
                var armed = now.Select(Armed).ToArray();
                var pick = Kinds[UnityEngine.Random.value < 0.5f ? 0 : 1];
                for (int i = 0; i < sets.Length; i++)
                {
                    var ours = sets[i].weaponOptions.Find(m => m == pick.Mount);
                    if (ours == null || (hq != null && hq.restrictedWeapons.Contains(ours.name))) continue;
                    if (now[i].MountType == MountType.Empty) continue;
                    if (now[i].MountType == MountType.Cargo || Nuclear(now[i]) || !Pod.AiCanSpare(armed, new[] { i })) continue;
                    var changed = from.Clone();
                    changed.mounts[i] = new Loadout.Mount(ours);
                    __result = new StandardLoadout { Name = __result?.Name ?? "", FuelRatio = __result?.FuelRatio ?? par.DefaultFuelLevel, loadout = changed };
                    return;
                }
            }

            private static bool Nuclear(Loadout.Mount m) => m.WeaponMount != null && m.WeaponMount.info != null && m.WeaponMount.info.nuclear;

            private static bool Armed(Loadout.Mount m)
            {
                if (m.MountType != MountType.Weapon || m.WeaponMount.info == null || m.WeaponMount.info.gun) return false;
                var e = m.WeaponMount.info.effectiveness;
                return Mathf.Max(e.antiAir, e.antiSurface, e.antiRadar) > 0.001f;
            }
        }
    }
}
