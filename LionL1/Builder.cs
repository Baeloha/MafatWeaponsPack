using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using UnityEngine;

namespace LionL1
{
    /// <summary>
    /// Makes the Lion from a copy of the FS-12 Revoker's prefab when the game starts: every part keeps its game systems, and gets
    /// our model, place, weight, wing area and strength. Nothing of the game's files is changed or shipped.
    /// </summary>
    internal static class Builder
    {
        public static GameObject Holder = null!;
        public static Material SkinMaterial = null!, PlainMaterial = null!;
        private static readonly string[] Sides = { "L", "R" };

        private static GameObject prefab = null!;
        private static Transform root = null!;
        private static readonly Dictionary<string, Transform> node = new Dictionary<string, Transform>();
        private static readonly HashSet<Renderer> farModel = new HashSet<Renderer>();

        // ---------------------------------------------------------------- the definition
        public static AircraftDefinition Build(Encyclopedia enc)
        {
            var baseDef = enc.aircraft.FirstOrDefault(a => a != null && a.jsonKey == Plugin.BaseKey);
            if (baseDef == null || baseDef.unitPrefab == null) throw new InvalidOperationException("the FS-12 Revoker was not found");
            Assets.LoadMeshes();

            // The copy lives under an inactive holder: it never wakes up, and the game spawns it like any other prefab.
            Holder = new GameObject("LionL1_Prefabs");
            Holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(Holder);
            prefab = UnityEngine.Object.Instantiate(baseDef.unitPrefab, Holder.transform);
            prefab.name = Plugin.JsonKey;
            root = prefab.transform;
            root.localPosition = Vector3.zero; root.localRotation = Quaternion.identity;

            var par = UnityEngine.Object.Instantiate(baseDef.aircraftParameters);
            par.name = "LionL1Parameters";
            var def = UnityEngine.Object.Instantiate(baseDef);
            def.name = Plugin.JsonKey; def.jsonKey = Plugin.JsonKey; def.WorkshopTag = "Lion L1"; def.RichPresenceOverride = "Lion L1";
            def.unitName = "Lion L1"; def.code = "L1";
            def.description = "A single-seat strike fighter that can defend itself: a delta wing, foreplanes that move, one afterburning engine and a wide air intake under the body. "
                + "It turns hard when it is light and becomes clearly heavier with a full load. One 30 mm cannon, eleven weapon stations, a drop tank and a 50 km radar. Needs a runway, and stops with a brake parachute.";
            def.unitPrefab = prefab; def.aircraftParameters = par;
            def.value = 75f; def.radarSize = 0.15f; def.length = 14.57f; def.width = 8.78f; def.height = 4.78f;
            def.spawnOffset = new Vector3(0f, 1.99f, 1f);
            def.mapIcon = Assets.Icon("mapicon.png");
            def.aircraftInfo = new AircraftInfo { emptyWeight = 7031f, maxSpeed = 1374f, stallSpeed = 240f, maneuverability = 9f, maxWeight = 19277f };

            var aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = def;

            RemoveUnused(aircraft);
            Index();
            Materials();
            PlaceParts();
            Flight(aircraft, par);
            Gear();
            Cockpit(aircraft);
            Weapons.Build(enc, aircraft, par);
            par.StatusDisplay = StatusPicture.Build(baseDef.aircraftParameters.StatusDisplay);
            FarModel();
            prefab.AddComponent<LionSystems>();
            prefab.AddComponent<TakeoffHelp>();
            prefab.AddComponent<LionCockpit>();

            // five paints; the key only holds the number, the texture comes from OwnPaint
            Faction? Side(string key) => baseDef.aircraftParameters.liveries.FirstOrDefault(l => l.name.StartsWith(key))?.faction;
            var blank = baseDef.aircraftParameters.liveries[0].assetReference;
            AircraftParameters.Livery Paint(string name, Faction? f) => new AircraftParameters.Livery { name = name, faction = f, assetReference = blank };
            par.liveries = new List<AircraftParameters.Livery> { Paint("Israeli Desert", null), Paint("Israeli Gray", null), Paint("BDF Gray Green", Side("BDF")), Paint("PALA Dark Earth", Side("PALA")), Paint("Prototype White and Blue", null) };

            PrefabHash(enc);
            return def;
        }

        /// <summary>The same steps as the game's own Encyclopedia.AfterLoad. When the game loads twice, our entry is already in its lists.</summary>
        public static void Register(Encyclopedia enc, AircraftDefinition def)
        {
            foreach (var m in Weapons.Own)
            {
                if (enc.weaponMounts.Contains(m)) continue;
                enc.weaponMounts.Add(m);
                Encyclopedia.WeaponLookup[m.jsonKey] = m;
                ((INetworkDefinition)m).LookupIndex = enc.IndexLookup.Count;
                enc.IndexLookup.Add(m);
            }
            if (enc.aircraft.Contains(def)) return;
            enc.aircraft.Add(def);
            def.CacheMass();
            Encyclopedia.Lookup[def.jsonKey] = def;
            ((INetworkDefinition)def).LookupIndex = enc.IndexLookup.Count;
            enc.IndexLookup.Add(def);
            Plugin.Log.LogInfo($"Lion L1 added: empty and dry {def.mass:0} kg by its parts, network number {((INetworkDefinition)def).LookupIndex}");
        }

