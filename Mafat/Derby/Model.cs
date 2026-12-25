using System;
using System.Linq;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mafat
{
    /// <summary>Loads the Derby-LR mesh once (the origin is the middle of the missile) and puts it on the copies of the AAM-36.</summary>
    internal static class DerbyModel
    {
        private static (Mesh mesh, Material[] materials) body;
        private static bool loaded;

        public static void Load(Renderer like)
        {
            if (loaded) return;
            using var file = new ModelFile("derby", 0x31524C44, 0, like); // DLR1
            body = file.Read("DLR");
            file.CheckEnd();
            loaded = true;
        }

        public static void Show(GameObject go)
        {
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            foreach (var extra in go.GetComponentsInChildren<MeshRenderer>(true)) // flames and smoke stay
                if (extra.gameObject != go) extra.enabled = false;
            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            ModelFile.Apply(go, body);
            foreach (var c in go.GetComponents<CapsuleCollider>())
            {
                c.direction = 2;
                c.center = Vector3.zero;
                c.height = Derby.LengthM;
            }
        }

        public static void Mount(GameObject root, WeaponInfo info, DerbySlot slot)
        {
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            var rounds = root.GetComponentsInChildren<MountedMissile>(true);
            if (rounds.Length != (slot == DerbySlot.Pylon ? 1 : 2)) throw new InvalidOperationException($"{root.name}: {rounds.Length} rounds");
            for (int i = 0; i < rounds.Length; i++)
            {
                var t = rounds[i].transform;
                var at = root.transform.InverseTransformPoint(t.position);
                at = slot == DerbySlot.Pylon
                    ? new Vector3(at.x, -Derby.Hang, at.z)
                    : new Vector3(i == 0 ? -Derby.BaySide : Derby.BaySide, -Derby.BayHang, slot == DerbySlot.FrontBay ? Derby.FrontBayZ : Derby.RearBayZ);
                t.position = root.transform.TransformPoint(at);
                rounds[i].info = info;
                Show(rounds[i].gameObject);
            }
        }

        /// <summary>Two rocket boosts: the AAM-36's booster flame for the first, a copy of it for the second. Its ramjet is not used.</summary>
        public static void Motors(Missile missile)
        {
            var motors = (Array)AccessTools.Field(typeof(Missile), "motors").GetValue(missile);
            if (motors.Length != 2) throw new InvalidOperationException("Expected two AAM-36 motors, found " + motors.Length);
            object first = motors.GetValue(0), second = motors.GetValue(1);
            var flame = Get<ParticleSystem[]>(first, "particleSystems")[0].transform;
            var ramjet = Get<ParticleSystem[]>(second, "particleSystems")[0].gameObject;
            if (ramjet == flame.gameObject || flame == missile.transform) throw new InvalidOperationException("Unexpected AAM-36 effects");

            float behind = flame.localPosition.z - -1.8f; // the AAM-36 ends at -1.8 m
            flame.localPosition = new Vector3(0, 0, Derby.Nozzle + behind);
            var again = Object.Instantiate(flame.gameObject, flame.parent);
            again.name = "FireParticlesSecondBoost";
            ramjet.SetActive(false);

            Set(first, "delayTimer", 0f);
            Boost(first, Derby.FirstThrust, Derby.FirstBurn, Derby.FirstFuelKg);
            Effects(first, flame.gameObject, Derby.FirstBurn);

            Set(second, "delayTimer", Derby.Hold);
            Set(second, "startupSource", null); // it would play during the whole wait
            Boost(second, Derby.SecondThrust, Derby.SecondBurn, Derby.SecondFuelKg);
            Set(second, "particleSystems", Matching(Get<ParticleSystem[]>(first, "particleSystems"), flame, again.transform));
            Set(second, "trailEmitters", Matching(Get<TrailEmitter[]>(first, "trailEmitters"), flame, again.transform));
            Set(second, "audioSources", again.GetComponents<AudioSource>());
            Set(second, "lights", again.GetComponents<Light>());
            Effects(second, again, Derby.SecondBurn);
        }

        private static void Boost(object motor, float thrust, float burn, float fuel)
        {
            Set(motor, "thrust", thrust);
            Set(motor, "burnTime", burn);
            Set(motor, "fuelMass", fuel);
            Set(motor, "topSpeed", Derby.TopSpeed);
        }

        // The AAM-36's booster burns 3 s: its flame and smoke are cut to that length.
        private static void Effects(object motor, GameObject root, float burn)
        {
            foreach (var p in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = p.main;
                main.loop = true;
            }
            foreach (var t in Get<TrailEmitter[]>(motor, "trailEmitters"))
            {
                AccessTools.Field(typeof(TrailEmitter), "emitLifetime").SetValue(t, burn);
                var main = ((ParticleSystem)AccessTools.Field(typeof(TrailEmitter), "trailSystem").GetValue(t)).main;
                main.maxParticles = 1000; // 15 s of smoke at full speed, one puff every 30 m
            }
        }

        /// <summary>The same components in the copied branch.</summary>
        private static T[] Matching<T>(T[] from, Transform old, Transform copy) where T : Component
        {
            var a = old.GetComponentsInChildren<T>(true);
            var b = copy.GetComponentsInChildren<T>(true);
            return from.Select(x => b[Array.IndexOf(a, x)]).ToArray();
        }

        private static T Get<T>(object o, string field) => (T)AccessTools.Field(o.GetType(), field).GetValue(o);
        private static void Set(object o, string field, object? value) => AccessTools.Field(o.GetType(), field).SetValue(o, value);
    }
}
