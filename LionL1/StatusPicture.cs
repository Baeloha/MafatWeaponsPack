using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace LionL1
{
    /// <summary>The damage diagram at the bottom right of the screen: the Lion from above, cut into its own parts.</summary>
    internal static class StatusPicture
    {
        /// <summary>The order of the pictures in status_parts.png, five in a row from the top left. The names are those of the jet's parts.</summary>
        private static readonly string[] parts =
        {
            "nose", "cockpit", "fuselage", "Fighter1", "tail", "vstab1", "vstab2", "rudder", "cheek_L", "cheek_R", "canard_L", "canard_R", "intake_L", "intake_R",
            "wing1a_L", "wing1a_R", "wing2_L", "wing2_R", "wingtip_L", "wingtip_R", "flap_L", "flap_R", "aileron_L", "aileron_R"
        };
        private const int Cell = 256;

        public static GameObject Build(GameObject from)
        {
            var go = UnityEngine.Object.Instantiate(from, Builder.Holder.transform); go.name = "LionL1_status";
            var display = go.GetComponent<StatusDisplay>();
            var list = Priv.Get<StatusDisplay, List<PartStatusDisplay>>(display, "statusDisplays");
            var outline = Priv.Get<StatusDisplay, Image>(display, "aircraftBackground");
            outline.sprite = Cut("status_lines.png", null);
            float size = ((RectTransform)go.transform).rect.width; if (size < 10f) size = 270f;

            var model = list[0].partImage; float limit = list[0].redStatusThreshold;
            var made = new List<PartStatusDisplay>();
            for (int i = 0; i < parts.Length; i++)
            {
                var image = UnityEngine.Object.Instantiate(model.gameObject, go.transform).GetComponent<Image>();
                image.name = parts[i] == "Fighter1" ? Plugin.JsonKey : parts[i]; // the game looks for a part with this very name, and the middle body carries the name of the whole jet
                image.sprite = Cut("status_parts.png", new Rect(i % 5 * Cell, (4 - i / 5) * Cell, Cell, Cell));
                var r = image.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(size, size);
                r.localScale = Vector3.one; r.localRotation = Quaternion.identity; r.SetSiblingIndex(i);
                made.Add(new PartStatusDisplay { partImage = image, redStatusThreshold = limit });
            }
            foreach (var old in list) if (old.partImage != null) UnityEngine.Object.DestroyImmediate(old.partImage.gameObject);
            Priv.Set(display, "statusDisplays", made);

            // the game's red bar for an engine fire, moved to where the Lion's engine is
            var fire = go.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "ENGINE FIRE");
            if (fire != null) { fire.anchoredPosition = new Vector2(0f, -62f) * (size / 270f); fire.sizeDelta = new Vector2(13f, 78f) * (size / 270f); }
            return go;
        }

        private static Sprite Cut(string file, Rect? part)
        {
            var t = Assets.Texture(file);
            var s = Sprite.Create(t, part ?? new Rect(0f, 0f, t.width, t.height), new Vector2(.5f, .5f));
            s.name = "lion_" + file; s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }
}
