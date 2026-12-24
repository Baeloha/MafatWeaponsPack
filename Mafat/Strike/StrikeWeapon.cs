using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mafat.Core;
using NuclearOption.SavedMission;

namespace Mafat
{
    /// <summary>Armed Q-4D loadout items: the game's own and those of Aryx's Weapons Pack (if installed), and which units their weapons can hit.</summary>
    internal static class StrikeWeapon
    {
        public static bool Disabled;
        private const string airOnly = "Aryx_UCAV1_internal_Fighter";
        private static readonly string[] keys = { "UCAV1_internal_A2A", "UCAV1_internal_A2G", "Aryx_UCAV1_internal_Strike", "Aryx_UCAV1_internal_EWAR", airOnly };
        private static readonly FieldInfo? loadout = AccessTools.Field(typeof(MountedUnit), "loadout"); // null, not an exception, after a game update
        private static readonly List<WeaponInfo> missiles = new List<WeaponInfo>();

        public static bool Is(WeaponInfo? info)
        {
            if (Disabled || info == null || !info.mountedUnit) return false;
            foreach (var k in keys)
                if (Has(k, info)) return true;
            return false;
        }

        /// <summary>User decision: the Fighter's guns could hurt trucks, but it is sent to aircraft only.</summary>
        public static bool AirOnly(WeaponInfo? info) => info != null && Has(airOnly, info);

        private static bool Has(string key, WeaponInfo info) =>
            Encyclopedia.WeaponLookup.TryGetValue(key, out var m) && m != null && ReferenceEquals(m.info, info);

        public static bool CanJam(Unit u) => Strike.CanJam(u is Aircraft, u.HasRadarEmission());

        /// <param name="neutral">also units of no side: only for a target the player selected</param>
        public static bool Target(Unit? u, FactionHQ? hq, bool neutral) =>
            u != null && !u.disabled && hq != null && (u.NetworkHQ != null ? u.NetworkHQ != hq : neutral) &&
            !(u is Missile) && !(u is PilotDismounted) && !(u is Scenery);

        public static bool FitsType(WeaponInfo w, Unit u) =>
            Strike.FitsType(u.definition.GetOpportunity(w.effectiveness), w.armorTierEffectiveness, u.definition.armorTier);

        public static bool FitsNow(WeaponInfo w, Unit u)
        {
            var r = w.targetRequirements;
            return Strike.FitsNow(u.speed, r.maxSpeed, u.radarAlt, r.minAltitude, r.maxAltitude);
        }

        /// <summary>Why the drone in this station can't be sent to the unit, or None. The closest miss of its weapons counts.</summary>
        public static Refusal Check(WeaponStation station, Unit u, FactionHQ? hq)
        {
            missiles.Clear();
            if (u.NetworkHQ != null && u.NetworkHQ == hq) return Refusal.Friendly;
            if (!Target(u, hq, true)) return Refusal.NotATarget;
            if (AirOnly(station.WeaponInfo) && !(u is Aircraft)) return Refusal.AircraftOnly;
            foreach (var w in station.Weapons)
            {
                if (!(w is MountedUnit drone)) continue;
                if (!(loadout?.GetValue(drone) is Loadout load)) break;
                foreach (var m in load.mounts)
                    if (m.WeaponMount != null && m.WeaponMount.info != null) missiles.Add(m.WeaponMount.info);
                break; // the same loadout in every bay of a station
            }
            var why = Refusal.WrongWeapon;
            foreach (var w in missiles)
            {
                if (w.jammer)
                {
                    if (CanJam(u)) return Refusal.None;
                    continue; // never the reason for a refusal: the drone's bombs decide
                }
                if (!FitsType(w, u))
                {
                    // It works on this kind of unit, so only the armour is in the way.
                    if (why == Refusal.WrongWeapon && u.definition.GetOpportunity(w.effectiveness) > 0) why = Refusal.Armour;
                    continue;
                }
                if (FitsNow(w, u)) return Refusal.None;
                why = u.speed > w.targetRequirements.maxSpeed ? Refusal.TooFast : Refusal.Altitude;
            }
            return why;
        }

        public static string Say(Refusal why) => why switch
        {
            Refusal.Friendly => "it is friendly",
            Refusal.WrongWeapon => "wrong weapons for it",
            Refusal.AircraftOnly => "this drone only attacks aircraft",
            Refusal.Armour => "its armour is too thick",
            Refusal.TooFast => "it is too fast",
            Refusal.Altitude => "wrong altitude",
            _ => "not a valid target"
        };

        public static string Describe(Unit u)
        {
            var log = $"{u.unitName} ({u.definition.jsonKey}, {u.GetType().Name}), side {(u.NetworkHQ == null ? "none" : u.NetworkHQ.name)}, armour {u.definition.armorTier}, speed {u.speed:0}, altitude {u.radarAlt:0.0}; weapons:";
            foreach (var w in missiles)
                log += $" {w.name} (use {u.definition.GetOpportunity(w.effectiveness):0.00}, armour {w.armorTierEffectiveness}, max speed {w.targetRequirements.maxSpeed:0}, altitude {w.targetRequirements.minAltitude:0}-{w.targetRequirements.maxAltitude:0})";
            return missiles.Count == 0 ? log + " none checked" : log;
        }
    }

    /// <summary>On the launching player's game: the selected unit, else the map point, else a free drone. The game sends it to the host.</summary>
    [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.LaunchMount))]
    internal static class StrikePick
    {
        private static float nextMessage;

        private static bool Prefix(WeaponStation __instance, Unit owner, ref Unit? target, ref GlobalPosition aimpoint)
        {
            if (!StrikeWeapon.Is(__instance.WeaponInfo) || !(owner is Aircraft carrier)) return true;
            if (carrier.Player == null || !GameManager.IsLocalAircraft(carrier)) return true; // computer pilot, or already picked
            if (__instance.Ammo <= 0) return true;
            string name = __instance.WeaponInfo.shortName;
            bool selected = target != null && !target.disabled;
            var why = selected ? StrikeWeapon.Check(__instance, target!, carrier.NetworkHQ) : Refusal.None;
            switch (Strike.ChooseLaunch(selected, why == Refusal.None, TeamMap.Point != null))
            {
                case StrikeChoice.Unit:
                    aimpoint = carrier.NetworkHQ.TryGetKnownPosition(target!, out var known) ? known : target!.GlobalPosition();
                    Plugin.Say($"{name}: target {target!.unitName}");
                    return true;
                case StrikeChoice.MapPoint:
                    target = null;
                    aimpoint = TeamMap.Point!.Value;
                    aimpoint.y = 0;
                    Plugin.Say($"{name}: attacks enemies near the target point");
                    return true;
                case StrikeChoice.Free:
                    target = null;
                    aimpoint = new GlobalPosition(0, Strike.FreeHeight, 0);
                    return true;
                default:
                    if (Time() >= nextMessage)
                    {
                        nextMessage = Time() + 1;
                        Plugin.Say($"{name} can't attack {target!.unitName}: {StrikeWeapon.Say(why)}");
                        Plugin.Log.LogInfo($"[Strike] launch refused, {why}: {StrikeWeapon.Describe(target)}");
                    }
                    return false;
            }
        }

        private static float Time() => UnityEngine.Time.unscaledTime;
    }
}
