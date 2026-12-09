using HarmonyLib;
using UnityEngine;
using Vampirizm.Core;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class AbilityPatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(PlayerController), "TakeInput")]
        private static void AfterTakeInput(PlayerController __instance, bool __result)
        {
            if (__instance == null) return;
            Player player = __instance.GetComponent<Player>();
            if (player == Player.m_localPlayer)
            {
                var controller = player.GetComponent<VampireController>();
                controller?.BatForm.SetInputAllowed(__result);
                controller?.BloodRage.Combat.SetInputAllowed(__result);
            }
        }

        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
        private static void BeforeSetControls(Player __instance, ref Vector3 movedir, ref bool attack, ref bool attackHold,
            ref bool secondaryAttack, ref bool secondaryAttackHold, ref bool block, ref bool blockHold, ref bool jump,
            ref bool crouch, ref bool run, ref bool autoRun, ref bool dodge)
        {
            if (__instance != Player.m_localPlayer) return;
            var controller = __instance.GetComponent<VampireController>();
            if (controller == null) return;
            if (Building.BloodAltarRitualEffect.Locked)
            {
                movedir = Vector3.zero;
                attack = attackHold = secondaryAttack = secondaryAttackHold = block = blockHold = false;
                jump = crouch = run = autoRun = dodge = false;
                return;
            }
            if (controller.BatForm.Active)
            {
                controller.BatForm.SetControls(movedir, run);
                attack = attackHold = false;
                if (controller.BatForm.IsTransforming) secondaryAttack = secondaryAttackHold = false;
                block = blockHold = false;
                dodge = run = autoRun = false;
                jump = crouch = false;
                return;
            }
            if (controller.BatForm.IsTransforming)
            {
                attack = attackHold = secondaryAttack = secondaryAttackHold = block = blockHold = false;
                crouch = dodge = false;
                return;
            }
            if (!controller.Dash.Active) return;
            movedir = Vector3.zero;
            attack = attackHold = false;
            secondaryAttack = secondaryAttackHold = false;
            block = blockHold = false;
            jump = crouch = run = autoRun = dodge = false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Character), "UpdateWalking")]
        private static void AfterUpdateWalking(Character __instance, float dt)
        {
            if (__instance != Player.m_localPlayer) return;
            var controller = __instance.GetComponent<VampireController>();
            if (controller == null) return;
            controller.Dash.FixedStep(dt);
            Vector3 walkingVelocity = controller.Drain.Active ? __instance.GetComponent<Rigidbody>().linearVelocity : Vector3.zero;
            controller.BatForm.FixedStep(dt);
            controller.Drain.FixedStep(dt, walkingVelocity);
        }
    }
}
