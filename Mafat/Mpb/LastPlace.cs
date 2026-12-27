using HarmonyLib;
using UnityEngine;

namespace Mafat
{
    /// <summary>
    /// Host only. The bombs keep the game's own seekers, which already fly to the last known place of a target the team can't see now.
    /// Two gaps are closed here: a target that was never spotted (only neutral units can be selected like that) is attacked where the map
    /// shows it, and a target that is out of contact at the release is not taken to be driving on.
    /// The glide kit also gets its drag for this release here.
    /// </summary>
    internal static class MpbLastPlace
    {
        private static void Fix(Missile missile, Unit? target, ref GlobalPosition knownPos, ref Vector3 knownVel)
        {
            if (target == null || !MpbLoadout.Is(missile)) return;
            var hq = missile.NetworkHQ;
            if (hq == null || hq.IsTargetBeingTracked(target)) return;
            knownPos = hq.TryGetKnownPosition(target, out var last) ? last : target.GlobalPosition();
            knownVel = Vector3.zero;
        }

        [HarmonyPatch(typeof(OpticalSeekerBomb), nameof(OpticalSeekerBomb.Initialize))]
        private static class Plain
        {
            private static void Postfix(Missile ___missile, Unit? target, ref GlobalPosition ___knownPos, ref Vector3 ___knownVel) =>
                Fix(___missile, target, ref ___knownPos, ref ___knownVel);
        }

        [HarmonyPatch(typeof(OpticalSeeker), nameof(OpticalSeeker.Initialize))]
        private static class Glide
        {
            private static void Postfix(Missile ___missile, Unit? target, ref GlobalPosition ___knownPos, ref Vector3 ___knownVel)
            {
                if (!MpbLoadout.Is(___missile)) return;
                Fix(___missile, target, ref ___knownPos, ref ___knownVel);
                var here = ___missile.GlobalPosition();
                MpbLoadout.Brake(___missile, target != null ? here.y - ___knownPos.y : here.y, ___missile.rb.linearVelocity.magnitude);
            }
        }
    }
}
