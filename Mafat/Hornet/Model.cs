using System;
using UnityEngine;

namespace Mafat
{
    // The loader runs once. Unity copies the transforms but shares meshes, materials and clips.
    internal sealed class HornetModel
    {
        private readonly Vector3[] sockets;
        private readonly (Mesh mesh, Material[] materials) pod, folded;

        public HornetModel(GameObject flight)
        {
            using var file = new ModelFile("lm50", 0x31464D4C, 2, flight.GetComponent<MeshRenderer>()); // LMF1
            sockets = file.Sockets;
            pod = file.Read("Pod");
            folded = file.Read("Folded");
            ModelFile.Apply(flight, file.Read("Body"));
            var visual = flight.AddComponent<HornetVisual>();
            visual.Prop = ModelFile.Child(flight, "Prop");
            visual.Prop.localPosition = file.V();
            int count = file.Data.ReadByte();
            visual.Parts = new Transform[count];
            visual.Folded = new Quaternion[count];
            visual.Open = new Quaternion[count];
            visual.Kinds = new int[count];
            for (int i = 0; i < count; i++)
            {
                int kind = file.Data.ReadByte();
                var t = ModelFile.Child(flight, "Panel_" + i);
                t.localPosition = file.V();
                visual.Parts[i] = t;
                visual.Kinds[i] = kind;
                t.localRotation = visual.Folded[i] = file.Q();
                visual.Open[i] = file.Q();
                if (kind == 2) t.SetParent(visual.Prop, true);
                ModelFile.Apply(t.gameObject, file.Read(t.name));
            }
            file.CheckEnd();
        }

        public void Mount(GameObject root, WeaponInfo info)
        {
            var rack = root.transform.Find("pylon");
            rack.localScale = Vector3.one;
            ModelFile.Apply(rack.gameObject, pod);
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (rounds.Length != 2) throw new InvalidOperationException("Expected two mounted missiles");
            var length = HarmonyLib.AccessTools.Field(typeof(MountedMissile), "railLength");
            var speed = HarmonyLib.AccessTools.Field(typeof(MountedMissile), "railSpeed");
            for (int i = 0; i < rounds.Length; i++)
            {
                length.SetValue(rounds[i], 1.8f); // pushed out of the tube
                speed.SetValue(rounds[i], 25f);
                rounds[i].info = info;
                rounds[i].transform.localPosition = sockets[i];
                ModelFile.Apply(rounds[i].gameObject, folded);
            }
        }
    }

    internal sealed class HornetVisual : MonoBehaviour
    {
        // Plain arrays: Unity does not copy a plugin's own structs when it copies the prefab.
        public Transform[] Parts = null!;
        public Quaternion[] Folded = null!, Open = null!;
        public int[] Kinds = null!;
        public Transform Prop = null!;
        private Missile missile = null!;
        private AudioSource? sound;
        private static AudioClip? buzz, whine;
        private bool opened;

        private void Start()
        {
            missile = GetComponent<Missile>();
            if (GameManager.gameState == GameState.Encyclopedia) { Unfold(1); enabled = false; return; }
            if (!GameManager.ShowEffects) return;
            if (buzz == null) buzz = Tone(108);
            if (whine == null) whine = Tone(650);
            sound = gameObject.AddComponent<AudioSource>();
            sound.outputAudioMixerGroup = SoundManager.i.EffectsMixer;
            sound.loop = true;
            sound.spatialBlend = 1;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.maxDistance = 900;
            sound.volume = 0.35f;
            sound.clip = buzz;
            sound.Play();
        }

        private void Unfold(float t)
        {
            for (int i = 0; i < Parts.Length; i++)
            {
                float start = Kinds[i] == 2 ? 0.34f : Kinds[i] == 1 ? 0.21f : 0.17f;
                Parts[i].localRotation = Quaternion.Slerp(Folded[i], Open[i], (t - start) / 0.16f);
            }
            opened = t >= 0.5f;
        }

        private void Update()
        {
            if (missile.disabled) { if (sound != null) sound.Stop(); enabled = false; return; }
            if (!opened) Unfold(missile.timeSinceSpawn);
            if (opened) Prop.Rotate(0, 0, 2400f * Time.deltaTime);
            if (sound != null && missile.seekerMode == Missile.SeekerMode.activeSearch && sound.clip != whine)
            {
                sound.clip = whine;
                sound.Play();
            }
        }

        private static AudioClip Tone(int frequency)
        {
            var samples = new float[22050];
            for (int i = 0; i < samples.Length; i++)
            {
                float a = i * (2 * Mathf.PI / samples.Length);
                samples[i] = (0.7f * Mathf.Sin(a * frequency) + 0.3f * Mathf.Sin(a * frequency * 3)) * (0.8f + 0.2f * Mathf.Sin(12 * a));
            }
            var clip = AudioClip.Create("LM50_" + frequency, samples.Length, 1, samples.Length, false);
            // Unity 6 also has a ReadOnlySpan overload which net472 can't bind.
            typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) })!.Invoke(clip, new object[] { samples, 0 });
            return clip;
        }
    }
}
