using System;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    // Runs once. Unity copies the transforms but shares meshes and materials.
    internal sealed class ChandelierModel
    {
        private const float Radius = 0.15f;
        private readonly (Mesh mesh, Material[] materials) closed;

        public ChandelierModel(GameObject flight)
        {
            using var file = new ModelFile("chandelier", 0x31444843, 1, flight.GetComponent<MeshRenderer>()); // CHD1
            closed = file.Read("Closed");
            flight.GetComponent<MeshFilter>().sharedMesh = null; // everything it shows is a child that can fall away
            var visual = flight.AddComponent<ChandelierVisual>();
            visual.Hinge = file.Sockets[0];
            visual.Tail = Part(flight, file.Read("Tail"), "Tail");
            visual.Shell = new[] { Part(flight, file.Read("ShellLeft"), "ShellLeft"), Part(flight, file.Read("ShellRight"), "ShellRight") };
            var fin = file.Read("Fin");
            visual.Fins = new Transform[4];
            for (int i = 0; i < 4; i++) visual.Fins[i] = Part(visual.Tail.gameObject, fin, "Fin" + i);
            visual.Turn(0);
            file.CheckEnd();
        }

        private static Transform Part(GameObject parent, (Mesh, Material[]) mesh, string name)
        {
            var t = ModelFile.Child(parent, name);
            ModelFile.Apply(t.gameObject, mesh);
            return t;
        }

        /// <summary>Puts our bomb in the place of the game's bombs. Pylon and rotary rack stay the game's own.</summary>
        public void Mount(GameObject root, WeaponInfo info, BombMount kind)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(lod); // they point at the old renderers
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (kind == BombMount.SixFromEight)
            {
                foreach (var r in rounds) // both rows below, and the front row above
                    if (r.transform.localPosition.y > 0 && r.transform.localPosition.z < 0) UnityEngine.Object.DestroyImmediate(r.gameObject);
                rounds = root.GetComponentsInChildren<MountedMissile>(true);
            }
            foreach (var r in rounds)
            {
                r.info = info;
                var at = r.transform.localPosition;
                // The GPO-500 is 6 cm thicker on each side: up to the pylon, and in to the rotary rack.
                if (kind == BombMount.Pylon) at = new Vector3(at.x, at.y + 0.21f - Radius - 0.02f, at.z);
                else if (kind == BombMount.SixRotary) at = at.normalized * (at.magnitude - 0.21f + Radius + 0.02f);
                r.transform.localPosition = at;
                ModelFile.Apply(r.gameObject, closed);
            }
        }
    }

    /// <summary>On every player's machine: the fins fold out, then the shell splits and falls away.</summary>
    internal sealed class ChandelierVisual : MonoBehaviour
    {
        private const float Folded = 97f, FoldTime = 0.35f; // models/chandelier.py
        public Transform[] Shell = null!, Fins = null!;
        public Transform Tail = null!;
        public Vector3 Hinge;
        private Missile missile = null!;
        private float age;

        private void Start()
        {
            missile = GetComponent<Missile>();
            if (GameManager.gameState != GameState.Encyclopedia) return;
            Turn(1);
            enabled = false;
        }

        /// <param name="out_">0 = wrapped around the tail, 1 = straight out</param>
        public void Turn(float out_)
        {
            for (int i = 0; i < Fins.Length; i++)
            {
                var a = 90f * i;
                Fins[i].localPosition = Quaternion.Euler(0, 0, a) * Hinge;
                Fins[i].localRotation = Quaternion.Euler(0, 0, 45f + a + Folded * (1 - out_));
            }
        }

        private void Update()
        {
            age += Time.deltaTime;
            Turn(Mathf.SmoothStep(0, 1, (age - 0.15f) / FoldTime));
            if (missile.seekerMode != Missile.SeekerMode.activeSearch) return;
            var v = missile.rb.linearVelocity;
            Drop(Tail, v * 0.9f - transform.forward * 5f);
            Drop(Shell[0], v * 0.8f - transform.right * 10f);
            Drop(Shell[1], v * 0.8f + transform.right * 10f);
            enabled = false;
        }

        private static void Drop(Transform part, Vector3 velocity)
        {
            part.gameObject.AddComponent<FallingPart>().Velocity = velocity;
            part.SetParent(Datum.origin, true);
        }
    }
}
