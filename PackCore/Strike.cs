namespace Mafat.Core
{
    /// <summary>What releasing an armed Q-4D does.</summary>
    public enum StrikeChoice { Unit, MapPoint, Free, Blocked }

    /// <summary>Why a selected unit can't be the target.</summary>
    public enum Refusal { None, Friendly, NotATarget, WrongWeapon, AircraftOnly, Armour, TooFast, Altitude }

    /// <summary>What a tasked Q-4D does now. Attack: the game's AI flies and shoots. Circle: wait at the place. Free: the task is over.</summary>
    public enum StrikeOrder { Attack, Circle, Free }

    /// <summary>How good a weapon is for the chosen target now, best last.</summary>
    public enum WeaponUse { None, Wait, Jam, Fire }

    /// <summary>Armed Q-4D with a chosen target: fixed values and rules.</summary>
    public static class Strike
    {
        public const float ZoneRadius = 5000f;   // map point: enemies this close to it are targets
        public const float SearchTime = 120f;    // at the last known position, then the drone is free
        public const float NearTarget = 4000f;   // closer than this without contact: search instead of flying on
        public const float CircleRadius = 1000f, CircleHeight = 1500f, CircleSpeed = 150f;
        public const float FreeHeight = -1000f;  // aim point height that tells the host "no task"

        /// <summary>A selected unit is never replaced by the map point: if the weapons don't suit it, the launch is blocked.</summary>
        public static StrikeChoice ChooseLaunch(bool unitSelected, bool suits, bool hasMapPoint) =>
            unitSelected ? suits ? StrikeChoice.Unit : StrikeChoice.Blocked
            : hasMapPoint ? StrikeChoice.MapPoint : StrikeChoice.Free;

        /// <summary>The host's side: map points are sent with height 0, anything else without a unit is a free drone.</summary>
        public static StrikeChoice ReadLaunch(bool unit, float aimHeight) =>
            unit ? StrikeChoice.Unit : aimHeight > -0.5f && aimHeight < 0.5f ? StrikeChoice.MapPoint : StrikeChoice.Free;

        /// <summary>Can this weapon type hurt this unit type at all?</summary>
        public static bool FitsType(float opportunity, float armorTierEffectiveness, float armorTier) =>
            opportunity > 0 && armorTierEffectiveness >= armorTier;

        /// <summary>The jammer of Aryx's Q-4D (EWAR) works on vehicles, ships and buildings with a working radar, never on aircraft.</summary>
        public static bool CanJam(bool aircraft, bool radarOn) => radarOn && !aircraft;

        /// <summary>What destroys the target goes first. The jammer fills the time until fired weapons arrive, or until the end when none are left.</summary>
        /// <param name="value">the game's rating, above 0: use it</param>
        /// <param name="waiting">enough is already on its way to the target</param>
        /// <param name="ignoreValue">a building the weapon fits, which the game may rate 0 for its altitude</param>
        public static WeaponUse Use(bool jammer, bool canJam, float value, bool waiting, bool ignoreValue, bool fitsNow) =>
            jammer ? canJam ? WeaponUse.Jam : WeaponUse.None
            : value > 0 ? WeaponUse.Fire
            : !fitsNow ? WeaponUse.None
            : waiting ? WeaponUse.Wait
            : ignoreValue ? WeaponUse.Fire : WeaponUse.None;

        /// <summary>Is the unit flying in a way the weapon can deal with right now?</summary>
        public static bool FitsNow(float speed, float maxSpeed, float altitude, float minAltitude, float maxAltitude) =>
            speed <= maxSpeed && FitsAltitude(altitude, minAltitude, maxAltitude);

        /// <summary>The game gives buildings that stand partly in the ground a negative altitude: only weapons that need a flying
        /// target have a lower limit.</summary>
        public static bool FitsAltitude(float altitude, float minAltitude, float maxAltitude) =>
            (minAltitude <= 0 || altitude >= minAltitude) && altitude <= maxAltitude;
    }

    /// <summary>A drone sent to one unit.</summary>
    public sealed class StrikeTask
    {
        private float searchSince = -1;

        public bool Searching => searchSince >= 0;

        /// <param name="alive">the target still exists and is still an enemy</param>
        /// <param name="ammo">a weapon that suits the target's type is left</param>
        /// <param name="contact">the team knows where it is</param>
        /// <param name="attackable">a weapon can be used on it as it moves now</param>
        /// <param name="distance">to its last known position</param>
        public StrikeOrder Decide(bool alive, bool ammo, bool contact, bool attackable, float distance, float now)
        {
            if (!alive || !ammo) return StrikeOrder.Free;
            if (contact && attackable) { searchSince = -1; return StrikeOrder.Attack; }
            if (distance > Strike.NearTarget)
            {
                // A search that has begun keeps its clock, or a drone thrown off by evasion would search forever.
                if (Searching && now - searchSince >= Strike.SearchTime) return StrikeOrder.Free;
                return attackable ? StrikeOrder.Attack : StrikeOrder.Circle;
            }
            if (!Searching) searchSince = now;
            return now - searchSince >= Strike.SearchTime ? StrikeOrder.Free : StrikeOrder.Circle;
        }
    }
}