        private static void PrefabHash(Encyclopedia enc)
        {
            var id = prefab.GetComponent<NetworkIdentity>();
            var taken = new HashSet<int>();
            foreach (var list in new IEnumerable<UnitDefinition>[] { enc.aircraft, enc.vehicles, enc.missiles, enc.buildings, enc.ships, enc.scenery, enc.otherUnits })
                foreach (var d in list)
                    if (d != null && d.unitPrefab != null && d.unitPrefab.TryGetComponent<NetworkIdentity>(out var other)) taken.Add(other.PrefabHash);
            int hash = unchecked((int)2166136261);
            foreach (char c in "LionL1.v1") hash = unchecked((hash ^ c) * 16777619);
            hash = (hash & 0x3FFFFFFF) | 0x40000000;
            while (taken.Contains(hash)) hash++;
            id.PrefabHash = hash;
        }

        // ---------------------------------------------------------------- parts the Lion does not have
        private static void RemoveUnused(Aircraft aircraft)
        {
            var gone = new HashSet<UnitPart>();
            foreach (string n in new[] { "wing1b_L", "wing1b_R", "weaponbay_L", "weaponbay_R" }) gone.Add(root.Find(n).GetComponent<UnitPart>());
            foreach (var part in prefab.GetComponentsInChildren<AeroPart>(true))
            {
                if (gone.Contains(part)) continue;
                var joints = Priv.Get<AeroPart, PartJoint[]>(part, "joints");
                Priv.Set(part, "joints", joints.Where(j => !gone.Contains(j.connectedPart) && (j.tensor == null || !gone.Contains(j.tensor))).ToArray());
            }
            foreach (var h in prefab.GetComponentsInChildren<HighLiftDevice>(true)) UnityEngine.Object.DestroyImmediate(h);
            foreach (var t in prefab.GetComponentsInChildren<FuelTank>(true).Where(t => t.name.StartsWith("wing2")).ToArray()) UnityEngine.Object.DestroyImmediate(t);
            foreach (var p in gone) UnityEngine.Object.DestroyImmediate(p.gameObject);
            aircraft.weaponManager.hardpointSets = new HardpointSet[0];

            var ladder = root.Find("ladder").gameObject;
            var ground = Priv.Get<Aircraft, GameObject[]>(aircraft, "groundEquipment");
            Priv.Set(aircraft, "groundEquipment", ground.Where(g => g != ladder).ToArray());
            UnityEngine.Object.DestroyImmediate(ladder);
            UnityEngine.Object.DestroyImmediate(root.Find("engine_lod1").gameObject);
        }

        private static void Index()
        {
            node.Clear();
            node["Fighter1"] = root;
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (!node.ContainsKey(t.name)) node[t.name] = t;
        }

        public static Transform Node(string name) => node.TryGetValue(name, out var t) ? t : throw new KeyNotFoundException("part " + name + " is not in the game's jet any more");

        /// <summary>Puts a part at a place given in the jet's axes. Parents go before their children.</summary>
        private static Transform Place(string name, Vector3 at, Quaternion? turn = null) => Place(Node(name), at, turn);
        private static Transform Place(Transform t, Vector3 at, Quaternion? turn = null)
        {
            t.localScale = Vector3.one;
            t.SetPositionAndRotation(root.TransformPoint(at), root.rotation * (turn ?? Quaternion.identity));
            return t;
        }

        /// <summary>Moves a part but keeps the way it points (particle effects, flare tubes).</summary>
        private static void Move(string name, Vector3 at) => Node(name).position = root.TransformPoint(at);

        public static Transform NewChild(Transform parent, string name, Vector3 at, int layer)
        {
            var t = new GameObject(name) { layer = layer }.transform;
            t.SetParent(parent, false);
            node[name] = t;
            return Place(t, at);
        }

        private static MeshRenderer Show(Transform t, string mesh, Material m)
        {
            if (!t.TryGetComponent<MeshFilter>(out var f)) f = t.gameObject.AddComponent<MeshFilter>();
            if (!t.TryGetComponent<MeshRenderer>(out var r)) r = t.gameObject.AddComponent<MeshRenderer>();
            f.sharedMesh = Assets.Mesh(mesh);
            r.sharedMaterials = new[] { m };
            return r;
        }

        /// <summary>A visible part under its own node, and one more picture for the damage and paint list of the part that carries it.</summary>
        private static MeshRenderer Skin(string name, string? mesh = null)
        {
            var r = Show(Node(name), mesh ?? name, SkinMaterial);
            var part = r.GetComponentInParent<UnitPart>(true);
            var list = DamageRenderers(part);
            if (!list.Contains(r)) list.Add(r);
            return r;
        }

        private static List<Renderer> DamageRenderers(UnitPart part)
        {
            var dm = Priv.Get<UnitPart, DamageMaterial>(part, "damageMaterial");
            return dm.renderers;
        }

