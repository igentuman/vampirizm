using System;

namespace Vampirizm.Abilities
{
    // Timeline (fractions of the swing; the hit window is 20–55%):
    //   0.00–0.18 wind-up: torso loads toward the striking hand, weight on the rear foot, no travel.
    //   0.20–0.48 strike: pelvis leads the spine into the same sweep as the claws, the step accelerates.
    //   0.30       impact beat: peak step speed, lead foot planted, knees and shoulder dip.
    //   0.48–0.55 follow-through: the body holds past the strike line while the step decelerates to rest.
    //   0.55–1.00 recovery: everything relaxes into locomotion.
    public static class BloodRageStrikeRules
    {
        public const float WindUpEnd = 0.18f, Impact = 0.3f, FollowThroughEnd = 0.48f, Settle = BloodRageCombatRules.HitEnd;
        public const float StepStart = 0.08f;
        // Half-width of the plant/dip bell in swing fractions: about 0.17 s each side at a 0.6 s swing.
        private const float DipWidth = 0.28f;

        public static float StepDistance(int phase) => phase == 3 ? 0.75f : 0.6f;

        public static int StrikeSide(int phase) => phase == 1 ? -1 : phase == 3 ? 0 : 1;

        public static int LeadSide(int phase) => phase % 2 == 0 ? -1 : 1;

        public static float Travel(float t)
        {
            if (float.IsNaN(t) || t <= StepStart) return 0f;
            if (t >= Settle) return 1f;
            float peakShare = (Impact - StepStart) / (Settle - StepStart);
            if (t < Impact)
            {
                float u = (t - StepStart) / (Impact - StepStart);
                return peakShare * u * u;
            }
            float v = (t - Impact) / (Settle - Impact);
            return peakShare + (1f - peakShare) * (1f - (1f - v) * (1f - v));
        }

        public static float Speed(float t)
        {
            if (float.IsNaN(t) || t <= StepStart || t >= Settle) return 0f;
            float peakShare = (Impact - StepStart) / (Settle - StepStart);
            if (t < Impact) return 2f * peakShare * (t - StepStart) / ((Impact - StepStart) * (Impact - StepStart));
            return 2f * (1f - peakShare) * (1f - (t - Impact) / (Settle - Impact)) / (Settle - Impact);
        }

        public static float PoseWeight(float t)
            => SmoothStep(t / 0.06f) * (1f - SmoothStep((t - Settle) / (1f - Settle)));

        public static float Sweep(float t)
        {
            float x = Math.Max(0f, Math.Min(1f, (t - BloodRageCombatRules.HitStart) / (FollowThroughEnd - BloodRageCombatRules.HitStart)));
            return x * x * x * (10f + x * (-15f + 6f * x));
        }

        public static float Drive(float t)
        {
            if (float.IsNaN(t) || t <= 0f || t >= 1f) return 0f;
            if (t < WindUpEnd) return -SmoothStep(t / WindUpEnd);
            if (t < FollowThroughEnd) return -1f + 2f * Sweep(t);
            if (t < Settle) return 1f - 0.3f * SmoothStep((t - FollowThroughEnd) / (Settle - FollowThroughEnd));
            return 0.7f * (1f - SmoothStep((t - Settle) / (1f - Settle)));
        }

        public static float Dip(int phase, float t)
        {
            if (float.IsNaN(t) || t <= 0f) return 0f;
            float x = (t - DipCentre(phase)) / DipWidth;
            if (x <= -1f || x >= 1f) return 0f;
            float bell = 1f - x * x;
            return bell * bell * Math.Min(1f, t / 0.08f);
        }

        public static float DipCentre(int phase) => phase == 2 ? WindUpEnd : Impact;

        public static float LeanAmplitude(int phase) => phase == 3 ? 28f : phase == 2 ? -9f : 12f;

        public static StrikePose Pose(int phase, float t)
        {
            float d = Drive(t), dip = Dip(phase, t);
            int side = StrikeSide(phase), lead = LeadSide(phase);
            float lean = LeanAmplitude(phase);
            var pose = new StrikePose { Side = side, Lead = lead };
            float leadTime = 0.03f * SmoothStep(t / WindUpEnd) * (1f - SmoothStep((t - Impact) / (FollowThroughEnd - Impact)));
            pose.HipsYaw = -Drive(t + leadTime) * side * 18f;
            pose.SpineYaw = -Drive(t + leadTime * 0.67f) * side * 14f;
            pose.Spine1Yaw = -Drive(t + leadTime * 0.33f) * side * 14f;
            pose.ChestYaw = -d * side * 12f;
            pose.HipsPitch = d * lean * 0.35f + dip * 4f;
            pose.SpinePitch = d * lean * 0.2f + dip * 1f;
            pose.Spine1Pitch = d * lean * 0.2f + dip * 1f;
            pose.ChestPitch = d * lean * 0.25f + dip * 3f;
            pose.HipsRoll = -d * lead * 4f;
            pose.HipsSide = d * lead * 0.045f;
            pose.HipsDrop = -dip * (phase == 3 ? 0.095f : 0.08f);
            if (side == 0)
            {
                pose.RightShoulderRoll = -dip * 12f;
                pose.LeftShoulderRoll = dip * 12f;
            }
            else
            {
                float strike = -d * side * 18f, other = -d * side * 6f;
                pose.RightShoulderYaw = side > 0 ? strike : other;
                pose.LeftShoulderYaw = side < 0 ? strike : other;
                pose.RightShoulderRoll = side > 0 ? -dip * 8f : -dip * 2f;
                pose.LeftShoulderRoll = side < 0 ? dip * 8f : dip * 2f;
            }
            float totalYaw = pose.HipsYaw + pose.SpineYaw + pose.Spine1Yaw + pose.ChestYaw;
            float totalPitch = pose.HipsPitch + pose.SpinePitch + pose.Spine1Pitch + pose.ChestPitch;
            pose.NeckYaw = -0.3f * totalYaw;
            pose.HeadYaw = -0.45f * totalYaw;
            pose.HeadPitch = -0.3f * totalPitch;
            pose.ThighCounterYaw = -pose.HipsYaw;
            pose.ThighCounterPitch = -pose.HipsPitch;
            pose.LeadThighPitch = -dip * 8f - dip * 2f;
            pose.LeadKneeBend = dip * 12f + dip * 4f;
            pose.RearThighPitch = dip * 6f - dip * 2f;
            pose.RearKneeBend = dip * 4f + dip * 4f;
            return pose;
        }

        public static void ClawDirection(int phase, out float up, out float forward)
        {
            up = phase == 3 ? -0.6f : phase == 2 ? 0.2f : -0.25f;
            forward = 1f;
        }

        public static float TotalYaw(StrikePose pose) => pose.HipsYaw + pose.SpineYaw + pose.Spine1Yaw + pose.ChestYaw;

        private static float SmoothStep(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }

    }

    public struct StrikePose
    {
        public int Side, Lead;
        public float HipsYaw, HipsPitch, HipsRoll;
        public float HipsSide, HipsDrop;
        public float SpineYaw, SpinePitch, Spine1Yaw, Spine1Pitch, ChestYaw, ChestPitch;
        public float RightShoulderYaw, RightShoulderRoll, LeftShoulderYaw, LeftShoulderRoll;
        public float NeckYaw, HeadYaw, HeadPitch;
        public float ThighCounterYaw, ThighCounterPitch;
        public float LeadThighPitch, LeadKneeBend, RearThighPitch, RearKneeBend;
    }
}
