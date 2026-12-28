using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace LionL1
{
    /// <summary>Everything that moves, lights up or speaks in the cockpit. Only runs for the jet you fly.</summary>
    public sealed class LionCockpit : MonoBehaviour
    {
        // every warning the cockpit knows; the Lion's panel has a lamp for eight of them, in the order of LampsHere
        private enum Lamp { Lock, Missile, Master, FlaresLow, Fire, FuelLow, Engine, Controls, Laser, Pod, Gear, Canopy, Tanks, Airbrake, PullUp, Chute, Stall }
        internal static readonly int[] LampsHere = { 0, 1, 4, 16, 8, 9, 5, 14 };
        private static readonly int emission = Shader.PropertyToID("_EmissionColor"), baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color yellow = new Color(1f, .72f, .1f), red = new Color(1f, .08f, .04f), green = new Color(.2f, 1f, .3f);
        private static readonly string[] needleNames = { "spd", "g", "noz", "rpm", "temp", "oil", "fuel", "alt" };

        private Aircraft aircraft = null!;
        private LionSystems systems = null!;
        private bool live; private float nextLook, nextFast, nextSlow;
        private Turbojet? jet; private JetNozzle? nozzle; private LaserDesignator? laser; private MissileWarning? warning; private CockpitWarningLights? gameLights; private Renderer? pullUpLight;
        private readonly Material?[] lamps = new Material?[17]; private readonly bool[] lit = new bool[17];
        private readonly Transform?[] needles = new Transform?[8]; private readonly float[] shown = new float[8], wanted = new float[8];
        private Painter? left, right, lines, horizon; private Texture? gamePicture; private float mapReach = 40000f; private readonly StoresView view = new StoresView();
        private int leftPage, middlePage, rightPage; private Painter? middle; private Texture? cameraPicture;
        private Canopy? hood;
        private bool engineHurt, engineDead; private FuelTank[] engineTanks = new FuelTank[0], wingTanks = new FuelTank[0]; private float slowSince = -1f; private bool stalling; private UnitPart[] controls = new UnitPart[0];
        private FlareEjector? flares; private RadarJammer? jammer; private PowerSupply? power;
        private readonly Dictionary<Unit, (float time, bool locked)> radars = new Dictionary<Unit, (float, bool)>();
        private readonly List<Threat> radarList = new List<Threat>(), missileList = new List<Threat>();
        private AudioClip? gamePullUp;

        // ---------------------------------------------------------------- the middle screen
        // The game's camera draws a wide picture (360 x 240) and writes its words over it. Our screen is tall, so the whole picture stands at the
        // top and we write the same words under it. The marks on the target stay in the picture.
        private static readonly Rect map = Rect.MinMaxRect(-418f, -104f, -60f, 254f);
        private const float HalfW = .093f, HalfH = .120f;
        /// <summary>The camera picture at the top over the full width. What comes below it is covered by the strip.</summary>
        private static readonly Rect wholePicture = new Rect(0f, 1f - 1200f / Pages.CameraHeight, 1f, 1200f / Pages.CameraHeight);
        /// <summary>The middle of the camera picture, as large as the screen allows.</summary>
        private static readonly Rect closeUp = new Rect(.5f - 930f / 1200f / 1.5f / 2f, 0f, 930f / 1200f / 1.5f, 1f);
        private readonly CameraView camera = new CameraView(); private TargetScreenUI? camWords; private bool cameraOn; private float nextWords;
        private static readonly string[] wordsOnPicture = { "typeText", "pilotText", "distance", "heading", "altitude", "rel_altitude", "speed", "rel_speed", "magText", "modeText", "gridText", "bearingText" };

        internal static Mesh MiddleScreen()
        {
            var m = new Mesh { name = "lion_middle", hideFlags = HideFlags.DontUnloadUnusedAsset };
            m.SetVertices(new List<Vector3> { new Vector3(-HalfW, -HalfH), new Vector3(-HalfW, HalfH), new Vector3(HalfW, HalfH), new Vector3(HalfW, -HalfH) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            m.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back }); m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        private static string Words(TargetScreenUI ui, string field) => Priv.Get<TargetScreenUI, TextMeshProUGUI>(ui, field) is TextMeshProUGUI t && t != null ? t.text ?? "" : "";

        /// <summary>The value without the game's short name in front ("RNG 12km", "MODE: IR"). Our letters have no degree sign.</summary>
        private static string Value(string s)
        {
            int cut = s.IndexOf(' '); s = cut >= 0 ? s.Substring(cut + 1) : s; return s.Replace("\u00b0", "").Trim();
        }

        /// <summary>Our letters are plain Latin: a name in another alphabet would be a row of question marks.</summary>
        private static string Readable(string s) => s.Count(c => c > 126) > 1 ? "Pilot : player" : s;

        private void ReadCamera()
        {
            var cam = aircraft.targetCam; var eye = cam == null ? null : Priv.Get<TargetCam, Camera>(cam, "cam"); cameraOn = eye != null && eye.enabled;
            var landing = cam == null ? null : Priv.Get<TargetCam, GameObject>(cam, "canvasObjectLanding"); camera.Landing = cameraOn && landing != null && landing.activeSelf;
            var ui = cam == null ? null : Priv.Get<TargetCam, TargetScreenUI>(cam, "targetScreenUI");
            if (ui != null && ui != camWords)
            {
                camWords = ui; // a new one: take the words off the picture, each with the dark box that holds it
                foreach (string n in wordsOnPicture) if (Priv.Get<TargetScreenUI, TextMeshProUGUI>(ui, n) is TextMeshProUGUI t && t != null && t.transform.parent != null && t.transform.parent != ui.transform) t.transform.parent.gameObject.SetActive(false);
            }
            var type = ui == null ? null : Priv.Get<TargetScreenUI, TextMeshProUGUI>(ui, "typeText");
            camera.HasTarget = cameraOn && !camera.Landing && type != null && type.gameObject.activeSelf && aircraft.weaponManager.GetTargetList().Count > 0;
            if (!camera.HasTarget || ui == null || type == null) return;
            camera.Name = type.text ?? ""; camera.Side = type.color;
            var pilot = Priv.Get<TargetScreenUI, TextMeshProUGUI>(ui, "pilotText"); camera.Pilot = pilot != null && pilot.gameObject.activeSelf ? Readable(pilot.text ?? "") : "";
            camera.Range = Value(Words(ui, "distance")); camera.Heading = Value(Words(ui, "heading")); camera.Altitude = Value(Words(ui, "altitude")); camera.Higher = Value(Words(ui, "rel_altitude"));
            camera.Speed = Value(Words(ui, "speed")); camera.Closing = Value(Words(ui, "rel_speed")); camera.Grid = Value(Words(ui, "gridText")); camera.Mode = Value(Words(ui, "modeText")); camera.Zoom = Value(Words(ui, "magText"));
            camera.Bearing = cam!.GetCamMount().localEulerAngles.y;
        }

        private void DrawMiddle(Painter p)
        {
            bool fresh = Time.time >= nextWords;
            if (fresh)
            {
                nextWords = Time.time + .1f; ReadCamera();
                if (middlePage == 1 && cameraOn && !camera.Landing) p.Sheet.Clear(); else Pages.Camera(p.Sheet, camera, cameraOn && cameraPicture != null);
            }
            else if (!cameraOn) return;
            bool close = middlePage == 1 && !camera.Landing;
            p.Paint(new Color(.0012f, .0021f, .003f), cameraOn ? cameraPicture : null, close ? closeUp : wholePicture, !fresh);
        }

        /// <summary>The piece of the game's picture that fills the right screen: the map over the full width at the top. What comes below it is covered by the list.</summary>
        private static readonly Rect mapPiece = new Rect((map.xMin + 512f) / 1024f, (map.yMax - map.width * 1200f / Pages.MapSize + 256f) / 512f, map.width / 1024f, map.width * 1200f / Pages.MapSize / 512f);

        /// <summary>A copy of the Revoker's cockpit picture with the camera moved to the right half, off the map. The weapon list there is replaced by our left screen.</summary>
        internal static GameObject ScreenLayout(GameObject from, Transform holder)
        {
            var go = Instantiate(from, holder); go.name = "LionL1_tacScreen";
            var canvas = go.transform.Find("Canvas") ?? throw new InvalidOperationException("the cockpit picture has no Canvas");
            foreach (string n in new[] { "TargetCam", "LandingCam" })
            {
                var r = canvas.Find(n) as RectTransform;
                if (r == null) { Plugin.Log.LogWarning("cockpit picture: no " + n); continue; }
                r.anchoredPosition = new Vector2(293.5f, 74.5f); r.localScale = Vector3.one * (1.472f * .8f);
            }
            var weapons = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WeaponPanel");
            if (weapons != null)
            {
                foreach (var p in weapons.GetComponentsInChildren<PylonIndicator>(true)) DestroyImmediate(p);
                weapons.gameObject.SetActive(false);
            }
            return go;
        }

        // ---------------------------------------------------------------- start
        private void Awake()
        {
            aircraft = GetComponent<Aircraft>(); systems = GetComponent<LionSystems>();
            // all found now: when the jet starts to fly, the game takes its parts out from under it
            foreach (var r in GetComponentsInChildren<Renderer>(true)) parts[r.name] = r;
            jet = GetComponent<Turbojet>(); nozzle = GetComponentInChildren<JetNozzle>(true); laser = GetComponentInChildren<LaserDesignator>(true); hood = GetComponentInChildren<Canopy>(true);
            controls = GetComponentsInChildren<ControlSurface>(true).Select(c => c.GetComponent<UnitPart>()).Where(p => p != null).ToArray();
            // the two tanks in the body lie around the engine
            var tanks = GetComponentsInChildren<FuelTank>(true);
            engineTanks = tanks.Where(t => !t.name.StartsWith("wing")).ToArray(); wingTanks = tanks.Except(engineTanks).ToArray();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("c_needle_")) { int i = Array.IndexOf(needleNames, t.name.Substring(9)); if (i >= 0) { needles[i] = t; t.localRotation = Quaternion.Euler(0f, 0f, 135f); } }
            }
        }

        private readonly Dictionary<string, Renderer> parts = new Dictionary<string, Renderer>();
        private Renderer? Part(string name) => parts.TryGetValue(name, out var r) && r != null ? r : null;

        private void Begin()
        {
            live = true;
            warning = aircraft.GetMissileWarningSystem();
            gameLights = aircraft.cockpitWarningLights;
            if (gameLights != null) { pullUpLight = Priv.Get<CockpitWarningLights, Renderer>(gameLights, "terrainWarningRenderer"); gamePullUp = Priv.Get<CockpitWarningLights, AudioClip>(gameLights, "terrainWarningClip"); }
            aircraft.countermeasureManager.TryGetFlareEjector(out flares); aircraft.countermeasureManager.TryGetRadarJammer(out jammer); power = aircraft.GetPowerSupply();
            aircraft.onRadarWarning += RadarSeen;
            if (jet != null) { jet.OnEngineDamage += EngineHurt; jet.OnEngineDisable += EngineDead; }

            for (int i = 0; i < 17; i++)
            {
                var r = Part("c_lamp" + i); if (r == null) continue;
                var m = lamps[i] = r.material; m.SetTexture("_EmissionMap", Texture2D.whiteTexture); m.EnableKeyword("_EMISSION"); lit[i] = true; Light((Lamp)i, false);
            }
            Painter? Screen(string part, float w, float h, float scale) { var r = Part(part); return r == null ? null : new Painter(part, r, w, h, scale); }
            left = Screen("c_left", 930f, 1200f, .75f); right = Screen("c_right", 930f, 1200f, .75f); lines = Screen("c_keypad", 520f, 480f, .5f); horizon = Screen("c_adi", 500f, 500f, .5f);
            var screen = Part("targetScreen");
            var tac = GetComponentInChildren<TacScreen>(true); if (tac == null && aircraft.cockpit != null) tac = aircraft.cockpit.GetComponentInChildren<TacScreen>(true);
            if (tac != null) { gamePicture = Priv.Get<TacScreen, RenderTexture>(tac, "renderTexture"); mapReach = Mathf.Max(1000f, Priv.Get<TacScreen, float>(tac, "displaySize") / 2f); }
            else { gamePicture = screen != null ? screen.sharedMaterial.GetTexture("_EmissionMap") : null; Plugin.Log.LogWarning("the game's cockpit picture was not found, the map takes the screen's own"); }
            // the game's camera draws into one picture; the cockpit picture shows it in its frame called TargetCam
            var frame = tac == null ? null : Priv.Get<TacScreen, GameObject>(tac, "targetCamDisplay"); cameraPicture = frame == null ? null : frame.GetComponent<UnityEngine.UI.RawImage>()?.texture;
            if (cameraPicture == null) Plugin.Log.LogWarning("the picture of the target camera was not found");
            middle = Screen("targetScreen", 930f, 1200f, .75f);
            Warnings.Start(gameObject); GameVoice();
            Plugin.Log.LogInfo("Lion L1 cockpit started");
        }

        private void OnDestroy()
        {
            if (!live) return;
            if (aircraft != null) aircraft.onRadarWarning -= RadarSeen;
            left?.Release(); middle?.Release(); right?.Release(); lines?.Release(); horizon?.Release();
        }

        private void EngineHurt() => engineHurt = true;
        private void EngineDead() => engineHurt = engineDead = true; // the game's own report for this is "engine fire"

        private static readonly HarmonyLib.AccessTools.FieldRef<FuelTank, bool> burning = HarmonyLib.AccessTools.FieldRefAccess<FuelTank, bool>("onFire");
        private static bool Burns(FuelTank[] tanks) { foreach (var t in tanks) if (t != null && burning(t)) return true; return false; }

        private bool EngineFire => engineDead || jet != null && jet.engineFire || Burns(engineTanks);

        /// <summary>Too slow for the weight, or the nose too far above the flight path. Quiet on the runway and during the last metres of a landing.</summary>
        private bool Stall()
        {
            const float area = 44f, steepest = 28f; // m2 of wing, foreplanes and body; degrees: past the limiter (23), before the lift breaks down (32)
            var body = aircraft.cockpit; if (body == null || body.rb == null) return false;
            bool landing = aircraft.gearState == LandingGear.GearState.LockedExtended && aircraft.radarAlt < 12f;
            if (aircraft.radarAlt < 4f || landing) { slowSince = -1f; return stalling = false; }
            var flow = body.transform.InverseTransformDirection(body.rb.linearVelocity);
            float angle = Mathf.Atan2(-flow.y, flow.z) * Mathf.Rad2Deg, margin = stalling ? 1.06f : 1f; // a little later off than on: no flicker
            Builder.Delta(24f * Mathf.Deg2Rad, out float lift, out _);
            float slowest = Mathf.Sqrt(2f * aircraft.GetMass() * 9.81f / (Mathf.Max(aircraft.airDensity, .05f) * area * lift));
            bool now = aircraft.speed < slowest * 1.03f * margin || angle > steepest / margin && aircraft.speed > 25f;
            if (!now) { slowSince = -1f; return stalling = false; }
            if (slowSince < 0f) slowSince = Time.time;
            return stalling = stalling || Time.time - slowSince > .25f;
        }

        /// <summary>The game says "terrain" itself; while our voice is on, it says "pull up" with ours instead.</summary>
        private void GameVoice()
        {
            if (gameLights != null) Priv.Set(gameLights, "terrainWarningClip", Plugin.Voice.Value ? Warnings.PullUp : gamePullUp);
        }

        private void RadarSeen(Aircraft.OnRadarWarning e)
        {
            if (e.emitter != null) radars[e.emitter] = (Time.time, e.isTarget);
        }

        // ---------------------------------------------------------------- every frame
        private void Update()
        {
            if (!live)
            {
                if (Time.time < nextLook) return;
                nextLook = Time.time + .4f;
                if (aircraft == null || aircraft.disabled || !GameManager.IsLocalAircraft(aircraft) || aircraft.GetMissileWarningSystem() == null) return;
                try { Begin(); }
                catch (Exception e) { Plugin.Log.LogError("the Lion's cockpit could not start: " + e); enabled = false; return; }
            }
            if (aircraft.disabled || !GameManager.IsLocalAircraft(aircraft)) { Warnings.Quiet(); return; }

            if (Input.GetKeyDown(Plugin.LeftPage.Value)) { leftPage = (leftPage + 1) % 2; nextSlow = 0f; }
            if (Input.GetKeyDown(Plugin.RightPage.Value)) { rightPage = (rightPage + 1) % 2; nextSlow = 0f; }
            if (Input.GetKeyDown(Plugin.MiddlePage.Value) && middle != null) { middlePage = (middlePage + 1) % 2; nextWords = 0f; }
            if (Input.GetKeyDown(Plugin.VoiceKey.Value)) { Plugin.Voice.Value = !Plugin.Voice.Value; GameVoice(); }

            Needles(); if (middle != null) DrawMiddle(middle);
            if (Time.time >= nextFast) { nextFast = Time.time + .05f; Lamps(); Warnings.Tick(); if (horizon != null) DrawHorizon(horizon); }
            if (Time.time >= nextSlow) { nextSlow = Time.time + .1f; DrawRight(); if (left != null) DrawLeft(left); if (lines != null) DrawLines(lines); }
        }

        private float FuelInside => aircraft.GetFuelTanks().Where(t => t != null).Sum(t => t.fuelMass) - systems.TankFuel;
        private float Afterburner => nozzle == null || jet == null ? 0f : Mathf.InverseLerp(.9f, 1f, aircraft.GetInputs().throttle) * (jet.GetRPMRatio() > .5f ? 1f : 0f);

        private void Needles()
        {
            float rpm = jet == null ? 0f : jet.GetRPMRatio(), ab = Afterburner, thrust = jet == null ? 0f : jet.GetThrustRatio();
            wanted[0] = aircraft.speed * 3.6f / 1600f; wanted[1] = (aircraft.gForce + 3f) / 12f; wanted[2] = Mathf.Lerp(Mathf.Lerp(.35f, .12f, thrust), .95f, ab); wanted[3] = rpm / 1.1f;
            wanted[4] = rpm <= .01f ? .03f : .30f + .38f * thrust + .08f * ab + (EngineFire ? .24f : 0f); wanted[5] = engineHurt ? rpm * .15f : rpm * .7f;
            wanted[6] = FuelInside / .8f / 6000f; wanted[7] = aircraft.transform.GlobalPosition().y / 10000f;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 6f);
            for (int i = 0; i < 8; i++)
            {
                shown[i] += (Mathf.Clamp(wanted[i], -.02f, 1.02f) - shown[i]) * k;
                if (needles[i] != null) needles[i]!.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * shown[i]);
            }
        }

        // ---------------------------------------------------------------- lamps
        private void Light(Lamp l, bool on)
        {
            int i = (int)l; if (lit[i] == on) return;
            lit[i] = on; var m = lamps[i]; if (m == null) return;
            var c = l is Lamp.Laser or Lamp.Pod or Lamp.Tanks ? green : l is Lamp.Missile or Lamp.Master or Lamp.Fire or Lamp.Stall or Lamp.Engine or Lamp.Gear or Lamp.PullUp ? red : yellow;
            m.SetColor(emission, on ? c * 4.5f : c * .02f); m.SetColor(baseColor, on ? c : Color.Lerp(c, Color.black, .82f));
        }

        private void Lamps()
        {
            bool blink = Time.time % .3f < .15f, slow = Time.time % .8f < .5f;
            bool missile = warning != null && warning.knownMissiles.Any(m => m != null && !m.disabled);
            bool locked = radars.Any(r => r.Value.locked && Time.time - r.Value.time < 5f && r.Key != null && !r.Key.disabled);
            bool engineFire = EngineFire, fire = engineFire || Burns(wingTanks), stall = Stall(), broken = controls.Any(p => p == null || p.IsDetached() || p.hitPoints < 40f);
            int flaresLeft = flares == null ? 0 : flares.ammo, flaresFull = flares == null ? 0 : flares.GetMaxAmmo();
            float low = aircraft.GetFuelLevel(); bool fuelLow = low < .18f, few = flaresFull > 0 && flaresLeft <= flaresFull / 4;
            bool moving = aircraft.gearState is LandingGear.GearState.Extending or LandingGear.GearState.Retracting;
            bool forgot = !aircraft.gearDeployed && aircraft.radarAlt < 150f && aircraft.speed < 105f && aircraft.GetInputs().throttle < .5f;
            bool pull = pullUpLight != null && pullUpLight.enabled, open = hood != null && hood.OpenAmount > .02f;

            Light(Lamp.Lock, locked); Light(Lamp.Missile, missile && blink); Light(Lamp.Master, (missile || fire || engineHurt || broken || pull) && slow || stall && blink); Light(Lamp.FlaresLow, few);
            Light(Lamp.Fire, fire && slow); Light(Lamp.FuelLow, fuelLow); Light(Lamp.Engine, engineHurt); Light(Lamp.Controls, broken); Light(Lamp.Laser, laser != null && laser.LasedTargetCount() > 0);
            Light(Lamp.Pod, HasPod()); Light(Lamp.Gear, moving ? slow : forgot && blink); Light(Lamp.Canopy, open); Light(Lamp.Tanks, systems.TanksOn > 0); Light(Lamp.Airbrake, aircraft.GetInputs().throttle <= 0f && aircraft.speed > 15f);
            Light(Lamp.PullUp, pull && blink); Light(Lamp.Chute, systems.ChuteOut); Light(Lamp.Stall, stall && blink);

            Warnings.Locked = locked; Warnings.Missile = missile; Warnings.Engine = engineHurt && !engineFire; Warnings.Fire = engineFire; Warnings.Stall = stall; Warnings.FuelLow = fuelLow && aircraft.speed > 30f; Warnings.FlaresLow = few;
            Warnings.TanksOn = systems.TanksOn; Warnings.TankFuel = systems.TankFuel; Warnings.Chute = systems.ChuteOut;
        }

        private static bool IsPod(WeaponMount m) => m.name.IndexOf("pod", StringComparison.OrdinalIgnoreCase) >= 0 && (m.info == null || !m.info.gun) && m.name.IndexOf("Rocket", StringComparison.OrdinalIgnoreCase) < 0
            || (m.mountName ?? "").IndexOf("pod", StringComparison.OrdinalIgnoreCase) >= 0 && (m.mountName ?? "").IndexOf("target", StringComparison.OrdinalIgnoreCase) >= 0;
        private bool HasPod() => aircraft.weaponManager.hardpointSets.Any(s => s.mount.WeaponMount != null && IsPod(s.mount.WeaponMount));

        // ---------------------------------------------------------------- screens
        private void DrawHorizon(Painter p)
        {
            var f = transform.forward; float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            var level = Vector3.Cross(Vector3.up, f); // points right when flying level
            float bank = level.sqrMagnitude < .0004f ? 0f : -Vector3.SignedAngle(level, transform.right, f);
            Pages.Horizon(p.Sheet, pitch, bank); p.Paint(Color.black);
        }

        private float Bearing(Vector3 to)
        {
            var d = to - transform.position; d.y = 0f; var f = transform.forward; f.y = 0f;
            return Vector3.SignedAngle(f, d, Vector3.up);
        }

        private static readonly Comparison<Threat> Nearest = (a, b) => a.Metres.CompareTo(b.Metres);

        private Threat Danger(Vector3 at, float far, string label, bool locked)
        {
            // the game's map puts things where the jet sees them: across and ahead in the jet's own axes
            float metres = Vector3.Distance(at, transform.position), bearing = Bearing(at), flat = Mathf.Min(metres, new Vector2(at.x - transform.position.x, at.z - transform.position.z).magnitude);
            return new Threat { Bearing = bearing, Metres = metres, Far = metres / far, Across = Mathf.Sin(bearing * Mathf.Deg2Rad) * flat / mapReach, Ahead = Mathf.Cos(bearing * Mathf.Deg2Rad) * flat / mapReach, Label = label, Locked = locked };
        }

        private void DrawRight()
        {
            if (right == null) return;
            radarList.Clear(); missileList.Clear();
            foreach (var gone in radars.Where(r => r.Key == null || r.Key.disabled || Time.time - r.Value.time > 9f).Select(r => r.Key).ToArray()) radars.Remove(gone);
            foreach (var r in radars)
            {
                string label = r.Key is Aircraft a ? Short(a.definition.code) : r.Key is Ship ? "SH" : "SA";
                radarList.Add(Danger(r.Key.transform.position, 60000f, label, r.Value.locked && Time.time - r.Value.time < 5f));
            }
            if (warning != null)
                foreach (var m in warning.knownMissiles)
                    if (m != null && !m.disabled) missileList.Add(Danger(m.transform.position, 15000f, "M", true));
            radarList.Sort(Nearest); missileList.Sort(Nearest);
            bool blink = Time.time % .4f < .25f, showMap = rightPage == 0 && gamePicture != null; var back = new Color(.004f, .012f, .008f);
            if (rightPage == 0) Pages.MapThreats(right.Sheet, radarList, missileList, blink); else Pages.Threats(right.Sheet, radarList, missileList, blink);
            right.Paint(back, showMap ? gamePicture : null, mapPiece);
        }

        /// <summary>"FS-12" becomes "12", "SFB-81" "81", "KR-67" "67": two signs fit best on the small round display.</summary>
        private static string Short(string? code)
        {
            if (string.IsNullOrEmpty(code)) return "A";
            int dash = code!.IndexOf('-'); string s = dash >= 0 && dash < code.Length - 1 ? code.Substring(dash + 1) : code;
            return s.Length > 3 ? s.Substring(0, 3) : s;
        }

        private void DrawLeft(Painter p)
        {
            if (leftPage == 0) { ReadStores(); Pages.Stores(p.Sheet, view); }
            else
            {
                float inside = FuelInside, rpm = jet == null ? 0f : jet.GetRPMRatio(); var i = aircraft.GetInputs(); bool broken = lit[(int)Lamp.Controls];
                Pages.Systems(p.Sheet, new (string, string, int)[]
                {
                    ("FUEL INSIDE", $"{inside:0} KG", aircraft.GetFuelLevel() < .18f ? 2 : 0), ("DROP TANKS", systems.TanksOn > 0 ? $"{systems.TanksOn}  {systems.TankFuel:0} KG" : "NONE", systems.TanksOn > 0 && systems.TankFuel < 1f ? 1 : 0),
                    ("ENGINE", EngineFire ? "FIRE" : engineHurt ? "DAMAGED" : $"{rpm * 100f:0} %", engineHurt || EngineFire ? 2 : 0), ("AFTERBURNER", Afterburner > .01f ? "ON" : "OFF", Afterburner > .01f ? 1 : 0),
                    ("WEIGHT", $"{aircraft.GetMass() / 1000f:0.0} T", 0), ("G", $"{aircraft.gForce:0.0}", Mathf.Abs(aircraft.gForce) > 8.5f ? 1 : 0),
                    ("CONTROLS", broken ? "DAMAGED" : "GOOD", broken ? 2 : 0), ("WHEELS", aircraft.gearState == LandingGear.GearState.LockedExtended ? "DOWN" : aircraft.gearState == LandingGear.GearState.LockedRetracted ? "UP" : "MOVING", 0),
                    ("AIR BRAKES", i.throttle <= 0f ? "OUT" : "IN", 0), ("PARACHUTE", systems.ChuteOut ? "OPEN" : "READY", systems.ChuteOut ? 1 : 0),
                    ("RADAR", aircraft.radar != null && aircraft.radar.activated ? "ON" : "OFF", 0), ("TARGETS", aircraft.weaponManager.GetTargetList().Count.ToString(), 0),
                    ("TARGET LASER", laser != null && laser.LasedTargetCount() > 0 ? "ON" : "OFF", 0), ("JAMMER", jammer == null ? "NONE" : Jamming ? "WORKING" : $"READY {Charge * 100f:0} %", Jamming ? 1 : 0), ("VOICE", Plugin.Voice.Value ? "ON" : "OFF", 0),
                });
            }
            p.Paint(new Color(.0012f, .0021f, .003f));
        }

        private bool Jamming => jammer != null && jammer.enabled && aircraft.GetECMIntensity() > .01f;
        private float Charge => power == null ? 0f : Mathf.Clamp01(power.GetCharge());

        private void ReadStores()
        {
            view.HasJammer = jammer != null; view.Jamming = Jamming; view.JamCharge = Charge;
            var now = aircraft.weaponManager.currentWeaponStation; var chosen = now?.WeaponInfo;
            view.Weapon = chosen == null ? "" : string.IsNullOrEmpty(chosen.shortName) ? chosen.weaponName ?? "" : chosen.shortName;
            view.WeaponLeft = now?.Ammo ?? 0; view.GunSelected = chosen != null && chosen.gun;
            view.Flares = flares == null ? 0 : flares.ammo; view.FlaresFull = flares == null ? 1 : Mathf.Max(1, flares.GetMaxAmmo());
            view.Rounds = 0;
            foreach (var s in aircraft.weaponStations) if (s.WeaponInfo != null && s.WeaponInfo.gun) view.Rounds += s.Ammo;
            for (int i = 0; i < 11; i++) view.At[i] = default;
            foreach (var set in aircraft.weaponManager.hardpointSets)
                foreach (var place in set.hardpoints)
                {
                    int i = place.HardpointIndex; if (i < 0 || i > 10) continue;
                    var mount = place.mount.WeaponMount; var hung = place.GetSpawnedPrefab(); if (mount == null || hung == null) continue;
                    var info = mount.info; int have = 0;
                    if (aircraft.weaponManager.HardpointsIndexes.TryGetValue(i, out var list)) foreach (var w in list) if (w != null && w.gameObject.activeInHierarchy) have += w.GetAmmoTotal();
                    bool tank = hung.TryGetComponent<LionTank>(out _), pod = IsPod(mount);
                    string label = tank ? "TANK" : info != null && !string.IsNullOrEmpty(info.shortName) ? info.shortName : mount.mountName ?? "";
                    view.At[i] = new Store
                    {
                        Kind = tank ? StoreKind.Tank : pod ? StoreKind.Pod : info != null && (info.bomb || info.glideBomb) ? StoreKind.Bomb : StoreKind.Missile, Label = label.ToUpperInvariant(),
                        Left = have, Full = mount.ammo, Selected = !tank && info != null && info == chosen
                    };
                }
        }

        private void DrawLines(Painter p)
        {
            float heading = Mathf.Repeat(Mathf.Atan2(transform.forward.x, transform.forward.z) * Mathf.Rad2Deg, 360f);
            string last; Color32 c = Pages.Green;
            if (lit[(int)Lamp.Missile] || Warnings.Missile) { last = "EVADE"; c = Pages.Red; }
            else if (Warnings.Stall) { last = "STALL"; c = Pages.Red; }
            else if (Warnings.Fire) { last = "ENG FIRE"; c = Pages.Red; }
            else if (Warnings.Locked) { last = "LOCKED"; c = Pages.Yellow; }
            else if (systems.ChuteOut) { last = "CHUTE"; c = Pages.Yellow; }
            else if (systems.TanksOn > 0 && Time.time % 5f < 2.5f) last = "TANK ON"; // takes turns with READY
            else last = "READY";
            var level = NetworkSceneSingleton<LevelInfo>.i; // the time of day in the mission
            string clock = level == null ? "--:--" : UnitConverter.TimeOfDay(Mathf.Repeat(level.timeOfDay, 24f), false);
            Pages.Lines(p.Sheet, $"HDG    {heading:000}", $"SPD {aircraft.speed * 3.6f,6:0}", $"ALT {aircraft.transform.GlobalPosition().y,6:0}", last, c, clock); p.Paint(new Color(.003f, .009f, .005f));
        }
    }

    /// <summary>The warning tones and the voice. One voice line at a time, the most important first.</summary>
    internal static class Warnings
    {
        public static bool Locked, Missile, Stall, Fire, Engine, FuelLow, FlaresLow, Chute; public static int TanksOn; public static float TankFuel;
        public static AudioClip? PullUp;
        private static AudioSource? voice, tone;
        private static AudioClip? beep, alarm, buzzer, bell; private static readonly Dictionary<string, AudioClip> lines = new Dictionary<string, AudioClip>();
        private static float saidMissile, saidLock, saidStall, saidFire, nextBeep, fireSince; private static int fireCalls; private static bool wasLocked, wasMissile, saidEngine, saidFuel, saidFlares, saidTanks, saidChute;

        public static void Start(GameObject jet)
        {
            if (lines.Count == 0)
            {
                foreach (string n in new[] { "missile", "lock", "fuel", "pullup", "flares", "tanks", "chute", "engine", "stall", "fire" }) lines[n] = Assets.Sound("voice_" + n + ".wav");
                PullUp = lines["pullup"];
                beep = Tone("beep", .34f, t => t < .12f || t > .2f && t < .32f ? 940f : 0f);
                buzzer = Tone("buzzer", .22f, t => t < .14f ? 330f : 0f);
                bell = Tone("bell", .6f, t => t < .3f ? 720f : 540f);
                alarm = Tone("alarm", .36f, t => t < .18f ? 1250f : 850f);
            }
            AudioSource New(string n)
            {
                var a = new GameObject(n).AddComponent<AudioSource>(); a.transform.SetParent(jet.transform, false);
                a.outputAudioMixerGroup = SoundManager.i.InterfaceMixer; a.spatialBlend = 0f; a.playOnAwake = false; a.bypassListenerEffects = true; a.dopplerLevel = 0f; return a;
            }
            voice = New("lion_voice"); tone = New("lion_tones");
            Locked = Missile = Stall = Fire = Engine = FuelLow = FlaresLow = Chute = wasLocked = wasMissile = saidEngine = saidFuel = saidFlares = saidTanks = saidChute = false;
            TanksOn = 0; TankFuel = 0f; saidMissile = saidLock = saidStall = saidFire = fireSince = -99f; fireCalls = 0; nextBeep = 0f;
        }

        private static AudioClip Tone(string name, float length, Func<float, float> pitch)
        {
            const int rate = 22050; var f = new float[(int)(length * rate)]; double phase = 0; float loud = 0f;
            for (int i = 0; i < f.Length; i++)
            {
                float hz = pitch(i / (float)rate); if (hz > 0f) phase += hz / rate;
                loud += ((hz > 0f && i < f.Length - 90 ? 1f : 0f) - loud) * .06f; // no clicks
                double s = Math.Sin(phase * 2 * Math.PI); f[i] = (float)(s + .3 * Math.Sin(phase * 6 * Math.PI)) * .5f * loud;
            }
            return Assets.Clip(name, f, rate);
        }

        public static void Quiet() { if (tone != null && tone.isPlaying) tone.Stop(); if (voice != null && voice.isPlaying) voice.Stop(); }

        private static bool Say(string line, bool urgent = false)
        {
            if (voice == null) return false;
            if (!Plugin.Voice.Value) return true; // counts as said
            if (voice.isPlaying && !urgent) return false;
            voice.Stop(); voice.clip = lines[line]; voice.volume = Plugin.VoiceVolume.Value; voice.Play();
            return true;
        }

        public static void Tick()
        {
            if (tone == null) return;
            float now = Time.time;
            if (!Fire) { fireSince = -99f; fireCalls = 0; } else if (fireSince < 0f) fireSince = now;
            // tones: a fast alarm while a missile is coming, a low buzzer in a stall, a slow two-tone for the first seconds of an engine fire, a double beep while a radar holds the jet
            var loop = Missile ? alarm : Stall ? buzzer : Fire && now - fireSince < 5f ? bell : null;
            if (loop != null) { if (tone.clip != loop || !tone.isPlaying) { tone.Stop(); tone.clip = loop; tone.loop = true; tone.volume = Plugin.VoiceVolume.Value * .45f; tone.Play(); } }
            else
            {
                if (tone.loop) { tone.Stop(); tone.loop = false; }
                if (Locked && now >= nextBeep) { nextBeep = now + 1.6f; tone.clip = beep; tone.volume = Plugin.VoiceVolume.Value * .4f; tone.Play(); }
            }
            // voice
            if (Missile && (!wasMissile || now - saidMissile > 5f)) { if (Say("missile", !wasMissile)) saidMissile = now; wasMissile = true; }
            if (!Missile) wasMissile = false;
            if (Stall && now - saidStall > 3.5f && !Missile && Say("stall")) saidStall = now;
            if (Fire && fireCalls < 3 && now - saidFire > 6f && Say("fire")) { saidFire = now; fireCalls++; }
            if (Locked && !wasLocked && !Missile && now - saidLock > 12f && Say("lock")) saidLock = now;
            wasLocked = Locked;
            if (Engine && !saidEngine) saidEngine = Say("engine");
            if (FuelLow && !saidFuel) saidFuel = Say("fuel"); if (!FuelLow) saidFuel = false;
            if (FlaresLow && !saidFlares) saidFlares = Say("flares"); if (!FlaresLow) saidFlares = false;
            if (TanksOn > 0 && TankFuel < 1f) { if (!saidTanks) saidTanks = Say("tanks"); } else saidTanks = false;
            if (Chute && !saidChute) saidChute = Say("chute"); if (!Chute) saidChute = false;
        }
    }
}