        /// <summary>The components stay, because game scripts point at them; there is just nothing to draw.</summary>
        private static void Hide(string name)
        {
            if (Node(name).TryGetComponent<MeshFilter>(out var f)) f.sharedMesh = null;
        }

        // ---------------------------------------------------------------- materials
        public static Material Clone(Material m, string name) => new Material(m) { name = "lion_" + name, hideFlags = HideFlags.DontUnloadUnusedAsset };

        private static Texture2D Flat(string name, bool linear, params Color32[] c)
        {
            var t = new Texture2D(c.Length, 1, TextureFormat.RGBA32, false, linear) { name = "lion_" + name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            t.SetPixels32(c); t.Apply(false, true);
            return t;
        }

        public static Material Plain(string name, float smooth, params Color32[] c)
        {
            var m = Clone(PlainMaterial, name);
            m.SetTexture("_Livery", Flat(name, false, c)); m.SetTexture("_Basecolor", Flat(name + "_b", false, c)); m.SetTexture("_BasecolorDmg", Flat(name + "_d", false, c));
            m.SetTexture("_Metallic", Flat(name + "_m", true, new Color32(0, 0, 0, (byte)(smooth * 255))));
            return m;
        }

        private static void Materials()
        {
            var skin = Node("fuselage").GetComponent<MeshRenderer>().sharedMaterial;
            SkinMaterial = Clone(skin, "skin");
            foreach (string p in new[] { "_AO", "_Basecolor", "_BasecolorDmg", "_Livery", "_Metallic", "_Normal", "_NormalDmg" })
                if (!skin.HasProperty(p)) throw new MissingFieldException("the Revoker's paint material has no " + p);
            SkinMaterial.SetTexture("_AO", Assets.Texture("ext_ao.jpg", true));
            SkinMaterial.SetTexture("_Basecolor", Assets.Texture(Assets.PaintFiles[0]));
            SkinMaterial.SetTexture("_Livery", Assets.Texture(Assets.PaintFiles[0]));
            SkinMaterial.SetTexture("_BasecolorDmg", Assets.Texture("ext_dmg.png"));
            SkinMaterial.SetTexture("_Metallic", Assets.Texture("ext_ms.png", true));
            SkinMaterial.SetTexture("_Normal", Assets.Texture("ext_n.jpg", true));
            SkinMaterial.SetTexture("_NormalDmg", Assets.Texture("ext_n.jpg", true));
            SkinMaterial.SetFloat("_Glossiness", 0f); SkinMaterial.SetFloat("_HitPoints", 100f);

            PlainMaterial = Clone(SkinMaterial, "plain");
            var white = Flat("white", true, new Color32(255, 255, 255, 255)); var bump = Flat("bump", true, new Color32(128, 128, 255, 255));
            PlainMaterial.SetTexture("_AO", white); PlainMaterial.SetTexture("_Normal", bump); PlainMaterial.SetTexture("_NormalDmg", bump);

            // the game's own meshes must not stay in the lists of parts that are painted or damaged
            foreach (var part in prefab.GetComponentsInChildren<UnitPart>(true)) DamageRenderers(part).Clear();
            // and nothing of the Revoker's shape may show: everything is emptied, then filled with our model
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
                if (!Keep.Contains(f.name)) f.sharedMesh = null;
        }

        /// <summary>Game pieces that stay: flame, seat, wheel chocks. The pilot is no plain mesh and stays too.</summary>
        private static readonly HashSet<string> Keep = new HashSet<string> { "afterburner_flame", "afterburner_nozzle_glow", "EjectionSeat", "chocks", "navlight_effects_L" };

        // ---------------------------------------------------------------- the airframe
        private static void PlaceParts()
        {
            var at = Pivots.At;
            foreach (string n in new[] { "tail", "nozzle" }) Place(n, at[n]);
            Place("thrustTransform", new Vector3(0f, 0f, -5.7f));
            Place("afterburner_flame", new Vector3(0f, 0f, -5.0f)).localScale = Vector3.one * .85f;
            Place("afterburner_nozzle_glow", new Vector3(0f, 0f, -5.16f)).localScale = Vector3.one * .85f;
            Move("heat_haze", new Vector3(0f, 0f, -5.7f));
            Move("flareEjectorL", new Vector3(-.85f, -.30f, -4.4f)); Move("flareEjectorR", new Vector3(.85f, -.30f, -4.4f));
            foreach (string n in new[] { "fuselage", "cockpit", "nose" }) Place(n, at[n]);
            Move("vaporCone", new Vector3(0f, .2f, .2f));
            Place("targetCamForward", new Vector3(0f, -.36f, 5.9f)); // under the nose, where the built-in camera looks from
            Move("targetCamRear", new Vector3(0f, 3.8f, -7.6f)); Move("landingCamPoint", new Vector3(0f, -.8f, -6.4f));
            Place("nose_liftNormal", at["nose"], Quaternion.Euler(0f, 0f, 90f));
            foreach (string s in Sides)
            {
                foreach (string n in new[] { "cheek_", "canard_" }) Place(n + s, at[n + s]);
                Place("canard_" + s + "_visible", at["canard_" + s + "_visible"]); Place("canard_" + s + "_liftNormal", at["canard_" + s]);
            }
            foreach (string n in new[] { "geardoor_FL", "geardoor_FR" }) Place(n, at[n]);
            foreach (string s in Sides)
            {
                foreach (string n in new[] { "wing1a_", "wing2_", "wingtip_" }) Place(n + s, at[n + s]);
                float x = s == "L" ? -1f : 1f;
                Place("wing2_" + s + "_liftNormal", at["wing2_" + s]);
                Place("aileron_" + s, at["aileron_" + s]); Place("aileron_" + s + "_visible", at["aileron_" + s + "_visible"], Assets.ElevonFrame(s));
                Place("flap_" + s, at["flap_" + s]); Place("flap_" + s + "_visible", at["flap_" + s + "_visible"], Assets.ElevonFrame(s));
                Move("navlight_effects_" + s, new Vector3(x * 4.33f, -.33f, -2.2f));
                Move("wingtipvortex_" + s, new Vector3(x * 4.33f, -.33f, -4.5f));
                Move("wingVapor_" + s, new Vector3(x * 1.8f, -.05f, -.2f));
                Place("intake_" + s, at["intake_" + s]);
                Place("airbrake_" + s, at["airbrake_" + s]);
                Place("geardoor_" + s, at["geardoor_" + s]);
            }
            Place("vstab1", at["vstab1"]); Place("vstab1_liftnormal", at["vstab1"], Quaternion.Euler(0f, 0f, 90f));
            Place("vstab2", at["vstab2"]); Place("vstab2_liftnormal", at["vstab2"], Quaternion.Euler(0f, 0f, 90f));
            Place("rudder", at["rudder"]); Place("rudder_visible", at["rudder_visible"], Assets.RudderFrame);

            foreach (string n in new[] { "tail", "nozzle", "fuselage", "cockpit", "nose", "geardoor_FL", "geardoor_FR", "vstab1", "vstab2", "rudder_visible" }) Skin(n);
            var body = Show(root, "Fighter1", SkinMaterial); DamageRenderers(root.GetComponent<UnitPart>()).Add(body);
            foreach (string s in Sides)
                foreach (string n in new[] { "cheek_?", "canard_?_visible", "intake_?", "wing1a_?", "wing2_?", "wingtip_?", "flap_?_visible", "aileron_?_visible", "airbrake_?", "geardoor_?" }) Skin(n.Replace("?", s));

            // collision shapes
            foreach (var c in prefab.GetComponentsInChildren<MeshCollider>(true))
            {
                string mesh = "hull_" + (c.transform == root ? "Fighter1" : c.name);
                if (Assets.Has(mesh)) { c.convex = true; c.sharedMesh = Assets.Mesh(mesh); }
                else if (c.name != "EjectionSeat") Plugin.Log.LogWarning("no collision shape for " + c.name);
            }
        }

        // ---------------------------------------------------------------- weight, wings, engine, controls
        private static void Flight(Aircraft aircraft, AircraftParameters par)
        {
            // our own thin delta wing: gentle lift that keeps growing to high angles, and a lot of drag when it does
            var lift = new Keyframe[129]; var drag = new Keyframe[129];
            for (int i = 0; i < 129; i++)
            {
                float a = (i - 64) * .04908734f; Delta(a, out float cl, out float cd);
                lift[i] = new Keyframe(a, cl); drag[i] = new Keyframe(a, cd);
            }
            var wing = new Airfoil { name = "LionL1_delta", liftCoef = Straight(lift), dragCoef = Straight(drag) };
            int own = par.airfoils.Length;
            par.airfoils = par.airfoils.Concat(new[] { wing }).ToArray();

            Part("Fighter1", 1.5f, .245f, 1250f, own); Part("tail", 1.0f, .23f, 1150f, own); Part("fuselage", 2.2f, .17f, 995f, own);
            Part("cockpit", 1.0f, .06f, 750f, own); Part("nose", .5f, .03f, 535f, own, "nose_liftNormal");
            Part("vstab1", 2.7f, .012f, 130f, 1, "vstab1_liftnormal"); Part("vstab2", 1.6f, 0f, 70f, 1, "vstab2_liftnormal");
            var fin = NewChild(Node("rudder_visible"), "rudder_lift", Pivots.At["rudder"], 14); // turns with the rudder; its up is the jet's right
            fin.rotation = root.rotation * Quaternion.Euler(0f, 0f, 90f);
            Part("rudder", 1.2f, 0f, 55f, 1, "rudder_lift"); Surface("rudder", 0f, 0f, -25f);
            foreach (string s in Sides)
            {
                float k = s == "L" ? -1f : 1f;
                Part("cheek_" + s, .8f, .03f, 130f, own); Part("intake_" + s, .6f, .03f, 120f, own);
                Part("canard_" + s, 2.4f, .004f, 60f, own, "canard_" + s + "_visible"); Surface("canard_" + s, 8f, 0f, 0f); // the foreplanes turn as a whole
                Part("wing1a_" + s, 5.6f, .02f, 320f, own); Part("wing2_" + s, 4.0f, 0f, 190f, own, "wing2_" + s + "_liftNormal"); Part("wingtip_" + s, 1.9f, .006f, 100f, own);
                Part("flap_" + s, 2.6f, 0f, 80f, own, "flap_" + s + "_visible"); Part("aileron_" + s, 1.4f, 0f, 48f, own, "aileron_" + s + "_visible");
                // the Revoker's flap becomes the inner of two elevons on each side
                Joints("flap_" + s, 30000f, ("wing2_" + s, null), ("Fighter1", "wing2_" + s));
                var cs = Node("flap_" + s).gameObject.AddComponent<ControlSurface>();
                foreach (var f in typeof(ControlSurface).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                    if (f.IsDefined(typeof(SerializeField), false)) f.SetValue(cs, f.GetValue(Node("aileron_" + s).GetComponent<ControlSurface>()));
                Priv.Set(cs, "attachedSurface", Node("flap_" + s).GetComponent<UnitPart>()); Priv.Set(cs, "visibleMesh", Node("flap_" + s + "_visible").gameObject);
                Surface("flap_" + s, -25f, k * 18f, 0f); Surface("aileron_" + s, -25f, k * 26f, 0f);
            }
            // the body part hangs at the jet's origin; its weight and lift belong further back and up
            var body = NewChild(root, "body_centre", new Vector3(0f, .10f, -1.9f), 14);
            Priv.Set<UnitPart>(root.GetComponent<UnitPart>(), "centerOfMass", body); Priv.Set(root.GetComponent<AeroPart>(), "liftNormal", body);

            Fuel(root.gameObject, 900f); Fuel(Node("fuselage").gameObject, 822f);
            foreach (string s in Sides)
            {
                Fuel(Node("wing1a_" + s).gameObject, 500f);
                Priv.Set(Node("wing1a_" + s).GetComponent<FuelTank>(), "connectedTanks", new[] { root.GetComponent<FuelTank>(), Node("fuselage").GetComponent<FuelTank>() });
            }

            var jet = prefab.GetComponent<Turbojet>();
            Priv.Set(jet, "maxThrust", 60000f); Priv.Set(jet, "maxSpeed", 520f); Priv.Set(jet, "thrustVectoring", Vector3.zero); Priv.Set(jet, "fuelConsumptionMax", 1.05f);
            var burner = ((IList)Priv.Get<JetNozzle, object>(Node("nozzle").GetComponent<JetNozzle>(), "afterburners"))[0]!;
            Priv.Field(burner.GetType(), "thrust").SetValue(burner, 31500f); Priv.Field(burner.GetType(), "fuelConsumption").SetValue(burner, 4.0f);

            var filter = Node("cockpit").GetComponent<ControlsFilter>();
            var fly = Priv.Get<ControlsFilter, object>(filter, "flyByWire");
            void Set(string n, float v) => Priv.Field(fly.GetType(), n).SetValue(fly, v);
            Set("gLimitPositive", 9.8f); Set("cornerSpeed", 150f); Set("alphaLimiter", 23f); Set("alphaLimiterStrength", .12f); Set("pFactorFast", 10f); Set("dFactorFast", 1f);
            Set("maxRollAngularVel", 5f); Set("maxRollSpeed", 300f); Set("rollTightness", .75f); Set("takeoffSpeed", 60f);

            var radar = Node("nose").GetComponent<Radar>();
            var rp = radar.RadarParameters; rp.maxRange = 50000f; radar.RadarParameters = rp;

            par.aircraftName = "Lion L1"; par.rankRequired = 3; par.takeoffSpeed = 80f; par.landingSpeed = 82f; par.shortLandingSpeed = 82f; par.cornerSpeed = 170f;
            par.turningRadius = 1500f; par.takeoffDistance = 1100f; par.aircraftGLimit = 9f; par.maxSpeed = 536f;
        }

        /// <summary>Lift and drag of the wing at an angle in radians. The flight numbers were checked with these in a simulation outside the game.</summary>
        internal static void Delta(float a, out float cl, out float cd)
        {
            const float slope = 2.85f, top = 1.14f, rest = .0100f, induced = .26f;
            float side = a >= 0f ? 1f : -1f, b = Mathf.Abs(a);
            if (b > Mathf.PI / 2f) { b = Mathf.PI - b; side = -side; }
            float d = b * Mathf.Rad2Deg;
            float Curve(float r) => top * (1f - Mathf.Exp(-Mathf.Pow(slope * r / top, 1.15f)));
            cl = d < 32f ? Curve(b) : Curve(32f * Mathf.Deg2Rad) * Mathf.Cos((d - 32f) * 90f / 58f * Mathf.Deg2Rad);
            cd = rest + induced * cl * cl + .9f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(b)), 2.5f) + Mathf.Max(0f, d - 45f) / 45f * .5f;
            cl *= side;
        }

