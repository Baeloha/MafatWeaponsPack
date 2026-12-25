using System;
using Mafat.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>Loads both Popeye meshes once. The origin is the middle of the missile.</summary>
    internal static class PopeyeModel
    {
        internal static (Mesh mesh, Material[] materials) He, Bb;
        private static bool loaded;

        public static void Load(Renderer like)
        {
            if (loaded) return;
            using var file = new ModelFile("popeye", 0x31504F50, 0, like); // POP1, parts HE then BB
            He = file.Read("HE");
            Bb = file.Read("BB");
            file.CheckEnd();
            loaded = true;
        }

        public static void Show(GameObject go, bool bunker)
        {
            foreach (var extra in go.GetComponentsInChildren<Renderer>(true))
                if (extra.gameObject != go) extra.enabled = false;
            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            ModelFile.Apply(go, bunker ? Bb : He);
        }

        /// <summary>Puts the missile on the Auger's pylon, middle 0.515 m below the pylon point.</summary>
        public static void Mount(GameObject root, WeaponInfo info, bool bunker)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (rounds.Length != 1) throw new InvalidOperationException("Expected one Popeye on the pylon");
            var round = rounds[0];
            round.info = info;
            var at = round.transform.localPosition;
            round.transform.localPosition = new Vector3(at.x, -Popeye.Hang, at.z);
            Show(round.gameObject, bunker);
        }
    }
}
