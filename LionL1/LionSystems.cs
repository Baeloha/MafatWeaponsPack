using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LionL1
{
    /// <summary>
    /// Drop tanks, brake parachute and hiding the folded wheels, on every machine. The pilot's own machine decides, and tells the others
    /// through an input the Revoker never uses (customAxis1), so no network message of our own is needed.
    /// </summary>
    public sealed class LionSystems : MonoBehaviour
    {
        private const int TanksGone = 1, ChuteOpen = 2, ChuteUsed = 4;
        private const float ChuteForce = 4f; // newton per (kg/m3 x (m/s)2): about a third of a g at 80 m/s

        private sealed class Slot { public FuelTank? Fuel; public Hardpoint Place = null!; public bool On; }

        private Aircraft aircraft = null!;
        private ControlInputs inputs = null!;
        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<Renderer> wheels = new List<Renderer>();
        private int state, seen;
        private bool flown;
        private float landedFor;
        private FuelTank? model;
        private Transform? chute; private float chuteOpen; private Rigidbody? tail; private UnitPart? tailPart;
        private static Material? chuteMaterial;

        public bool Mine => GameManager.IsLocalAircraft(aircraft);
        public bool ChuteOut => chute != null;
        public int TanksOn => slots.Count(s => s.On);
        public float TankFuel => slots.Where(s => s.On && s.Fuel != null).Sum(s => s.Fuel!.fuelMass);

        private void Awake()
        {
            aircraft = GetComponent<Aircraft>();
            inputs = aircraft.GetInputs();
            aircraft.weaponManager.OnWeaponsLoaded += TanksLoaded;
            aircraft.onSetGear += GearMoved;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if ((r.name.StartsWith("gear_") || r.name.StartsWith("wheel_")) && r.GetComponentInParent<LandingGear>(true) != null) wheels.Add(r);
            model = GetComponentsInChildren<FuelTank>(true).FirstOrDefault(t => t.name.StartsWith("wing1a_"));
            tailPart = GetComponentsInChildren<UnitPart>(true).FirstOrDefault(p => p.name == "tail");
        }

        /// <summary>Our collision shapes overlap where wing and body meet. The jet's own parts must not push each other apart.</summary>
        private void Start()
        {
            var own = GetComponentsInChildren<Collider>(false).Concat(aircraft.partLookup.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<Collider>(false))).Distinct().Where(c => c.enabled).ToArray();
            for (int i = 0; i < own.Length; i++)
                for (int j = i + 1; j < own.Length; j++) Physics.IgnoreCollision(own[i], own[j], true);
        }

        private void OnDestroy()
        {
            if (aircraft == null) return;
            aircraft.onSetGear -= GearMoved;
            if (aircraft.weaponManager != null) aircraft.weaponManager.OnWeaponsLoaded -= TanksLoaded;
        }

        // The thin wing is no taller than the wheels, so folded legs would show through it.
        private void GearMoved(Aircraft.OnSetGear e)
        {
            bool show = e.gearState != LandingGear.GearState.LockedRetracted;
            foreach (var r in wheels) if (r != null) r.enabled = show;
        }

        // ---------------------------------------------------------------- drop tanks
        private void TanksLoaded()
        {
            bool any = false;
            foreach (var set in aircraft.weaponManager.hardpointSets)
                foreach (var place in set.hardpoints)
                {
                    var hung = place.GetSpawnedPrefab();
                    bool on = hung != null && hung.TryGetComponent<LionTank>(out _);
                    var slot = slots.FirstOrDefault(s => s.Place == place);
                    if (slot == null) { if (!on) continue; slots.Add(slot = new Slot { Place = place }); }
                    any |= on;
                    if (slot.On == on) continue;
                    if (on) Fill(slot); else Empty(slot);
                }
            if (any) { state &= ~TanksGone; seen &= ~TanksGone; }
            aircraft.RecalcFuelCapacity();
        }

        private void Fill(Slot s)
        {
            if (s.Place.part == null || s.Place.part.IsDetached()) return;
            if (s.Fuel == null)
            {
                // a real fuel tank for the game: it counts on the fuel gauge, weighs, leaks and burns
                if (model == null) return;
                var go = new GameObject("lion_tank_fuel"); go.SetActive(false);
                go.transform.SetParent(s.Place.part.transform, false); go.transform.position = s.Place.transform.position;
                var tank = go.AddComponent<FuelTank>();
                foreach (var f in typeof(FuelTank).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    if (f.IsPublic || f.IsDefined(typeof(SerializeField), false)) f.SetValue(tank, f.GetValue(model));
                Priv.Set(tank, "part", s.Place.part); Priv.Set(tank, "connectedTanks", new FuelTank[0]); Priv.Set(tank, "fuelCapacity", 0f);
                go.SetActive(true); // registers itself with the jet
                tank.enabled = aircraft.LocalSim;
                s.Fuel = tank;
            }
            Priv.Set(s.Fuel, "fuelCapacity", Weapons.TankFuel);
            s.Fuel.Refuel(1f);
            s.On = true;
        }

        private static void Empty(Slot s)
        {
            s.On = false;
            if (s.Fuel == null) return;
            if (s.Place.part != null && s.Place.part.rb != null) s.Place.part.ModifyMass(-s.Fuel.fuelMass);
            s.Fuel.fuelMass = 0f;
            Priv.Set(s.Fuel, "fuelCapacity", 0f);
        }

        /// <summary>Takes as much as it can from the drop tanks and returns what the jet's own tanks still have to give.</summary>
        public float DrawFromTanks(float amount)
        {
            if (amount <= 0f || slots.Count == 0) return amount;
            float have = TankFuel;
            if (have <= 0f) return amount;
            float take = Mathf.Min(have, amount);
            foreach (var s in slots) if (s.On && s.Fuel != null && s.Fuel.fuelMass > 0f) s.Fuel.UseFuel(take * (s.Fuel.fuelMass / have));
            return amount - take;
        }

        private void LetTanksGo()
        {
            foreach (var s in slots)
            {
                if (!s.On) continue;
                var hung = s.Place.GetSpawnedPrefab();
                if (hung != null && s.Place.part != null) Falling(hung, s.Place.part.rb);
                Empty(s);
                s.Place.RemoveMount();
            }
            aircraft.RecalcFuelCapacity();
        }

        private static void Falling(GameObject hung, Rigidbody? from)
        {
            var go = new GameObject("lion_dropped_tank") { layer = hung.layer };
            go.transform.SetPositionAndRotation(hung.transform.position, hung.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = hung.GetComponent<MeshFilter>().sharedMesh;
            // the jet cleans up its painted materials when it goes, so the falling tank gets its own
            var paint = new Material(hung.GetComponent<MeshRenderer>().sharedMaterial);
            go.AddComponent<MeshRenderer>().sharedMaterial = paint;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 110f; body.linearDamping = .06f; body.angularDamping = .4f; body.interpolation = RigidbodyInterpolation.Interpolate;
            if (from != null) body.linearVelocity = from.GetPointVelocity(hung.transform.position) - hung.transform.up * 3f;
            body.angularVelocity = hung.transform.right * .35f;
            Destroy(go, 20f); Destroy(paint, 20.5f);
        }

        // ---------------------------------------------------------------- keys, rules, network
        private void Update()
        {
            if (aircraft.disabled) { if (chute != null) CutChute(); return; }
            float speed = aircraft.speed, height = aircraft.radarAlt;
            if (height > 15f && speed > 60f) flown = true;
            bool ground = height < 2.9f;
            landedFor = ground && speed < 1.5f ? landedFor + Time.deltaTime : 0f;
            if (landedFor > 8f) { state &= ~(ChuteOpen | ChuteUsed); flown = false; } // the ground crew packs a new one

            bool mine = Mine;
            if (mine)
            {
                if (Input.GetKeyDown(Plugin.DropTanks.Value) && TanksOn > 0 && height > 5f) state |= TanksGone;
                if (Input.GetKeyDown(Plugin.Chute.Value))
                {
                    if ((state & ChuteOpen) != 0) state = (state & ~ChuteOpen) | ChuteUsed;
                    else if ((state & ChuteUsed) == 0 && height < 4f && speed > 15f) state |= ChuteOpen;
                }
                if (Plugin.AutoChute.Value && Touchdown(ground, speed)) state |= ChuteOpen;
            }
            else if (aircraft.Player == null)
            {
                // a computer pilot: every machine follows the same rules by itself, and the tanks stay on
                if (Touchdown(ground, speed)) state |= ChuteOpen;
            }
            else
            {
                int bits = Mathf.RoundToInt(inputs.customAxis1 * 8f);
                state = bits >= 1 && bits <= 7 ? bits : 0;
            }
            if ((mine || aircraft.Player == null) && (state & ChuteOpen) != 0 && (speed < 8f || inputs.throttle > .5f || speed > 115f)) state = (state & ~ChuteOpen) | ChuteUsed;

            if ((state & TanksGone) != 0 && (seen & TanksGone) == 0) LetTanksGo();
            if ((state & ChuteOpen) != 0 && chute == null) OpenChute();
            if ((state & ChuteOpen) == 0 && chute != null) CutChute();
            seen = state;
            if (mine) inputs.customAxis1 = state / 8f;
            if (chute != null) FlyChute();
        }

        private bool Touchdown(bool ground, float speed) =>
            flown && ground && aircraft.gearDeployed && (state & (ChuteOpen | ChuteUsed)) == 0 && speed > 25f && speed < 95f && inputs.throttle < .15f && inputs.brake > .1f;

        // ---------------------------------------------------------------- brake parachute
        private void OpenChute()
        {
            if (tailPart == null || tailPart.IsDetached()) { state = (state & ~ChuteOpen) | ChuteUsed; return; }
            chuteMaterial ??= Builder.Plain("chute", .1f, new Color32(235, 232, 222, 255), new Color32(222, 110, 40, 255));
            tail = tailPart.rb;
            chute = new GameObject("lion_chute") { layer = 14 }.transform;
            chute.SetParent(tailPart.transform, false);
            chute.localPosition = new Vector3(0f, .99f, -6.17f) - Pivots.At["tail"];
            chute.gameObject.AddComponent<MeshFilter>().sharedMesh = Assets.Mesh("chutecanopy");
            chute.gameObject.AddComponent<MeshRenderer>().sharedMaterial = chuteMaterial;
            chuteOpen = 0f; chute.localScale = new Vector3(.08f, .08f, .3f);
        }

        private void FlyChute()
        {
            chuteOpen = Mathf.Min(1f, chuteOpen + Time.deltaTime / .9f);
            float wide = Mathf.SmoothStep(.08f, 1f, chuteOpen) * (1f + .025f * Mathf.Sin(Time.time * 17f));
            chute!.localScale = new Vector3(wide, wide, Mathf.Lerp(.3f, 1f, Mathf.Min(1f, chuteOpen * 2f)));
            var v = tail != null ? tail.linearVelocity : Vector3.zero;
            var sway = new Vector3(Mathf.Sin(Time.time * 2.3f) * 2f, Mathf.Sin(Time.time * 1.7f) * 2f - Mathf.Lerp(14f, 0f, aircraft.speed / 25f), 0f);
            if (v.sqrMagnitude > 9f) chute.rotation = Quaternion.LookRotation(v, transform.up) * Quaternion.Euler(sway.y, sway.x, 0f);
        }

        private void FixedUpdate()
        {
            if (chute == null || tail == null || !aircraft.LocalSim) return;
            var v = tail.linearVelocity;
            tail.AddForceAtPosition(-v.normalized * (ChuteForce * chuteOpen * aircraft.airDensity * v.sqrMagnitude), chute.position);
        }

        private void CutChute()
        {
            if (chute == null) return;
            var t = chute; chute = null;
            t.SetParent(null, true);
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.mass = 20f; body.linearDamping = 2.5f; body.angularDamping = 2f;
            if (tail != null) body.linearVelocity = tail.linearVelocity * .5f;
            Destroy(t.gameObject, 6f);
        }
    }
}
