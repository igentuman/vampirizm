using System;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Vampirizm.Effects
{
    internal static class SerpentBreathEffects
    {
        internal const string PoisonName = "VampirizmSerpentPoisonEffect";
        internal const string FrostName = "VampirizmSerpentFrostEffect";
        internal const float Duration = 10f;
        internal const float DamagePerSecond = 7f;

        internal static T Create<T>(string name, string source) where T : StatusEffect
        {
            StatusEffect original = PrefabManager.Cache.GetPrefab<StatusEffect>(source);
            if (original == null) throw new InvalidOperationException("Missing serpent status effect: " + source);
            T effect = ScriptableObject.CreateInstance<T>();
            effect.name = name;
            effect.m_name = original.m_name;
            effect.m_tooltip = original.m_tooltip;
            effect.m_icon = original.m_icon;
            effect.m_flashIcon = original.m_flashIcon;
            effect.m_startEffects = original.m_startEffects;
            effect.m_stopEffects = original.m_stopEffects;
            effect.m_startMessage = original.m_startMessage;
            effect.m_ttl = Duration;
            if (effect is SE_Frost frost && original is SE_Frost originalFrost)
            {
                frost.m_minSpeedFactor = originalFrost.m_minSpeedFactor;
                frost.m_frostSlowMultipliers = originalFrost.m_frostSlowMultipliers;
            }
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(effect, false));
            return effect;
        }

        internal static bool CanAdd(Character character, HitData.DamageType type)
        {
            HitData.DamageModifier modifier = character.GetDamageModifiers().GetModifier(type);
            return modifier != HitData.DamageModifier.Immune && modifier != HitData.DamageModifier.Ignore;
        }

        internal static void Tick(Character character, Character attacker, float previousTime, float time, bool frost)
        {
            int ticks = (int)Math.Min(time, Duration) - (int)Math.Min(previousTime, Duration);
            for (int i = 0; i < ticks && !character.IsDead(); i++)
            {
                var hit = new HitData { m_point = character.GetCenterPoint(),
                    m_hitType = frost ? HitData.HitType.Freezing : HitData.HitType.Poisoned };
                if (frost) hit.m_damage.m_frost = DamagePerSecond;
                else hit.m_damage.m_poison = DamagePerSecond;
                if (attacker != null) hit.SetAttacker(attacker);
                if (attacker != null && !attacker.IsPlayer())
                {
                    hit.ApplyModifier(Game.instance.GetDifficultyDamageScalePlayer(character.transform.position));
                    hit.ApplyModifier(Game.m_enemyDamageRate);
                }
                hit.ApplyResistance(character.GetDamageModifiers(), out HitData.DamageModifier modifier);
                character.ApplyDamage(hit, showDamageText: true, triggerEffects: false, modifier);
            }
        }
    }

    public sealed class SerpentPoisonEffect : StatusEffect
    {
        private Character _attacker;
        public override bool CanAdd(Character character) => SerpentBreathEffects.CanAdd(character, HitData.DamageType.Poison);
        public override void SetAttacker(Character attacker) => _attacker = attacker;
        public override bool IsDone() => m_time >= m_ttl;

        public override void UpdateStatusEffect(float dt)
        {
            float previousTime = m_time;
            base.UpdateStatusEffect(dt);
            SerpentBreathEffects.Tick(m_character, _attacker, previousTime, m_time, false);
        }
    }

    public sealed class SerpentFrostEffect : SE_Frost
    {
        private Character _attacker;
        public override bool CanAdd(Character character) => SerpentBreathEffects.CanAdd(character, HitData.DamageType.Frost);
        public override void SetAttacker(Character attacker) => _attacker = attacker;
        public override bool IsDone() => m_time >= m_ttl;

        public override void UpdateStatusEffect(float dt)
        {
            float previousTime = m_time;
            base.UpdateStatusEffect(dt);
            SerpentBreathEffects.Tick(m_character, _attacker, previousTime, m_time, true);
        }
    }
}
