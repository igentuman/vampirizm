#nullable disable
// Only the game API used by the real BloodyWineEffect. Rendering and consumption
// registration are validated by the game build and the manual smoke-test checklist.
public class Character : UnityEngine.Object { }

public static class Skills
{
    public enum SkillType { Run, BloodMagic, Jump }
}

public class StatusEffect
{
    public Character m_character;
    protected float m_time;
    public virtual void UpdateStatusEffect(float dt) => m_time += dt;
    public virtual void ModifySkillLevel(Skills.SkillType skill, ref float level) { }
}

public static class WineTestHash
{
    public static int GetStableHashCode(this string value) => StringComparer.Ordinal.GetHashCode(value);
}

public class SEMan
{
    public bool HaveStatusEffect(int hash) => false;
}

public partial class Player
{
    public bool Dead, Intro, Teleporting;
    public float Health, Eitr;
    public float MaxHealth = 10000, MaxEitr = 10000;
    public Vampirizm.Core.VampireController Controller;
    public bool IsDead() => Dead;
    public bool InIntro() => Intro;
    public bool IsTeleporting() => Teleporting;
    public void Heal(float amount) => Health = Math.Min(MaxHealth, Health + amount);
    public void AddEitr(float amount) => Eitr = Math.Min(MaxEitr, Eitr + amount);
    public T GetComponent<T>() where T : class => Controller as T;
    public SEMan GetSEMan() => new();
}

namespace Vampirizm.Core
{
    public class VampireController
    {
        public VampireState State = new(true);
        public float Capacity = 10000;
        public bool IsActiveVampire => State.IsVampire;
        public float AddBlood(float amount) => State.AddBlood(amount, Capacity);
    }
}
