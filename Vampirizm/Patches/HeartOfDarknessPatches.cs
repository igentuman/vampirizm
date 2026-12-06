using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Core;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class HeartOfDarknessPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Bed), "CheckFire")]
        private static bool BeforeCheckFire(Bed __instance, Player human, ref bool __result)
        {
            if (!CanRestHere(human, __instance.transform.position)) return true;
            __result = true;
            return false;
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(Player), "UpdateEnvStatusEffects")]
        private static IEnumerable<CodeInstruction> AllowRestNearTheHeart(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            var nearFireTimer = AccessTools.Field(typeof(Player), "m_nearFireTimer");
            var restingEffect = AccessTools.Field(typeof(SEMan), nameof(SEMan.s_statusEffectResting));
            int fireCheck = code.FindIndex(i => i.LoadsField(nearFireTimer));
            while (fireCheck >= 0 && fireCheck + 3 < code.Count)
            {
                if (code[fireCheck + 1].opcode == OpCodes.Ldc_R4 &&
                    code[fireCheck + 2].opcode == OpCodes.Clt && code[fireCheck + 3].IsStloc())
                    break;
                fireCheck = code.FindIndex(fireCheck + 1, i => i.LoadsField(nearFireTimer));
            }

            if (fireCheck >= 0 && fireCheck + 3 < code.Count)
            {
                int fireLocal = LocalIndex(code[fireCheck + 3]);
                var match = new CodeMatcher(code).MatchStartForward(
                    new CodeMatch(i => i.IsLdloc() && LocalIndex(i) == fireLocal),
                    new CodeMatch(OpCodes.And),
                    new CodeMatch(i => i.IsStloc()),
                    new CodeMatch(i => i.IsLdloc()),
                    new CodeMatch(i => i.opcode == OpCodes.Brfalse || i.opcode == OpCodes.Brfalse_S),
                    new CodeMatch(OpCodes.Ldarg_0),
                    new CodeMatch(OpCodes.Ldfld),
                    new CodeMatch(i => i.LoadsField(restingEffect)));
                if (match.IsValid && LocalIndex(code[match.Pos + 2]) == LocalIndex(code[match.Pos + 3]))
                {
                    // Expand the fire check inside the vanilla resting condition only.
                    code.InsertRange(match.Pos + 1, new[]
                    {
                        new CodeInstruction(OpCodes.Ldarg_0),
                        CodeInstruction.Call(typeof(HeartOfDarknessPatches), nameof(HasRestSource))
                    });
                    return code;
                }
            }

            Plugin.Warn("Could not locate Valheim's resting fire check for Heart of Darkness");
            return code;
        }

        private static int LocalIndex(CodeInstruction instruction)
        {
            if (instruction.operand is LocalBuilder local) return local.LocalIndex;
            OpCode opcode = instruction.opcode;
            if (opcode == OpCodes.Ldloc_0 || opcode == OpCodes.Stloc_0) return 0;
            if (opcode == OpCodes.Ldloc_1 || opcode == OpCodes.Stloc_1) return 1;
            if (opcode == OpCodes.Ldloc_2 || opcode == OpCodes.Stloc_2) return 2;
            if (opcode == OpCodes.Ldloc_3 || opcode == OpCodes.Stloc_3) return 3;
            return System.Convert.ToInt32(instruction.operand);
        }

        private static bool HasRestSource(bool nearFire, Player player) =>
            nearFire || CanRestHere(player, player.transform.position);

        private static bool CanRestHere(Player player, Vector3 point) =>
            player != null && player.GetComponent<VampireController>()?.IsActiveVampire == true &&
            HeartOfDarkness.IsNear(point);
    }
}
