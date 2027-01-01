using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

namespace LionL1
{
    /// <summary>The Lion L1: a single-seat strike fighter built from our own model on the systems of the game's FS-12 Revoker.</summary>
    [BepInPlugin(Guid, "Lion L1", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.baeloha.lionl1";
        public const string Version = "0.1.4";
        public const string JsonKey = "Lion_L1", BaseKey = "Fighter1";

        internal static ManualLogSource Log = null!;
        internal static ConfigEntry<KeyCode> LeftPage = null!, MiddlePage = null!, RightPage = null!, DropTanks = null!, Chute = null!, VoiceKey = null!;
        internal static ConfigEntry<bool> Voice = null!, AutoChute = null!;
        internal static ConfigEntry<float> VoiceVolume = null!;
        internal static AircraftDefinition? Definition;
        private static bool patchesFailed;

        private void Awake()
        {
            Log = Logger;
            const string joy = " A joystick button also works: for example JoystickButton5.";
            LeftPage = Config.Bind("Keys", "LeftScreenPage", KeyCode.PageUp, "Next page of the left screen: weapons, or systems." + joy);
            RightPage = Config.Bind("Keys", "RightScreenPage", KeyCode.PageDown, "Next page of the right screen: map with threats, or threats only." + joy);
            MiddlePage = Config.Bind("Keys", "MiddleScreenPage", KeyCode.Insert, "The middle screen: the whole target camera with its data below, or a close-up of the camera alone." + joy);
            DropTanks = Config.Bind("Keys", "DropTanks", KeyCode.Delete, "Lets go of all drop tanks." + joy);
            Chute = Config.Bind("Keys", "BrakeParachute", KeyCode.End, "Opens the brake parachute on the runway. Press again to let it go." + joy);
            VoiceKey = Config.Bind("Keys", "VoiceOnOff", KeyCode.Home, "Turns the cockpit voice on or off." + joy);
            Voice = Config.Bind("Cockpit", "Voice", true, "The spoken warnings.");
            VoiceVolume = Config.Bind("Cockpit", "WarningVolume", 0.7f, new ConfigDescription("How loud the voice and the warning tones are.", new AcceptableValueRange<float>(0f, 1f)));
            AutoChute = Config.Bind("Landing", "AutomaticParachute", true, "The parachute opens by itself after touchdown, when you brake with the throttle closed.");

            var harmony = new Harmony(Guid);
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { patchesFailed = true; Log.LogError($"patch {type.Name} failed (game update?): {e}"); }
            }
            Log.LogInfo($"Lion L1 {Version} loaded" + (patchesFailed ? ", but a patch failed: the jet will not be added" : ""));
        }

        private void Update() => Fitting.Tick();

        /// <summary>Right after the game fills its encyclopedia, so that every machine with the same mods gets the same order.</summary>
        [HarmonyPatch]
        private static class EncyclopediaReady
        {
            private static MethodBase TargetMethod() => AccessTools.Method(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes);

            [HarmonyPriority(Priority.First)]
            private static void Postfix(Encyclopedia __instance)
            {
                if (patchesFailed) return;
                try
                {
                    Definition ??= Builder.Build(__instance);
                    Builder.Register(__instance, Definition);
                    Fitting.Start(__instance);
                }
                catch (Exception e) { Definition = null; Log.LogError("The Lion L1 could not be built and was left out: " + e); }
            }
        }

        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> HangarAircraft =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

        /// <summary>The game's small open shelter. The Revoker does not use it, the F-16M mod does, and so does the Lion.</summary>
        private const string Revetment = "revetment1";

        /// <summary>Every land hangar that has the Revoker also has the Lion, and so do the revetments.</summary>
        [HarmonyPatch(typeof(Airbase), "AddHangar")]
        private static class HangarList
        {
            private static void Prefix(Airbase __instance, Hangar hangar)
            {
                var def = Definition;
                if (def == null || hangar == null || __instance.GetComponentInParent<Ship>() != null) return;
                var list = HangarAircraft(hangar);
                if (list == null || list.Contains(def)) return;
                var building = hangar.attachedUnit != null ? hangar.attachedUnit.definition : null;
                if (!(building != null && building.jsonKey == Revetment) && !list.Any(a => a != null && a.jsonKey == BaseKey)) return;
                HangarAircraft(hangar) = list.Concat(new[] { def }).ToArray();
            }
        }

        /// <summary>
        /// Computer pilots start from any base with a fitting hangar, and the game does not look at the runway.
        /// They could not take off from, or land again at, a very short one: the game then tries its next base. Players may start anywhere.
        /// </summary>
        [HarmonyPatch(typeof(Airbase), nameof(Airbase.TrySpawnAircraft))]
        private static class LongRunwayForComputerPilots
        {
            private static bool Prefix(Airbase __instance, Player player, AircraftDefinition definition, ref Airbase.TrySpawnResult __result)
            {
                if (Definition == null || definition != Definition || player != null) return true;
                var need = definition.aircraftParameters.takeoffDistance;
                if (__instance.runways != null && __instance.runways.Any(r => r != null && r.Takeoff && r.Length >= need)) return true;
                __result = default;
                return false;
            }
        }

        private static readonly AccessTools.FieldRef<LiveryBehaviour, Aircraft> LiveryAircraft = AccessTools.FieldRefAccess<LiveryBehaviour, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<LiveryBehaviour, LiveryKey> LiveryKeyOf = AccessTools.FieldRefAccess<LiveryBehaviour, LiveryKey>("key");
        private static readonly AccessTools.FieldRef<LiveryBehaviour, bool> LiveryLoaded = AccessTools.FieldRefAccess<LiveryBehaviour, bool>("hasLoaded");

        /// <summary>Our five paints come from this DLL, not from the game's downloads.</summary>
        [HarmonyPatch(typeof(LiveryBehaviour), nameof(LiveryBehaviour.GetLiveryData))]
        private static class OwnPaint
        {
            private static bool Prefix(LiveryBehaviour __instance, LiveryKey key, ref UniTask<LiveryData?> __result)
            {
                var aircraft = LiveryAircraft(__instance);
                if (Definition == null || aircraft == null || aircraft.definition != Definition || key.Type != LionPaint.Builtin) return true;
                LiveryKeyOf(__instance) = key;
                LiveryLoaded(__instance) = true;
                __result = UniTask.FromResult<LiveryData?>(Assets.Paint(key.Index));
                return false;
            }
        }

        /// <summary>Drop tanks are emptied before the fuel inside the jet.</summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.UseFuel))]
        private static class TanksFirst
        {
            private static void Prefix(Aircraft __instance, ref float fuelDrawn)
            {
                if (__instance.definition == Definition && Definition != null && __instance.TryGetComponent<LionSystems>(out var s)) fuelDrawn = s.DrawFromTanks(fuelDrawn);
            }
        }
    }

    internal static class LionPaint { public const LiveryKey.KeyType Builtin = LiveryKey.KeyType.Builtin; }

    /// <summary>Private fields of game classes. A name that no longer exists stops the build of the jet with a clear message.</summary>
    internal static class Priv
    {
        public static FieldInfo Field(Type t, string name) => AccessTools.Field(t, name) ?? throw new MissingFieldException(t.Name, name);
        public static void Set<T>(T o, string name, object? value) where T : class => Field(typeof(T), name).SetValue(o, value);
        public static V Get<T, V>(T o, string name) where T : class => (V)Field(typeof(T), name).GetValue(o);
    }
}
