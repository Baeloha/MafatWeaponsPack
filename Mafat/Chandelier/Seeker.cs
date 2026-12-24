using System;
using Mafat.Core;
using NuclearOption.Networking;
using UnityEngine;

namespace Mafat
{
    /// <summary>The bomb in the air, on the host only: a second of falling, then three Fireflies. Other machines see "open" from seekerMode.</summary>
    internal sealed class ChandelierSeeker : MissileSeeker
    {
        private Aircraft? carrier;
        private Player? player;
        private float height;
        private bool open;

        public override string GetSeekerType() => "Flare";
        public override float GetMinSpeed() => 0f;

        private void Awake() => missile = GetComponent<Missile>();

        public override void Initialize(Unit target, GlobalPosition aimpoint)
        {
            carrier = missile.owner as Aircraft;
            player = carrier != null ? carrier.Player : null;
            height = missile.GlobalPosition().y;
            missile.rb.useGravity = true;
        }

        public override void Seek()
        {
            if (missile.disabled) return;
            var v = missile.rb.linearVelocity;
            missile.rb.angularVelocity = Vector3.zero;
            if (v.sqrMagnitude > 400f) missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(v), 30f * Time.fixedDeltaTime));
            if (!open && missile.timeSinceSpawn >= Chandelier.OpenAfter)
            {
                open = true;
                missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                Release(v);
            }
            else if (open && missile.timeSinceSpawn >= Chandelier.OpenAfter + 1f) // long enough for the others to see it open
            {
                missile.Networkdisabled = true;
                Destroy(missile.gameObject, 2f);
            }
        }

        private void Release(Vector3 v)
        {
            var prefab = FireflyLoadout.Prefab;
            if (prefab == null) { Plugin.Log.LogError("[Chandelier] no Firefly to drop"); return; }
            var level = new Vector3(v.x, 0, v.z);
            float speed = level.magnitude;
            var ahead = speed > 5f ? level / speed : Vector3.ProjectOnPlane(missile.transform.forward, Vector3.up).normalized;
            if (ahead.sqrMagnitude < 0.5f) ahead = Vector3.forward;
            var here = missile.GlobalPosition();
            for (int i = 0; i < Chandelier.Flares; i++)
            {
                FireflyLaunches.Strip = new FireflyLaunches.StripOrder
                {
                    Carrier = carrier, Player = player, Height = height,
                    Place = here + ahead * ChandelierRules.Place(i, speed),
                    Cruise = ChandelierRules.FlightSpeed(i, speed),
                };
                try
                {
                    // Owner = the bomb: it is still there when the aircraft was shot down in this second. The game passes the flare on to the aircraft.
                    NetworkSceneSingleton<Spawner>.i.SpawnMissile(prefab, missile.transform.position + missile.transform.forward * (0.55f * (i - 1)),
                        Quaternion.LookRotation(ahead), v, null, missile);
                }
                catch (Exception e) { Plugin.Log.LogError($"[Chandelier] flare {i + 1}: {e}"); }
                finally { FireflyLaunches.Strip = null; }
            }
            Plugin.Log.LogInfo($"[Chandelier {missile.persistentID.Id}] opened at {here.x:0},{here.z:0}, {here.y - HornetSeeker.Ground(here.x, here.z):0} m above the ground, {speed:0} m/s");
        }
    }
}