        private static AnimationCurve Straight(Keyframe[] k)
        {
            for (int i = 0; i < k.Length; i++)
            {
                float into = i > 0 ? (k[i].value - k[i - 1].value) / (k[i].time - k[i - 1].time) : 0f;
                float outOf = i < k.Length - 1 ? (k[i + 1].value - k[i].value) / (k[i + 1].time - k[i].time) : 0f;
                k[i].inTangent = into; k[i].outTangent = outOf;
            }
            return new AnimationCurve(k);
        }

        private static void Part(string name, float area, float drag, float mass, int airfoil, string? lift = null)
        {
            var p = Node(name).GetComponent<AeroPart>();
            p.mass = mass; p.dragArea = drag;
            Priv.Set(p, "wingArea", area); Priv.Set(p, "streamlining", 0f); Priv.Set(p, "airfoil", airfoil);
            Priv.Set(p, "centerOfLift", Vector3.zero); Priv.Set(p, "liftNormal", lift == null ? p.transform : Node(lift));
            if (name != "Fighter1") Priv.Set<UnitPart>(p, "centerOfMass", NewChild(p.transform, name + "_centre", Pivots.At[name], 14));
        }

        private static void Surface(string name, float pitch, float roll, float yaw)
        {
            var c = Node(name).GetComponent<ControlSurface>();
            Priv.Set(c, "pitchRange", pitch); Priv.Set(c, "rollRange", roll); Priv.Set(c, "yawRange", yaw); Priv.Set(c, "brakeRange", 0f); Priv.Set(c, "servoSpeed", 70f);
        }

