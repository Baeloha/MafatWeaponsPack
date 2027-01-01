using System.Linq;
using UnityEngine;

namespace CubC7
{
    /// <summary>
    /// A little help on the runway and nowhere else: more push while the wheels roll at high power, and a hand under the nose, which is heavy on this jet because its main wheels stand far behind its centre of weight.
    /// It fades away within three seconds after the wheels leave the ground. Lift, drag, engine and controls in flight stay as they are.
    /// </summary>
    public sealed class TakeoffHelp : MonoBehaviour
    {
        // tuned in a simulation of the whole take-off run with the game's own wheel and fly-by-wire rules
        private const float Push = .15f;       // extra share of the engine's own thrust
        private const float NoseForce = 5000f; // newton, upwards at the nose leg, only while the pilot pulls
        private const float Power = .85f, FadeIn = 1f, FadeOut = 3f, FadeOutThrottled = .3f;

        private Aircraft aircraft = null!;
        private ControlInputs inputs = null!;
        private Turbojet? jet;
        private UnitPart? tail, front;
        private Transform? exhaust;
        private LandingGear[] mains = new LandingGear[0];
        private Vector3 noseLeg;
        private float share; // 0 in flight, 1 on the take-off run

        private void Awake()
        {
            aircraft = GetComponent<Aircraft>();
            inputs = aircraft.GetInputs();
            jet = GetComponent<Turbojet>();
            var parts = GetComponentsInChildren<UnitPart>(true);
            tail = parts.FirstOrDefault(p => p.name == "tail"); front = parts.FirstOrDefault(p => p.name == "cockpit");
            var all = GetComponentsInChildren<Transform>(true);
            exhaust = all.FirstOrDefault(t => t.name == "thrustTransform");
            mains = GetComponentsInChildren<LandingGear>(true).Where(g => g.name != "gear_F").ToArray();
            var leg = all.FirstOrDefault(t => t.name == "bumpstop_F"); // the gear is down in the prefab
            if (front != null && leg != null) noseLeg = front.transform.InverseTransformPoint(leg.position); else front = null;
            if (jet == null || tail == null || front == null || exhaust == null || mains.Length != 2) Plugin.Log.LogWarning("take-off help: part of the jet not found, some or all of it is off");
        }

        private void FixedUpdate()
        {
            if (!aircraft.LocalSim || aircraft.disabled) { share = 0f; return; }
            bool power = inputs.throttle > Power, rolling = false;
            foreach (var g in mains) if (g != null && g.WeightOnWheel(.005f)) rolling = true;
            share = rolling && power ? Mathf.Min(share + Time.fixedDeltaTime / FadeIn, 1f) : Mathf.Max(share - Time.fixedDeltaTime / (power ? FadeOut : FadeOutThrottled), 0f);
            if (share <= 0f) return;

            if (jet != null && exhaust != null && tail != null && !tail.IsDetached() && tail.rb != null)
                tail.rb.AddForceAtPosition(exhaust.forward * (jet.GetThrust() * Push * share), exhaust.position);

            if (NoseForce <= 0f || front == null || front.IsDetached() || front.rb == null) return;
            float pull = Mathf.Clamp01(-aircraft.GetControlsFilter().GetFlyByWire().GetRawPitch());
            float pitch = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float force = NoseForce * share * pull * Mathf.InverseLerp(60f, 80f, aircraft.speed) * Mathf.InverseLerp(11f, 7f, pitch);
            if (force > 0f) front.rb.AddForceAtPosition(transform.up * force, front.transform.TransformPoint(noseLeg));
        }
    }
}
