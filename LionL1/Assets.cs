using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace LionL1
{
    /// <summary>Our own model, textures and sounds, embedded in the DLL.</summary>
    internal static class Assets
    {
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static LiveryData[]? paints;
        public static readonly string[] PaintFiles = { "paint_desert.jpg", "paint_grey.jpg", "paint_bdf.jpg", "paint_pala.jpg", "paint_white.jpg" };

        /// <summary>The rudder's mesh is turned so that its hinge line is the local X axis, which is what the game turns it about.</summary>
        public static readonly Quaternion RudderFrame = Quaternion.LookRotation(new Vector3(0f, 0.735f, 1f), Vector3.left);

        /// <summary>The same for the four elevons: their hinge line is swept back by 9.5 degrees.</summary>
        public static Quaternion ElevonFrame(string side) => Quaternion.Euler(0f, side == "L" ? -9.54f : 9.54f, 0f);

        private static Quaternion Frame(string mesh) => mesh == "rudder_visible" ? RudderFrame : (mesh.StartsWith("flap_") || mesh.StartsWith("aileron_")) && mesh.EndsWith("_visible") ? ElevonFrame(mesh.Substring(mesh.Length - 9, 1)) : Quaternion.identity;

        private static byte[] Read(string name)
        {
            using var s = typeof(Assets).Assembly.GetManifestResourceStream("Lion." + name) ?? throw new FileNotFoundException("missing in the DLL: " + name);
            var b = new byte[s.Length];
            for (int n = 0; n < b.Length;) { int k = s.Read(b, n, b.Length - n); if (k <= 0) throw new EndOfStreamException(name); n += k; }
            return b;
        }

        public static void LoadMeshes()
        {
            if (meshes.Count > 0) return;
            using var r = new BinaryReader(new MemoryStream(Read("lion.mesh")));
            if (new string(r.ReadChars(4)) != "LION") throw new InvalidDataException("lion.mesh");
            int count = r.ReadInt32();
            for (int m = 0; m < count; m++)
            {
                string name = new string(r.ReadChars(r.ReadByte()));
                int n = r.ReadInt32();
                var p = new Vector3[n]; var nrm = new Vector3[n]; var uv = new Vector2[n]; var col = new Color32[n];
                var turn = Quaternion.Inverse(Frame(name));
                for (int i = 0; i < n; i++)
                {
                    p[i] = turn * new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    nrm[i] = turn * new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    col[i] = new Color32(255, 255, 255, 255); // the skin shader shows the paint where the red channel is full
                }
                var t = new int[r.ReadInt32()];
                for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32();
                var mesh = new Mesh { name = "lion_" + name, indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = p; mesh.normals = nrm; mesh.uv = uv; mesh.colors32 = col; mesh.triangles = t;
                mesh.RecalculateBounds();
                if (!name.StartsWith("hull_")) mesh.RecalculateTangents();
                meshes[name] = mesh;
            }
        }

        public static Mesh Mesh(string name) => meshes.TryGetValue(name, out var m) ? m : throw new KeyNotFoundException("model part " + name);
        public static bool Has(string name) => meshes.ContainsKey(name);

        private static readonly MethodInfo loadImage = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) })
            ?? throw new MissingMethodException("ImageConversion.LoadImage");

        public static Texture2D Texture(string name, bool linear = false, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            if (textures.TryGetValue(name, out var t) && t != null) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = "lion_" + name };
            if (!(bool)loadImage.Invoke(null, new object[] { t, Read(name) })) throw new InvalidDataException(name);
            t.wrapMode = wrap; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return textures[name] = t;
        }

        public static Sprite Icon(string name)
        {
            var t = Texture(name);
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            s.name = "lion_" + name; s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        public static LiveryData Paint(int index)
        {
            if (paints == null)
            {
                paints = new LiveryData[PaintFiles.Length];
                Color32[] main = { new Color32(176, 141, 100, 255), new Color32(120, 128, 134, 255), new Color32(104, 112, 100, 255), new Color32(92, 84, 74, 255), new Color32(226, 228, 230, 255) };
                for (int i = 0; i < paints.Length; i++)
                {
                    var p = paints[i] = ScriptableObject.CreateInstance<LiveryData>();
                    p.name = "lion_paint_" + i; p.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    p.Texture = Texture(PaintFiles[i]); p.Glossiness = 0f;
                    p.Colors = new[] { new LiveryData.TextureColor { Color = main[i], Count = 1 } };
                }
            }
            return paints[Mathf.Clamp(index, 0, paints.Length - 1)];
        }

        /// <summary>16-bit mono WAV files only.</summary>
        public static AudioClip Sound(string name)
        {
            var b = Read(name);
            int rate = BitConverter.ToInt32(b, 24), at = 12;
            while (BitConverter.ToInt32(b, at) != 0x61746164) at += 8 + BitConverter.ToInt32(b, at + 4); // "data"
            var f = new float[BitConverter.ToInt32(b, at + 4) / 2];
            for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(b, at + 8 + i * 2) / 32768f;
            return Clip(name, f, rate);
        }

        private static readonly MethodInfo setData = typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) }) ?? throw new MissingMethodException("AudioClip.SetData");

        public static AudioClip Clip(string name, float[] f, int rate)
        {
            var c = AudioClip.Create("lion_" + name, f.Length, 1, rate, false);
            setData.Invoke(c, new object[] { f, 0 });
            c.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return c;
        }
    }
}
