using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// Builds the RQ-4D at load time from the game's own Q-4D: a copy of the aircraft (with radar and sensor pod) and a copy
    /// of the C-75's "Q-4D (A2G)" loadout item that drops it. Both go at the END of the game's network index, so the game's own
    /// entries keep their numbers.
    /// </summary>
    internal static class Airframe
    {
        public const string Key = "RQ4D_Recon", MountKey = "RQ4D_Recon_internal";
        private const string BaseKey = "UCAV1", BaseMountKey = "UCAV1_internal_A2G", CarrierKey = "CargoJet1";
        private const float Price = 25f; // must be the same on every machine, so not a setting

        public static bool Disabled;
        public static AircraftDefinition? Def, BaseDef;
        public static WeaponInfo? Info;
        private static WeaponMount? mount;
        private static GameObject? holder;
        private static readonly List<Transform> podParts = new List<Transform>();

        public static bool IsRecon(Unit? u) => u != null && Def != null && ReferenceEquals(u.definition, Def);

        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
        private static class EncyclopediaAfterLoad
        {
            private static void Prefix(Encyclopedia __instance)
            {
                // If the game ever loads its lists again, ours must not be in the middle of them.
                if (Def != null) __instance.aircraft.Remove(Def);
                if (mount != null) __instance.weaponMounts.Remove(mount);
            }

            [HarmonyPriority(Priority.First)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (Disabled) return;
                try { Register(__instance); }
                catch (Exception e) { Plugin.Log.LogError("[Airframe] could not add the RQ-4D: " + e); }
            }
        }

        private static void Register(Encyclopedia enc)
        {
            if (Def == null || mount == null) Build(enc);
            enc.aircraft.Add(Def!);
            Encyclopedia.Lookup[Key] = Def!;
            ((INetworkDefinition)Def!).LookupIndex = enc.IndexLookup.Count;
            enc.IndexLookup.Add(Def!);
            enc.weaponMounts.Add(mount!);
            Encyclopedia.WeaponLookup[MountKey] = mount!;
            ((INetworkDefinition)mount!).LookupIndex = enc.IndexLookup.Count;
            enc.IndexLookup.Add(mount!);

            var baseMount = Encyclopedia.WeaponLookup[BaseMountKey];
            int bays = 0;
            foreach (var set in enc.aircraft.First(a => a.jsonKey == CarrierKey).unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets)
            {
                if (!set.weaponOptions.Contains(baseMount)) continue;
                if (!set.weaponOptions.Contains(mount!)) set.weaponOptions.Add(mount!);
                bays++;
            }
            Plugin.Log.LogInfo($"[Airframe] RQ-4D added: {bays} C-75 bay sets, index {((INetworkDefinition)Def!).LookupIndex}/{((INetworkDefinition)mount!).LookupIndex}, mass {Def!.mass:0} kg");
        }

        private static void Build(Encyclopedia enc)
        {
            BaseDef = enc.aircraft.First(a => a.jsonKey == BaseKey);
            var baseMount = Encyclopedia.WeaponLookup[BaseMountKey];

            // Copies live under an inactive object so they never wake up; the game instantiates them like any prefab.
            holder = new GameObject("RQ4D_Prefabs");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);

            var prefab = UnityEngine.Object.Instantiate(BaseDef.unitPrefab, holder.transform);
            prefab.name = Key;
            prefab.transform.localPosition = Vector3.zero;
            prefab.transform.localRotation = Quaternion.identity;

            var def = UnityEngine.Object.Instantiate(BaseDef);
            def.name = Key;
            def.jsonKey = Key;
            def.unitName = "RQ-4D Hammerhead";
            def.code = "RQ-4D";
            def.description = "Unarmed reconnaissance version of the Q-4D. Dropped from a C-75, it flies to its target, circles above it " +
                              "and shares everything it detects with the team. Carries a downward sensor pod and a small air-search radar.";
            def.value = Price;
            def.mass = BaseDef.mass; // measured by the game on the original; an inactive copy would measure 0
            def.unitPrefab = prefab;

            var aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = def;
            AddSensors(prefab, aircraft);
            SetPrefabHash(prefab, enc);

            var info = UnityEngine.Object.Instantiate(baseMount.info);
            info.name = MountKey;
            info.weaponName = info.shortName = "Q-4D (Recon)";
            Icons.Set(info, "Mafat.icon_rq4d.png");
            info.description = "Reconnaissance drone in airdrop configuration, two per bay selection. Select a ground unit, ship or building, or set a recon point on the map, then release.";
            info.SetCostPerRound(Price);

            var mountPrefab = UnityEngine.Object.Instantiate(baseMount.prefab, holder.transform);
            mountPrefab.name = MountKey;
            foreach (var m in mountPrefab.GetComponentsInChildren<MountedUnit>(true))
            {
                m.definition = def;
                m.info = info;
                AccessTools.Field(typeof(MountedUnit), "loadout").SetValue(m, EmptyLoadout(aircraft));
            }

            var wm = UnityEngine.Object.Instantiate(baseMount);
            wm.name = MountKey;
            wm.jsonKey = MountKey;
            // A bay choice fills its left and right hardpoint with one drone each. The game only counts drones per hardpoint, so it would not show the 2.
            wm.mountName = "Q-4D (Recon) x2";
            wm.info = info;
            wm.prefab = mountPrefab;

            Info = info;
            mount = wm;
            Def = def;
        }

        /// <summary>Empty weapon bays, stored the way Unity copies it (the runtime list alone would be lost on instantiate).</summary>
        private static Loadout EmptyLoadout(Aircraft aircraft)
        {
            var list = new List<Loadout.InspectorMount>();
            foreach (var _ in aircraft.weaponManager.hardpointSets) list.Add(default);
            var l = new Loadout();
            AccessTools.Field(typeof(Loadout), "_mounts").SetValue(l, list);
            return l;
        }

        private static void AddSensors(GameObject prefab, Aircraft aircraft)
        {
            var eye = prefab.GetComponent<TargetDetector>();
            if (eye == null) throw new InvalidOperationException("Q-4D has no TargetDetector");
            // The camera scans once a second; what it sees is decided in Sensors.VisualCheck.
            Set(eye, "checkInterval", 1f);
            Set(eye, "alertCheckInterval", 1f);

            var nose = prefab.GetComponentsInChildren<Transform>(true).First(t => t.name == "nose");
            var body = nose.GetComponent<MeshFilter>() != null ? nose.GetComponent<MeshFilter>() : nose.GetComponentInChildren<MeshFilter>(true);
            var pod = AddPod(nose, body);

            var go = new GameObject("RQ4D_Radar");
            go.transform.SetParent(pod, false);
            var radar = go.AddComponent<Radar>(); // asleep: the holder is inactive
            Set(radar, "attachedUnit", aircraft);
            Set(radar, "scanner", go.transform);
            Set(radar, "part", nose.GetComponent<UnitPart>());
            Set(radar, "checkInterval", 2f);
            Set(radar, "alertCheckInterval", 2f);
            Set(radar, "visualRange", 0f);
            Set(radar, "maxSpeed", 10000f);
            Set(radar, "jamTolerance", 0.5f);
            Set(radar, "radarCone", 0f); // all directions
            Set(radar, "powerDraw", 1.5f);
            Set(radar, "shared", false);
            var rotators = AccessTools.Field(typeof(TargetDetector), "rotators");
            rotators.SetValue(radar, Array.CreateInstance(rotators.FieldType.GetElementType()!, 0));
            // Values of a small fighter radar in the game, with a shorter range.
            radar.RadarParameters = new RadarParams(Plugin.RadarRange, 4f, 0.5f, 0.2f, 0.1f);
        }

        private static void Set(TargetDetector d, string field, object? value)
        {
            var f = AccessTools.Field(d.GetType(), field) ?? throw new MissingFieldException(d.GetType().Name, field);
            f.SetValue(d, value);
        }

        // ---- sensor pod: a collar and a camera ball under the nose ----

        private static Transform AddPod(Transform nose, MeshFilter? body)
        {
            var pod = new GameObject("RQ4D_SensorPod").transform;
            pod.SetParent(nose, false);
            pod.gameObject.layer = nose.gameObject.layer;
            // Measured on the game's mesh: on the skin just ahead of the nose wheel doors, clear of doors, wheel and leg.
            pod.localPosition = new Vector3(0f, -0.283f, 0.187f);
            Material? skin = body != null ? body.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            pod.rotation = Quaternion.identity;
            Part(pod, PrimitiveType.Cylinder, "collar", new Vector3(0, 0.02f, 0), new Vector3(0.34f, 0.07f, 0.34f), skin, null);
            Part(pod, PrimitiveType.Sphere, "ball", new Vector3(0, -0.13f, 0), Vector3.one * 0.32f, skin, new Color(0.16f, 0.17f, 0.18f));
            Part(pod, PrimitiveType.Sphere, "lens", new Vector3(0, -0.17f, 0.1f), Vector3.one * 0.15f, skin, new Color(0.01f, 0.02f, 0.05f));
            return pod;
        }

        private static void Part(Transform pod, PrimitiveType type, string name, Vector3 pos, Vector3 size, Material? skin, Color? colour)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            var fallback = temp.GetComponent<MeshRenderer>().sharedMaterial;
            UnityEngine.Object.DestroyImmediate(temp);
            var go = new GameObject("RQ4D_" + name);
            go.layer = pod.gameObject.layer;
            go.transform.SetParent(pod, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = skin != null ? skin : fallback;
            if (colour != null)
            {
                mat = new Material(mat);
                foreach (var tex in new[] { "_BaseMap", "_MainTex" }) if (mat.HasProperty(tex)) mat.SetTexture(tex, null);
                foreach (var col in new[] { "_BaseColor", "_Color" }) if (mat.HasProperty(col)) mat.SetColor(col, colour.Value);
            }
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            podParts.Add(go.transform);
        }

        /// <summary>A fixed prefab number, the same on every machine.</summary>
        private static void SetPrefabHash(GameObject prefab, Encyclopedia enc)
        {
            var taken = new HashSet<int>();
            foreach (var list in new IEnumerable<UnitDefinition>[] { enc.aircraft, enc.vehicles, enc.missiles, enc.buildings, enc.ships, enc.scenery, enc.otherUnits })
                foreach (var d in list)
                    if (d != null && d.unitPrefab != null && d.unitPrefab.TryGetComponent<NetworkIdentity>(out var id)) taken.Add(id.PrefabHash);
            int hash = 0x5A4D0001;
            while (taken.Contains(hash)) hash++;
            prefab.GetComponent<NetworkIdentity>().PrefabHash = hash;
        }

        // ---- in the bay ----

        /// <summary>The bay copies the visible meshes of the drone's prefab, but skips inactive ones, and our prefab is inactive.
        /// So let it copy the original Q-4D, then add the pod.</summary>
        [HarmonyPatch(typeof(MountedUnit), nameof(MountedUnit.AttachToHardpoint))]
        private static class ShowInBay
        {
            private static void Prefix(MountedUnit __instance, out bool __state)
            {
                __state = Def != null && ReferenceEquals(__instance.definition, Def);
                if (__state) __instance.definition = BaseDef;
            }

            private static void Postfix(MountedUnit __instance, bool __state)
            {
                if (!__state) return;
                foreach (var p in podParts)
                {
                    var copy = UnityEngine.Object.Instantiate(p.gameObject, __instance.transform);
                    copy.transform.localPosition = p.position + Vector3.up * Def!.spawnOffset.y;
                    copy.transform.localRotation = p.rotation;
                    copy.transform.localScale = p.lossyScale;
                }
            }

            private static void Finalizer(MountedUnit __instance, bool __state)
            {
                if (__state) __instance.definition = Def;
            }
        }

        /// <summary>Same reason: weighing the inactive prefab gives 0.</summary>
        [HarmonyPatch(typeof(Unit), nameof(Unit.GetPrefabMass))]
        private static class PrefabMass
        {
            private static void Postfix(Unit __instance, ref float __result)
            {
                if (__result <= 0f && BaseDef != null && IsRecon(__instance)) __result = BaseDef.mass;
            }
        }
    }
}
