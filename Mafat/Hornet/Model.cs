using System;
using System.IO;
using UnityEngine;

namespace Mafat
{
    // The loader runs once. Unity copies the transforms but shares meshes, materials and clips.
    internal sealed class HornetModel
    {
        private readonly Material[] palette;
        private readonly Vector3[] sockets;
        private readonly (Mesh mesh, Material[] materials) pod, folded;
        private static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static Quaternion Q(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        public HornetModel(GameObject flight)
        {
            using var r = new BinaryReader(typeof(Plugin).Assembly.GetManifestResourceStream("Mafat.lm50.mesh")
                ?? throw new InvalidDataException("Missing LM-50 model"));
            if (r.ReadUInt32() != 0x31464D4C) throw new InvalidDataException("Expected LMF1");
            sockets = new[] { V(r), V(r) };
            palette = new Material[r.ReadByte()];
            var renderer = flight.GetComponent<MeshRenderer>();
            for (int i = 0; i < palette.Length; i++)
            {
                var m = palette[i] = new Material(renderer.sharedMaterial) { name = "Hornet_" + i };
                var rgb = V(r);
                var colour = new Color(rgb.x, rgb.y, rgb.z).gamma;
                foreach (var key in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap" })
                    if (m.HasProperty(key)) m.SetTexture(key, null);
                foreach (var key in new[] { "_BaseColor", "_Color" })
                    if (m.HasProperty(key)) m.SetColor(key, colour);
                float metal = r.ReadSingle(), smooth = r.ReadSingle();
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            }
            pod = Read(r, "Pod");
            folded = Read(r, "Folded");
            Apply(flight, Read(r, "Body"));
            var visual = flight.AddComponent<HornetVisual>();
            visual.Prop = Child(flight, "Prop");
            visual.Prop.localPosition = V(r);
            int count = r.ReadByte();
            visual.Parts = new Transform[count];
            visual.Folded = new Quaternion[count];
            visual.Open = new Quaternion[count];
            visual.Kinds = new int[count];
            for (int i = 0; i < count; i++)
            {
                int kind = r.ReadByte();
                var t = Child(flight, "Panel_" + i);
                t.localPosition = V(r);
                visual.Parts[i] = t;
                visual.Kinds[i] = kind;
                t.localRotation = visual.Folded[i] = Q(r);
                visual.Open[i] = Q(r);
                if (kind == 2) t.SetParent(visual.Prop, true);
                Apply(t.gameObject, Read(r, t.name));
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing mesh data");
        }

        private static Transform Child(GameObject root, string name)
        {
            var t = new GameObject(name) { layer = root.layer }.transform;
            t.SetParent(root.transform, false);
            t.gameObject.AddComponent<MeshFilter>();
            t.gameObject.AddComponent<MeshRenderer>();
            return t;
        }

        private (Mesh, Material[]) Read(BinaryReader r, string name)
        {
            var points = new Vector3[r.ReadUInt16()];
            var normals = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++) { points[i] = V(r); normals[i] = V(r); }
            var materials = new Material[r.ReadByte()];
            var mesh = new Mesh { name = "LM50_" + name, vertices = points, normals = normals, subMeshCount = materials.Length };
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = palette[r.ReadByte()];
                var indices = new int[r.ReadInt32()];
                for (int j = 0; j < indices.Length; j++) indices[j] = r.ReadUInt16();
                mesh.SetTriangles(indices, i, false);
            }
            mesh.RecalculateBounds();
            return (mesh, materials);
        }

        private static void Apply(GameObject go, (Mesh mesh, Material[] materials) part)
        {
            go.GetComponent<MeshFilter>().sharedMesh = part.mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = part.materials;
        }

        public void Mount(GameObject root, WeaponInfo info)
        {
            var rack = root.transform.Find("pylon");
            rack.localScale = Vector3.one;
            Apply(rack.gameObject, pod);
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
                Apply(rounds[i].gameObject, folded);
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