        private static void Joints(string name, float strength, params (string to, string? through)[] list)
        {
            var part = Node(name).GetComponent<AeroPart>();
            var old = Priv.Get<AeroPart, PartJoint[]>(part, "joints");
            Priv.Set(part, "joints", list.Select(j => new PartJoint
            {
                connectedPart = Node(j.to).GetComponent<UnitPart>(), tensor = j.through == null ? null : Node(j.through).GetComponent<UnitPart>(),
                solverIterations = 6, breakForce = strength, breakTorque = strength, breakSound = old.Length > 0 ? old[0].breakSound : null
            }).ToArray());
        }

        private static void Fuel(GameObject go, float litres) => Priv.Set(go.GetComponent<FuelTank>(), "fuelCapacity", litres);

        // ---------------------------------------------------------------- wheels
        private static void Gear()
        {
            var at = Pivots.At; const float ground = -1.95f;
            Place("gearHinge_F", at["gear_F"]); Place("gear_F", at["gear_F"]);
            Place("bumpstop_F", new Vector3(0f, -1.446f, 3.05f)); Place("gear_F_unsprung", at["gear_F_unsprung"]); Place("wheel_F", at["wheel_F"]);
            Leg("gear_F", .55f, .48f, .27f, 92f, 0f, new Vector3(0f, -.5f, 0f), new Vector3(.14f, .9f, .2f), ("geardoor_FL", -90f), ("geardoor_FR", 90f), ("geardoor_FF", 90f));
            foreach (string s in Sides)
            {
                float k = s == "L" ? -1f : 1f; Vector3 top = at["gear_" + s + "_sprung"], wheel = at["wheel_" + s];
                // the leg swings forward and inward about a slanted line: the mount is turned so that this line is its X axis, and everything below it is turned back
                Vector3 down = new Vector3(k * .575f, -1f, -.10f).normalized, up = new Vector3(-k * .22f, .24f, 1.05f).normalized, line = Vector3.Cross(down, up).normalized;
                Place("gearMount_" + s, top, Quaternion.LookRotation(down, Vector3.Cross(down, line))); var hinge = Node("gearHinge_" + s); hinge.localPosition = Vector3.zero; hinge.localRotation = Quaternion.identity; hinge.localScale = Vector3.one;
                Place("gear_" + s + "_sprung", top);
                Place("gear_" + s + "_unsprung", at["gear_" + s + "_unsprung"]); Place("wheel_" + s, wheel); Place("axle_" + s, wheel);
                Place("bumpstop_" + s, new Vector3(at["gear_" + s + "_unsprung"].x, -1.504f, wheel.z)); Place("castPoint_" + s, new Vector3(wheel.x, -1.504f, wheel.z));
                Leg("gear_" + s + "_sprung", .55f, .5f, .35f, Vector3.Angle(down, up), 0f, new Vector3(k * .25f, -.5f, 0f), new Vector3(.2f, .8f, .3f), ("geardoor_" + s, k * 115f));
                Priv.Set(Node("gear_" + s + "_sprung").GetComponent<LandingGear>(), "hingeFoldMotion", Vector3.zero);
                Skin("gear_" + s + "_sprung"); Skin("gear_" + s + "_unsprung"); Skin("wheel_" + s);
            }
            Skin("gear_F"); Skin("gear_F_unsprung"); Skin("wheel_F");
            Place("geardoorHinge_FF", new Vector3(0f, -.80f, 3.2f), Quaternion.Euler(0f, -90f, 0f)); Move("gearlight_F", new Vector3(0f, -.95f, 3.2f));

            foreach (var c in prefab.GetComponentsInChildren<Transform>(true).Where(t => t.name == "chocks"))
            {
                string w = c.parent.name; float x = w.Contains("_L") ? -1.155f : w.Contains("_R") ? 1.155f : 0f;
                Place(c, new Vector3(x, ground, x == 0f ? 2.95f : -.91f)).localScale = Vector3.one * (x == 0f ? .9f : 1.3f);
            }
        }

