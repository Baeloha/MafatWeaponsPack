using System.Collections.Generic;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// The LM-50 in flight. Runs on the host only (the game calls Seek there); other players get position and velocity from the
    /// game's own missile sync. It sets the velocity directly, so the game's missile steering and lift are switched off for it.
    /// </summary>
    internal sealed class HornetSeeker : MissileSeeker
    {
        private const float CameraRange = 4000f; // across the ring to the far edge of the 3 km search area

        /// <summary>Host only: every LM-50 in the air.</summary>
        public static readonly HashSet<HornetSeeker> All = new HashSet<HornetSeeker>();

        private static readonly List<Contact> contacts = new List<Contact>();
        private static readonly List<Unit> units = new List<Unit>();

        private readonly HornetTask task = new HornetTask();
        private readonly FlareRule flares = new FlareRule();
        private HornetPath path = null!;
        private bool assigned, flying, lost, sees, arrived;
        private int unseen;
        private float nextLook, cruiseHeight;
        private GlobalPosition point, spot;
        private Unit? prey;

        public Missile Missile => missile;
        public GlobalPosition Point => point;
        public HornetTask Task => task;

        public override string GetSeekerType() => "IR"; // the game's pilots then answer its warning with flares
        public override float GetMinSpeed() => 50f;

        private void Awake() => missile = GetComponent<Missile>();

        public void Assign(GlobalPosition at)
        {
            point = at;
            assigned = true;
        }

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            if (!assigned) return;
            path = new HornetPath(missile.persistentID.Id);
            missile.rb.useGravity = false;
            point.y = Ground(point.x, point.z);
            cruiseHeight = missile.GlobalPosition().y;
            flying = true;
            All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Forget();
        }

        private void Forget()
        {
            if (!ReferenceEquals(targetUnit, null)) targetUnit.onAddIRSource -= OnFlare;
            targetUnit = null;
        }

        public static bool Enemy(Unit me, Unit other) =>
            me.NetworkHQ != null && other.NetworkHQ != null && me.NetworkHQ != other.NetworkHQ;

        private static bool IsHelicopter(Unit u) =>
            u is Aircraft a && a.pilots != null && a.pilots.Length > 0 && a.pilots[0] != null &&
            (a.pilots[0].pilotType == Pilot.PilotType.Helo || a.pilots[0].pilotType == Pilot.PilotType.Tiltwing || a.definition.jsonKey == "QuadVTOL1");

        internal static float Ground(float x, float z)
        {
            var from = new GlobalPosition(x, 12000f, z).ToLocalPosition();
            return Physics.Raycast(from, Vector3.down, out var hit, 13000f, PhysicsLayers.StaticsMask) ? Mathf.Max(hit.point.GlobalY(), 0f) : 0f;
        }

        private bool Sees(Unit u) =>
            FastMath.InRange(u.transform.position, missile.transform.position, CameraRange) && u.LineOfSight(missile.transform.position, 1000f);

        public override void Seek()
        {
            if (missile.disabled) return;
            if (!flying) { missile.Detonate(Vector3.up, false, false); return; }
            float dt = Time.fixedDeltaTime;
            if (!missile.IsTangible() && missile.timeSinceSpawn > 0.5f) missile.SetTangible(true);

            var here = missile.GlobalPosition();
            if (Time.timeSinceLevelLoad >= nextLook)
            {
                nextLook = Time.timeSinceLevelLoad + 0.25f;
                if (task.Diving) Track();
                else { Look(here); Terrain(here); }
            }
            flares.Recover(dt);

            if (!arrived)
            {
                var e = path.Entry;
                arrived = Rules.InFootprint(here.x - point.x, here.z - point.z, e.x, e.z, Hornet.ArrivalRadius);
            }
            bool wasDiving = task.Diving;
            task.Step(dt, arrived, prey != null, sees);
            if (task.Diving && !wasDiving) StartDive();

            (float x, float y, float z) want;
            float change;
            if (task.Diving)
            {
                var aim = Aim(here);
                if (missile.disabled) return;
                want = HornetPath.Move(aim.x - here.x, aim.y - here.y, aim.z - here.z, Hornet.DiveSpeed, dt);
                change = Hornet.DiveAcceleration * dt;
            }
            else
            {
                want = task.Phase == HornetPhase.Approach && prey != null
                    ? HornetPath.Cruise(prey.GlobalPosition().x - here.x, cruiseHeight - here.y, prey.GlobalPosition().z - here.z, Hornet.TransitSpeed)
                    : path.Patrol(here.x - point.x, here.y, here.z - point.z, cruiseHeight, task.Phase == HornetPhase.Loiter);
                change = Hornet.CruiseAcceleration * dt;
            }
            var v = missile.rb.linearVelocity;
            var next = HornetPath.Turn((v.x, v.y, v.z), want, change);
            var velocity = new Vector3(next.x, next.y, next.z);
            missile.rb.linearVelocity = velocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (missile.timeSinceSpawn > 0.4f && velocity.sqrMagnitude > 400f)
                missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(velocity), 120f * dt));
            missile.SetAimpoint(here + velocity * 10f, Vector3.zero);
        }

        /// <summary>Steepest ground on the next stretch of the way, plus the flying height.</summary>
        private void Terrain(GlobalPosition here)
        {
            var v = missile.rb.linearVelocity;
            v.y = 0;
            var ahead = v.sqrMagnitude > 1f ? v.normalized : missile.transform.forward;
            float ground = 0;
            for (int i = 0; i < 5; i++) ground = Mathf.Max(ground, Ground(here.x + ahead.x * i * 400f, here.z + ahead.z * i * 400f));
            cruiseHeight = ground + Hornet.Height;
        }

        private void Look(GlobalPosition here)
        {
            prey = null;
            sees = false;
            if (!arrived) return;
            contacts.Clear();
            units.Clear();
            foreach (var u in UnitRegistry.allUnits)
            {
                if (u == null || u.disabled || !Enemy(missile, u)) continue;
                bool vehicle = u is GroundVehicle, helicopter = IsHelicopter(u);
                if (!vehicle && !helicopter) continue;
                var p = u.GlobalPosition();
                if (!Rules.InFootprint(point.x, point.z, p.x, p.z, Hornet.RadarSearchRadius)) continue;
                var track = missile.NetworkHQ.GetTrackingData(u.persistentID);
                units.Add(u);
                contacts.Add(new Contact
                {
                    X = p.x, Z = p.z, Enemy = true, Alive = true, Vehicle = vehicle, Helicopter = helicopter,
                    TeamKnows = track != null && track.Observed(), Visible = Sees(u), Emitting = u.HasRadarEmission()
                });
            }
            int best = HornetRules.Choose(contacts, here.x, here.z, point.x, point.z);
            if (best >= 0) { prey = units[best]; sees = contacts[best].Visible; }
            units.Clear();
        }

        private void StartDive()
        {
            missile.NetworkseekerMode = Missile.SeekerMode.activeSearch; // the dive sound on every machine
            missile.Arm();
            if (task.TargetIsSet && prey != null)
            {
                targetUnit = prey;
                spot = prey.GlobalPosition();
                if (prey is Aircraft) prey.onAddIRSource += OnFlare;
                missile.SetTarget(prey); // from here the game warns the pilot
            }
            else { lost = true; spot = point; }
        }

        private void Track()
        {
            if (lost) return;
            unseen = targetUnit != null && !targetUnit.disabled && Sees(targetUnit) ? 0 : unseen + 1;
            if (targetUnit == null || targetUnit.disabled || unseen > 1) Lose();
        }

        /// <summary>Finishes the dive on the last known spot.</summary>
        private void Lose()
        {
            lost = true;
            Forget();
            missile.SetTarget(null);
            if (spot.y - Ground(spot.x, spot.z) > 5f) spot.y = Ground(spot.x, spot.z);
        }

        private GlobalPosition Aim(GlobalPosition here)
        {
            if (lost || targetUnit == null) return spot;
            var at = targetUnit.GlobalPosition();
            if (unseen > 0) return spot;
            var speed = targetUnit.rb != null ? targetUnit.rb.linearVelocity : Vector3.zero;
            float distance = FastMath.Distance(at, here);
            // The game ignores contact between two bodies moving at nearly the same speed, such as a fleeing helicopter.
            if (targetUnit is Aircraft && distance < targetUnit.maxRadius * 0.6f) missile.Detonate(-missile.transform.forward, true, false);
            spot = at;
            return at + speed * Mathf.Min(distance / Hornet.DiveSpeed, 8f);
        }

        private void OnFlare(IRSource source)
        {
            if (lost || targetUnit == null || source == null || !source.flare || source.transform == null) return;
            var line = (targetUnit.transform.position - missile.transform.position).normalized;
            var side = (targetUnit.transform.position - source.transform.position).normalized;
            if (!flares.Flare(1f - Mathf.Abs(Vector3.Dot(line, side)), 1.5f, 3f)) return;
            spot = source.transform.GlobalPosition();
            Lose();
        }

        // Seek moves it; the game's rocket steering and lift would fight that.
        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class NoSteering { private static bool Prefix(Missile __instance) => !HornetLoadout.Is(__instance); }

        [HarmonyPatch(typeof(Missile), "ApplyAero")]
        private static class NoAero { private static bool Prefix(Missile __instance) => !HornetLoadout.Is(__instance); }
    }
}
