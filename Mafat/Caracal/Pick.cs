using System.Collections.Generic;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>J in flight: selects the closest known target that the selected weapon can hurt.</summary>
    internal static class CaracalPick
    {
        private static readonly PodCycle cycle = new PodCycle();
        private static readonly List<(uint id, float distance)> targets = new List<(uint, float)>(256);

        public static bool Surface(Unit u) => u is GroundVehicle || u is Ship || u is Building;

        public static void Tick()
        {
            if (!Input.GetKeyDown(Plugin.PodKey.Value) || DynamicMap.mapMaximized || TeamMap.Typing()) return;
            if (!GameManager.GetLocalAircraft(out var a) || a == null || a.disabled || !CaracalCarrier.Has(a)) return;
            var hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft != a || a.NetworkHQ == null || BootHandler.IsBooting) return;
            if (a.radarAlt < 1f) { Plugin.Say("Caracal: works only in flight"); return; }
            var station = a.weaponManager.currentWeaponStation;
            var weapon = station?.WeaponInfo;
            if (station == null || weapon == null) { Plugin.Say("Caracal: select a weapon first"); return; }

            string name = string.IsNullOrEmpty(weapon.shortName) ? weapon.weaponName : weapon.shortName;
            bool drone = StrikeWeapon.Is(weapon), flare = FireflyLoadout.Is(weapon) || ChandelierLoadout.Is(weapon), recon = weapon == Airframe.Info;
            var e = weapon.effectiveness;
            var seeks = drone ? PodSeeks.AirOrSurface : recon ? PodSeeks.Surface : Pod.Seeks(weapon.gun, weapon.jammer, e.antiAir, e.antiSurface, e.antiRadar);
            if (seeks == PodSeeks.Nothing) { Plugin.Say($"Caracal: {name} has no targets"); return; }

            targets.Clear();
            var here = a.GlobalPosition();
            foreach (var kv in a.NetworkHQ.trackingDatabase)
            {
                var info = kv.Value;
                if (!info.TryGetUnit(out var u) || !StrikeWeapon.Target(u, a.NetworkHQ, false)) continue; // enemies only, no missiles
                if (!Pod.Known(info.Observed(), u is Building)) continue;
                if (!Pod.Matches(seeks, u is Aircraft, Surface(u), u.HasRadarEmission())) continue;
                if (drone ? StrikeWeapon.Check(station, u, a.NetworkHQ) != Refusal.None : !(flare || recon || weapon.jammer) && !Hurts(weapon, u)) continue;
                targets.Add((kv.Key.Id, FastMath.Distance(here, info.GetPosition())));
            }

            var pick = cycle.Next(targets, weapon, Time.unscaledTime);
            if (pick == null || !UnitRegistry.TryGetUnit(new PersistentID { Id = pick.Value }, out Unit target) || target == null)
            {
                Plugin.Say($"Caracal: no known target for {name}");
                return;
            }
            var list = a.weaponManager.GetTargetList();
            if (list.Count != 1 || list[0] != target)
            {
                hud.DeselectAll();
                hud.SelectUnit(target);
            }
            float distance = targets.Find(t => t.id == pick.Value).distance;
            Plugin.Say($"Caracal: {target.unitName}, {UnitConverter.DistanceReading(distance)}");
        }

        private static bool Hurts(WeaponInfo w, Unit u)
        {
            if (HornetLoadout.Is(w) && !HornetSeeker.IsGround(u)) return false; // it hunts vehicles, emplacements and helicopters only
            return StrikeWeapon.FitsType(w, u) && StrikeWeapon.FitsNow(w, u);
        }
    }
}
