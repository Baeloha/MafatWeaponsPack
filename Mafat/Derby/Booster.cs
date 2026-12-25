using System;
using HarmonyLib;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    /// <summary>On the flying missile, on every player's machine: lets the second boost go when DerbyRules says so.</summary>
    internal sealed class DerbyBooster : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<Missile, int> stageOf = AccessTools.FieldRefAccess<Missile, int>("motorStage");
        private static readonly System.Reflection.FieldInfo motorsOf = AccessTools.Field(typeof(Missile), "motors");
        private static readonly System.Reflection.FieldInfo delayOf = AccessTools.Field(motorsOf.FieldType.GetElementType(), "delayTimer");

        private Missile missile = null!;
        internal bool LostAtLaunch; // host only, see DerbyLastPlace

        private void Awake() => missile = GetComponent<Missile>();

        private void FixedUpdate()
        {
            if (missile.disabled) return;
            int stage = stageOf(missile);
            if (stage < 1) return;
            bool known = missile.targetID.TryGetUnit(out var target) && target != null;
            float distance = known ? Vector3.Distance(target!.transform.position, transform.position) : 0;
            if (stage == 1)
            {
                if (!DerbyRules.SecondBoost(stage, known, distance, missile.speed)) return;
                delayOf.SetValue(((Array)motorsOf.GetValue(missile)).GetValue(1), 0f);
            }
            enabled = false;
        }
    }
}
