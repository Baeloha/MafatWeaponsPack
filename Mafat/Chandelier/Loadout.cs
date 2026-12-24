using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>The Chandelier as a loadout item for jets and bombers: a copy of the PAB-250 on copies of the game's bomb mounts.</summary>
    internal static class ChandelierLoadout
    {
        private const string Key = "Mafat_Chandelier";
        private const int Hash = 0x5A4D0004;
        private const string Description = "Illumination bomb. Opens one second after release and leaves three Firefly flares in a line ahead of you, 1 km apart, at the height of the drop. Each burns for 3 minutes, lights the ground and shows your team every enemy on the surface within 1.5 km. Release between 300 and 3,000 m above the ground; from high up the light is weak at first. It is not aimed and does no damage.";

        // Order matters: it is the order of the network indices.
        private static readonly (BombMount kind, string source, string key)[] kinds =
        {
            (BombMount.Pylon, "bomb_500_single", Key + "_single"),
            (BombMount.Bay, "bomb_250_internalx2", Key + "_internalx2"),
            (BombMount.SixInRows, "bomb_500_internalx6", Key + "_internalx6"),
            (BombMount.SixFromEight, "bomb_500_internalx8", Key + "_internalx6_long"),
            (BombMount.SixRotary, "bomb_500_rotaryx6", Key + "_rotaryx6"),
        };

        internal static bool Disabled;
        private static MissileDefinition? def;
        private static WeaponInfo? info;
        private static readonly Dictionary<BombMount, WeaponMount> mounts = new Dictionary<BombMount, WeaponMount>();
        private static Encyclopedia? registered;
        private static int checkedCount;
        public static bool Is(WeaponInfo i) => info != null && i == info;
        public static bool Is(Missile missile) => def != null && missile.definition == def;

        public static void Forget(Encyclopedia enc)
        {
            registered = null;
            if (def != null) enc.missiles.Remove(def);
            foreach (var m in mounts.Values) enc.weaponMounts.Remove(m);
        }

        public static void Register(Encyclopedia enc)
        {
            FireflyLoadout.CheckFree(Hash, Key, kinds.Select(k => k.key).ToArray());
            if (def == null) Build(enc);
            FireflyLoadout.Add(enc, "Chandelier", def!, kinds.Select(k => mounts[k.kind]).ToArray());
            registered = enc;
            checkedCount = -1;
            CheckCarriers();
        }

        private static void Build(Encyclopedia enc)
        {
            var original = enc.missiles.Single(m => m.jsonKey == "bomb_250_1");
            var holder = new GameObject("Chandelier_Prefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var made = new List<Object> { holder };
            try
            {
                var d = Object.Instantiate(original);
                made.Add(d);
                var i = Object.Instantiate(Encyclopedia.WeaponLookup["bomb_250_internalx2"].info);
                made.Add(i);
                var flight = Object.Instantiate(original.unitPrefab, holder.transform);
                d.jsonKey = d.name = flight.name = Key;
                d.unitName = i.weaponName = i.shortName = "Chandelier";
                i.name = "info_" + Key;
                Icons.Set(i, "Mafat.icon_chandelier.png");
                d.description = i.description = Description;
                d.value = Chandelier.Price;
                d.mass = Chandelier.MassKg;
                d.typeIdentity = default; // like the Firefly: air defence never chooses it as a target
                d.roleIdentity = default;
                d.radarSize = 0.0001f;
                d.unitPrefab = i.weaponPrefab = flight;
                i.targetRequirements.minRange = 0;
                i.targetRequirements.maxRange = Chandelier.AiReach;
                i.targetRequirements.lineOfSight = false;
                i.fireInterval = Chandelier.Interval;
                i.pierceDamage = i.blastDamage = i.pK = i.airburstHeight = 0;
                i.bomb = i.glideBomb = false; // no aiming: the game's bombsight would show where a falling bomb hits
                i.effectiveness = new RoleIdentity { antiSurface = 0.0001f }; // computer pilots prefer any other weapon
                i.SetCostPerRound(Chandelier.Price);
                i.SetMassPerRound(Chandelier.MassKg);
                var missile = flight.GetComponent<Missile>();
                missile.definition = d;
                foreach (var (field, value) in new (string, object)[] { ("mass", Chandelier.MassKg), ("info", i), ("blastYield", 0f), ("pierceDamage", 0f), ("impactFuse", false) })
                    AccessTools.Field(typeof(Missile), field).SetValue(missile, value);
                flight.GetComponent<NetworkIdentity>().PrefabHash = Hash;
                Object.DestroyImmediate(flight.GetComponent<OpticalSeekerBomb>());
                flight.AddComponent<ChandelierSeeker>().triggerMissileWarning = false;
                missile.seekerMode = Missile.SeekerMode.passive;
                var model = new ChandelierModel(flight);

                var built = new Dictionary<BombMount, WeaponMount>();
                foreach (var (kind, source, key) in kinds)
                {
                    var from = Encyclopedia.WeaponLookup[source];
                    var wm = Object.Instantiate(from);
                    made.Add(wm);
                    wm.prefab = Object.Instantiate(from.prefab, holder.transform);
                    wm.name = wm.jsonKey = wm.prefab.name = key;
                    wm.description = Description;
                    wm.info = i;
                    wm.emptyCost = 0;
                    model.Mount(wm.prefab, i, kind);
                    wm.Initialize(); // counts the bombs, and names the mount after them
                    int want = kind == BombMount.Pylon ? 1 : kind == BombMount.Bay ? 2 : 6;
                    if (wm.ammo != want) throw new InvalidOperationException($"{key}: {wm.ammo} bombs instead of {want}");
                    built[kind] = wm;
                }
                foreach (var kv in built) mounts[kv.Key] = kv.Value;
                info = i;
                def = d;
            }
            catch
            {
                foreach (var o in made) Object.Destroy(o);
                throw;
            }
        }

        private static float Mass(WeaponInfo i) =>
            i.weaponPrefab != null && i.weaponPrefab.TryGetComponent<Missile>(out var m) && m.definition != null ? m.definition.mass : i.massPerRound;

        /// <summary>Mod aircraft are added after AfterLoad, so this runs again whenever there are more of them.</summary>
        public static void CheckCarriers()
        {
            if (registered == null || checkedCount == registered.aircraft.Count) return;
            checkedCount = registered.aircraft.Count;
            foreach (var d in registered.aircraft)
            {
                if (d == null || d.unitPrefab == null || !d.unitPrefab.TryGetComponent<Aircraft>(out var a) || a.weaponManager == null) continue;
                var sets = a.weaponManager.hardpointSets;
                if (sets.Any(s => s?.weaponOptions != null && s.weaponOptions.Any(m => m != null && Is(m.info)))) continue; // done before
                bool firefly = FireflyLoadout.CarriedBy(a);
                var fits = sets.Select(s =>
                {
                    if (s?.weaponOptions == null || s.hardpoints.Count == 0 || s.hardpoints.Any(h => h.transform == null)) return BombMount.None;
                    var offers = s.weaponOptions.Where(m => m != null && m.info != null)
                        .Select(m => new Offer(m.jsonKey, m.info.bomb || m.info.glideBomb, m.info.nuclear, Mass(m.info)));
                    return ChandelierRules.Fit(d.jsonKey, firefly, s.name, s.hardpoints.Any(h => h.bayDoors?.Length > 0), offers);
                }).ToArray();
                bool separate = Enumerable.Range(0, sets.Length).Any(i => fits[i] > BombMount.Pylon && !ChandelierRules.Combined(sets[i].name));
                var done = new List<string>();
                for (int i = 0; i < sets.Length; i++)
                {
                    if (fits[i] == BombMount.None || (separate && ChandelierRules.Combined(sets[i].name))) continue;
                    var mount = mounts[fits[i]];
                    if (sets[i].massLimit > 0 && sets[i].massLimit < mount.mass) continue;
                    sets[i].weaponOptions.Add(mount);
                    done.Add($"{sets[i].name} {sets[i].hardpoints.Count}x{mount.ammo}");
                }
                Plugin.Log.LogInfo($"[Chandelier] {d.unitName}: {(done.Count > 0 ? string.Join(", ", done) : firefly ? "carries the Firefly instead" : "no fitting bomb slot")}");
            }
        }
    }
}
