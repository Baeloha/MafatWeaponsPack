using System;
using System.IO;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    // Runs once. Unity copies the transforms but shares meshes and materials.
    internal sealed class FireflyModel
    {
        private readonly Vector3[] sockets;
        private readonly (Mesh mesh, Material[] materials) rack, stowed;

        public FireflyModel(GameObject flight)
        {
            using var file = new ModelFile("firefly", 0x314D4646, 2, flight.GetComponent<MeshRenderer>()); // FFM1
            sockets = file.Sockets;
            rack = file.Read("Rack");
            stowed = file.Read("Stowed");
            // The missile's own renderer stays empty: everything it shows is a child that can be dropped.
            flight.GetComponent<MeshFilter>().sharedMesh = null;
            var visual = flight.AddComponent<FireflyVisual>();
            visual.Shell = new[] { Part(flight, file, "Body"), Part(flight, file, "NoseLeft"), Part(flight, file, "NoseRight") };
            visual.Canister = Part(flight, file, "Canister");
            visual.Canopy = Part(flight, file, "Canopy");
            visual.Canister.gameObject.SetActive(false);
            visual.Canopy.gameObject.SetActive(false);
            file.CheckEnd();
        }

        private static Transform Part(GameObject root, ModelFile file, string name)
        {
            var t = ModelFile.Child(root, name);
            ModelFile.Apply(t.gameObject, file.Read(name));
            return t;
        }

        public void Mount(GameObject root, WeaponInfo info)
        {
            var pylon = root.transform.Find("pylon");
            pylon.localScale = Vector3.one;
            ModelFile.Apply(pylon.gameObject, rack);
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (rounds.Length != sockets.Length) throw new InvalidOperationException("Expected two mounted missiles");
            for (int i = 0; i < rounds.Length; i++)
            {
                rounds[i].info = info;
                rounds[i].transform.localPosition = sockets[i];
                ModelFile.Apply(rounds[i].gameObject, stowed);
            }
        }
    }

    /// <summary>On every player's machine: the shell falls away, the parachute opens, the flare burns.</summary>
    internal sealed class FireflyVisual : MonoBehaviour
    {
        public Transform[] Shell = null!;
        public Transform Canister = null!, Canopy = null!;
        private Missile missile = null!;
        private Light? lamp;
        private ParticleSystem? glow;
        private bool strip;
        /// <summary>From a Chandelier: a bare flare, no missile around it and no motor.</summary>
        public bool Strip => strip |= missile != null && missile.seekerMode == Missile.SeekerMode.activeLock;
        private float burning = -1, ground, nextGround, nightVision;

        private void Awake() => missile = GetComponent<Missile>();

        private void Start()
        {
            if (GameManager.gameState == GameState.Encyclopedia) enabled = false;
        }

        private void Update()
        {
            if (missile.disabled) { Stop(); return; }
            if (burning < 0)
            {
                if (Strip && !Canister.gameObject.activeSelf)
                {
                    foreach (var part in Shell) part.gameObject.SetActive(false);
                    Canister.gameObject.SetActive(true);
                }
                if (missile.seekerMode != Missile.SeekerMode.activeSearch) return;
                Open();
            }
            burning += Time.deltaTime;
            Canopy.localScale = Vector3.one * Mathf.SmoothStep(0.05f, 1f, burning / 1.5f);
            if (lamp == null) return;
            if (Time.time >= nextGround)
            {
                nextGround = Time.time + 1f;
                var p = transform.GlobalPosition();
                ground = HornetSeeker.Ground(p.x, p.z);
            }
            var at = transform.GlobalPosition();
            at.y = Mathf.Max(at.y, ground + Firefly.LowestLight); // or the lit area would shrink to a small bright spot
            lamp.transform.position = at.ToLocalPosition();
            float fade = Mathf.Clamp01(burning / 2f) * Mathf.Clamp01((Firefly.BurnTime - burning) / 6f);
            float flicker = 0.94f + 0.12f * Mathf.PerlinNoise(Time.time * 7f, 0.5f);
            float eyes = Mathf.Lerp(1f, Firefly.NightVisionShare, nightVision = Mathf.MoveTowards(nightVision, NightVisionOn() ? 1f : 0f, Time.deltaTime * 2f));
            lamp.intensity = Firefly.LightIntensity * Plugin.FlareBrightness.Value * fade * flicker * eyes;
        }

        private static readonly AccessTools.FieldRef<NightVision, Behaviour> goggles = AccessTools.FieldRefAccess<NightVision, Behaviour>("postProcessing");
        private static bool NightVisionOn() => NightVision.i != null && goggles(NightVision.i) is Behaviour v && v != null && v.enabled;

        private void Open()
        {
            burning = 0;
            for (int i = 0; i < Shell.Length && !strip; i++)
            {
                var side = i == 0 ? -transform.forward * 4f : (i == 1 ? -transform.right : transform.right) * 9f;
                Shell[i].gameObject.AddComponent<FallingPart>().Velocity = missile.rb.linearVelocity * 0.6f + side;
                Shell[i].SetParent(Datum.origin, true);
            }
            Canister.gameObject.SetActive(true);
            Canopy.gameObject.SetActive(true);
            if (!GameManager.ShowEffects) return;

            lamp = new GameObject("Firefly_Light").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.92f, 0.74f);
            lamp.range = Firefly.LightRange;
            lamp.shadows = LightShadows.None;
            lamp.intensity = 0;
            glow = Glow();
        }

        /// <summary>The bright point in the sky. Uses the material of the game's own flares, found while the game runs.</summary>
        private ParticleSystem? Glow()
        {
            var flares = Resources.FindObjectsOfTypeAll<IRFlare>();
            var source = flares.Length > 0 ? flares[0].GetComponent<ParticleSystemRenderer>() : null;
            if (source == null || source.sharedMaterial == null) { Plugin.Log.LogWarning("[Firefly] The game's flare material was not found: light without a glow"); return null; }
            var go = new GameObject("Firefly_Glow");
            go.SetActive(false);
            go.transform.SetParent(Canister, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startSpeed = 0;
            main.startLifetime = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 20;
            var emission = ps.emission;
            emission.rateOverTime = 14;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = source.sharedMaterial; // own copy
            r.material.SetColor("_EmissionColor", new Color(760f, 640f, 430f));
            r.minParticleSize = 0.0025f; // still visible from many kilometres away
            r.maxParticleSize = 0.5f;
            go.SetActive(true);
            return ps;
        }

        private void Stop()
        {
            if (lamp != null) lamp.enabled = false;
            if (glow != null) glow.Stop();
            enabled = false;
        }
    }

    /// <summary>A dropped piece of the shell. Looks only.</summary>
    internal sealed class FallingPart : MonoBehaviour
    {
        public Vector3 Velocity;
        private Vector3 spin;

        private void Start()
        {
            spin = UnityEngine.Random.insideUnitSphere * 200f;
            Destroy(gameObject, 20f);
        }

        private void Update()
        {
            Velocity += (Vector3.down * 9.81f - Velocity * 0.15f) * Time.deltaTime;
            transform.position += Velocity * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime);
        }
    }
}
