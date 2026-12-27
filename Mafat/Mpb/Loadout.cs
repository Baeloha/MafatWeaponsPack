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
    /// <summary>
    /// MPB-1000, a clone of the GPO-500, and MPB-1000G, a clone of the PAB-250LR. Both keep the game's own seekers, so release, HUD, moving
    /// targets and computer pilots work the game's own way.
    /// </summary>
    internal static class MpbLoadout
    {
        private sealed class Kind
        {
            public string Key = "", Name = "", Icon = "", From = "", Description = "";
            public int Hash;
            public bool Glide;
            public MissileDefinition? Def;
            public readonly Dictionary<MpbSlot, WeaponMount> Mounts = new Dictionary<MpbSlot, WeaponMount>();
            public string MountKey(MpbSlot slot) => $"{Key}_{slot.ToString().ToLowerInvariant()}";
        }

        private static readonly Kind[] kinds =
        {
            new Kind
            {
                Key = "Mafat_MPB1000", Name = "MPB-1000", Icon = "Mafat.icon_mpb1000.png", From = "bomb500", Hash = 0x5A4D000A,
                Description = "Optically guided 1-ton general purpose bomb with four times the blast of the PAB-250, against large buildings, ships and groups of vehicles."
            },
            new Kind
            {
                Key = "Mafat_MPB1000G", Name = "MPB-1000G", Icon = "Mafat.icon_mpb1000g.png", From = "bomb_250_glide", Hash = 0x5A4D000B, Glide = true,
                Description = "The MPB-1000 with a wing kit that opens after release. Glides about 18 km from 1,000 m, 34 km from 3,000 m, 42 km from 5,000 m and 50 km from 10,000 m."
            }
        };

        // Order matters: it is the order of the network indices.
        private static readonly (MpbSlot slot, string from)[] mounts =
        {
            (MpbSlot.Pylon, "bomb_penetrator1_mount"),
            (MpbSlot.Stack, "bomb_500_internalx4_stack"),
            (MpbSlot.Flat, "bomb_500_internalx4_flat"),
            (MpbSlot.Pair, "bomb_penetrator1_internalx2")
        };

        internal static bool Disabled;
        private static Encyclopedia? registered;
        private static int checkedVersion;

        public static bool Is(Missile? m) => m != null && m.definition != null && kinds.Any(k => k.Def == m.definition);
        public static bool IsGlide(Missile m) => m.definition == kinds[1].Def;
        private static bool Is(WeaponMount? m) => m != null && kinds.Any(k => k.Mounts.ContainsValue(m));

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class Load
        {
            private static void Prefix(Encyclopedia __instance)
            {
                registered = null;
                foreach (var k in kinds)
                {
                    if (k.Def != null) __instance.missiles.Remove(k.Def);
                    foreach (var m in k.Mounts.Values) __instance.weaponMounts.Remove(m);
                }
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[MPB-1000] Registration failed: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            foreach (var k in kinds) FireflyLoadout.CheckFree(k.Hash, k.Key, mounts.Select(m => k.MountKey(m.slot)).ToArray());
            if (kinds[0].Def == null) Build(enc);
            foreach (var k in kinds) FireflyLoadout.Add(enc, k.Name, k.Def!, mounts.Select(m => k.Mounts[m.slot]).ToArray());
            registered = enc;
            checkedVersion = -1;
            CheckCarriers();
        }

        private static void Build(Encyclopedia enc)
        {
            var big = enc.missiles.Single(m => m.jsonKey == "bomb500").unitPrefab;
            MpbModel.Load(big.GetComponent<MeshRenderer>() ?? throw new InvalidOperationException("GPO-500 has no renderer to copy"));

            var holder = new GameObject("MPB_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                foreach (var k in kinds)
                {
                    var original = enc.missiles.Single(m => m.jsonKey == k.From);
                    var d = Object.Instantiate(original);
                    made.Add(d);
                    var i = Object.Instantiate(original.unitPrefab.GetComponent<Missile>().GetWeaponInfo());
                    made.Add(i);
                    var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                    float price = k.Glide ? Mpb.GlidePrice : Mpb.Price;
                    d.jsonKey = d.name = flight.name = k.Key;
                    d.unitName = i.weaponName = i.shortName = k.Name;
                    i.name = "info_" + k.Key;
                    Icons.Set(i, k.Icon);
                    d.description = i.description = k.Description;
                    d.value = price;
                    d.mass = Mpb.MassKg;
                    d.length = k.Glide ? Mpb.GlideLength : Mpb.Length;
                    d.width = d.height = Mpb.Radius * 2;
                    d.spawnOffset = new Vector3(0, Mpb.Radius, 0);
                    d.visibleRange = 3500f; // the Auger's
                    d.radarSize = 0.2f;
                    d.unitPrefab = i.weaponPrefab = flight;
                    i.pierceDamage = 700f;  // what the game writes next to the GPO-500's real 500
                    i.blastDamage = 1000f;  // and twice its 500, like the real blast
                    i.pK = 4f;              // the Auger's: how many bombs a computer pilot counts for a target
                    i.armorTierEffectiveness = 8f; // the GPO-500's, like its pierce
                    if (k.Glide)
                    {
                        i.targetRequirements.minRange = Mpb.MinReach;
                        i.targetRequirements.maxRange = Mpb.Reach;
                    }
                    i.SetCostPerRound(price);
                    i.SetMassPerRound(Mpb.MassKg);

                    var missile = flight.GetComponent<Missile>();
                    missile.definition = d;
                    Set(missile, "info", i);
                    Set(missile, "mass", Mpb.MassKg);
                    Set(missile, "blastYield", Mpb.Blast);
                    Set(missile, "pierceDamage", Mpb.Pierce);
                    Set(missile, "finArea", k.Glide ? Mpb.GlideFinArea : Mpb.FinArea);
                    if (k.Glide)
                    {
                        Brake(missile, 5000, 250); // set again at every release
                        var seeker = flight.GetComponent<OpticalSeeker>() ?? throw new InvalidOperationException("PAB-250LR has another seeker");
                        AccessTools.Field(typeof(OpticalSeeker), "loftAmount").SetValue(seeker, Mpb.Loft);
                        BigExplosion(big.GetComponent<Missile>(), missile);
                    }
                    MpbModel.Flight(flight, k.Glide);
                    flight.GetComponent<NetworkIdentity>().PrefabHash = k.Hash;

                    foreach (var (slot, from) in mounts)
                    {
                        var source = Encyclopedia.WeaponLookup[from];
                        var wm = Object.Instantiate(source);
                        made.Add(wm);
                        wm.prefab = Object.Instantiate(source.prefab, holder.transform);
                        wm.name = wm.jsonKey = wm.prefab.name = k.MountKey(slot);
                        wm.mountName = k.Name;
                        wm.description = k.Description;
                        wm.info = i;
                        wm.emptyCost = 0;
                        wm.emptyMass = 0;
                        MpbModel.Mount(wm.prefab, i, k.Glide, slot);
                        wm.Initialize();
                        if (wm.ammo != Mpb.Count(slot)) throw new InvalidOperationException($"{wm.name}: ammo {wm.ammo}");
                        k.Mounts[slot] = wm;
                    }
                    k.Def = d;
                }
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                foreach (var k in kinds)
                {
                    k.Def = null;
                    k.Mounts.Clear();
                }
                throw;
            }
        }

        // The PAB-250LR explodes like a 100 kg bomb: take the GPO-500's effects, the biggest the game has for bombs. The Auger uses them too.
        private static void BigExplosion(Missile from, Missile to)
        {
            object a = Get(from, "warhead"), b = Get(to, "warhead");
            foreach (var effect in new[] { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect", "fizzleEffect" })
            {
                var field = AccessTools.Field(a.GetType(), effect) ?? throw new MissingFieldException("Warhead", effect);
                field.SetValue(b, field.GetValue(a));
            }
        }

        /// <summary>Host only matters: the others follow its flight. Every bomb has its own copy of the curve.</summary>
        internal static void Brake(Missile missile, float height, float speed)
        {
            var drag = new AnimationCurve(((AnimationCurve)Get(missile, "dragCurve")).keys);
            var straight = drag.keys[0];
            straight.value = Mpb.DragFrom(height, speed);
            drag.MoveKey(0, straight);
            Set(missile, "dragCurve", drag);
        }

        private static object Get(Missile m, string field) => AccessTools.Field(typeof(Missile), field).GetValue(m);
        private static void Set(Missile m, string field, object value) => AccessTools.Field(typeof(Missile), field).SetValue(m, value);

        // The HUD shows a range scale for every glide bomb. The game's own estimate knows neither lift nor our drag, so it says something else.
        [HarmonyPatch(typeof(Missile), nameof(Missile.CalcRange))]
        private static class HudRange
        {
            private static bool Prefix(Missile __instance, float launchSpeed, float launchAltitude, float targetAltitude, float targetRelativeSpeed,
                ref float noEscapeDistance, ref float __result)
            {
                if (!Is(__instance) || !IsGlide(__instance)) return true;
                __result = Mpb.ReachFrom(launchAltitude - targetAltitude, launchSpeed);
                noEscapeDistance = Mpb.NoEscapeFrom(__result, targetRelativeSpeed);
                return false;
            }
        }

        public static void CheckCarriers()
        {
            if (registered == null || checkedVersion == Carriers.Version(registered)) return;
            checkedVersion = Carriers.Version(registered);
            var auger = Encyclopedia.WeaponLookup["bomb_penetrator1_mount"].info;
            foreach (var (d, a) in Carriers.All(registered))
            {
                int count = 0;
                foreach (var set in a.weaponManager.hardpointSets)
                {
                    if (set?.weaponOptions == null || set.hardpoints == null || set.hardpoints.Count == 0 || set.hardpoints.Any(h => h == null || h.transform == null)) continue;
                    int augers = set.weaponOptions.Where(m => m != null && Carriers.Same(m.info, auger)).Select(m => m.ammo).DefaultIfEmpty(0).Max();
                    var slot = Mpb.Slot(d.jsonKey, set.name, set.hardpoints.Any(h => h.bayDoors?.Length > 0), augers);
                    if (slot == MpbSlot.None)
                    {
                        if (augers > 0 && d.jsonKey != "Darkreach") Plugin.Log.LogInfo($"[MPB-1000] {d.unitName} {set.name}: takes the Auger in its own way, left out");
                        continue;
                    }
                    foreach (var k in kinds)
                    {
                        var mount = k.Mounts[slot];
                        if (set.weaponOptions.Contains(mount)) continue;
                        if (set.massLimit > 0 && set.massLimit < mount.mass)
                        {
                            Plugin.Log.LogWarning($"[MPB-1000] {d.unitName} {set.name}: mass limit {set.massLimit} kg is below {mount.mass}");
                            continue;
                        }
                        set.weaponOptions.Add(mount);
                    }
                    if (set.weaponOptions.Any(Is)) count += set.hardpoints.Count * Mpb.Count(slot);
                }
                if (count > 0) Plugin.Log.LogInfo($"[MPB-1000] {d.unitName}: up to {count}");
            }
        }

        /// <summary>About one in four computer aircraft that can carry them takes some, plain or with the glide kit.</summary>
        [HarmonyPatch(typeof(AircraftParameters), nameof(AircraftParameters.GetRandomStandardLoadout))]
        private static class Computer
        {
            [HarmonyPriority(-3)] // after the other weapons of the pack (the Derby-LR has -2), so that what they took stays
            private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout? __result)
            {
                if (Disabled || registered == null || UnityEngine.Random.value >= Mpb.AiShare) return;
                var par = definition.aircraftParameters;
                var from = __result?.loadout ?? par.DefaultPlayerLoadout; // null: the game uses the default one
                var sets = definition.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;
                if (from == null || from.mounts.Count != sets.Length) return;
                var kind = kinds[UnityEngine.Random.value < 0.5f ? 0 : 1];
                var now = from.mounts;
                var slots = new MpbAiSlot[sets.Length];
                for (int i = 0; i < sets.Length; i++)
                {
                    var offer = kind.Mounts.FirstOrDefault(p => sets[i].weaponOptions.Contains(p.Value) && (hq == null || !hq.restrictedWeapons.Contains(p.Value.name)));
                    slots[i] = new MpbAiSlot(offer.Value == null ? MpbSlot.None : offer.Key, now[i].MountType != MountType.Empty, Armed(now[i]), Keep(now[i]),
                        sets[i].precludingHardpointSets?.Select(b => (int)b).ToArray() ?? Array.Empty<int>());
                }
                List<int> load = new List<int>(), empty = new List<int>();
                if (!MpbRules.AiPlan(slots, load, empty)) return;
                var changed = from.Clone(); // the original belongs to the aircraft type
                foreach (int i in empty) changed.mounts[i] = Loadout.Mount.Empty;
                foreach (int i in load) changed.mounts[i] = new Loadout.Mount(kind.Mounts[slots[i].Offer]);
                __result = new StandardLoadout { Name = __result?.Name ?? "", FuelRatio = __result?.FuelRatio ?? par.DefaultFuelLevel, loadout = changed };
            }

            private static bool Keep(Loadout.Mount m) => m.MountType == MountType.Cargo ||
                (m.MountType == MountType.Weapon && (m.WeaponMount.jsonKey.StartsWith("Mafat_") || (m.WeaponMount.info != null && m.WeaponMount.info.nuclear)));

            private static bool Armed(Loadout.Mount m)
            {
                if (m.MountType != MountType.Weapon || m.WeaponMount.info == null || m.WeaponMount.info.gun) return false;
                var e = m.WeaponMount.info.effectiveness;
                return Mathf.Max(e.antiAir, e.antiSurface, e.antiRadar) > 0.001f;
            }
        }
    }
}
