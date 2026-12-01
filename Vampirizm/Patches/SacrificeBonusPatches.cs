using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Networking;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class SacrificeBonusPatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(Player), "GetRunSpeedFactor")]
        private static void Run(Player __instance, ref float __result)
            => __result *= SacrificeBonusRules.Multiplier(LocalBonus(__instance, "run_speed_percent"));
        [HarmonyPostfix, HarmonyPatch(typeof(SEMan), nameof(SEMan.ApplyStatusEffectJumpMods))]
        private static void Jump(Character ___m_character, ref Vector3 jump)
        {
            if (jump.y <= 0f) return;
            jump.y *= SacrificeBonusRules.JumpMultiplier(LocalBonus(___m_character, "jump_height_percent"));
            jump.y *= Mathf.Sqrt(1f + LocalEssenceBonus(___m_character, BloodEssenceKind.Ulv, 0.02f));
        }
        [HarmonyPostfix, HarmonyPatch(typeof(SEMan), nameof(SEMan.ModifyTimedBlockBonus))]
        private static void Parry(Character ___m_character, ref float timedBlockBonus)
        {
            timedBlockBonus *= SacrificeBonusRules.Multiplier(LocalBonus(___m_character, "parry_bonus_percent"));
            timedBlockBonus *= 1f + LocalEssenceBonus(___m_character, BloodEssenceKind.Berserker, 0.01f);
        }
        private static float LocalBonus(Character character, string stat)
            => character != null && character == Player.m_localPlayer ? character.GetComponent<VampireController>()?.Bonus(stat) ?? 0 : 0;
        private static float LocalEssenceBonus(Character character, BloodEssenceKind kind, float perJar)
            => character != null && character == Player.m_localPlayer ? VampireController.Local?.EssenceBonus(kind, perJar) ?? 0f : 0f;

        private struct SwimScope { internal Character Character; internal bool Pending; }
        [ThreadStatic] private static Character _swimming;
        [ThreadStatic] private static bool _swimSpeedPending;
        [HarmonyPrefix, HarmonyPatch(typeof(Character), "UpdateSwimming")]
        private static void BeforeSwimming(Character __instance, out SwimScope __state)
        { __state = new SwimScope { Character = _swimming, Pending = _swimSpeedPending }; _swimming = __instance; _swimSpeedPending = true; }
        [HarmonyFinalizer, HarmonyPatch(typeof(Character), "UpdateSwimming")]
        private static Exception AfterSwimming(Exception __exception, SwimScope __state)
        { _swimming = __state.Character; _swimSpeedPending = __state.Pending; return __exception; }
        [HarmonyPostfix, HarmonyPatch(typeof(SEMan), nameof(SEMan.ApplyStatusEffectSpeedMods))]
        private static void Swim(Character ___m_character, ref float speed)
        {
            if (_swimming != ___m_character || !_swimSpeedPending) return;
            _swimSpeedPending = false;
            speed *= SacrificeBonusRules.Multiplier(LocalBonus(___m_character, "swim_speed_percent"));
            speed *= 1f + LocalEssenceBonus(___m_character, BloodEssenceKind.Serpent, 0.05f);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.Damage))]
        private static void Outgoing(ref HitData hit)
        {
            if (hit == null || !(hit.GetAttacker() is Player attacker) || !VampireNetwork.IsVampire(attacker)) return;
            hit = hit.Clone();
            var d = hit.m_damage;
            d.m_blunt *= Factor(attacker, "blunt"); d.m_slash *= Factor(attacker, "slash"); d.m_pierce *= Factor(attacker, "pierce");
            d.m_fire *= Factor(attacker, "fire"); d.m_frost *= Factor(attacker, "frost"); d.m_lightning *= Factor(attacker, "lightning");
            d.m_poison *= Factor(attacker, "poison"); d.m_spirit *= Factor(attacker, "spirit");
            hit.m_damage = d;
        }
        private static float Factor(Player p, string type) => SacrificeBonusRules.Multiplier(VampireNetwork.Bonus(p, "damage_" + type + "_percent"));

        [HarmonyTranspiler, HarmonyPatch(typeof(Character), "RPC_Damage")]
        private static IEnumerable<CodeInstruction> Resistance(IEnumerable<CodeInstruction> instructions)
        {
            var target = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyResistance));
            var replacement = AccessTools.Method(typeof(SacrificeBonusPatches), nameof(ApplyResistance));
            int found = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(target))
                {
                    found++;
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(instruction.labels); instruction.labels.Clear();
                    yield return load;
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                }
                else yield return instruction;
            }
            if (found != 1) throw new InvalidOperationException("Expected one final Character.RPC_Damage resistance call; found " + found);
        }
        private static void ApplyResistance(HitData hit, HitData.DamageModifiers mods, out HitData.DamageModifier significant, Character victim)
        {
            var before = hit.m_damage;
            hit.ApplyResistance(mods, out significant);
            if (victim != Player.m_localPlayer) return;
            var c = victim.GetComponent<VampireController>();
            if (c?.IsActiveVampire != true) return;
            var d = hit.m_damage;
            d.m_blunt = Reduce(before.m_blunt, d.m_blunt, c, "blunt"); d.m_slash = Reduce(before.m_slash, d.m_slash, c, "slash");
            d.m_pierce = Reduce(before.m_pierce, d.m_pierce, c, "pierce"); d.m_fire = Reduce(before.m_fire, d.m_fire, c, "fire");
            d.m_frost = Reduce(before.m_frost, d.m_frost, c, "frost"); d.m_lightning = Reduce(before.m_lightning, d.m_lightning, c, "lightning");
            d.m_poison = Reduce(before.m_poison, d.m_poison, c, "poison"); d.m_spirit = Reduce(before.m_spirit, d.m_spirit, c, "spirit");
            hit.m_damage = d;
        }
        private static float Reduce(float before, float after, VampireController c, string type)
            => SacrificeBonusRules.Resist(before, after, c.Bonus("resist_" + type + "_percent"));
    }
}