        private static void Leg(string name, float travel, float limit, float radius, float fold, float strut, Vector3 centre, Vector3 size, params (string door, float open)[] doors)
        {
            var g = Node(name).GetComponent<LandingGear>();
            Priv.Set(g, "suspensionTravel", travel); Priv.Set(g, "maxCompression", limit); Priv.Set(g, "wheelRadius", radius); Priv.Set(g, "foldDegrees", fold); Priv.Set(g, "strutRotation", strut);
            Priv.Set(g, "movingParts", new GearPart[0]); Priv.Set(g, "hingeBaseAngles", Vector3.zero); Priv.Set(g, "extendedDrag", name == "gear_F" ? .8f : 1.4f);
            Priv.Set(g, "gearDoors", doors.Select(d => new LandingGear.GearDoor { transform = Node(d.door), closedAngle = Vector3.zero, openAngle = new Vector3(0f, 0f, d.open) }).ToList());
            var box = Node(name).GetComponent<BoxCollider>(); box.center = centre; box.size = size;
        }

        // ---------------------------------------------------------------- cockpit
        private static void Cockpit(Aircraft aircraft)
        {
            var at = Pivots.At; const int inside = 3, outside = 0;
            var intMat = Clone(PrefabMaterial("cockpit_interior"), "cockpit");
            intMat.SetTexture("_BaseMap", Assets.Texture("cock_c.jpg")); intMat.SetTexture("_MainTex", Assets.Texture("cock_c.jpg"));
            intMat.SetTexture("_BumpMap", Assets.Texture("cock_n.jpg", true)); intMat.SetTexture("_MetallicGlossMap", Assets.Texture("cock_ms.png", true)); intMat.SetTexture("_OcclusionMap", Assets.Texture("cock_ao.jpg", true));
            Material Screen(string n) => Clone(PrefabMaterial("targetScreen"), n);

            Place("cockpit_interior", at["cockpit"]); Place("cockpit_interior_simple", at["cockpit"]); Place("targetScreen", at["cockpit"]);
            var inner = Node("cockpit_interior");
            var renderers = new List<Renderer>(); // seen only by the pilot
            var statics = NewChild(inner, "c_static", at["c_static"], inside); renderers.Add(Show(statics, "c_static", intMat));
            Place("joystick", at["c_stick"]).gameObject.layer = inside; renderers.Add(Show(Node("joystick"), "c_stick", intMat));
            Place("throttle", at["c_throttle"]).gameObject.layer = inside; renderers.Add(Show(Node("throttle"), "c_throttle", intMat));
            var ink = Screen("ink"); ink.SetTexture("_EmissionMap", Texture2D.whiteTexture); ink.SetColor("_BaseColor", new Color(.8f, .83f, .82f)); ink.SetColor("_EmissionColor", new Color(.25f, .27f, .27f));
            var dials = Screen("dials"); dials.SetTexture("_EmissionMap", Assets.Texture("dials.png")); dials.SetTexture("_BaseMap", Assets.Texture("dials.png")); dials.SetColor("_BaseColor", Color.white); dials.SetColor("_EmissionColor", Color.white * .5f);
            void Inside(string n, Material m) => renderers.Add(Show(NewChild(inner, n, at[n], inside), n, m));
            Inside("c_ink", ink); Inside("c_dials", dials);
            Inside("c_left", Screen("left")); Inside("c_right", Screen("right")); Inside("c_keypad", Screen("keypad")); Inside("c_adi", Screen("adi"));
            foreach (int i in LionCockpit.LampsHere) Inside("c_lamp" + i, Screen("lamp" + i));
            foreach (string n in new[] { "spd", "g", "noz", "rpm", "temp", "oil", "fuel", "alt" }) Inside("c_needle_" + n, ink);

            // the middle screen: LionCockpit draws the target camera and its words on it
            var middle = Node("targetScreen"); middle.position = root.TransformPoint(at["c_middle"]); middle.gameObject.layer = inside;
            middle.GetComponent<MeshFilter>().sharedMesh = LionCockpit.MiddleScreen(); renderers.Add(middle.GetComponent<MeshRenderer>());

            // the canopy: glass outside for everybody else, glass inside for the pilot
            Place("canopyHingea", at["canopyFrame"]); Place("canopyHingeb", at["canopyFrame"]); Place("canopyFrame", at["canopyFrame"]);
            // from outside: thin clear glass that still mirrors the sky. The Revoker's own tint is painted for its canopy and comes out dark on ours
            var outer = Clone(Node("canopyGlass_exterior").GetComponent<Renderer>().sharedMaterials.FirstOrDefault(m => m != null && m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) ?? PrefabMaterial("canopyGlass_exterior"), "clearcanopy");
            foreach (string n in new[] { "_BaseColor", "_Color" }) outer.SetColor(n, new Color(.62f, .72f, .72f, .09f));
            outer.SetFloat("_Metallic", 0f); outer.SetFloat("_Smoothness", .93f);
            foreach (string n in new[] { "canopyGlass_exterior", "canopyGlass_interior", "canopyFrame_int", "canopyFrame_int_simple" }) Place(n, at["canopyFrame"]);
            var outsideOnly = new List<Renderer>();
            // the pilot's own canopy: a slim frame and clear glass on the parts that the game swings open
            var clear = Clone(PrefabMaterial("canopyGlass_interior"), "clearglass");
            // the game's glass is full of dust and scratches: flat pictures instead of those, but the cracks after a hit stay
            clear.SetTexture("Texture2D_15033af04b7f42909945f09cd1b851a9", Flat("glass_colour", false, new Color32(190, 205, 205, 26)));
            clear.SetTexture("_Transmission_Strength", Flat("glass_strength", true, new Color32(4, 4, 4, 255)));
            clear.SetTexture("_Transmission_Roughness", Flat("glass_rough", true, new Color32(40, 40, 40, 255)));
            clear.SetColor("Color_ebc4234c048d46f093d81898c9ff2cd0", new Color(.18f, .25f, .24f, .1f));
            foreach (string n in new[] { "canopyFrame_int", "canopyGlass_interior" }) Node(n).gameObject.layer = inside;
            renderers.Add(Show(Node("canopyFrame_int"), "c_hood", intMat));
            var hood = Show(Node("canopyGlass_interior"), "c_hoodglass", clear); renderers.Add(hood);
            Priv.Set(aircraft.GetComponentInChildren<Canopy>(true), "glassRenderers", new Renderer[] { hood }); // this one cracks
            // the sight and the glass over the dials
            Inside("c_hudglass", clear); Inside("c_dialglass", clear);
            // everybody else sees the painted frames and the tinted glass
            outsideOnly.Add(Show(Node("canopyGlass_exterior"), "hoodglass", outer)); outsideOnly.Add(Skin("canopyFrame"));
            NewChild(Node("cockpit"), "windframe", at["windframe"], outside); outsideOnly.Add(Skin("windframe"));
            var front = Show(NewChild(Node("cockpit"), "windscreen_exterior", at["windscreen"], outside), "windscreen", outer);
            front.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; outsideOnly.Add(front); // glass that throws a shadow leaves the cockpit dark
            outsideOnly.Add(Show(Node("cockpit_interior_simple"), "cockpit_interior_simple", SkinMaterial));

            Priv.Set(aircraft, "cockpitRenderers", renderers.ToArray());
            Priv.Set(aircraft, "exteriorRenderers", outsideOnly.ToArray());

            // the pilot's place, found by putting the helmet at the eye point the cockpit was drawn for
            var seat = Node("cockpit").Cast<Transform>().First(t => t.name == "pilot"); seat.localPosition = new Vector3(0f, .152f, .002f);

            // game parts that point at things: the warning lights stay hidden, ours show the same and more
            var game = inner.GetComponent<Cockpit>();
            foreach (var lever in (Array)Priv.Field(typeof(Cockpit), "throttles").GetValue(game)) Priv.Field(lever.GetType(), "range").SetValue(lever, 45f); // the Revoker's long arm needs 6.5 degrees, ours swings from IDLE to A/B
            var screen = Priv.Get<Cockpit, GameObject>(game, "tacScreenUIPrefab");
            Priv.Set(game, "tacScreenUIPrefab", LionCockpit.ScreenLayout(screen, Holder.transform));
        }

