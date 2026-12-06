using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Vampirizm.Hunts;

namespace Vampirizm.Patches
{
    [HarmonyPatch]
    internal static class BloodHuntLifecyclePatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(ZNet), "Awake")]
        private static void RegisterRpc() => BloodHuntNetwork.Register();

        [HarmonyPostfix, HarmonyPatch(typeof(ZNet), "Update")]
        private static void Tick(ZNet __instance)
        {
            if (__instance.IsServer()) BloodHuntServer.Tick();
            if (!__instance.IsDedicated()) BloodHuntClient.Tick();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ZNet), "SaveWorld")]
        private static void WorldSave() => BloodHuntServer.Save();

        [HarmonyPostfix, HarmonyPatch(typeof(ZNet), "OnDestroy")]
        private static void Reset()
        {
            BloodHuntClient.Reset();
            BloodHuntServer.Reset();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerProfile), nameof(PlayerProfile.Save))]
        private static void ProfileSaved(PlayerProfile __instance, bool __result)
        {
            if (__result) BloodHuntClient.ProfileSaved(__instance);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(EnvMan), nameof(EnvMan.SkipToMorning))]
        private static bool SkipNight() => !BloodHuntServer.HoldsNight;

        [HarmonyPrefix, HarmonyPatch(typeof(Menu), "Update")]
        private static bool CloseWithEscape()
        {
            if (!BloodHuntMenu.IsOpen) return true;
            if (Input.GetKeyDown(KeyCode.Escape)) BloodHuntMenu.Close();
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(InventoryGui), "Update")]
        private static void Inventory() => BloodHuntMenu.Inventory();
    }

    [HarmonyPatch]
    internal static class BloodHuntCreaturePatches
    {
        private static readonly Func<BaseAI, float, bool> BaseUpdate =
            AccessTools.MethodDelegate<Func<BaseAI, float, bool>>(AccessTools.Method(typeof(BaseAI), nameof(BaseAI.UpdateAI)), virtualCall: false);
        private static readonly Action<MonsterAI> Wakeup =
            AccessTools.MethodDelegate<Action<MonsterAI>>(AccessTools.Method(typeof(MonsterAI), "Wakeup"));

        [HarmonyPostfix, HarmonyPatch(typeof(Character), "Awake")]
        private static void Attach(Character __instance, ZNetView ___m_nview)
        {
            if (BloodHuntServer.IsTarget(___m_nview?.GetZDO()))
                __instance.gameObject.AddComponent<BloodHuntMovement>();
        }

        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(BaseAI), "FindEnemy")]
        private static bool FindEnemy(BaseAI __instance, ZNetView ___m_nview, ref Character __result)
        {
            var data = ___m_nview?.GetZDO();
            if (!BloodHuntServer.IsTarget(data)) return true;
            __result = null;
            if (!HuntDefinition.All[data.GetInt(BloodHuntServer.TypeKey)].Sea ||
                __instance.GetComponent<BloodHuntMovement>()?.ReturningToSea == true ||
                ZoneSystem.instance.GetGlobalKey(GlobalKeys.PassiveMobs)) return false;

            float nearest = float.MaxValue;
            foreach (var player in Player.GetAllPlayers())
            {
                float distance = Utils.DistanceXZ(player.transform.position, __instance.transform.position);
                if (distance >= nearest || player.IsDead() || player.IsTeleporting() || player.m_aiSkipTarget ||
                    !__instance.IsEnemy(player) || !__instance.CanSenseTarget(player)) continue;
                nearest = distance;
                __result = player;
            }
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(MonsterAI), "OnDamaged")]
        private static void Damage(MonsterAI __instance, ZNetView ___m_nview, ref Character attacker)
        {
            var data = ___m_nview?.GetZDO();
            if (!BloodHuntServer.IsTarget(data)) return;
            if (!(attacker is Player player))
            {
                attacker = null;
                return;
            }
            if (!HuntDefinition.All[data.GetInt(BloodHuntServer.TypeKey)].Sea && ___m_nview.IsOwner())
                __instance.GetComponent<BloodHuntMovement>()?.Retaliate(data, player);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
        private static bool MoveMonster(MonsterAI __instance, float dt, ZNetView ___m_nview, Character ___m_character,
            ref Character ___m_targetCreature, ref StaticTarget ___m_targetStatic, ref bool __result)
        {
            var data = ___m_nview?.GetZDO();
            if (!BloodHuntServer.IsTarget(data)) return true;
            var movement = __instance.GetComponent<BloodHuntMovement>();
            if (movement == null) return true;
            movement.CheckOwnership(___m_nview.IsOwner());
            if (!___m_nview.IsOwner()) return true;
            if (movement.UpdateVirtualTravel(__instance, data))
            {
                __result = false;
                return false;
            }

            var definition = HuntDefinition.All[data.GetInt(BloodHuntServer.TypeKey)];
            __instance.m_attackPlayerObjects = false;
            if (definition.Sea)
            {
                if (___m_targetCreature != null && !___m_targetCreature.IsPlayer()) ___m_targetCreature = null;
                if (!movement.ReturnToSea(data)) return true;
            }
            else
            {
                // Retreats bypass MonsterAI's sleep update. Keep targets awake during retaliation too.
                __instance.m_fallAsleepDistance = 0f;
                if (__instance.IsSleeping()) Wakeup(__instance);
                movement.LeaveTrack(___m_character, data);
                if (movement.Fight(data, out var attacker))
                {
                    ___m_targetCreature = attacker;
                    return true;
                }
                movement.EndFight();
            }

            ___m_targetCreature = null;
            ___m_targetStatic = null;
            __result = BaseUpdate(__instance, dt);
            if (__result) movement.Move(__instance, data, definition.Sea);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(AnimalAI), nameof(AnimalAI.UpdateAI))]
        private static bool MoveAnimal(AnimalAI __instance, float dt, ZNetView ___m_nview, Character ___m_character, ref bool __result)
        {
            var data = ___m_nview?.GetZDO();
            if (!BloodHuntServer.IsTarget(data)) return true;
            var movement = __instance.GetComponent<BloodHuntMovement>();
            if (movement == null) return true;
            movement.CheckOwnership(___m_nview.IsOwner());
            if (!___m_nview.IsOwner()) return true;
            if (movement.UpdateVirtualTravel(__instance, data))
            {
                __result = false;
                return false;
            }
            __result = BaseUpdate(__instance, dt);
            if (__result)
            {
                movement.LeaveTrack(___m_character, data);
                movement.Move(__instance, data, sea: false);
            }
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        private static void Death(ZNetView ___m_nview)
        {
            var data = ___m_nview?.GetZDO();
            if (!BloodHuntServer.IsTarget(data) || !___m_nview.IsOwner()) return;
            BloodHuntServer.StopSavingTarget(data);
            BloodHuntNetwork.Death(data);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(CharacterDrop), nameof(CharacterDrop.GenerateDropList))]
        private static void GuaranteeTrophy(CharacterDrop __instance, ref List<KeyValuePair<CharacterDrop.Drop, float>> __state)
        {
            var data = __instance.GetComponent<ZNetView>()?.GetZDO();
            if (!BloodHuntServer.IsTarget(data)) return;
            string trophy = HuntDefinition.All[data.GetInt(BloodHuntServer.TypeKey)].Trophy;
            foreach (var drop in __instance.m_drops)
            {
                if (drop.m_prefab == null || drop.m_prefab.name != trophy) continue;
                if (__state == null) __state = new List<KeyValuePair<CharacterDrop.Drop, float>>();
                __state.Add(new KeyValuePair<CharacterDrop.Drop, float>(drop, drop.m_chance));
                drop.m_chance = 1f;
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(CharacterDrop), nameof(CharacterDrop.GenerateDropList))]
        private static void AddLegacyEssenceDrop(CharacterDrop __instance, List<KeyValuePair<GameObject, int>> __result)
        {
            var data = __instance.GetComponent<ZNetView>()?.GetZDO();
            if (!BloodHuntServer.IsTarget(data) || data.GetBool(BloodHuntServer.EssenceOnClaimKey)) return;
            var definition = HuntDefinition.All[data.GetInt(BloodHuntServer.TypeKey)];
            var essence = ZNetScene.instance?.GetPrefab(definition.Essence);
            if (essence != null) __result.Add(new KeyValuePair<GameObject, int>(essence, 1));
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(CharacterDrop), nameof(CharacterDrop.GenerateDropList))]
        private static void RestoreDropChances(List<KeyValuePair<CharacterDrop.Drop, float>> __state)
        {
            if (__state == null) return;
            foreach (var pair in __state) pair.Key.m_chance = pair.Value;
        }
    }
}
