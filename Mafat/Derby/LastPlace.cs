using System;
using HarmonyLib;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// Host only. The game's radar missile gives up when its aircraft is more than 2 km from where the team last saw it, and destroys
    /// itself after 10 s. A Derby-LR launched without contact flies to the last known place instead and looks for that aircraft there.
    /// Contact lost after the launch stays as the game has it, like the Scimitar.
    /// </summary>
    internal static class DerbyLastPlace
    {
        private static readonly Func<ARHSeeker, float> radarReturn =
            AccessTools.MethodDelegate<Func<ARHSeeker, float>>(AccessTools.Method(typeof(ARHSeeker), "GetRadarReturn"));

        [HarmonyPatch(typeof(ARHSeeker), nameof(ARHSeeker.Initialize))]
        private static class Start
        {
            private static void Prefix(Missile? ___missile, Unit? target)
            {
                if (target == null || !DerbyLoadout.Is(___missile)) return;
                var hq = ___missile!.NetworkHQ;
                if (hq == null || !___missile.TryGetComponent<DerbyBooster>(out var derby)) return;
                derby.LostAtLaunch = !hq.IsTargetBeingTracked(target);
                // Never spotted: only neutral aircraft can be selected like that, and the map shows where they are. The seeker needs a
                // contact, or it would aim at the middle of the map.
                if (!hq.TryGetKnownPosition(target, out _)) hq.RpcUpdateTrackingInfo(target.persistentID);
            }

            private static void Postfix(Missile ___missile, Unit? target, ref GlobalPosition ___knownPos)
            {
                if (target == null || !DerbyLoadout.Is(___missile)) return;
                var hq = ___missile.NetworkHQ;
                if (hq == null || hq.TryGetKnownPosition(target, out _)) return;
                ___knownPos = target.GlobalPosition();
                ___missile.SetAimpoint(___knownPos, Vector3.zero);
            }
        }

        [HarmonyPatch(typeof(ARHSeeker), "DatalinkMode")]
        private static class Datalink
        {
            private static bool Prefix(ARHSeeker __instance, Missile ___missile, Unit? ___targetUnit, ref GlobalPosition ___knownPos,
                ref Vector3 ___knownVel, float ___terminalRange, RadarParams ___radarParameters)
            {
                if (___targetUnit == null || !DerbyLoadout.Is(___missile)) return true;
                if (!___missile.TryGetComponent<DerbyBooster>(out var derby) || !derby.LostAtLaunch) return true;
                var hq = ___missile.NetworkHQ;
                if (hq == null || hq.IsTargetPositionAccurate(___targetUnit, 1500f)) return true; // the game's own way works
                if (hq.TryGetKnownPosition(___targetUnit, out var last)) ___knownPos = last;
                ___knownVel = Vector3.zero;
                if (!FastMath.InRange(___knownPos, ___missile.GlobalPosition(), ___terminalRange)) return false;
                if (radarReturn(__instance) > ___radarParameters.minSignal) return true; // found it: the game locks on
                if (___missile.seekerMode != Missile.SeekerMode.activeSearch) ___missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
                return false;
            }
        }
    }
}
