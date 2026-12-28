using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Mafat
{
    [BepInDependency(OldDrone, BepInDependency.DependencyFlags.SoftDependency)] // so that it loads first and can be seen
    [BepInPlugin(Guid, "Mafat Planes & Weapons Pack", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.baeloha.mafatweaponspack";
        public const string Version = "0.16.3";
        private const string OldDrone = "com.baeloha.rq4dhammerhead";
        internal static bool OldDroneFound;

        internal static ManualLogSource Log = null!;

        // RQ-4D: fixed values, the same for everyone.
        internal const float Radius = 500f, Height = 1500f, Speed = 110f, Footprint = 1250f, RadarRange = 15000f, NextTargetRange = 10000f;
        internal static ConfigEntry<KeyCode> MapKey = null!, PodKey = null!;
        internal static ConfigEntry<float> FlareBrightness = null!;

        private void Awake()
        {
            Log = Logger;
            MapKey = Config.Bind("Controls", "MapPointKey", KeyCode.J, "With the full map open: sets the target point for the RQ-4D, the Q-4D, the LM-50 and the Firefly under the mouse. Press it on the point again to clear it.");
            PodKey = Config.Bind("Controls", "PodTargetKey", KeyCode.J, "In flight with the map closed and a Caracal targeting pod on board: selects the closest known target for the selected weapon. Press it again for the next one.");
            FlareBrightness = Config.Bind("Test", "FireflyBrightness", 1f, new ConfigDescription("How strongly a Firefly lights the ground. Changes only your own picture. Works while the game runs: save this file and wait a second.", new AcceptableValueRange<float>(0.1f, 10f)));

            if (Chainloader.PluginInfos.ContainsKey(OldDrone))
            {
                Airframe.Disabled = true; // never add the same drone twice
                OldDroneFound = true;
                Log.LogWarning("[Plugin] the separate RQ-4D mod is installed: the pack leaves its own RQ-4D out. Delete RQ4DHammerhead.dll.");
            }

            var harmony = new Harmony(Guid);
            int failed = 0;
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failed++;
                    if (type.DeclaringType == typeof(HornetLoadout) || type.DeclaringType == typeof(HornetLaunches) ||
                        type.DeclaringType == typeof(HornetSeeker)) HornetLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(FireflyLoadout) || type.DeclaringType == typeof(FireflyLaunches) ||
                        type.DeclaringType == typeof(FireflySeeker)) FireflyLoadout.Disabled = ChandelierLoadout.Disabled = true; // the bomb drops Fireflies
                    else if (type.DeclaringType == typeof(ChandelierLaunches)) ChandelierLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(CaracalLoadout) || type.DeclaringType == typeof(CaracalCarrier)) CaracalLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(PopeyeLoadout) || type.DeclaringType == typeof(PopeyeLaunches) ||
                        type.DeclaringType == typeof(PopeyeSeeker)) PopeyeLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(DerbyLoadout) || type.DeclaringType == typeof(DerbyLastPlace)) DerbyLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(DragonLoadout) || type.DeclaringType == typeof(DragonLaunches) ||
                        type.DeclaringType == typeof(DragonPalletSeeker) || type.DeclaringType == typeof(DragonSeeker)) DragonLoadout.Disabled = true;
                    else if (type.DeclaringType == typeof(MpbLoadout) || type.DeclaringType == typeof(MpbLastPlace)) MpbLoadout.Disabled = true;
                    else if (type == typeof(StrikePick) || type.DeclaringType == typeof(StrikeBrain)) StrikeWeapon.Disabled = true;
                    else Airframe.Disabled = StrikeWeapon.Disabled = true; // shared launch code
                    Log.LogError($"[Plugin] patch {type.FullName} failed (game update?): {e}");
                }
            }
            Log.LogInfo($"Mafat Planes & Weapons Pack {Version} loaded; patch failures: {failed}, RQ-4D disabled: {Airframe.Disabled}, LM-50 disabled: {HornetLoadout.Disabled}, Firefly disabled: {FireflyLoadout.Disabled}, Chandelier disabled: {ChandelierLoadout.Disabled}, Caracal disabled: {CaracalLoadout.Disabled}, Popeye disabled: {PopeyeLoadout.Disabled}, Derby-LR disabled: {DerbyLoadout.Disabled}, Dragon disabled: {DragonLoadout.Disabled}, MPB-1000 disabled: {MpbLoadout.Disabled}, Q-4D targets disabled: {StrikeWeapon.Disabled}");
        }

        private void Update()
        {
            if (OldDroneFound && GameManager.GetLocalAircraft(out _))
            {
                OldDroneFound = false; // say it once
                Say("Delete the separate RQ-4D mod: it is part of the Mafat Planes & Weapons Pack now", 10);
            }
            if (Airframe.Disabled && HornetLoadout.Disabled && FireflyLoadout.Disabled && StrikeWeapon.Disabled && CaracalLoadout.Disabled && PopeyeLoadout.Disabled && DerbyLoadout.Disabled && DragonLoadout.Disabled && MpbLoadout.Disabled) return;
            Carriers.Tick();
            if (!HornetLoadout.Disabled) Run(HornetLoadout.CheckCarriers, "LM-50");
            if (!FireflyLoadout.Disabled) Run(FireflyLoadout.CheckCarriers, "Firefly");
            if (!ChandelierLoadout.Disabled) Run(ChandelierLoadout.CheckCarriers, "Chandelier");
            if (!PopeyeLoadout.Disabled) Run(PopeyeLoadout.CheckCarriers, "Popeye");
            if (!DerbyLoadout.Disabled) Run(DerbyLoadout.CheckCarriers, "Derby-LR");
            if (!DragonLoadout.Disabled) Run(DragonLoadout.CheckCarriers, "Dragon");
            if (!MpbLoadout.Disabled) Run(MpbLoadout.CheckCarriers, "MPB-1000");
            if (!CaracalLoadout.Disabled)
            {
                Run(CaracalLoadout.CheckCarriers, "Caracal");
                Run(CaracalPick.Tick, "Caracal");
            }
            Run(Net.Tick, "Net");
            Run(TeamMap.Tick, "Map");
            Run(PointHud.Tick, "HUD");
            if (!FireflyLoadout.Disabled) Run(WatchConfig, "Config");
        }

        // For the brightness test: a saved config file counts at once, without a restart.
        private float nextConfig;
        private DateTime configTime;
        private void WatchConfig()
        {
            if (Time.unscaledTime < nextConfig) return;
            nextConfig = Time.unscaledTime + 1;
            var saved = System.IO.File.GetLastWriteTimeUtc(Config.ConfigFilePath);
            if (configTime == saved) return;
            bool first = configTime == default;
            configTime = saved;
            if (first) return;
            float before = FlareBrightness.Value;
            Config.Reload();
            configTime = System.IO.File.GetLastWriteTimeUtc(Config.ConfigFilePath);
            if (before != FlareBrightness.Value) Say($"Firefly brightness: {FlareBrightness.Value:0.##}");
        }

        private static float nextError;
        private static void Run(Action a, string what)
        {
            try { a(); }
            catch (Exception e)
            {
                if (Time.unscaledTime < nextError) return;
                nextError = Time.unscaledTime + 5;
                Log.LogError($"[{what}] {e}");
            }
        }

        /// <summary>Short message in the game's own action report.</summary>
        internal static void Say(string text, float seconds = 4)
        {
            var r = SceneSingleton<AircraftActionsReport>.i;
            if (r != null) r.ReportText(text, seconds);
        }
    }
}
