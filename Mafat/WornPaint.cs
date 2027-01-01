using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mafat
{
    /// <summary>The worn paint of our weapons: four pictures per set, made by models/paint/wornfile.py and embedded in the DLL.</summary>
    internal static class WornPaint
    {
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        // By name: the game's library also has a version this project cannot be built against.
        private static readonly System.Reflection.MethodInfo loadImage = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) })
            ?? throw new MissingMethodException("ImageConversion.LoadImage");

        /// <param name="like">the game's own weapon material: its shader and settings stay, only the surface is ours</param>
        public static Material Make(Material like, string set)
        {
            var m = new Material(like) { name = "mafat_" + set };
            Put(m, () => Colour(set), "_BaseMap", "_MainTex");
            foreach (var key in new[] { "_BaseColor", "_Color" })
                if (m.HasProperty(key)) m.SetColor(key, Color.white);
            if (Put(m, () => Bumps(set), "_BumpMap"))
            {
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (Put(m, () => Surface(set), "_MetallicGlossMap"))
            {
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f); // times the picture
                if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);
                if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (m.HasProperty("_OcclusionMap")) m.SetTexture("_OcclusionMap", null); // the game weapon's own, for other UVs
            return m;
        }

        private static bool Put(Material m, Func<Texture2D> make, params string[] keys)
        {
            bool any = false;
            foreach (var key in keys)
            {
                if (!m.HasProperty(key)) continue;
                m.SetTexture(key, make());
                m.SetTextureScale(key, Vector2.one);
                m.SetTextureOffset(key, Vector2.zero);
                any = true;
            }
            return any;
        }

        private static Texture2D Colour(string set) => Get(set + "_color", () =>
        {
            var t = Picture(set + "_color", false, true);
            t.Compress(true);
            return t;
        });

        /// <summary>A normal map the way the game's shaders read it: left/right in alpha, up/down in green.</summary>
        private static Texture2D Bumps(string set) => Get(set + "_normal", () =>
        {
            var t = Picture(set + "_normal", true, false);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, px[i].g, px[i].g, px[i].r);
            return Finish(t, px);
        });

        /// <summary>Metal in red, smoothness in alpha.</summary>
        private static Texture2D Surface(string set) => Get(set + "_surface", () =>
        {
            var t = Picture(set + "_metal", true, false);
            var smooth = Picture(set + "_smooth", true, false);
            var px = t.GetPixels32();
            var s = smooth.GetPixels32();
            if (s.Length != px.Length) throw new InvalidDataException($"{set}: pictures of different sizes");
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(px[i].r, px[i].r, px[i].r, s[i].r);
            UnityEngine.Object.Destroy(smooth);
            return Finish(t, px);
        });

        /// <summary>LoadImage turns a JPG into a picture without alpha, so the result goes into a new one.</summary>
        private static Texture2D Finish(Texture2D from, Color32[] px)
        {
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, true, true) { name = from.name };
            UnityEngine.Object.Destroy(from);
            t.SetPixels32(px);
            t.Apply(true);
            t.Compress(true);
            return t;
        }

        private static Texture2D Picture(string name, bool linear, bool mips)
        {
            using var s = typeof(WornPaint).Assembly.GetManifestResourceStream($"Mafat.{name}.jpg") ?? throw new InvalidDataException($"Missing picture {name}");
            using var copy = new MemoryStream();
            s.CopyTo(copy);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear) { name = "mafat_" + name };
            if (!(bool)loadImage.Invoke(null, new object[] { t, copy.ToArray() })) throw new InvalidDataException($"Unreadable picture {name}");
            return t;
        }

        private static Texture2D Get(string name, Func<Texture2D> make)
        {
            if (textures.TryGetValue(name, out var t) && t != null) return t;
            t = make();
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 6;
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply(false, true); // to the graphics card, and out of the main memory
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return textures[name] = t;
        }
    }
}
