namespace Mafat.Core
{
    public enum DerbySlot { None, Pylon, FrontBay, RearBay }

    /// <summary>Derby-LR, the long-range air-to-air missile: fixed values, the same for everyone.</summary>
    public static class Derby
    {
        public const float Price = 2.5f, MassKg = 350f, Reach = 120000f, LengthM = 5.04f;

        // Flight, tuned in a copy of the game's missile physics next to the AAM-36: about 1.2x its reach at every height,
        // 3 % more top speed and 10 % more turning rate and g.
        public const float FinArea = 0.96f, GLimit = 33f, TurnRate = 22f;
        public const float ZeroLiftDrag = 0.011f;            // the AAM-36 has 0.015
        public const float TopSpeed = 1550f;
        public const float FirstThrust = 21000f, FirstBurn = 30f, FirstFuelKg = 60f;
        public const float SecondThrust = 20000f, SecondBurn = 22f, SecondFuelKg = 45f;
        public const float SecondBoostRange = 30000f, SecondBoostSpeed = 1000f;
        public const float Hold = 1e6f;                      // seconds: the second boost waits for DerbyRules, not for a clock

        public const float Hang = 0.30f;                     // missile middle below the pylon point
        public const float BayHang = 0.20f, BaySide = 0.35f; // two next to each other
        public const float FrontBayZ = -0.25f, RearBayZ = 0.40f; // the bays end in walls on opposite sides
        public const float Nozzle = -2.535f;
        public const float AiShare = 0.25f;

        /// <summary>User decision: one under each wing of the Revoker, Vortex and Ifrit, two in each bay of the Alkyon.</summary>
        public static DerbySlot Slot(string aircraft, string set) => aircraft switch
        {
            "Fighter1" when set == "Wing Pylons" => DerbySlot.Pylon,
            "SmallFighter1" when set == "Inner wing pylons" => DerbySlot.Pylon,
            "Multirole1" when set == "Inner Wing Pylons" => DerbySlot.Pylon,
            "FastBomber1" when set == "Forward Weapon Bay" => DerbySlot.FrontBay,
            "FastBomber1" when set == "Rear Weapon Bay" => DerbySlot.RearBay,
            _ => DerbySlot.None
        };
    }

    public static class DerbyRules
    {
        /// <summary>The second boost waits until the missile gets slow, or until it is close and needs the energy to turn.</summary>
        /// <param name="stage">0 = first boost burning, 1 = first boost used up</param>
        public static bool SecondBoost(int stage, bool target, float distance, float speed) =>
            stage == 1 && (speed < Derby.SecondBoostSpeed || (target && distance < Derby.SecondBoostRange));
    }
}
