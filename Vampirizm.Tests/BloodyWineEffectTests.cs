using Vampirizm.Core;
using Vampirizm.Effects;

internal static class BloodyWineEffectTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("Wine regeneration preserves uneven ticks and stops exactly at 15 minutes", () =>
        {
            var player = LocalPlayer();
            var effect = new BloodyWineEffect { m_character = player };
            effect.UpdateStatusEffect(0.75f);
            Equal(0, player.Health);
            effect.UpdateStatusEffect(2.5f);
            Equal(3, player.Health);
            Equal(3, player.Eitr);
            Equal(3, player.Controller.State.Blood);
            effect.UpdateStatusEffect(896.5f);
            Equal(899, player.Health);
            effect.UpdateStatusEffect(10f); // Cross expiry in a single slow update.
            effect.UpdateStatusEffect(10f);
            Equal(900, player.Health);
            Equal(900, player.Eitr);
            Equal(900, player.Controller.State.Blood);
        }),
        ("Wine caps all resources and cannot grant blood to ordinary or cured players", () =>
        {
            var player = LocalPlayer();
            player.MaxHealth = player.MaxEitr = player.Controller.Capacity = 2;
            var effect = new BloodyWineEffect { m_character = player };
            effect.UpdateStatusEffect(4);
            Equal(2, player.Health);
            Equal(2, player.Eitr);
            Equal(2, player.Controller.State.Blood);
            player.Controller.State.Cure();
            effect.UpdateStatusEffect(1);
            Equal(0, player.Controller.State.Blood);
            player.Controller = null;
            player.Health = player.Eitr = 0;
            effect.UpdateStatusEffect(1);
            Equal(1, player.Health);
            Equal(1, player.Eitr);
        }),
        ("Wine never regenerates remote, dead, intro or teleporting players", () =>
        {
            foreach (string blocked in new[] { "remote", "dead", "intro", "teleport" })
            {
                var player = LocalPlayer();
                if (blocked == "remote") Player.m_localPlayer = new Player();
                player.Dead = blocked == "dead";
                player.Intro = blocked == "intro";
                player.Teleporting = blocked == "teleport";
                new BloodyWineEffect { m_character = player }.UpdateStatusEffect(5);
                Equal(0, player.Health);
                Equal(0, player.Eitr);
                Equal(0, player.Controller.State.Blood);
            }
        }),
        ("Wine skill bonuses add to existing buffs without affecting other skills", () =>
        {
            var effect = new BloodyWineEffect();
            float run = 35, bloodMagic = 40, jump = 50;
            effect.ModifySkillLevel(Skills.SkillType.Run, ref run);
            effect.ModifySkillLevel(Skills.SkillType.BloodMagic, ref bloodMagic);
            effect.ModifySkillLevel(Skills.SkillType.Jump, ref jump);
            Equal(55, run);
            Equal(55, bloodMagic);
            Equal(50, jump);
        })
    };

    private static Player LocalPlayer()
    {
        var player = new Player { Controller = new VampireController() };
        Player.m_localPlayer = player;
        return player;
    }

    private static void Equal(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > 0.0001f) throw new Exception($"Expected {expected}, got {actual}");
    }
}
