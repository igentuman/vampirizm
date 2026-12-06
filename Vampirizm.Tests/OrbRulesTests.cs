using Vampirizm.Abilities.Orb;

internal static class OrbRulesTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("Orb bat count and shield duration grow per upgrade", () =>
        {
            Check(OrbRules.BatCount(1, 7, 2) == 7);
            Check(OrbRules.BatCount(2, 7, 2) == 9);
            Check(OrbRules.BatCount(3, 7, 2) == 11);
            Check(OrbRules.BatCount(9, 7, 2) == 11);
            Check(OrbRules.BatCount(0, 7, 2) == 7);
            Check(OrbRules.BatCount(1, 0, 2) == 1);
            Equal(200, OrbRules.ShieldDuration(1, 200, 25));
            Equal(225, OrbRules.ShieldDuration(2, 200, 25));
            Equal(250, OrbRules.ShieldDuration(3, 200, 25));
            Equal(1, OrbRules.ShieldDuration(1, float.NaN, 25));
        }),
        ("Orb eitr cost rounds down after the Blood magic reduction", () =>
        {
            Equal(55, OrbRules.EitrCost(55, 0, 0.33f));
            Equal(36, OrbRules.EitrCost(55, 1, 0.33f));
            Equal(45, OrbRules.EitrCost(55, 0.5f, 0.33f));
            Equal(36, OrbRules.EitrCost(55, 4, 0.33f));
            Equal(55, OrbRules.EitrCost(55.9f, 0, 0.33f));
            Equal(0, OrbRules.EitrCost(float.NaN, 1, 0.33f));
            Equal(55, OrbRules.EitrCost(55, float.NaN, 0.33f));
        }),
        ("Orb casts check vampirism, swarm mode, durability and eitr in order", () =>
        {
            Check(OrbRules.CheckCast(false, true, SwarmMode.Attack, false, 0, true, 0, 0, 55) == OrbBlock.NotVampire);
            Check(OrbRules.CheckCast(true, true, SwarmMode.None, false, 100, true, 100, 100, 55) == OrbBlock.Busy);
            Check(OrbRules.CheckCast(true, false, SwarmMode.Attack, false, 100, true, 100, 100, 55) == OrbBlock.SwarmBusy);
            Check(OrbRules.CheckCast(true, false, SwarmMode.Attack, true, 100, true, 100, 100, 55) == OrbBlock.SwarmBusy);
            Check(OrbRules.CheckCast(true, false, SwarmMode.Shield, true, 100, true, 100, 100, 55) == OrbBlock.None);
            Check(OrbRules.CheckCast(true, false, SwarmMode.Shield, false, 100, true, 100, 100, 55) == OrbBlock.None);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 0, true, 100, 100, 55) == OrbBlock.Broken);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 0, false, 100, 100, 55) == OrbBlock.None);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 100, true, 0, 0, 55) == OrbBlock.NoEitrBar);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 100, true, 54.99f, 55, 55) == OrbBlock.NoEitr);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 100, true, 55, 55, 55) == OrbBlock.None);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, true, 100, true, 36, 36,
                OrbRules.EitrCost(55, 1, 0.33f)) == OrbBlock.None);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 100, true, float.NaN, 100, 55) == OrbBlock.NoEitr);
            Check(OrbRules.CheckCast(true, false, SwarmMode.None, false, 100, true, 0, 0, 0) == OrbBlock.None);
        }),
        ("Only a primary cast converts an active shield", () =>
        {
            Check(OrbRules.ConvertsShield(SwarmMode.Shield, false));
            Check(!OrbRules.ConvertsShield(SwarmMode.Shield, true));
            Check(!OrbRules.ConvertsShield(SwarmMode.None, false));
            Check(!OrbRules.ConvertsShield(SwarmMode.Attack, false));
        }),
        ("Orb cone, dive stagger, returned blood and absorb", () =>
        {
            Check(OrbRules.InCone(0, 30));
            Check(OrbRules.InCone(15, 30));
            Check(!OrbRules.InCone(15.1f, 30));
            Check(!OrbRules.InCone(float.NaN, 30));
            Equal(0, OrbRules.FirstDiveDelay(0, 7, 3));
            Equal(3f * 3 / 7, OrbRules.FirstDiveDelay(3, 7, 3));
            Check(OrbRules.FirstDiveDelay(6, 7, 3) < 3);
            Equal(0, OrbRules.FirstDiveDelay(1, 0, 3));
            Equal(21, OrbRules.ReturnBlood(7, 3));
            Equal(0, OrbRules.ReturnBlood(-1, 3));
            Equal(0, OrbRules.ReturnBlood(4, float.NaN));
            Equal(0, OrbRules.PassThrough(1));
            Equal(0.25f, OrbRules.PassThrough(0.75f));
            Equal(1, OrbRules.PassThrough(-2));
        })
    };

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Assertion failed");
    }

    private static void Equal(float expected, float actual) => Check(Math.Abs(expected - actual) < 0.0001f);
}
