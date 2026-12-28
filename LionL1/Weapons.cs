using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LionL1
{
    /// <summary>Marks a drop tank that hangs on the jet.</summary>
    public sealed class LionTank : MonoBehaviour { }

    /// <summary>The cannon, the drop tank and the eleven places for weapons.</summary>
    internal static class Weapons
    {
        /// <summary>The eleven places in the order used by the left screen: middle, front left/right, rear left/right, inner wing left/right, outer wing left/right, wing tips left/right.</summary>
        public static readonly string[] Pylons = { "pylC", "pylBFL", "pylBFR", "pylBAL", "pylBAR", "pylIL", "pylIR", "pylOL", "pylOR", "", "" };
        public const int GunIndex = 11;
        public const float TankFuel = 900f;
        public static readonly List<WeaponMount> Own = new List<WeaponMount>();

        public static void Build(Encyclopedia enc, Aircraft aircraft, AircraftParameters par)
        {
            Own.Clear();
            WeaponMount? Find(string name) => enc.weaponMounts.FirstOrDefault(m => m != null && m.name == name);
            var gun = Gun(Find("gun_27mm_internal") ?? throw new InvalidOperationException("the 27 mm cannon was not found"));
            var tank = Tank();
            Own.Add(gun); Own.Add(tank);

            List<WeaponMount> Options(params string[] names)
            {
                var list = new List<WeaponMount> { null! }; // the first line of every list is "empty"
                foreach (string n in names)
                {
                    var m = n == "tank" ? tank : Find(n);
                    if (m != null && !list.Contains(m)) list.Add(m); else if (m == null) Plugin.Log.LogWarning("weapon not in this game version: " + n);
                }
                return list;
            }

            string[] front = { "AGM1_double_compact", "AGM_scanner1_double_compact", "AGM_heavy_single", "Rocket2_4Pod", "bomb_125_single", "bomb_250_single", "bomb_250_glide_single" };
            // where the shells leave: the muzzle on the left shoulder of the air intake
            var guns = Pair("Cannon", new List<WeaponMount> { null!, gun }, Place(Builder.NewChild(Builder.Node("cheek_L"), "gun_L", new Vector3(-.70f, .20f, 2.72f), 14), "cheek_L", GunIndex, null));
            var sets = new List<HardpointSet>
            {
                guns,
                // one weapon per job, no double and triple versions of the same thing; Fitting.cs adds the few from other mods
                Pair("Centerline", Options("tank", "AShM2_single", "bomb_500_single", "bomb_500_glide_single", "bomb_penetrator1"), Pylon(0, "fuselage")),
                // missiles and rockets for ground targets sit in front, where nothing hangs ahead of them; the rear pair drops bombs
                Pair("Front Left (or targeting pod)", Options(front), Pylon(1, "fuselage")),
                Pair("Front Right", Options(front), Pylon(2, "fuselage")),
                Pair("Rear Body Pylons", Options("bomb_125_single", "bomb_250_single", "bomb_250_glide_single", "bomb_500_single"), Pylon(3, "Fighter1"), Pylon(4, "Fighter1")),
                // Mafat finds this pair by the AAM-36 and the Auger: both must stay, or the Popeye and Derby-LR disappear
                Pair("Inner Wing Pylons", Options("AAM4_single", "AAM2_double", "AGM_heavy_double", "Rocket2_4Podx3", "ARM1_single", "AShM2_single", "AShM1_single", "bomb_cluster1_single", "bomb_250_triple", "bomb_500_glide_single", "bomb_penetrator1"), Pylon(5, "wing2_L"), Pylon(6, "wing2_R")),
                Pair("Outer Wing Pylons", Options("AAM4_single", "AAM2_single", "AGM1_double", "AGM_heavy_single", "AGM_scanner1_double_compact", "Rocket2_4Pod", "RocketPod1_single", "ARM1_single", "bomb_250_single", "bomb_250_glide_single"), Pylon(7, "wingtip_L"), Pylon(8, "wingtip_R")),
                Pair("Wing Tips", Options("AAM1_single", "AAM2_single"), Tip("L", 9), Tip("R", 10)),
            };
            aircraft.weaponManager.hardpointSets = sets.ToArray();

            Loadout.Mount Load(string name) => Loadout.Mount.FromWeaponMountSafe(name == "gun" ? gun : name == "tank" ? tank : Find(name)!);
            // the order of the names is the order of the sets above; "" is an empty place
            Loadout Full(params string[] names) => new Loadout(names.Select(n => n != "tank" && n != "gun" && Find(n) == null ? Loadout.Mount.Empty : Load(n)).ToList());
            par.DefaultPlayerLoadout = Full("gun", "tank", "AGM1_double_compact", "AGM1_double_compact", "bomb_250_glide_single", "AGM_heavy_double", "AAM4_single", "AAM2_single"); // a bit of everything
            // computer pilots take one of these at random; the game only offers those that fit the mission's rules
            StandardLoadout Job(string name, float fuel, params string[] names) => new StandardLoadout { Name = name, loadout = Full(names), FuelRatio = fuel };
            par.StandardLoadouts = new[]
            {
                Job("Air patrol", 1f, "gun", "tank", "", "", "", "AAM4_single", "AAM4_single", "AAM2_single"),
                Job("Intercept", .8f, "gun", "", "", "", "", "AAM4_single", "AAM2_single", "AAM2_single"),
                Job("Multi-role", .9f, "gun", "tank", "AGM1_double_compact", "AGM1_double_compact", "", "AGM_heavy_double", "AAM4_single", "AAM2_single"),
                Job("Close support", .9f, "gun", "tank", "Rocket2_4Pod", "Rocket2_4Pod", "", "AGM_heavy_double", "AGM1_double", "AAM1_single"),
                Job("Fighter-bomber", .9f, "gun", "tank", "AGM_heavy_single", "AGM_heavy_single", "bomb_250_glide_single", "AAM2_double", "AGM_heavy_single", "AAM1_single"),
                Job("Strike", .9f, "gun", "tank", "", "", "bomb_250_glide_single", "AGM_heavy_double", "AAM4_single", "AAM1_single"),
                Job("Bombs", .9f, "gun", "", "", "", "bomb_250_glide_single", "bomb_500_glide_single", "bomb_250_glide_single", "AAM1_single"),
                Job("Radar hunter", .9f, "gun", "tank", "", "", "", "ARM1_single", "ARM1_single", "AAM2_single"),
                Job("Ship attack", .9f, "gun", "tank", "", "", "", "AShM2_single", "AAM4_single", "AAM1_single"),
                Job("Long-range ship attack", .9f, "gun", "tank", "", "", "", "AShM1_single", "AAM4_single", "AAM2_single"),
            };
        }

        private static HardpointSet Pair(string name, List<WeaponMount> options, params Hardpoint[] places) => new HardpointSet
        {
            name = name, precludingHardpointSets = new List<byte>(), SymmetryName = "", weaponOptions = options, hardpoints = places.ToList(), mount = Loadout.Mount.Empty
        };

        private static Hardpoint Place(Transform at, string part, int index, Renderer? pylon)
        {
            var h = new Hardpoint
            {
                transform = at, part = Builder.Node(part).GetComponent<UnitPart>(), bayDoors = new BayDoor[0], Pylon = pylon!, BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0],
                HardpointIndex = index, mount = Loadout.Mount.Empty
            };
            var f = Priv.Field(typeof(Hardpoint), "pylonOptions");
            // the game shows a pylon only through this list: one entry without a weapon of its own stands for "any weapon"
            var kind = f.FieldType.GetElementType()!; var list = Array.CreateInstance(kind, pylon == null ? 0 : 1);
            if (pylon != null) { var show = Activator.CreateInstance(kind, true); Priv.Field(kind, "renderer").SetValue(show, pylon); list.SetValue(show, 0); }
            f.SetValue(h, list);
            return h;
        }

        private static Hardpoint Pylon(int index, string part)
        {
            string name = Pylons[index];
            var carrier = Builder.Node(part);
            var t = Builder.NewChild(carrier, name, Pivots.At[name], 14);
            var r = t.gameObject.AddComponent<MeshRenderer>(); t.gameObject.AddComponent<MeshFilter>().sharedMesh = Assets.Mesh(name);
            r.sharedMaterials = new[] { Builder.SkinMaterial }; r.enabled = false; // shown by the game when something hangs on it
            Priv.Get<UnitPart, DamageMaterial>(carrier.GetComponent<UnitPart>(), "damageMaterial").renderers.Add(r);
            return Place(t, part, index, r);
        }

        /// <summary>The missile hangs right under the rail at the wing tip, so there is no pylon to show.</summary>
        private static Hardpoint Tip(string side, int index) =>
            Place(Builder.NewChild(Builder.Node("wingtip_" + side), "tip_" + side, new Vector3(side == "L" ? -4.31f : 4.31f, -.384f, -3.15f), 14), "wingtip_" + side, index, null);

        /// <summary>The 30 mm cannon: the game's 27 mm cannon with 150 heavier, slower shells.</summary>
        private static WeaponMount Gun(WeaponMount from)
        {
            var info = UnityEngine.Object.Instantiate(from.info);
            info.name = "LionL1_Gun30mm"; info.weaponName = "30mm Cannon"; info.shortName = "GUN 30MM"; info.hideFlags = HideFlags.DontUnloadUnusedAsset;
            info.description = "One single-barrel 30 mm cannon beside the air intake, with 150 rounds. Each shell hits harder than the 27 mm round but flies slower, so lead the target more.";
            info.muzzleVelocity = 850f; info.pierceDamage = from.info.pierceDamage * 1.1f; info.blastDamage = from.info.blastDamage * 1.3f; info.massPerRound = .55f;

            var prefab = UnityEngine.Object.Instantiate(from.prefab, Builder.Holder.transform);
            prefab.name = "LionL1_gun_30mm"; prefab.transform.localPosition = Vector3.zero; prefab.transform.localRotation = Quaternion.identity;
            var gun = prefab.GetComponentInChildren<Gun>(true);
            gun.info = info; gun.ammo = 150;
            Priv.Set(gun, "magazineCapacity", 150); Priv.Set(gun, "fireRate", 1500f); Priv.Set(gun, "recoilImpulse", 250f);
            foreach (var muzzle in Priv.Get<Gun, Transform[]>(gun, "muzzles")) { muzzle.position = prefab.transform.position; foreach (Transform fx in muzzle) fx.localPosition = Vector3.zero; }

            var m = UnityEngine.Object.Instantiate(from);
            m.name = "LionL1_gun_30mm"; m.jsonKey = "LionL1_gun_30mm"; m.mountName = "30mm Cannon (150 rounds)"; m.info = info; m.prefab = prefab; m.ammo = 150; m.mass = 150 * .55f;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }

        private static WeaponMount Tank()
        {
            var info = ScriptableObject.CreateInstance<WeaponInfo>();
            info.name = "LionL1_tank_info"; info.weaponName = "Drop Tank"; info.shortName = "TANK"; info.useWeaponDoors = false; info.hideInDisplay = true; info.hideFlags = HideFlags.DontUnloadUnusedAsset;
            info.description = $"A fuel tank with {TankFuel:0} kg of extra fuel. It is used up before the fuel inside the jet, slows the jet down, and can be dropped in flight ({Plugin.DropTanks.Value} key).";
            var prefab = new GameObject("LionL1_tank") { layer = 14 };
            prefab.transform.SetParent(Builder.Holder.transform, false);
            prefab.AddComponent<MeshFilter>().sharedMesh = Assets.Mesh("tank");
            var r = prefab.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { Builder.SkinMaterial };
            prefab.AddComponent<LionTank>();
            var paint = prefab.AddComponent<ColorableMount>(); // the game gives it the jet's paint
            Priv.Set(paint, "colorableRenderers", new Renderer[0]); Priv.Set(paint, "skinnableRenderers", new Renderer[] { r });

            var m = ScriptableObject.CreateInstance<WeaponMount>();
            m.name = "LionL1_tank"; m.jsonKey = "LionL1_tank"; m.mountName = "Drop Tank"; m.description = info.description; m.info = info; m.prefab = prefab;
            m.emptyMass = 110f; m.mass = 110f + TankFuel; m.drag = m.emptyDrag = .045f; m.RCS = m.emptyRCS = .02f; m.emptyCost = .02f; m.dontAutomaticallyAddToEncyclopedia = true;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }
    }
}
