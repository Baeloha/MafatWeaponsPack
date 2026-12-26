using System;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>Loads the Dragon pallet, folded rounds, missile, wings and parachute once.</summary>
    internal static class DragonModel
    {
        internal static Vector3[] Sockets = Array.Empty<Vector3>();
        internal static (Mesh mesh, Material[] materials) Pallet, Folded, Body, WingRight, WingLeft, Canopy;
        private static bool loaded;

        public static void Load(Renderer like)
        {
            if (loaded) return;
            using var file = new ModelFile("dragon", 0x31475244, 6, like); // DRG1
            Sockets = file.Sockets;
            Pallet = file.Read("Pallet");
            Folded = file.Read("RoundFolded");
            Body = file.Read("Body");
            WingRight = file.Read("WingRight");
            WingLeft = file.Read("WingLeft");
            Canopy = file.Read("Canopy");
            file.CheckEnd();
            loaded = true;
        }

        public static void ShowPallet(GameObject go, bool withRounds)
        {
            HideOwn(go);
            var visual = go.GetComponent<DragonPalletVisual>() ?? go.AddComponent<DragonPalletVisual>();
            visual.Build(withRounds);
        }

        public static void ShowMissile(GameObject go, bool folded)
        {
            HideOwn(go);
            if (folded)
            {
                if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
                if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
                ModelFile.Apply(go, Folded);
                return;
            }
            var visual = go.GetComponent<DragonMissileVisual>() ?? go.AddComponent<DragonMissileVisual>();
            visual.Build();
        }

        private static void HideOwn(GameObject go)
        {
            foreach (var extra in go.GetComponentsInChildren<Renderer>(true))
                if (extra.gameObject != go) extra.enabled = false;
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = null;
        }

        public static Transform Part(GameObject root, (Mesh mesh, Material[] materials) part, string name)
        {
            var t = ModelFile.Child(root, name);
            ModelFile.Apply(t.gameObject, part);
            return t;
        }
    }

    /// <summary>On every machine: parachute, hang nose down, hide each round as it leaves.</summary>
    internal sealed class DragonPalletVisual : MonoBehaviour
    {
        public Transform[] Rounds = Array.Empty<Transform>();
        public Transform? Canopy;
        private Missile missile = null!;
        private float open = -1, letting = -1;

        public void Build(bool withRounds)
        {
            if (transform.Find("Pallet") != null) return;
            DragonModel.Part(gameObject, DragonModel.Pallet, "Pallet");
            if (withRounds)
            {
                Rounds = new Transform[DragonModel.Sockets.Length];
                for (int i = 0; i < Rounds.Length; i++)
                {
                    Rounds[i] = DragonModel.Part(gameObject, DragonModel.Folded, "Round" + i);
                    Rounds[i].localPosition = DragonModel.Sockets[i];
                }
            }
            Canopy = DragonModel.Part(gameObject, DragonModel.Canopy, "Canopy");
            Canopy.localPosition = new Vector3(0f, 0f, Dragon.CanopyZ);
            Canopy.gameObject.SetActive(false);
        }

        private void Awake() => missile = GetComponent<Missile>();

        private void Start()
        {
            if (GameManager.gameState == GameState.Encyclopedia) enabled = false;
        }

        private void Update()
        {
            if (missile == null || missile.disabled) return;
            var mode = missile.seekerMode;
            if (mode == Missile.SeekerMode.passive) return;
            if (Canopy != null && !Canopy.gameObject.activeSelf)
            {
                Canopy.gameObject.SetActive(true);
                open = 0;
            }
            if (open >= 0 && Canopy != null)
            {
                open += Time.deltaTime;
                Canopy.localScale = Vector3.one * Mathf.SmoothStep(0.08f, 1f, open / 1.2f);
            }
            if (mode != Missile.SeekerMode.activeSearch) return;
            letting = letting < 0 ? 0 : letting + Time.deltaTime; // counted from the first real release: the host sets the mode with it
            int gone = Mathf.Clamp(Mathf.FloorToInt(letting / Dragon.ReleaseEvery) + 1, 0, Rounds.Length);
            for (int i = 0; i < gone && i < Rounds.Length; i++)
                if (Rounds[i] != null) Rounds[i].gameObject.SetActive(false);
        }
    }

    /// <summary>On every machine: wings stay folded until the missile pulls up, then open and level. A short flame and smoke when the engine starts.</summary>
    internal sealed class DragonMissileVisual : MonoBehaviour
    {
        public Transform? Right, Left;
        public ParticleSystem[] Fire = Array.Empty<ParticleSystem>();
        public TrailEmitter[] Smoke = Array.Empty<TrailEmitter>();
        public Light[] Glow = Array.Empty<Light>();
        private Missile missile = null!;
        private bool burning, burnt;

        public void Build()
        {
            if (transform.Find("Body") != null) return;
            DragonModel.Part(gameObject, DragonModel.Body, "Body");
            Right = DragonModel.Part(gameObject, DragonModel.WingRight, "WingRight");
            Left = DragonModel.Part(gameObject, DragonModel.WingLeft, "WingLeft");
            Right.localPosition = new Vector3(Dragon.WingHingeX, Dragon.WingHingeY, Dragon.WingHingeZ);
            Left.localPosition = new Vector3(-Dragon.WingHingeX, Dragon.WingHingeY, Dragon.WingHingeZ);
            Fold(1);
            Engine();
        }

        /// <summary>The AGM-68's own flame and smoke, moved to this missile's nozzle. Its motor is gone, so nothing else plays them.</summary>
        private void Engine()
        {
            Fire = GetComponentsInChildren<ParticleSystem>(true);
            Smoke = GetComponentsInChildren<TrailEmitter>(true);
            Glow = GetComponentsInChildren<Light>(true);
            if (Fire.Length == 0) Plugin.Log.LogWarning("[Dragon] the AGM-68 has no flame to copy: no engine start");
            foreach (var p in Fire)
            {
                p.GetComponent<ParticleSystemRenderer>().enabled = true;
                if (p.transform.parent == transform) p.transform.localPosition = new Vector3(0f, 0f, Dragon.Nozzle);
            }
            foreach (var t in Smoke)
            {
                AccessTools.Field(typeof(TrailEmitter), "emitLifetime").SetValue(t, Dragon.EngineBurn);
                t.enabled = false;
            }
            foreach (var l in Glow) l.enabled = false;
        }

        private void Awake() => missile = GetComponent<Missile>();

        private void Start()
        {
            if (GameManager.gameState == GameState.Encyclopedia) { Fold(0); enabled = false; }
        }

        private void Update()
        {
            if (missile == null) return;
            Burn();
            Fold(missile.seekerMode == Missile.SeekerMode.activeSearch ? 0 : 1); // the host sets it when the pull-up is over
        }

        private void Burn()
        {
            if (burnt) return;
            float age = missile.timeSinceSpawn - Dragon.EngineStart;
            if (!burning)
            {
                if (age < 0f) return;
                // Already cruising when this player joined: the start is long over.
                if (missile.disabled || missile.seekerMode == Missile.SeekerMode.activeSearch) { burnt = true; return; }
                burning = true;
                foreach (var p in Fire) if (p != null) p.Play(false);
                foreach (var t in Smoke) if (t != null) t.StartTrail();
                foreach (var l in Glow) if (l != null) l.enabled = true;
            }
            else if (age >= Dragon.EngineBurn || missile.disabled)
            {
                burnt = true;
                foreach (var p in Fire) if (p != null) p.Stop(false); // smoke already out stays and fades
                foreach (var t in Smoke) if (t != null) t.StopTrail();
                foreach (var l in Glow) if (l != null) l.enabled = false;
            }
        }

        private void Fold(float folded)
        {
            if (Right != null) Right.localRotation = Quaternion.Euler(0f, -Dragon.WingFoldDeg * folded, 0f);
            if (Left != null) Left.localRotation = Quaternion.Euler(0f, Dragon.WingFoldDeg * folded, 0f);
        }
    }
}
