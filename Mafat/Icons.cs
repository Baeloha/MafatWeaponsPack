using System;
using System.IO;
using UnityEngine;

namespace Mafat
{
    /// <summary>Our own drawings for the weapon panel, in the game's icon format (512x256, white lines on black; the HUD tints them).</summary>
    internal static class Icons
    {
        public static void Set(WeaponInfo info, string resource)
        {
            try
            {
                using var s = typeof(Icons).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidDataException("missing " + resource);
                using var bytes = new MemoryStream();
                s.CopyTo(bytes);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = resource, wrapMode = TextureWrapMode.Clamp };
                // Unity 6 also has a ReadOnlySpan overload which net472 can't bind.
                var load = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) })
                    ?? throw new MissingMethodException("ImageConversion.LoadImage");
                if (!(bool)load.Invoke(null, new object[] { tex, bytes.ToArray() })) throw new InvalidDataException("unreadable " + resource);
                var icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                icon.name = resource;
                info.weaponIcon = icon;
            }
            catch (Exception e) { Plugin.Log.LogError($"[Icons] {resource}: keeping the game's drawing: {e}"); } // never lose a weapon over its picture
        }
    }
}
