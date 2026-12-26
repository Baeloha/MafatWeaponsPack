using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CubC7
{
    /// <summary>
    /// Adds the few weapons of other mods that belong on the Cub: Mafat's, and a short choice of Aryx's under the inner wing. Those mods add
    /// their weapons late, so this looks again whenever something new appears. Only the lists of choices grow: nothing is added to the
    /// game's numbered lists.
    /// </summary>
    internal static class Fitting
    {
        /// <summary>The largest weapon a place takes: weight in kg; width, depth below the pylon, length ahead and behind in metres.</summary>
        private readonly struct Limit
        {
            public readonly float Mass, Width, Depth, Ahead, Behind;
            public Limit(float mass, float width, float depth, float ahead, float behind) { Mass = mass; Width = width; Depth = depth; Ahead = ahead; Behind = behind; }
        }

        // the wheels, the ground and the neighbouring pylons set the size under the inner wing
        private static readonly Limit inner = new Limit(1300f, 1.10f, 1.0f, 2.6f, 2.6f);
        private const int Centre = 1, InnerWing = 5, OuterWing = 6, Count = 7; // in the order of Weapons.Build

        // One version of each kind of Aryx weapon that does something the others on this pylon do not:
        // fast anti-ship missile, small cruise missile, fast anti-tank missile, heavy rocket, cluster bomb, medium heat seeker.
        private static readonly string[] aryx = { "Aryx_FastAShM1_Single", "Aryx_SmallCruiseMissile1_Single", "Aryx_FastAGM1_x2", "Aryx_HeavyRocket1_x1", "Aryx_ClusterBomb1_Single", "Aryx_LRIRM1_Single" };

        // Mafat's own rules decide where its other weapons go. These two are kept for slow aircraft there, but the Cub carries them too.
        private static readonly string[] small = { "Mafat_LM50_double", "Mafat_Firefly_double" };
        private const string Popeye = "Mafat_Popeye", Derby = "Mafat_Derby";
        private const float PopeyeRaise = .22f; // its fins would touch the ground under the body

        private static Encyclopedia? known;
        private static int seen = -1; private static float next;
        private static readonly HashSet<string> refused = new HashSet<string>();
        private static readonly Dictionary<WeaponMount, Bounds?> sizes = new Dictionary<WeaponMount, Bounds?>();

        public static void Start(Encyclopedia enc) { known = enc; seen = -1; Look(); }

        /// <summary>Once a second: cheap, because it only counts until a number changes.</summary>
        public static void Tick()
        {
            if (known == null || Plugin.Definition == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            Look();
        }

        private static HardpointSet[] Sets(AircraftDefinition? d) =>
            d != null && d.unitPrefab != null && d.unitPrefab.TryGetComponent<Aircraft>(out var a) && a.weaponManager != null && a.weaponManager.hardpointSets != null ? a.weaponManager.hardpointSets : Array.Empty<HardpointSet>();

        private static void Look()
        {
            try
            {
                int now = known!.aircraft.Count * 7919 + known.weaponMounts.Count;
                foreach (var d in known.aircraft) foreach (var s in Sets(d)) now = now * 31 + (s?.weaponOptions?.Count ?? 0);
                if (now == seen) return;
                Fill(known);
                now = known.aircraft.Count * 7919 + known.weaponMounts.Count; // our own additions are no news
                foreach (var d in known.aircraft) foreach (var s in Sets(d)) now = now * 31 + (s?.weaponOptions?.Count ?? 0);
                seen = now;
            }
            catch (Exception e) { Plugin.Log.LogError("weapons of other mods could not be added: " + e); known = null; }
        }

        private static void Fill(Encyclopedia enc)
        {
            var ours = Sets(Plugin.Definition);
            if (ours.Length != Count) return;
            var added = new List<string>();
            void Add(int set, WeaponMount m)
            {
                var list = ours[set].weaponOptions;
                if (list.Contains(m)) return;
                list.Add(m); added.Add($"{m.mountName} ({ours[set].name})");
            }

            foreach (string key in aryx)
                if (Encyclopedia.WeaponLookup.TryGetValue(key, out var m) && m != null && m.prefab != null && m.info != null && m.IsAllowed(true))
                    if (Fits(m, inner)) Add(InnerWing, m); else if (refused.Add(key)) Plugin.Log.LogInfo($"{m.mountName} is too big or heavy for the Cub C7's inner wing");

            if (ours[InnerWing].weaponOptions.Any(o => Key(o, "Mafat_"))) // after Mafat has had its turn
                foreach (string key in small)
                    if (Encyclopedia.WeaponLookup.TryGetValue(key, out var m) && m != null) Add(OuterWing, m);
            // one Popeye or one Derby-LR in the middle, next to the pairs that Mafat hangs under the wings
            foreach (var m in ours[InnerWing].weaponOptions.Where(o => Key(o, Popeye) || Key(o, Derby)).ToArray()) Add(Centre, m);

            if (added.Count > 0) Plugin.Log.LogInfo($"{added.Count} more weapon choices for the Cub C7: " + string.Join(", ", added));
        }

        private static bool Key(WeaponMount? m, string start) => m != null && m.jsonKey != null && m.jsonKey.StartsWith(start, StringComparison.Ordinal);

        private static bool Fits(WeaponMount m, Limit l)
        {
            if (m.mass > l.Mass || !(Size(m) is Bounds b)) return false;
            return b.max.x - b.min.x <= l.Width && Mathf.Abs(b.center.x) < .1f && b.max.y > -.1f && b.max.y < .2f && -b.min.y <= l.Depth && b.max.z <= l.Ahead && -b.min.z <= l.Behind;
        }

        private static Bounds? Size(WeaponMount m)
        {
            if (sizes.TryGetValue(m, out var known)) return known;
            Bounds? all = null; var home = m.prefab.transform.worldToLocalMatrix;
            foreach (var f in m.prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.TryGetComponent<MeshRenderer>(out _) || f.GetComponentInParent<ParticleSystem>(true) != null) continue;
                var b = f.sharedMesh.bounds; var to = home * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    if (all is Bounds a) { a.Encapsulate(p); all = a; } else all = new Bounds(p, Vector3.zero);
                }
            }
            return sizes[m] = all;
        }

        /// <summary>The Popeye under the body sits higher than under the wing, so that its fins stay off the ground.</summary>
        [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
        private static class CentrePopeye
        {
            private static void Postfix(Hardpoint __instance, Aircraft aircraft, GameObject? __result)
            {
                if (__result == null || __instance.HardpointIndex != 0 || Plugin.Definition == null || aircraft == null || aircraft.definition != Plugin.Definition) return;
                if (Key(__instance.mount.WeaponMount, Popeye)) __result.transform.localPosition += Vector3.up * PopeyeRaise;
            }
        }
    }
}
