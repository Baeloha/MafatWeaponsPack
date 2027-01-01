using System.Linq;
using UnityEngine;

namespace LionL1
{
    /// <summary>
    /// A little help on the runway and nowhere else: more push while the wheels roll at high power.
    /// It fades away within three seconds after the wheels leave the ground. Lift, drag, engine and controls in flight stay as they are.
    /// </summary>
    public sealed class TakeoffHelp : MonoBehaviour
    {
        // tuned in a simulation of the whole take-off run with the game's own wheel and fly-by-wire rules
        private const float Push = .20f;       // extra share of the engine's own thrust
        private const float Power = .85f, FadeIn = 1f, FadeOut = 3f, FadeOutThrottled = .3f;

        private Aircraft aircraft = null!;
        private ControlInputs inputs = null!;
        private Turbojet? jet;
        private UnitPart? tail;
        private Transform? exhaust;
        private LandingGear[] mains = new LandingGear[0];
        private float share; // 0 in flight, 1 on the take-off run

        private void Awake()
        {
            aircraft = GetComponent<Aircraft>();
            inputs = aircraft.GetInputs();
            jet = GetComponent<Turbojet>();
            var parts = GetComponentsInChildren<UnitPart>(true);
            tail = parts.FirstOrDefault(p => p.name == "tail");
            var all = GetComponentsInChildren<Transform>(true);
            exhaust = all.FirstOrDefault(t => t.name == "thrustTransform");
            mains = GetComponentsInChildren<LandingGear>(true).Where(g => g.name != "gear_F").ToArray();
            if (jet == null || tail == null || exhaust == null || mains.Length != 2) Plugin.Log.LogWarning("take-off help: part of the jet not found, some or all of it is off");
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
        }
    }
}
