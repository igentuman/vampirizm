using Newtonsoft.Json;
using System.Text.RegularExpressions;
using Vampirizm.Building;
using Vampirizm.Configuration;
using Vampirizm.Core;
using Vampirizm.Persistence;

internal static class BloodAltarTests
{
    internal static IEnumerable<(string Name, Action Run)> Cases => new (string, Action)[]
    {
        ("Altar defaults parse all 61 explicit non-boss recipes and serialize strictly", () =>
        {
            var c = Config();
            Check(c.Version == 2 && c.Recipes.Count == 61);
            Check(c.BloodSacrifice.AllowTamed);
            Equal(4, c.BloodSacrifice.RadiusM);
            var restored = BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.Serialize(c));
            Check(restored.Version == 2 && restored.Recipes.Count == 61 && restored.BloodSacrifice.KillsPerBatch == 1);
            foreach (var r in c.Recipes.Values) Check(r.GoldPerTrophy > 0 && SacrificeBonusRules.Stats.Contains(r.Reward.Stat));
        }),
        ("Altar YAML accepts legacy settings and round-trips both tamed donor policies", () =>
        {
            var config = Config();
            config.Version = 1;
            config.BloodSacrifice.RadiusM = 3;
            config.BloodSacrifice.AllowTamed = false;
            var legacy = BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.Serialize(config));
            Check(legacy.Version == 1 && !legacy.BloodSacrifice.AllowTamed);
            Equal(3, legacy.BloodSacrifice.RadiusM);

            config.Version = 2;
            foreach (bool allowTamed in new[] { false, true })
            {
                config.BloodSacrifice.AllowTamed = allowTamed;
                var restored = BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.Serialize(config));
                Check(restored.BloodSacrifice.AllowTamed == allowTamed);
            }
        }),
        ("Altar YAML rejects unknown duplicate null oversized nonfinite and unsupported rules", () =>
        {
            string yaml = BloodAltarConfigLoader.DefaultYaml;
            var radius = new Regex(@"(?m)^  radius_m: [^\r\n]*");
            Check(radius.Matches(yaml).Count == 1);
            foreach (string invalid in new[] { "", yaml + "\nunknown: true", yaml + "\nversion: 2", yaml.Replace("version: 2", "version: 3"),
                radius.Replace(yaml, "  radius_m: .nan"), radius.Replace(yaml, "  radius_m: -.1"),
                yaml.Replace("max_trophies_per_batch: 10", "max_trophies_per_batch: 11"), yaml.Replace("gold_per_trophy: 50", "gold_per_trophy: 2147483647"),
                yaml.Replace("run_speed_percent, per_trophy: 0.2", "resist_water_percent, per_trophy: 0.2"),
                yaml.Replace("per_trophy: 0.2", "per_trophy: .inf"), yaml.Replace("currency_prefab: Coins", "currency_prefab: null"),
                yaml.Replace("payer: initiator", "payer: anyone"), yaml.Replace("kills_per_batch: 1", "kills_per_batch: 2"),
                new string('a', BloodAltarConfigLoader.MaxYamlBytes + 1) })
            {
                Check(invalid != yaml);
                Reject(() => BloodAltarConfigLoader.Parse(invalid));
            }
        }),
        ("Whole trophy stacks accept 1 and 10 and reject 0 and 11 without reservation", () =>
        {
            var p = new SacrificeProgression(); var c = Config();
            Check(BloodAltarRules.CanOffer(p, c, "TrophyBoar", 1)); Check(BloodAltarRules.CanOffer(p, c, "TrophyBoar", 10));
            Check(!BloodAltarRules.CanOffer(p, c, "TrophyBoar", 0)); Check(!BloodAltarRules.CanOffer(p, c, "TrophyBoar", 11));
            Check(!BloodAltarRules.CanOffer(p, c, "TrophyEikthyr", 1)); Check(!BloodAltarRules.CanOffer(p, c, "Unknown", 1));
            Check(p.ActiveRitual == null && p.Receipts.Count == 0);
        }),
        ("Seven then three trophies exhaust one type while other types remain available", () =>
        {
            var p = new SacrificeProgression(); var c = Config();
            Complete(p, Offer(7));
            Check(BloodAltarRules.Allowance(p, c, "TrophyBoar") == 3);
            Check(!BloodAltarRules.CanOffer(p, c, "TrophyBoar", 4)); Check(BloodAltarRules.CanOffer(p, c, "TrophyBoar", 3));
            Complete(p, Offer(3)); Check(p.Completed("TrophyBoar") == 10);
            Check(!BloodAltarRules.CanOffer(p, c, "TrophyBoar", 1)); Check(BloodAltarRules.CanOffer(p, c, "TrophyDeer", 10));
            Equal(2, p.Bonus("run_speed_percent"));
        }),
        ("Stat caps and aliases share the historical count without recooking earned rewards", () =>
        {
            var p = new SacrificeProgression(); var c = Config();
            c.Progression.Caps["run_speed_percent"] = 20f;
            p.Bonuses["run_speed_percent"] = 19.6f;
            Check(BloodAltarRules.Allowance(p, c, "TrophyBoar") == 2);
            c.Recipes["RenamedBoar"] = new SacrificeRecipe { CountKey = "TrophyBoar", GoldPerTrophy = 50, Reward = c.Recipes["TrophyBoar"].Reward };
            p.Counts["TrophyBoar"] = 9;
            Check(BloodAltarRules.Allowance(p, c, "RenamedBoar") == 1);
            c.Recipes["TrophyBoar"].Reward.PerTrophy = 100;
            Equal(19.6f, p.Bonus("run_speed_percent"));
        }),
        ("Delayed requests from an earlier ritual cannot mutate a new offering at the same revision", () =>
        {
            var old = Offer(3); old.Revision = 5;
            var current = Offer(4); current.Revision = 5;
            Check(BloodAltarRules.MatchesRequest(old, old.RitualId, 5));
            Check(!BloodAltarRules.MatchesRequest(current, old.RitualId, 5));
            Check(!BloodAltarRules.MatchesRequest(current, current.RitualId, 4));
            Check(BloodAltarRules.MatchesRequest(null, "", -1));
            Check(!BloodAltarRules.MatchesRequest(null, old.RitualId, -1));
        }),
        ("Partial coin payments never overcharge and zero or negative payments do nothing", () =>
        {
            Check(BloodAltarRules.Payment(100, 0, 250) == 100);
            Check(BloodAltarRules.Payment(200, 100, 250) == 150);
            Check(BloodAltarRules.Payment(200, 250, 250) == 0);
            Check(BloodAltarRules.Payment(-5, 0, 250) == 0);
        }),
        ("One credited donor death completes any batch only after all gold at exact radius", () =>
        {
            var s = Offer(10); s.Stage = SacrificeStage.AwaitingBlood;
            Check(!BloodAltarRules.CanSacrifice(s, s.Recipient, 4, 2));
            s.GoldPaid = s.GoldRequired;
            Check(BloodAltarRules.CanSacrifice(s, s.Recipient, 4, 2));
            Check(!BloodAltarRules.CanSacrifice(s, s.Recipient + 1, 0, 2));
            Check(!BloodAltarRules.CanSacrifice(s, s.Recipient, 4.001f, 2));
            Check(!BloodAltarRules.CanSacrifice(s, s.Recipient, float.NaN, 2));
            s.Stage = SacrificeStage.RitualPlaying;
            Check(!BloodAltarRules.CanSacrifice(s, s.Recipient, 0, 2));
        }),
        ("Owner transactions reject duplicate and out-of-order payments across reloads", () =>
        {
            var s = Offer(5); s.Operation = Guid.NewGuid().ToString("N");
            string trophyOp = s.Operation;
            Check(!BloodAltarTransaction.BeginPayment(s, Guid.NewGuid().ToString("N"), 50));
            Check(!BloodAltarTransaction.ConfirmConsumption(s, trophyOp, 1, true, false, out _));
            Check(BloodAltarTransaction.ConfirmConsumption(s, trophyOp, 0, true, false, out bool clear) && !clear);
            Check(s.Stage == SacrificeStage.AwaitingGold && s.GoldPaid == 0);
            Check(!BloodAltarTransaction.ConfirmConsumption(s, trophyOp, 0, true, false, out _));
            string payment = Guid.NewGuid().ToString("N");
            Check(BloodAltarTransaction.BeginPayment(s, payment, 100));
            int revision = s.Revision;
            Check(!BloodAltarTransaction.BeginPayment(s, Guid.NewGuid().ToString("N"), 100));
            s = BloodAltarState.Read(s.Serialize());
            Check(BloodAltarTransaction.ConfirmConsumption(s, payment, revision, true, false, out clear) && !clear);
            Check(s.GoldPaid == 100 && s.Stage == SacrificeStage.AwaitingGold);
            Check(!BloodAltarTransaction.ConfirmConsumption(s, payment, revision, true, false, out _));
            Check(!BloodAltarTransaction.BeginPayment(s, Guid.NewGuid().ToString("N"), 151));
            Check(!BloodAltarTransaction.CommitDeath(s, "donor", 10));
            payment = Guid.NewGuid().ToString("N"); Check(BloodAltarTransaction.BeginPayment(s, payment, 150));
            Check(BloodAltarTransaction.ConfirmConsumption(s, payment, s.Revision, true, false, out _));
            Check(s.Stage == SacrificeStage.AwaitingBlood && s.GoldPaid == 250);
            Check(BloodAltarTransaction.CommitDeath(s, "donor", 10));
            Check(s.StartedAt == 11);
            Check(!BloodAltarTransaction.CommitDeath(s, "donor", 10));
            Check(!BloodAltarTransaction.BeginRefund(s));
            s = BloodAltarState.Read(s.Serialize());
            Check(s.StartedAt == 11);
            Check(!BloodAltarTransaction.BeginRewardDelivery(s, 10.99));
            Check(!BloodAltarTransaction.BeginRewardDelivery(s, 14));
            Check(!BloodAltarTransaction.BeginRewardDelivery(s, 14.99));
            Check(BloodAltarTransaction.BeginRewardDelivery(s, 15));
            s = BloodAltarState.Read(s.Serialize()); revision = s.Revision;
            Check(BloodAltarTransaction.AcknowledgeDelivery(s, revision));
            Check(!BloodAltarTransaction.AcknowledgeDelivery(s, revision));
            Check(s.Stage == SacrificeStage.Complete);
        }),
        ("Destruction reconciles in-flight consumption before returning actual escrow", () =>
        {
            var s = Offer(4); s.Operation = Guid.NewGuid().ToString("N");
            Check(!BloodAltarTransaction.BeginRefund(s));
            Check(BloodAltarTransaction.ConfirmConsumption(s, s.Operation, s.Revision, false, true, out bool clear) && clear);
            s = Offer(4); s.Operation = Guid.NewGuid().ToString("N");
            Check(BloodAltarTransaction.ConfirmConsumption(s, s.Operation, s.Revision, true, false, out _));
            string op = Guid.NewGuid().ToString("N"); Check(BloodAltarTransaction.BeginPayment(s, op, 50));
            s = BloodAltarState.Read(s.Serialize());
            Check(BloodAltarTransaction.ConfirmConsumption(s, op, s.Revision, true, true, out clear) && !clear);
            Check(s.Stage == SacrificeStage.Refunding && s.GoldPaid == 50 && !s.Committed);
            Check(!BloodAltarTransaction.BeginPayment(s, Guid.NewGuid().ToString("N"), 50));
            Check(!BloodAltarTransaction.CommitDeath(s, "donor", 10));
            Check(BloodAltarTransaction.AcknowledgeDelivery(s, s.Revision));
        }),
        ("Character reservation prevents concurrent offerings and travels through saves", () =>
        {
            var state = new VampireState(true, 23); var offer = Offer(4);
            Check(state.Sacrifices.Reserve(offer)); Check(state.Sacrifices.Reserve(offer));
            Check(!state.Sacrifices.Reserve(Offer(1)));
            var restored = Restore(state);
            Check(restored.Sacrifices.ActiveRitual == offer.RitualId);
            Check(!BloodAltarRules.CanOffer(restored.Sacrifices, Config(), "TrophyDeer", 1));
        }),
        ("Frozen paid offering roundtrips all stages and survives recipe edits", () =>
        {
            var s = Offer(5); s.GoldPaid = 100; s.Operation = Guid.NewGuid().ToString("N"); s.Payment = 50;
            foreach (var stage in Enum.GetValues<SacrificeStage>())
            {
                s.Stage = stage;
                var copy = BloodAltarState.Read(s.Serialize());
                Check(copy.Stage == stage && copy.GoldPaid == 100 && copy.GoldRequired == 250 && copy.Count == 5 && copy.Payment == 50 && copy.Operation == s.Operation);
                Equal(1, copy.Reward);
            }
            Config().Recipes.Clear(); Equal(1, BloodAltarState.Read(s.Serialize()).Reward);
        }),
        ("Grant retries increment earned bonuses and lifetime counts exactly once", () =>
        {
            var state = new VampireState(true, 5); var offer = Offer(5);
            Pay(state.Sacrifices, offer);
            Check(!state.Sacrifices.Grant(offer));
            offer.Stage = SacrificeStage.RewardPending; offer.GoldPaid = offer.GoldRequired;
            Check(state.Sacrifices.Grant(offer)); Check(state.Sacrifices.Grant(offer));
            state = Restore(state); Check(state.Sacrifices.Grant(offer));
            Equal(1, state.Sacrifices.Bonus("run_speed_percent")); Check(state.Sacrifices.Completed("TrophyBoar") == 5); Equal(5, state.Blood);
            state.Sacrifices.Finish(offer.RitualId); state.Sacrifices.Finish(offer.RitualId);
            Check(state.Sacrifices.ActiveRitual == null);
        }),
        ("Unpaid altered or refunded transactions cannot grant rewards", () =>
        {
            var p = new SacrificeProgression(); var s = Offer(3); Check(p.Reserve(s)); s.Stage = SacrificeStage.RewardPending;
            Check(!p.Grant(s)); p.Receipts[s.RitualId].TrophyConsumed = true; Check(!p.Grant(s));
            p.Receipts[s.RitualId].Payments.Add(Guid.NewGuid().ToString("N"), s.GoldRequired);
            s.Reward++; Check(!p.Grant(s)); s.Reward--;
            p.Receipts[s.RitualId].Outcome = "refunded"; Check(!p.Grant(s));
            p.Finish(s.RitualId); Check(p.ActiveRitual == null && p.Completed("TrophyBoar") == 0);
            Check(BloodAltarRules.CanOffer(p, Config(), "TrophyBoar", 10));
        }),
        ("Partially returned escrow survives reload and cannot also be granted", () =>
        {
            var state = new VampireState(true, 0); var s = Offer(4); Pay(state.Sacrifices, s);
            var receipt = state.Sacrifices.Receipts[s.RitualId]; receipt.TrophiesReturned = 2; receipt.GoldReturned = 10;
            state = Restore(state); receipt = state.Sacrifices.Receipts[s.RitualId];
            Check(receipt.TrophiesReturned == 2 && receipt.GoldReturned == 10 && receipt.Paid == 200);
            s.Stage = SacrificeStage.RewardPending; Check(!state.Sacrifices.Grant(s));
        }),
        ("Death cure reconversion preserve counts receipts and numeric bonuses", () =>
        {
            var state = new VampireState(true, 10); Complete(state.Sacrifices, Offer(7));
            state.LoseOnDeath(.5f); state.Cure(); state = Restore(state);
            Check(!state.IsVampire && state.Sacrifices.Completed("TrophyBoar") == 7); Equal(1.4f, state.Sacrifices.Bonus("run_speed_percent"));
            Check(state.Convert(100, .1f)); state = Restore(state); Check(state.Sacrifices.Receipts.Count == 1);
        }),
        ("Schema two rejects corrupt future invalid numeric counts and dangling reservations", () =>
        {
            foreach (string raw in new[] { "2|{}", "2|new format", "2|{\"Vampire\":true,\"Blood\":\"NaN\",\"Progression\":{}}", "2|null" })
                Check(VampireSaveData.Read(Data(raw), out _) == SaveReadResult.Invalid);
            Check(VampireSaveData.Read(Data("3|anything"), out _) == SaveReadResult.UnsupportedVersion);
            var state = new VampireState(true); state.Sacrifices.Counts["TrophyBoar"] = 11;
            Check(VampireSaveData.Read(Data(VampireSaveData.Serialize(state)), out _) == SaveReadResult.Invalid);
            state.Sacrifices.Counts.Clear(); state.Sacrifices.ActiveRitual = "missing";
            Check(VampireSaveData.Read(Data(VampireSaveData.Serialize(state)), out _) == SaveReadResult.Invalid);
        }),
        ("Every resistance adds percentage points after normal defense with an immunity floor", () =>
        {
            foreach (string type in SacrificeBonusRules.DamageTypes)
            {
                Check(SacrificeBonusRules.Stats.Contains("resist_" + type + "_percent"));
                Check(SacrificeBonusRules.Stats.Contains("damage_" + type + "_percent"));
                Equal(40, SacrificeBonusRules.Resist(100, 50, 10)); // mead + permanent = 60% total
                Equal(90, SacrificeBonusRules.Resist(100, 100, 10)); // mead expires
                Equal(140, SacrificeBonusRules.Resist(100, 150, 10)); // ordinary weakness
                Equal(0, SacrificeBonusRules.Resist(100, 0, 10)); // immunity
                Equal(0, SacrificeBonusRules.Resist(100, 5, 10));
            }
            Equal(1.5f, SacrificeBonusRules.Multiplier(50));
            Equal(1.5f, SacrificeBonusRules.JumpMultiplier(125));
            Equal(0, 0 * SacrificeBonusRules.Multiplier(25)); // typed damage never creates a component
        })
    };
    private static BloodAltarConfig Config() => BloodAltarConfigLoader.Parse(BloodAltarConfigLoader.DefaultYaml);
    private static BloodAltarState Offer(int count) => new()
    {
        RitualId = Guid.NewGuid().ToString("N"), WorldId = 1, AltarId = "1:2", Recipient = 3, RecipientName = "Vampire", Trophy = "TrophyBoar", CountKey = "TrophyBoar", Count = count,
        Currency = "Coins", GoldRequired = count * 50, Stat = "run_speed_percent", Reward = count * .2f, ConfigurationRevision = "frozen", Ritual = Config().Ritual
    };
    private static void Pay(SacrificeProgression p, BloodAltarState s)
    {
        Check(p.Reserve(s)); p.Receipts[s.RitualId].TrophyConsumed = true;
        p.Receipts[s.RitualId].Payments.Add(Guid.NewGuid().ToString("N"), s.GoldRequired);
    }
    private static void Complete(SacrificeProgression p, BloodAltarState s)
    { Pay(p, s); s.Stage = SacrificeStage.RewardPending; Check(p.Grant(s)); p.Finish(s.RitualId); }
    private static VampireState Restore(VampireState state)
    { Check(VampireSaveData.Read(Data(VampireSaveData.Serialize(state)), out var loaded) == SaveReadResult.Loaded); return loaded; }
    private static Dictionary<string, string> Data(string raw) => new() { [VampireSaveData.Key] = raw };
    private static void Check(bool value) { if (!value) throw new Exception("Assertion failed"); }
    private static void Equal(float expected, float actual) { if (Math.Abs(expected - actual) > .0001f) throw new Exception($"Expected {expected}, got {actual}"); }
    private static void Reject(Action action) { try { action(); } catch { return; } throw new Exception("Invalid configuration was accepted"); }
}
