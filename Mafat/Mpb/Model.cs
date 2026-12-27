using System;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    internal enum MpbShape { Open, Pylon, Bay }

    /// <summary>Loads the meshes of both bombs once (the origin is the middle of the bomb) and puts them on copies of the game's bombs.</summary>
    internal static class MpbModel
    {
        private static readonly (Mesh mesh, Material[] materials)[] bodies = new (Mesh, Material[])[6]; // plain, then glide; each in the order of MpbShape
        private static (Mesh mesh, Material[] materials) right, left;
        private static Vector3 hinge; // right wing
        private static bool loaded;

        public static void Load(Renderer like)
        {
            if (loaded) return;
            using var file = new ModelFile("mpb", 0x3142504D, 1, like); // MPB1
            hinge = file.Sockets[0];
            for (int i = 0; i < bodies.Length; i++) bodies[i] = file.Read("body" + i);
            right = file.Read("wingR");
            left = file.Read("wingL");
            file.CheckEnd();
            loaded = true;
        }

        public static void Body(GameObject go, bool glide, MpbShape shape) => ModelFile.Apply(go, bodies[(glide ? 3 : 0) + (int)shape]);

        private static void Show(GameObject go, bool glide, MpbShape shape)
        {
            foreach (var extra in go.GetComponentsInChildren<Renderer>(true))
                if (extra.gameObject != go) extra.enabled = false;
            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            Body(go, glide, shape);
        }

        private static void PlaceWing(Transform wing, bool isRight)
        {
            ModelFile.Apply(wing.gameObject, isRight ? right : left);
            wing.GetComponent<MeshRenderer>().enabled = true;
            wing.localPosition = new Vector3(isRight ? hinge.x : -hinge.x, hinge.y, hinge.z);
            wing.localEulerAngles = Folded(isRight);
            wing.localScale = Vector3.one;
        }

        private static Vector3 Folded(bool isRight) => new Vector3(0, isRight ? Mpb.WingFold : -Mpb.WingFold, 0);

        /// <summary>The falling bomb. It leaves the aircraft packed; MpbFins and the game's own folding wings open it.</summary>
        public static void Flight(GameObject go, bool glide)
        {
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            Show(go, glide, MpbShape.Bay);
            go.AddComponent<MpbFins>();
            foreach (var c in go.GetComponents<CapsuleCollider>())
            {
                c.direction = 2;
                c.center = Vector3.zero;
                c.radius = Mpb.Radius;
                c.height = glide ? Mpb.GlideLength : Mpb.Length;
            }
            if (!glide) return;

            // The PAB-250LR's wings swing out in their own way: keep that and change only the wing, its hinge and the angles.
            var fins = (Array)AccessTools.Field(typeof(Missile), "foldingFins").GetValue(go.GetComponent<Missile>());
            if (fins.Length != 2) throw new InvalidOperationException("Expected two PAB-250LR wings, found " + fins.Length);
            for (int i = 0; i < fins.Length; i++)
            {
                object fin = fins.GetValue(i);
                var wing = (Transform)AccessTools.Field(fin.GetType(), "fin").GetValue(fin);
                bool isRight = wing.name == "wingR";
                if (!isRight && wing.name != "wingL") throw new InvalidOperationException("Unexpected PAB-250LR wing " + wing.name);
                PlaceWing(wing, isRight);
                AccessTools.Field(fin.GetType(), "foldAngle").SetValue(fin, Folded(isRight));
                AccessTools.Field(fin.GetType(), "deployAngle").SetValue(fin, Vector3.zero);
            }
        }

        public static void Mount(GameObject root, WeaponInfo info, bool glide, MpbSlot slot)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            if (slot != MpbSlot.Pylon && root.TryGetComponent<MeshRenderer>(out var rack)) rack.enabled = false; // the Auger pair's small rack
            // The game's upper bombs have longer rails, to come out below the lower ones: sort them the way Mpb.Place does.
            var rounds = root.GetComponentsInChildren<MountedMissile>(true)
                .Select(r => (round: r, at: root.transform.InverseTransformPoint(r.transform.position)))
                .OrderBy(r => Mathf.Round(r.at.y * 10)).ThenByDescending(r => Mathf.Round(r.at.z * 10)).ThenByDescending(r => r.at.x).ToArray();
            if (rounds.Length != Mpb.Count(slot)) throw new InvalidOperationException($"{root.name}: {rounds.Length} rounds");
            for (int i = 0; i < rounds.Length; i++)
            {
                var (round, at) = rounds[i];
                var (x, y, z) = Mpb.Place(slot, i);
                round.transform.position = root.transform.TransformPoint(slot == MpbSlot.Pylon ? new Vector3(at.x, y, at.z) : new Vector3(x, y, z));
                round.info = info;
                if (slot == MpbSlot.Stack) round.priority = i / 2; // the lower ones leave first: the game itself sorts only by distance
                Show(round.gameObject, glide, slot == MpbSlot.Pylon ? MpbShape.Pylon : MpbShape.Bay);
                if (!glide) continue;
                PlaceWing(ModelFile.Child(round.gameObject, "wingR"), true);
                PlaceWing(ModelFile.Child(round.gameObject, "wingL"), false);
            }
        }
    }

    /// <summary>On every PC: the tail fins come out shortly after the release.</summary>
    internal sealed class MpbFins : MonoBehaviour
    {
        private float open;

        private void Start() => open = Time.time + Mpb.FinsOpen;

        private void Update()
        {
            if (Time.time < open) return;
            MpbModel.Body(gameObject, MpbLoadout.IsGlide(GetComponent<Missile>()), MpbShape.Open);
            enabled = false;
        }
    }
}
