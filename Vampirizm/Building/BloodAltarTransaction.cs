#nullable disable
using System;

namespace Vampirizm.Building
{
    public static class BloodAltarTransaction
    {
        public const float StartDelaySeconds = 1f;

        public static bool BeginPayment(BloodAltarState s, string operation, int amount)
        {
            if (s == null || s.Stage != SacrificeStage.AwaitingGold || s.Operation != null || amount < 1 ||
                amount > s.GoldRequired - s.GoldPaid || !Guid.TryParseExact(operation, "N", out _)) return false;
            s.Operation = operation; s.Payment = amount; s.Revision++;
            return true;
        }
        public static bool ConfirmConsumption(BloodAltarState s, string operation, int revision, bool consumed, bool recovery, out bool clear)
        {
            clear = false;
            if (s == null || s.Operation == null || s.Operation != operation || s.Revision != revision ||
                (s.Stage != SacrificeStage.Preparing && s.Stage != SacrificeStage.AwaitingGold)) return false;
            if (!consumed && s.Stage == SacrificeStage.Preparing) { clear = true; return true; }
            if (consumed && s.Stage == SacrificeStage.AwaitingGold) s.GoldPaid += s.Payment;
            s.Stage = recovery ? SacrificeStage.Refunding : s.GoldPaid == s.GoldRequired ? SacrificeStage.AwaitingBlood : SacrificeStage.AwaitingGold;
            s.Payment = 0; s.Operation = null; s.Revision++;
            return true;
        }
        public static bool BeginRefund(BloodAltarState s)
        {
            if (s == null || s.Operation != null || (s.Stage != SacrificeStage.AwaitingGold && s.Stage != SacrificeStage.AwaitingBlood)) return false;
            s.Stage = SacrificeStage.Refunding; s.Revision++;
            return true;
        }
        public static bool CommitDeath(BloodAltarState s, string victim, double time)
        {
            if (s == null || s.Stage != SacrificeStage.AwaitingBlood || s.Operation != null || s.GoldPaid != s.GoldRequired || string.IsNullOrEmpty(victim) ||
                double.IsNaN(time) || double.IsInfinity(time) || time < 0) return false;
            s.Victim = victim; s.StartedAt = time + StartDelaySeconds; s.Stage = SacrificeStage.RitualPlaying; s.Revision++;
            return true;
        }
        public static bool BeginRewardDelivery(BloodAltarState s, double now)
        {
            if (s == null || s.Stage != SacrificeStage.RitualPlaying || now - s.StartedAt < s.Ritual.StrikeAt) return false;
            s.Stage = SacrificeStage.RewardPending; s.Revision++;
            return true;
        }
        public static bool AcknowledgeDelivery(BloodAltarState s, int revision)
        {
            if (s == null || s.Revision != revision || (s.Stage != SacrificeStage.RewardPending && s.Stage != SacrificeStage.Refunding)) return false;
            s.Stage = SacrificeStage.Complete; s.Revision++;
            return true;
        }
    }
}