        private static readonly Dictionary<string, Material> gameMaterials = new Dictionary<string, Material>();
        private static Material PrefabMaterial(string n) => gameMaterials.TryGetValue(n, out var m) ? m : gameMaterials[n] = Node(n).GetComponent<Renderer>().sharedMaterial;

        // ---------------------------------------------------------------- the shape far away
        private static void FarModel()
        {
            var far = Plain("far", .3f, new Color32(140, 128, 108, 255));
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_lod1")).ToArray())
            {
                string p = t.parent.name; if (p.EndsWith("_visible")) p = p.Substring(0, p.Length - 8);
                if (!Assets.Has("hull_" + p)) continue;
                Place(t, Pivots.At[p]); farModel.Add(Show(t, "hull_" + p, far));
            }
            farModel.Add(Show(NewChild(root, "Fighter1_far", Vector3.zero, 14), "hull_Fighter1", far));

            var group = Node("cockpit").GetComponent<LODGroup>();
            var near = prefab.GetComponentsInChildren<Renderer>(true).Where(r => !farModel.Contains(r) && r.GetComponentInParent<ParticleSystem>(true) == null
                && !(r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter f && f.sharedMesh == null)).ToList();
            foreach (var old in group.GetLODs()[0].renderers) if (old != null && old is ParticleSystemRenderer) near.Add(old);
            group.localReferencePoint = new Vector3(0f, .2f, .7f); group.size = 16f;
            group.SetLODs(new[] { new LOD(.015f, near.Distinct().ToArray()), new LOD(.0005f, farModel.ToArray()) });
        }
    }
}
