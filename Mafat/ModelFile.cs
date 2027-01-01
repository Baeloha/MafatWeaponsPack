using System;
using System.IO;
using UnityEngine;

namespace Mafat
{
    /// <summary>Reads our own model files (models/export_*.py), embedded in the DLL.</summary>
    internal sealed class ModelFile : IDisposable
    {
        public readonly BinaryReader Data;
        public readonly Vector3[] Sockets;
        private Material[] palette;
        private readonly string name;

        public Vector3 V() => new Vector3(Data.ReadSingle(), Data.ReadSingle(), Data.ReadSingle());
        public Quaternion Q() => new Quaternion(Data.ReadSingle(), Data.ReadSingle(), Data.ReadSingle(), Data.ReadSingle());

        /// <param name="like">our materials are copies of this renderer's</param>
        public ModelFile(string name, uint magic, int sockets, Renderer like)
        {
            this.name = name;
            Data = new BinaryReader(typeof(Plugin).Assembly.GetManifestResourceStream($"Mafat.{name}.mesh")
                ?? throw new InvalidDataException($"Missing {name} model"));
            if (Data.ReadUInt32() != magic) throw new InvalidDataException($"Unexpected {name} model format");
            Sockets = new Vector3[sockets];
            for (int i = 0; i < sockets; i++) Sockets[i] = V();
            palette = new Material[Data.ReadByte()];
            for (int i = 0; i < palette.Length; i++)
            {
                var m = palette[i] = new Material(like.sharedMaterial) { name = $"{name}_{i}" };
                var rgb = V();
                var colour = new Color(rgb.x, rgb.y, rgb.z).gamma;
                foreach (var key in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap" })
                    if (m.HasProperty(key)) m.SetTexture(key, null);
                foreach (var key in new[] { "_BaseColor", "_Color" })
                    if (m.HasProperty(key)) m.SetColor(key, colour);
                float metal = Data.ReadSingle(), smooth = Data.ReadSingle();
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            }
            // Behind the plain colours: the worn paint, one set of textures each (models/paint/wornfile.py).
            var painted = new Material[Data.ReadByte()];
            for (int i = 0; i < painted.Length; i++)
                painted[i] = WornPaint.Make(like.sharedMaterial, System.Text.Encoding.ASCII.GetString(Data.ReadBytes(Data.ReadByte())));
            int plain = palette.Length;
            Array.Resize(ref palette, plain + painted.Length);
            painted.CopyTo(palette, plain);
        }

        public (Mesh, Material[]) Read(string part)
        {
            var points = new Vector3[Data.ReadUInt16()];
            var normals = new Vector3[points.Length];
            var uv = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) { points[i] = V(); normals[i] = V(); uv[i] = new Vector2(Data.ReadSingle(), Data.ReadSingle()); }
            var materials = new Material[Data.ReadByte()];
            var mesh = new Mesh { name = $"{name}_{part}", vertices = points, normals = normals, uv = uv, subMeshCount = materials.Length };
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = palette[Data.ReadByte()];
                var indices = new int[Data.ReadInt32()];
                for (int j = 0; j < indices.Length; j++) indices[j] = Data.ReadUInt16();
                mesh.SetTriangles(indices, i, false);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents(); // for the small bumps of the paint
            return (mesh, materials);
        }

        public void CheckEnd()
        {
            if (Data.BaseStream.Position != Data.BaseStream.Length) throw new InvalidDataException("Trailing mesh data");
        }

        public void Dispose() => Data.Dispose();

        public static Transform Child(GameObject root, string name)
        {
            var t = new GameObject(name) { layer = root.layer }.transform;
            t.SetParent(root.transform, false);
            t.gameObject.AddComponent<MeshFilter>();
            t.gameObject.AddComponent<MeshRenderer>();
            return t;
        }

        public static void Apply(GameObject go, (Mesh mesh, Material[] materials) part)
        {
            go.GetComponent<MeshFilter>().sharedMesh = part.mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = part.materials;
        }
    }
}
