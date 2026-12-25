using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>The pod's three parts: fixed body, section that rolls, ball that turns up and down inside it.</summary>
    internal static class CaracalModel
    {
        public static void Build(GameObject root, Renderer like)
        {
            using var file = new ModelFile("caracal", 0x314D5054, 2, like); // TPM1; sockets: roll section, ball inside it
            var body = Part(root, file, "Body");
            var section = Part(body.gameObject, file, "Roll");
            section.localPosition = file.Sockets[0];
            var ball = Part(section.gameObject, file, "Ball");
            ball.localPosition = file.Sockets[1];
            file.CheckEnd();
            var pod = root.AddComponent<CaracalPod>();
            pod.Body = body;
            pod.Section = section;
            pod.Ball = ball;
        }

        private static Transform Part(GameObject root, ModelFile file, string name)
        {
            var t = ModelFile.Child(root, name);
            ModelFile.Apply(t.gameObject, file.Read(name));
            return t;
        }
    }

    /// <summary>On the pod itself, on every player's machine. Looks only, and tells the aircraft when the pod is gone.</summary>
    internal sealed class CaracalPod : MonoBehaviour
    {
        public Transform Body = null!, Section = null!, Ball = null!;
        internal CaracalCarrier? Carrier;
        private Aircraft? aircraft;
        private float roll, pitch;

        internal void Attach(Aircraft a, bool visible)
        {
            aircraft = a;
            Body.localPosition += Vector3.up * Pod.Lift(a.definition.jsonKey);
            Body.gameObject.SetActive(visible);
            enabled = visible;
        }

        private void Update()
        {
            if (aircraft == null || aircraft.disabled || aircraft.weaponManager == null) { enabled = false; return; }
            float wantRoll = roll, wantPitch = 0;
            var targets = aircraft.weaponManager.GetTargetList();
            if (targets.Count > 0 && targets[0] != null)
            {
                var d = Body.InverseTransformDirection(targets[0].transform.position - Ball.position);
                (wantRoll, wantPitch) = PodGimbal.Aim(d.x, d.y, d.z, roll);
            }
            float step = PodGimbal.Rate * Time.deltaTime;
            roll = Mathf.MoveTowardsAngle(roll, wantRoll, step * 2f);
            pitch = Mathf.MoveTowards(pitch, wantPitch, step);
            Section.localRotation = Quaternion.Euler(0, 0, roll);
            Ball.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        private void OnDestroy()
        {
            if (Carrier != null) Carrier.Lost(this);
        }
    }
}
