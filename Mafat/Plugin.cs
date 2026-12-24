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
    [BepInPlugin(Guid, "Mafat Weapons Pack", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.baeloha.mafatweaponspack";
        public const string Version = "0.4.0";
        private const string OldDrone = "com.baeloha.rq4dhammerhead";
        internal static bool OldDroneFound;

        internal static ManualLogSource Log = null!;

        // RQ-4D: fixed values, the same for everyone.
        internal const float Radius = 500f, Height = 1500f, Speed = 110f, Footprint = 1250f, RadarRange = 15000f, NextTargetRange = 10000f;
        internal static ConfigEntry<KeyCode> MapKey = null!;

        private void Awake()
        {
            Log = Logger;
            MapKey = Config.Bind("Controls", "MapPointKey", KeyCode.J, "With the full map open: sets the target point for the RQ-4D, the Q-4D and the LM-50 under the mouse. Press it on the point again to clear it.");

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
                    else if (type == typeof(StrikePick) || type.DeclaringType == typeof(StrikeBrain)) StrikeWeapon.Disabled = true;
                    else Airframe.Disabled = StrikeWeapon.Disabled = true; // shared launch code
                    Log.LogError($"[Plugin] patch {type.FullName} failed (game update?): {e}");
                }
            }
            Log.LogInfo($"Mafat Weapons Pack {Version} loaded; patch failures: {failed}, RQ-4D disabled: {Airframe.Disabled}, LM-50 disabled: {HornetLoadout.Disabled}, Q-4D targets disabled: {StrikeWeapon.Disabled}");
        }

        private void Update()
        {
            if (OldDroneFound && GameManager.GetLocalAircraft(out _))
            {
                OldDroneFound = false; // say it once
                Say("Delete the separate RQ-4D mod: it is part of the Mafat Weapons Pack now", 10);
            }
            if (Airframe.Disabled && HornetLoadout.Disabled && StrikeWeapon.Disabled) return;
            if (!HornetLoadout.Disabled) Run(HornetLoadout.CheckCarriers, "LM-50");
            Run(Net.Tick, "Net");
            Run(TeamMap.Tick, "Map");
            Run(PointHud.Tick, "HUD");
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
