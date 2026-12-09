using System.Globalization;
using Vampirizm.Abilities;
using Vampirizm.Building;
using Vampirizm.Combat;
using Vampirizm.Conversion;
using Vampirizm.Core;
using Vampirizm.Effects;
using Vampirizm.Feeding;
using Vampirizm.Persistence;

var tests = new (string Name, Action Run)[]
{
    ("Essences load independently and halve their bonuses outside Blood Rage", () =>
    {
        var oldSave = new Dictionary<string, string>
        {
            [VampireSaveData.Key] = "2|" + Newtonsoft.Json.JsonConvert.SerializeObject(new
            { Vampire = true, Blood = 50, Progression = new SacrificeProgression() })
        };
        Check(VampireSaveData.Read(oldSave, out var state) == SaveReadResult.Loaded);
        Equal(0.5f, state.Essences.AttackDamage(true));
        Equal(0.5f, state.Essences.AttackSpeed(true));
        state.Essences.RecordDrink(BloodEssenceKind.Bear);
        state.Essences.RecordDrink(BloodEssenceKind.Serpent);
        for (int i = 0; i < BloodEssenceProgression.Limit; ++i) state.Essences.RecordDrink(BloodEssenceKind.Ulv);
        oldSave[VampireSaveData.Key] = VampireSaveData.Serialize(state);
        Check(VampireSaveData.Read(oldSave, out state) == SaveReadResult.Loaded);
        Equal(0.55f, state.Essences.AttackDamage(true));
        Equal(1.025f, state.Essences.AttackDamage(false));
        Equal(1f, state.Essences.AttackSpeed(true));
        Equal(0.025f, state.Essences.Bonus(BloodEssenceKind.Serpent, 0.05f, false));
        Equal(0.05f, state.Essences.Bonus(BloodEssenceKind.Serpent, 0.05f, true));
        Equal(0f, state.Essences.Count(BloodEssenceKind.Moose));
        Check(!state.Essences.CanDrink(BloodEssenceKind.Ulv));
    }),
    ("Blood Rage respects configured unlock and resource boundaries", () =>
    {
        var state = new VampireState(true, 25);
        foreach (var input in new[] { (Level: 19f, Blood: 25f, Busy: false, Ready: 0f),
            (Level: 20f, Blood: 24f, Busy: false, Ready: 0f),
            (Level: 20f, Blood: 25f, Busy: true, Ready: 0f),
            (Level: 20f, Blood: 25f, Busy: false, Ready: 10f) })
        {
            var block = AbilityRules.Check(true, input.Level, 20, input.Busy, 0, input.Ready, input.Blood, BloodRageRules.Cost);
            Check(block != AbilityBlock.None);
        }
        Check(AbilityRules.Check(true, 20, 20, false, 0, 0, state.Blood, BloodRageRules.Cost) == AbilityBlock.None);
        Check(AbilityRules.Check(true, 20, 30, false, 0, 0, state.Blood, BloodRageRules.Cost) == AbilityBlock.Locked);
        Check(state.TrySpend(BloodRageRules.Cost));
        Equal(0, state.Blood);
    }),
    ("Blood Rage cooldown begins on exit and cleanup cannot extend it", () =>
    {
        var rage = new BloodRageRules();
        rage.Begin();
        Check(rage.Active);
        Equal(0, rage.ReadyAt);
        rage.End(BloodRageRules.Duration);
        Check(!rage.Active);
        Equal(150, rage.ReadyAt);
        rage.End(100);
        Equal(150, rage.ReadyAt);
        Check(AbilityRules.Check(true, 20, 20, false, 149, rage.ReadyAt, 25, 25) == AbilityBlock.Cooldown);
        Check(AbilityRules.Check(true, 20, 20, false, 150, rage.ReadyAt, 25, 25) == AbilityBlock.None);
        rage.Begin();
        rage.End(151);
        Equal(211, rage.ReadyAt);
    }),
    ("Conversion is idempotent and does not refill blood", () =>
    {
        var state = new VampireState();
        Check(state.Convert(100, 0.25f));
        Check(state.TrySpend(10));
        Check(!state.Convert(100, 1));
        Equal(15, state.Blood);
    }),
    ("Blood respects available capacity and spending is atomic", () =>
    {
        var state = new VampireState(true, 90);
        Equal(10, state.AddBlood(25, 100));
        Equal(0, state.AddBlood(25, 100));
        Check(!state.TrySpend(101));
        Equal(100, state.Blood);
        Check(state.TrySpend(100));
        Equal(0, state.Blood);
        Check(!state.TrySpend(1));
    }),
    ("Death halves blood and never touches humans", () =>
    {
        var state = new VampireState(true, 80);
        Equal(40, state.LoseOnDeath(0.5f));
        Equal(40, state.Blood);
        Equal(0, state.LoseOnDeath(1f));
        Equal(40, state.Blood);
        Equal(40, state.LoseOnDeath(float.NaN));
        Equal(0, state.Blood);
        var human = new VampireState();
        Equal(0, human.LoseOnDeath(0.5f));
        Equal(0, human.Blood);
    }),
    ("Humans cannot feed and cure clears blood", () =>
    {
        var state = new VampireState(false, 100);
        Equal(0, state.AddBlood(100, 100));
        Check(!state.TrySpend(1));
        state.Convert(100, 1);
        state.Cure();
        state.Cure();
        Check(!state.IsVampire);
        Equal(0, state.Blood);
    }),
    ("Nonfinite and negative inputs cannot create blood", () =>
    {
        foreach (float input in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
        {
            var state = new VampireState(true, 50);
            Equal(0, state.AddBlood(input, 100));
            Check(!state.TrySpend(input));
            Equal(50, state.Blood);
            Check(BloodRules.IsFinite(BloodRules.Capacity(input, input, input)));
        }
    }),
    ("Level increases never refill blood or reduce HP/stamina potential", () =>
    {
        foreach (float blood in new[] { 0f, 1f, 50f, 100f })
        foreach (float coefficient in new[] { 0.5f, 1f, 2f })
        {
            var state = new VampireState(true, blood);
            float previous = 0;
            for (int level = 0; level <= 100; level++)
            {
                float capacity = BloodRules.Capacity(level, 100, 2);
                state.Normalize(capacity);
                Equal(blood, state.Blood);
                float bonus = BloodRules.StatBonus(state.Blood, capacity, coefficient);
                Check(bonus >= previous);
                previous = bonus;
            }
        }
    }),
    ("Capacity decreases clamp absolute blood", () =>
    {
        var state = new VampireState(true, 300);
        state.Normalize(BloodRules.Capacity(0, 100, 2));
        Equal(100, state.Blood);
        state.Normalize(BloodRules.Capacity(100, 100, 2));
        Equal(100, state.Blood);
    }),
    ("Saves round trip independently of current culture", () =>
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            var data = Data(VampireSaveData.Serialize(new VampireState(true, 12.75f)));
            Check(VampireSaveData.Read(data, out var restored) == SaveReadResult.Loaded);
            Check(restored.IsVampire);
            Equal(12.75f, restored.Blood);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }),
    ("Version zero migrates to version two without losing blood", () =>
    {
        Check(VampireSaveData.Read(Data("0|True|27.5"), out var state) == SaveReadResult.Migrated);
        Check(VampireSaveData.Serialize(state).StartsWith("2|"));
        Equal(27.5f, state.Blood);
    }),
    ("Missing data is human; invalid and future data are preserved", () =>
    {
        Check(VampireSaveData.Read(new Dictionary<string, string>(), out var state) == SaveReadResult.Missing);
        Check(!state.IsVampire);
        foreach (string raw in new[] { "", "broken", "1|2|5", "1|1|NaN", "1|1|Infinity", "1|1|5|extra" })
        {
            var data = Data(raw);
            Check(VampireSaveData.Read(data, out _) == SaveReadResult.Invalid);
            Check(data[VampireSaveData.Key] == raw);
        }
        Check(VampireSaveData.Read(Data("3|new format"), out _) == SaveReadResult.UnsupportedVersion);
    }),
    ("Restored humans and negative saved blood normalize safely", () =>
    {
        Check(VampireSaveData.Read(Data("1|0|100"), out var human) == SaveReadResult.Migrated);
        Equal(0, human.Blood);
        Check(VampireSaveData.Read(Data("1|1|-10"), out var vampire) == SaveReadResult.Migrated);
        Equal(0, vampire.Blood);
    }),
    ("Passive drain stops at zero and ignores humans and bad input", () =>
    {
        var state = new VampireState(true, 2);
        Equal(1.5f, state.Drain(1.5f));
        Equal(0.5f, state.Drain(10));
        Equal(0, state.Blood);
        Equal(0, state.Drain(1));
        foreach (float input in new[] { float.NaN, float.PositiveInfinity, -1f })
        {
            var full = new VampireState(true, 50);
            Equal(0, full.Drain(input));
            Equal(50, full.Blood);
        }
        Equal(0, new VampireState().Drain(5));
    }),
    ("Passive drain scales with time and world food rate", () =>
    {
        Equal(3, BloodRules.PassiveDrain(3, 60, 1));
        Equal(1.5f, BloodRules.PassiveDrain(3, 60, 0.5f));
        Equal(0, BloodRules.PassiveDrain(-3, 60, 1));
        Equal(0, BloodRules.PassiveDrain(3, -1, 1));
        Equal(0, BloodRules.PassiveDrain(float.NaN, 60, 1));
        Equal(0, BloodRules.PassiveDrain(3, 60, float.PositiveInfinity));
    }),
    ("Full bar is detected with float drift, partial bar accepts remaining space only", () =>
    {
        Check(BloodRules.IsFull(100, 100));
        Check(BloodRules.IsFull(99.995f, 100));
        Check(BloodRules.IsFull(150, 100));
        Check(!BloodRules.IsFull(99.5f, 100));
        Check(BloodRules.IsFull(0, 0));
        var state = new VampireState(true, 95);
        Equal(5, state.AddBlood(20, 100));
    }),
    ("Blood item table parses exact IDs and rejects bad entries", () =>
    {
        var errors = new List<string>();
        var table = BloodItemTable.Parse(" RawMeat:10, DeerMeat : 7.5;Bloodbag:25\nBad, :5, Neg:-1, Zero:0, NaN:NaN, Inf:Infinity, Two words:3, RawMeat:12", errors);
        Equal(12, table["RawMeat"]);
        Equal(7.5f, table["DeerMeat"]);
        Equal(25, table["Bloodbag"]);
        Check(table.Count == 3);
        Check(!table.ContainsKey("rawmeat"));
        Check(errors.Count == 8);
        Equal(BloodItemTable.MaxAmount, BloodItemTable.Parse("Big:1e9")["Big"]);
        Check(BloodItemTable.Parse("").Count == 0);
        Check(BloodItemTable.Parse(null!).Count == 0);
    }),
    ("Default blood item list is valid", () =>
    {
        const string defaults = "RawMeat:10, DeerMeat:10, NeckTail:6, WolfMeat:15, LoxMeat:20, SerpentMeat:20, ChickenMeat:10, " +
            "HareMeat:12, BjornMeat:18, AsksvinMeat:22, VoltureMeat:22, " +
            "Bloodbag:25, GiantBloodSack:35";
        var errors = new List<string>();
        Check(BloodItemTable.Parse(defaults, errors).Count == 13);
        Check(errors.Count == 0);
    }),
    ("Silver or spirit doubles a hit once and never stacks", () =>
    {
        foreach (SpiritRule rule in new[] { SpiritRule.WholeHit, SpiritRule.SpiritOnly })
        {
            var plain = VampireDamageRules.Scale(false, false, rule, 2);
            Check(plain.IsIdentity);
            var silver = VampireDamageRules.Scale(true, false, rule, 2);
            Equal(2, silver.Whole); Equal(1, silver.Spirit);
            var both = VampireDamageRules.Scale(true, true, rule, 2);
            Equal(2, both.Whole); Equal(1, both.Spirit);
        }
        var whole = VampireDamageRules.Scale(false, true, SpiritRule.WholeHit, 2);
        Equal(2, whole.Whole); Equal(1, whole.Spirit);
        var spiritOnly = VampireDamageRules.Scale(false, true, SpiritRule.SpiritOnly, 2);
        Equal(1, spiritOnly.Whole); Equal(2, spiritOnly.Spirit);
    }),
    ("Weakness multiplier is clamped and never heals", () =>
    {
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -5f, 0f, 0.5f })
        {
            var scale = VampireDamageRules.Scale(true, true, SpiritRule.WholeHit, bad);
            Check(scale.Whole >= 1f && BloodRules.IsFinite(scale.Whole));
        }
        Equal(100, VampireDamageRules.Scale(true, false, SpiritRule.WholeHit, 1000).Whole);
    }),
    ("Unarmed multiplier scales linearly with skill and stays sane", () =>
    {
        Equal(1, VampireDamageRules.UnarmedMultiplier(0, 5));
        Equal(2, VampireDamageRules.UnarmedMultiplier(25, 5));
        Equal(3, VampireDamageRules.UnarmedMultiplier(50, 5));
        Equal(5, VampireDamageRules.UnarmedMultiplier(100, 5));
        Equal(5, VampireDamageRules.UnarmedMultiplier(500, 5));
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -5f })
        {
            Equal(1, VampireDamageRules.UnarmedMultiplier(bad, 5));
            Equal(1, VampireDamageRules.UnarmedMultiplier(100, bad));
        }
    }),
    ("Ability damage bonuses start at level one and grow linearly to level one hundred", () =>
    {
        Equal(1, VampireDamageRules.OrbMultiplier(1));
        Equal(3, VampireDamageRules.OrbMultiplier(50.5f));
        Equal(295f / 99f, VampireDamageRules.OrbMultiplier(50));
        Equal(5, VampireDamageRules.OrbMultiplier(100));
        Equal(1, VampireDamageRules.BloodRageMultiplier(1, 1));
        Equal(3, VampireDamageRules.BloodRageMultiplier(100, 1));
        Equal(3, VampireDamageRules.BloodRageMultiplier(1, 100));
        Equal(4, VampireDamageRules.BloodRageMultiplier(50.5f, 50.5f));
        Equal(9, VampireDamageRules.BloodRageMultiplier(100, 100));
        Equal(1, VampireDamageRules.DrainMultiplier(1, 1));
        Equal(5, VampireDamageRules.DrainMultiplier(100, 1));
        Equal(2, VampireDamageRules.DrainMultiplier(1, 100));
        Equal(4.5f, VampireDamageRules.DrainMultiplier(50.5f, 50.5f));
        Equal(10, VampireDamageRules.DrainMultiplier(100, 100));
    }),
    ("Ability skill bonuses stay within their ranges for missing, invalid and buffed levels", () =>
    {
        foreach (float level in new[] { 0f, -1f, float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Equal(1, VampireDamageRules.OrbMultiplier(level));
            Equal(1, VampireDamageRules.BloodRageMultiplier(level, level));
            Equal(1, VampireDamageRules.DrainMultiplier(level, level));
            // An invalid skill does not discard the other skill's valid bonus.
            Equal(3, VampireDamageRules.BloodRageMultiplier(level, 100));
            Equal(3, VampireDamageRules.BloodRageMultiplier(100, level));
            Equal(2, VampireDamageRules.DrainMultiplier(level, 100));
            Equal(5, VampireDamageRules.DrainMultiplier(100, level));
        }
        Equal(5, VampireDamageRules.OrbMultiplier(115));
        Equal(9, VampireDamageRules.BloodRageMultiplier(120, 115));
        Equal(10, VampireDamageRules.DrainMultiplier(120, 115));
    }),
    ("Scaled drain rewards use actual damage and cannot exceed the victim's remaining health", () =>
    {
        float requested = 6f * VampireDamageRules.DrainMultiplier(100, 100);
        Equal(60, DrainRules.DealtDamage(requested, 1000));
        Equal(90, DrainRules.Blood(DrainRules.DealtDamage(requested, 1000), 1.5f));
        Equal(20, DrainRules.DealtDamage(requested, 20));
        Equal(30, DrainRules.Blood(DrainRules.DealtDamage(requested, 20), 1.5f));
        Equal(120, DrainRules.Experience(30, 4, true));
        Equal(0, DrainRules.Experience(30, 4, false));
        Equal(200, 20f * VampireDamageRules.DrainMultiplier(100, 100)); // Bat-form bite.
        Equal(35, 7f * VampireDamageRules.OrbMultiplier(100)); // One orb bat, before target defenses.
    }),
    ("Silver contact ticks once per interval and resets without silver", () =>
    {
        var contact = new SilverContact();
        Check(!contact.Update(true, 0.5f, 1));
        Check(contact.Touching);
        Check(contact.Update(true, 0.5f, 1));
        Check(!contact.Update(true, 0.75f, 1));
        Check(contact.Update(true, 0.25f, 1));
        Check(!contact.Update(false, 5, 1));
        Check(!contact.Touching);
        Check(!contact.Update(true, 0.75f, 1));
        Check(!contact.Update(true, float.NaN, 1));
        Check(!contact.Touching);
    }),
    ("Silver contact damage counts stacks, not items", () =>
    {
        Equal(15, SilverContact.TickDamage(3, 5));
        Equal(0, SilverContact.TickDamage(0, 5));
        Equal(0, SilverContact.TickDamage(-2, 5));
        Equal(0, SilverContact.TickDamage(3, -5));
        Equal(0, SilverContact.TickDamage(3, float.NaN));
        Equal(0, SilverContact.TickDamage(3, float.PositiveInfinity));
    }),
    ("Sun exposure needs day, no shelter and no slime", () =>
    {
        Check(SunExposure.IsExposed(true, false, false));
        Check(!SunExposure.IsExposed(false, false, false));
        Check(!SunExposure.IsExposed(true, true, false));
        Check(!SunExposure.IsExposed(true, false, true));
    }),
    ("Sun does not burn two minutes after sunrise and before sunset", () =>
    {
        // 1200 s day: daylight is 840 s, so 120 s is 1/7 of the 0.5 daytime span.
        float grace = 0.5f / 7f;
        Check(SunExposure.IsTwilight(0.25f, 120, 1200));
        Check(SunExposure.IsTwilight(0.25f + grace - 0.001f, 120, 1200));
        Check(!SunExposure.IsTwilight(0.25f + grace + 0.001f, 120, 1200));
        Check(!SunExposure.IsTwilight(0.5f, 120, 1200));
        Check(!SunExposure.IsTwilight(0.75f - grace - 0.001f, 120, 1200));
        Check(SunExposure.IsTwilight(0.75f - grace + 0.001f, 120, 1200));
        Check(SunExposure.IsTwilight(0.75f, 120, 1200));
        Check(!SunExposure.IsTwilight(0.26f, 0, 1200));
        Check(!SunExposure.IsTwilight(0.26f, 120, 0));
        Check(!SunExposure.IsTwilight(float.NaN, 120, 1200));
        Check(SunExposure.IsTwilight(0.5f, 600, 1200));
    }),
    ("Sun intensity scales by weather and biome", () =>
    {
        Equal(1, SunExposure.Intensity(false, false, 0, 0.5f, 1));
        Equal(0.5f, SunExposure.Intensity(false, true, 0, 0.5f, 1));
        Equal(0, SunExposure.Intensity(true, true, 0, 0.5f, 1));
        Equal(0, SunExposure.Intensity(false, false, 0, 0.5f, 0));
        Equal(2, SunExposure.Intensity(false, false, 0, 0.5f, 2));
        Equal(1, SunExposure.Intensity(false, true, 0, 0.5f, 2));
        Equal(0, SunExposure.Intensity(false, false, 0, 0.5f, -1));
        Equal(0, SunExposure.Intensity(false, false, 0, 0.5f, float.NaN));
        Check(SunExposure.IsThunderstorm("ThunderStorm"));
        Check(SunExposure.IsThunderstorm("Mistlands_thunder"));
        Check(!SunExposure.IsThunderstorm("Rain"));
        Check(!SunExposure.IsThunderstorm(null!));
    }),
    ("Sun warns first, then ticks at interval, and resets when covered", () =>
    {
        var sun = new SunExposure();
        Check(sun.Update(true, 0.1f, 3, 2) == SunEvent.Warning);
        Check(sun.Update(true, 2.9f, 3, 2) == SunEvent.None);
        Check(sun.Update(true, 0.2f, 3, 2) == SunEvent.Damage);
        Check(sun.Update(true, 1.8f, 3, 2) == SunEvent.None);
        Check(sun.Update(true, 0.2f, 3, 2) == SunEvent.Damage);
        Check(sun.Update(false, 0.1f, 3, 2) == SunEvent.None);
        Check(!sun.Exposed);
        Check(sun.Update(true, 0.1f, 3, 2) == SunEvent.Warning);
        Check(sun.Update(true, 100f, 3, 2) == SunEvent.Damage);
        Check(sun.Update(true, 0.01f, 3, 2) == SunEvent.None);
    }),
    ("Sun damage combines flat and max-health parts safely", () =>
    {
        Equal(5, SunExposure.TickDamage(1, 0.02f, 200));
        Equal(0, SunExposure.TickDamage(-1, -1, 200));
        Equal(0, SunExposure.TickDamage(float.NaN, 0.02f, 200));
    }),
    ("Prefab ID lists are exact and report bad entries", () =>
    {
        var errors = new List<string>();
        var ids = PrefabIdList.Parse("SwordSilver, MaceSilver;ArrowSilver\nSwordSilver, bad id, Ooze:1", errors);
        Check(ids.Count == 3);
        Check(ids.Contains("ArrowSilver") && !ids.Contains("swordsilver"));
        Check(errors.Count == 3);
        Check(PrefabIdList.Parse(null!).Count == 0);
    }),
    ("Donors: unknown forbidden, ban beats permission", () =>
    {
        var allowed = PrefabIdList.Parse("Boar, Deer, Greydwarf");
        var denied = PrefabIdList.Parse("Greydwarf");
        Check(DrainRules.IsDonor("Boar", allowed, denied));
        Check(!DrainRules.IsDonor("Greydwarf", allowed, denied));
        Check(!DrainRules.IsDonor("Troll", allowed, denied));
        Check(!DrainRules.IsDonor("boar", allowed, denied));
        Check(!DrainRules.IsDonor("", allowed, denied));
    }),
    ("Only boars, necks and hares are lifted while draining", () =>
    {
        foreach (string id in new[] { "Boar", "Neck", "Hare" }) Check(DrainRules.CanLift(id));
        foreach (string id in new[] { "Deer", "Deer_White", "Hen", "Chicken", "Wolf", "Wolf_cub", "Bjorn",
            "Lox", "Lox_Calf", "Goblin", "GoblinArcher", "GoblinShaman", "GoblinBrute", "boar", "", null! })
            Check(!DrainRules.CanLift(id));
    }),
    ("Drain scan includes only the forward 45 degree cone within one meter", () =>
    {
        float Dot(float degrees) => (float)Math.Cos(degrees * Math.PI / 180);
        Check(DrainRules.DefaultRange == 1f);
        Check(DrainRules.IsInScan(1f, 1f, DrainRules.DefaultRange));
        Check(DrainRules.IsInScan(0.25f, Dot(22.5f), DrainRules.DefaultRange));
        Check(DrainRules.IsInScan(0.25f, Dot(-22.5f), DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(0.25f, Dot(22.6f), DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(0.25f, Dot(-22.6f), DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(1.001f, 1f, DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(0.01f, -1f, DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(float.NaN, 1f, DrainRules.DefaultRange));
        Check(!DrainRules.IsInScan(0.25f, float.NaN, DrainRules.DefaultRange));
    }),
    ("Drain approach moves gradually and finishes within its short dash duration", () =>
    {
        float duration = DrainRules.ApproachDuration;
        Check(duration > 0f && duration < 0.25f);
        Equal(0, DrainRules.ApproachTravel(0));
        float previous = 0f;
        for (int i = 1; i < 10; ++i)
        {
            float travel = DrainRules.ApproachTravel(duration * i / 10f);
            Check(travel > previous && travel < 1f);
            previous = travel;
        }
        Equal(0.5f, DrainRules.ApproachTravel(duration / 2f));
        Equal(1, DrainRules.ApproachTravel(duration));
        Equal(1, DrainRules.ApproachTravel(duration * 2f));
        Equal(0, DrainRules.ApproachTravel(-1f));
        Check(DrainRules.ApproachTravel(duration * 0.1f) < 0.1f);
        Check(DrainRules.ApproachTravel(duration * 0.9f) > 0.9f);
    }),
    ("Last bite gives no blood beyond remaining health", () =>
    {
        Equal(6, DrainRules.DealtDamage(6, 50));
        Equal(2, DrainRules.DealtDamage(6, 2));
        Equal(0, DrainRules.DealtDamage(6, -5));
        Equal(0, DrainRules.DealtDamage(float.NaN, 50));
        Equal(3, DrainRules.Blood(2, 1.5f));
        Equal(0, DrainRules.Blood(-2, 1.5f));
    }),
    ("Experience only for accepted blood from allowed victims", () =>
    {
        Equal(2, DrainRules.Experience(10, 0.2f, true));
        Equal(0, DrainRules.Experience(10, 0.2f, false));
        Equal(0, DrainRules.Experience(0, 0.2f, true));
        Check(DrainRules.MaxTicks(8, 1) == 8);
        Check(DrainRules.MaxTicks(8, 3) == 3);
        Check(DrainRules.MaxTicks(8, 0) == 1);
    }),
    ("Item experience tapers for small top-ups and keeps the full rate from half a portion", () =>
    {
        var state = new VampireState(true, 98f);
        float accepted = state.AddBlood(25f, 100f);
        Equal(2f, accepted);
        Equal(2.32f, DrainRules.ItemExperience(accepted, 25f, 2f));
        Equal(0f, DrainRules.ItemExperience(state.AddBlood(25f, 100f), 25f, 2f));
        Equal(25f, DrainRules.ItemExperience(12.5f, 25f, 2f));
        Equal(50f, DrainRules.ItemExperience(25f, 25f, 2f));
        Equal(0f, DrainRules.ItemExperience(2f, 25f, 0f));
        Equal(0f, DrainRules.ItemExperience(2f, float.NaN, 2f));
    }),
    ("Victim ledger processes each tick once and in order", () =>
    {
        var ledger = new DrainLedger();
        Check(ledger.Accept(1, 77, 2, 0, 3, 10) == DrainVerdict.Stale);
        Check(ledger.Accept(1, 77, 1, 0, 3, 10) == DrainVerdict.Accepted);
        Check(ledger.Accept(1, 77, 1, 0.5f, 3, 10) == DrainVerdict.Stale);
        Check(ledger.Accept(1, 77, 3, 0.5f, 3, 10) == DrainVerdict.Stale);
        Check(ledger.Accept(1, 77, 2, 1, 3, 10) == DrainVerdict.Accepted);
        Check(ledger.Accept(2, 99, 1, 1.5f, 3, 10) == DrainVerdict.Busy);
        Check(ledger.Accept(1, 78, 1, 1.5f, 3, 10) == DrainVerdict.Busy);
        Check(ledger.IsActive(4, 3));
        Check(!ledger.IsActive(4.5f, 3));
        Check(ledger.Accept(2, 99, 1, 5, 3, 10) == DrainVerdict.Accepted);
        // The early release request is matched against the owner and session of the active bite.
        Check(ledger.Attacker == 2 && ledger.Session == 99);
        ledger.Release();
        Check(!ledger.IsActive(5, 3));
    }),
    ("Victim ledger enforces the session length", () =>
    {
        var ledger = new DrainLedger();
        for (int tick = 1; tick <= 3; tick++) Check(ledger.Accept(1, 5, tick, tick, 3, 3) == DrainVerdict.Accepted);
        Check(ledger.Accept(1, 5, 4, 4, 3, 3) == DrainVerdict.Expired);
        // Default 2 s bite with 1 s ticks: a claim tick, two damage ticks and one of network slack.
        Check(DrainRules.SessionTicks(2, 1) + 1 == 4);
    }),
    ("Bite damage lands at the end of each interval", () =>
    {
        Equal(0, DrainRules.TickOffset(1, 2, 1));
        Equal(1, DrainRules.TickOffset(2, 2, 1));
        Equal(2, DrainRules.TickOffset(3, 2, 1));
        // The last tick is clamped to the session end.
        Check(DrainRules.SessionTicks(2.5f, 1) == 4);
        Equal(2.5f, DrainRules.TickOffset(4, 2.5f, 1));
        Equal(0, DrainRules.TickOffset(2, 2, 0));
    }),
    ("Vampire tracker accepts one confirmation per outstanding tick", () =>
    {
        var tracker = new DrainTracker();
        tracker.Start(42);
        Check(!tracker.Confirm(42, 0));
        int tick = tracker.Next();
        Check(!tracker.Confirm(41, tick));
        Check(!tracker.Confirm(42, tick + 1));
        Check(tracker.Confirm(42, tick));
        Check(!tracker.Confirm(42, tick));
        tracker.Start(43);
        Check(!tracker.Confirm(42, 2));
    }),
    ("Ritual needs a living human on a clear night under the open sky", () =>
    {
        var blocked = RitualRules.SplitKeywords("Rain, Storm, Snow, Mist, Fog, Ash");
        Check(RitualRules.Check(true, false, true, false, "Clear", blocked, true, true) == RitualResult.Ok);
        Check(RitualRules.Check(false, false, true, false, "Clear", blocked, true, true) == RitualResult.Unavailable);
        Check(RitualRules.Check(true, true, true, false, "Clear", blocked, true, true) == RitualResult.AlreadyVampire);
        Check(RitualRules.Check(true, false, false, false, "Clear", blocked, true, true) == RitualResult.NotNight);
        Check(RitualRules.Check(true, false, true, true, "Clear", blocked, true, true) == RitualResult.BadWeather);
        Check(RitualRules.Check(true, false, true, false, "ThunderStorm", blocked, true, true) == RitualResult.BadWeather);
        Check(RitualRules.Check(true, false, true, false, "DeepForest Mist", blocked, true, true) == RitualResult.BadWeather);
        Check(RitualRules.Check(true, false, true, false, "Clear", blocked, true, false) == RitualResult.NoOpenSky);
        Check(RitualRules.Check(true, false, true, false, "Clear", blocked, false, false) == RitualResult.Ok);
        Check(!RitualRules.IsBlocked(null!, blocked));
        Check(!RitualRules.IsBlocked("Clear", RitualRules.SplitKeywords("")));
    }),
    ("Abilities unlock at their level and report the most relevant block", () =>
    {
        Check(AbilityRules.IsUnlocked(10, 10));
        Check(!AbilityRules.IsUnlocked(9.99f, 10));
        Check(!AbilityRules.IsUnlocked(float.NaN, 0));
        Check(AbilityRules.Check(false, 50, 10, true, 0, 5, 0, 5) == AbilityBlock.NotVampire);
        Check(AbilityRules.Check(true, 9, 10, true, 0, 5, 0, 5) == AbilityBlock.Locked);
        Check(AbilityRules.Check(true, 10, 10, true, 0, 5, 0, 5) == AbilityBlock.Busy);
        Check(AbilityRules.Check(true, 10, 10, false, 4.9f, 5, 0, 5) == AbilityBlock.Cooldown);
        Check(AbilityRules.Check(true, 10, 10, false, 5, 5, 4.9f, 5) == AbilityBlock.NoBlood);
        Check(AbilityRules.Check(true, 10, 10, false, 5, 5, 5, 5) == AbilityBlock.None);
        Check(AbilityRules.Check(true, 10, 10, false, 5, 5, 0, 0) == AbilityBlock.None);
        Check(AbilityRules.Check(true, 10, 10, false, 5, 5, 100, float.NaN) == AbilityBlock.NoBlood);
        Check(AbilityRules.Check(true, 10, 10, false, 5, 5, float.NaN, 1) == AbilityBlock.NoBlood);
    }),
    ("Dash stops short of the first obstacle and never goes past its maximum", () =>
    {
        Equal(6, AbilityRules.DashDistance(6, float.PositiveInfinity, 0.2f));
        Equal(6, AbilityRules.DashDistance(6, 10, 0.2f));
        Equal(2.8f, AbilityRules.DashDistance(6, 3, 0.2f));
        Equal(0, AbilityRules.DashDistance(6, 0.1f, 0.2f));
        Equal(0, AbilityRules.DashDistance(6, float.NaN, 0.2f));
        Equal(0, AbilityRules.DashDistance(float.PositiveInfinity, 3, 0.2f));
        Equal(0, AbilityRules.DashDistance(-1, 3, 0.2f));
    }),
    ("Eitr grows from 50 at level 50 to 125 at level 100 with 1/s regen per 5 levels", () =>
    {
        Equal(0, EitrRules.MaxEitr(49.9f, 50, 50, 1.5f));
        Equal(0, EitrRules.Regen(49, 50, 1, 1, 5));
        Equal(50, EitrRules.MaxEitr(50, 50, 50, 1.5f));
        Equal(1, EitrRules.Regen(50, 50, 1, 1, 5));
        Equal(51.5f, EitrRules.MaxEitr(51.7f, 50, 50, 1.5f));
        Equal(54.5f, EitrRules.MaxEitr(53, 50, 50, 1.5f));
        Equal(56, EitrRules.MaxEitr(54, 50, 50, 1.5f));
        Equal(1, EitrRules.Regen(54, 50, 1, 1, 5));
        Equal(2, EitrRules.Regen(55, 50, 1, 1, 5));
        Equal(87.5f, EitrRules.MaxEitr(75, 50, 50, 1.5f));
        Equal(6, EitrRules.Regen(75, 50, 1, 1, 5));
        Equal(125, EitrRules.MaxEitr(100, 50, 50, 1.5f));
        Equal(11, EitrRules.Regen(100, 50, 1, 1, 5));
        Equal(125, EitrRules.MaxEitr(250, 50, 50, 1.5f));
    }),
    ("Eitr rules reject nonfinite input", () =>
    {
        foreach (float input in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Equal(0, EitrRules.MaxEitr(input, 50, 50, 5));
            Equal(0, EitrRules.Regen(100, input, 1, 1, 5));
            Check(BloodRules.IsFinite(EitrRules.MaxEitr(100, 50, input, input)));
            Check(BloodRules.IsFinite(EitrRules.Regen(100, 50, input, input, input)));
            Equal(0, EitrRules.VanillaRegenBase(input, 10, 100));
            Equal(0, EitrRules.VanillaRegenBase(5, 10, input));
        }
        Equal(0, EitrRules.VanillaRegenBase(5, 0, 0));
    }),
    ("Vanilla eitr regen base yields the configured flat rate", () =>
    {
        foreach (float eitr in new[] { 0f, 25f, 150f, 299f, 300f })
        {
            float vanillaBase = EitrRules.VanillaRegenBase(11, eitr, 300);
            Equal(11, vanillaBase + (1f - eitr / 300f) * vanillaBase);
        }
    }),
    ("Coffins grant blood only for a living vampire's completed sleep", () =>
    {
        foreach (int reward in new[] { CoffinRules.WoodenBlood, CoffinRules.VampireBlood })
        {
            Equal(reward, CoffinRules.WakeBlood(true, false, true, true, reward));
            Equal(0, CoffinRules.WakeBlood(false, false, true, true, reward)); // cancelled rest or duplicate wake
            Equal(0, CoffinRules.WakeBlood(false, true, true, true, reward)); // sleep starts
            Equal(0, CoffinRules.WakeBlood(true, true, true, true, reward));
            Equal(0, CoffinRules.WakeBlood(true, false, false, true, reward));
            Equal(0, CoffinRules.WakeBlood(true, false, true, false, reward));
            var state = new VampireState(true, 95);
            Equal(5, state.AddBlood(CoffinRules.WakeBlood(true, false, true, true, reward), 100));
            Equal(100, state.Blood);
        }
        Equal(0, CoffinRules.WakeBlood(true, false, true, true, 0)); // ordinary bed
    }),
    ("Vampires sleep from morning until nightfall and wake at dusk", () =>
    {
        Check(!SleepRules.IsDaySleep(0.1f));
        Check(SleepRules.IsDaySleep(0.15f));
        Check(SleepRules.IsDaySleep(0.5f));
        Check(SleepRules.IsDaySleep(0.749f));
        Check(!SleepRules.IsDaySleep(0.75f));
        Check(!SleepRules.IsDaySleep(0.9f));
        Check(SleepRules.IsDuskWake(0.76f));
        Check(!SleepRules.IsDuskWake(0.15f));
        Check(Math.Abs(SleepRules.DuskTime(1200 * 5 + 300, 1200) - (1200 * 5 + 912)) < 0.001);
        Check(Math.Abs(SleepRules.DuskTime(1200 * 5 + 950, 1200) - (1200 * 6 + 912)) < 0.001);
        Check(SleepRules.DuskTime(500, 0) == 500);
        Check(SleepRules.DuskTime(double.NaN, 1200) is double.NaN);
    }),
    ("Vampire dusk starts at the sleep skip target on each world day", () =>
    {
        const double dayLength = 1200;
        double dusk = SleepRules.DuskTime(5 * dayLength + 300, dayLength);
        Check(!SleepRules.HasReachedDusk(dusk - 0.001, dayLength));
        Check(SleepRules.HasReachedDusk(dusk, dayLength));
        Check(SleepRules.HasReachedDusk(dusk + 60, dayLength));
        Check(!SleepRules.HasReachedDusk(6 * dayLength, dayLength));
        Check(!SleepRules.HasReachedDusk(dusk, 0));
    })
}.Concat(BloodAltarTests.Cases).Concat(InvisibilityVisualTests.Cases).Concat(OrbRulesTests.Cases).Concat(BloodRageCombatTests.Cases).Concat(BloodRageEffectTests.Cases).Concat(PcmWaveTests.Cases).Concat(BloodyWineEffectTests.Cases).ToArray();

int failed = 0;
foreach (var test in tests)
{
    try { test.Run(); Console.WriteLine("PASS " + test.Name); }
    catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + test.Name + ": " + error.Message); }
}
Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
return failed == 0 ? 0 : 1;

static Dictionary<string, string> Data(string raw) => new() { [VampireSaveData.Key] = raw };
static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
static void Equal(float expected, float actual) => Check(Math.Abs(expected - actual) < 0.0001f);
