using Vampirizm.Abilities;
using Vampirizm.Combat;
using Vampirizm.Core;

internal static class BloodRageCombatTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("Claw skill bonuses multiply the entire hit once and preserve triple secondary damage", () =>
        {
            // Ten baseline fist damage gives twenty-five claw damage before vampire skill bonuses.
            Equal(25, BloodRageCombatRules.Damage(10, false, 1, 1));
            Equal(75, BloodRageCombatRules.Damage(10, false, 100, 1));
            Equal(75, BloodRageCombatRules.Damage(10, false, 1, 100));
            Equal(100, BloodRageCombatRules.Damage(10, false, 50.5f, 50.5f));
            Equal(225, BloodRageCombatRules.Damage(10, false, 100, 100));
            Equal(675, BloodRageCombatRules.Damage(10, true, 100, 100));
            Equal(135, BloodRageCombatRules.Damage(0, false, 100, 100)); // Flat claw bonus scales too.
            Equal(25, BloodRageCombatRules.Damage(10, false, 0, 0));
        }),
        ("Primary swings keep the combo cadence with the authored rising rake", () =>
        {
            for (int phase = 0; phase < 4; ++phase)
            {
                float clip = phase == 3 ? 0.5f : 0.4f;
                float duration = BloodRageCombatRules.Duration(phase, clip);
                Equal(clip, duration * 1.125f);
            }
            Equal(0.4f / 1.125f, BloodRageCombatRules.Duration(2, 0.4f));
            Equal(0.65f, BloodRageCombatRules.Duration(4, 0.8f));
        }),
        ("Each primary has anticipation before damage and registers a skipped contact frame", () =>
        {
            // Source-clock seconds: three native impact events and the rising rake at mid-sweep.
            float[] impacts = { 0.18206f, 0.17684f, 0.152f, 0.17569f };
            for (int phase = 0; phase < 4; ++phase)
            {
                float duration = BloodRageCombatRules.Duration(phase, phase == 3 ? 0.5f : 0.4f);
                float windup = BloodRageCombatRules.TrailStart(phase) * duration;
                Check(!BloodRageCombatRules.InHitWindow(0f, windup, duration, phase));
                Check(BloodRageCombatRules.TrailEnd(phase) >= BloodRageCombatRules.HitWindowEnd(phase));
                float impact = impacts[phase] / BloodRageCombatRules.PrimaryAnimationSpeed;
                Check(BloodRageCombatRules.InHitWindow(impact - 0.001f, impact, duration, phase));
                Check(BloodRageCombatRules.InHitWindow(-1f, duration + 1f, duration, phase));
                float end = duration * BloodRageCombatRules.HitWindowEnd(phase);
                Check(!BloodRageCombatRules.InHitWindow(end + 0.001f, duration + 1f, duration, phase));
            }
        }),
        ("Close forward animal contact is accepted while hits behind the player are rejected", () =>
        {
            Check(BloodRageCombatRules.InForwardArc(0.2f, 0f));
            Check(BloodRageCombatRules.InForwardArc(1f, 0.7f));
            Check(BloodRageCombatRules.InForwardArc(1f, -0.7f));
            Check(!BloodRageCombatRules.InForwardArc(-0.2f, 0f));
            Check(!BloodRageCombatRules.InForwardArc(0.1f, 1f));
        }),
        ("Every new claw hit window is accepted by the victim clock including large world times", () =>
        {
            foreach (double now in new[] { 10d, 64000000000d })
            for (int phase = 0; phase <= 4; ++phase)
            {
                float duration = BloodRageCombatRules.Duration(phase, 1.2f);
                var ledger = new BloodRageAttackLedger();
                ledger.Begin(12, now);
                Check(ledger.Attack(12, 1, phase, duration, now, now));
                Check(ledger.CanHit(12, 1, phase, now + duration * BloodRageCombatRules.HitWindowStart(phase)));
                Check(ledger.CanHit(12, 1, phase, now + duration * BloodRageCombatRules.HitWindowEnd(phase)));
            }
        }),
        ("Hit stop pauses the attack clock for the vanilla freeze length and resumes in place", () =>
        {
            var stop = new BloodRageHitStop();
            float start = 100f;
            Equal(0f, stop.Advance(100f));
            Equal(0f, stop.Advance(100.1f));
            start += stop.Advance(100.2f);
            Equal(100f, start);
            stop.Begin(100.2d, 0.15f);
            Check(stop.Frozen(100.3d));
            start += stop.Advance(100.3f);
            Equal(100.1f, start);
            Equal(0f, 100.3f - start - 0.2f);
            start += stop.Advance(100.5f);
            Check(!stop.Frozen(100.5d));
            // Only the frozen part of a frame crossing the deadline is skipped.
            Equal(100.15f, start);
            Equal(0f, stop.Advance(100.6f));
            // A repeated hit restarts the pause; the previous frozen time is kept.
            stop.Begin(100.6d, 0.15f);
            start += stop.Advance(100.7f);
            Equal(100.25f, start);
            stop.Clear();
            Equal(0f, stop.Advance(100.9f));
            Equal(0f, stop.Advance(101f));
            stop.Begin(101d, float.NaN);
            Check(!stop.Frozen(101d));
            stop.Begin(101d, 5f);
            Check(!stop.Frozen(102.5d));
        }),
        ("Dash acquires mobs ahead during a jump without requiring downward camera aim", () =>
        {
            Check(BloodRageCombatRules.InDashCone(3f, 0f, 0f, 0.4f));
            Check(BloodRageCombatRules.InDashCone(3f, 0f, -3f, 0.4f));
            Check(BloodRageCombatRules.InDashCone(3f, 0f, 3f, 0.4f));
            Check(!BloodRageCombatRules.InDashCone(-3f, 0f, 0f, 0.4f));
            Check(!BloodRageCombatRules.InDashCone(0f, 3f, 0f, 0.4f));
            Check(BloodRageCombatRules.InDashCone(9f, 0f, 0f, 0.4f));
            Check(!BloodRageCombatRules.InDashCone(11f, 0f, 0f, 0.4f));
            Check(!BloodRageCombatRules.InDashCone(3f, 0f, -11f, 0.4f));
        }),
        ("Dash aim includes the mob body when its centre is just outside the cone", () =>
        {
            Check(!BloodRageCombatRules.InDashCone(3f, 1.3f, 0f, 0f));
            Check(BloodRageCombatRules.InDashCone(3f, 1.3f, 0f, 0.4f));
            Check(BloodRageCombatRules.InDashCone(3f, -1.3f, -2f, 0.4f));
            Check(!BloodRageCombatRules.InDashCone(3f, 2f, 0f, 0.4f));
        }),
        ("Primary combo orders four hands and resets after timeout or secondary", () =>
        {
            int phase = -1;
            foreach (int expected in new[] { 0, 1, 2, 3, 0, 1 })
            {
                phase = BloodRageCombatRules.NextPhase(phase, 0.1f);
                Check(phase == expected);
            }
            Check(BloodRageCombatRules.NextPhase(1, 0.66f) == 0);
            Check(BloodRageCombatRules.NextPhase(4, 0.1f) == 0);
            Check(BloodRageCombatRules.NextPhase(-1, 0f) == 0);
        }),
        ("Primary step is still during the wind-up, fastest on the impact beat and complete before recovery", () =>
        {
            Equal(0f, BloodRageStrikeRules.Travel(0f));
            Equal(0f, BloodRageStrikeRules.Travel(BloodRageStrikeRules.StepStart));
            Equal(1f, BloodRageStrikeRules.Travel(BloodRageStrikeRules.Settle));
            Equal(1f, BloodRageStrikeRules.Travel(1f));
            Check(BloodRageStrikeRules.Settle <= BloodRageCombatRules.HitEnd);
            Check(BloodRageStrikeRules.Impact > BloodRageCombatRules.HitStart && BloodRageStrikeRules.Impact < BloodRageCombatRules.HitEnd);
            float previous = 0f, peak = 0f, peakAt = 0f;
            for (int i = 1; i <= 1000; ++i)
            {
                float t = i / 1000f;
                float travel = BloodRageStrikeRules.Travel(t);
                Check(travel >= previous && travel <= 1f);
                previous = travel;
                float speed = BloodRageStrikeRules.Speed(t);
                Check(speed >= 0f);
                if (speed > peak) { peak = speed; peakAt = t; }
            }
            Check(Math.Abs(peakAt - BloodRageStrikeRules.Impact) < 0.002f);
            // Speed is continuous through the peak: the step does not jerk on the impact beat.
            Check(Math.Abs(BloodRageStrikeRules.Speed(BloodRageStrikeRules.Impact - 0.001f) - BloodRageStrikeRules.Speed(BloodRageStrikeRules.Impact + 0.001f)) < 0.2f);
            // Finite-difference derivative matches the analytic speed.
            foreach (float t in new[] { 0.15f, 0.25f, 0.4f, 0.5f })
                Check(Math.Abs((BloodRageStrikeRules.Travel(t + 0.0005f) - BloodRageStrikeRules.Travel(t - 0.0005f)) / 0.001f - BloodRageStrikeRules.Speed(t)) < 0.05f);
            // Each primary swing advances a real step: at least 0.4 m within a 0.6 s swing, peaking below
            // vanilla run speed (about 7 m/s) so the lunge reads as a stride, not a dash.
            for (int phase = 0; phase < 4; ++phase)
            {
                Check(BloodRageStrikeRules.StepDistance(phase) >= 0.5f && BloodRageStrikeRules.StepDistance(phase) <= 0.8f);
                float metresPerSecond = peak * BloodRageStrikeRules.StepDistance(phase) / 0.6f;
                Check(metresPerSecond > 3f && metresPerSecond < 6f);
            }
            Equal(0f, BloodRageStrikeRules.Travel(float.NaN));
        }),
        ("Primary strike pose loads away from the sweep, snaps through it and relaxes by the end", () =>
        {
            for (int phase = 0; phase < 4; ++phase)
            {
                int side = BloodRageStrikeRules.StrikeSide(phase);
                Check(side == (phase == 1 ? -1 : phase == 3 ? 0 : 1));
                Check(BloodRageStrikeRules.LeadSide(phase) == -BloodRageStrikeRules.LeadSide(phase + 1));
                StrikePose rest = BloodRageStrikeRules.Pose(phase, 0f), end = BloodRageStrikeRules.Pose(phase, 1f);
                foreach (StrikePose pose in new[] { rest, end })
                {
                    Equal(0f, BloodRageStrikeRules.TotalYaw(pose));
                    Equal(0f, pose.HipsPitch); Equal(0f, pose.HipsRoll); Equal(0f, pose.LeadKneeBend);
                    Equal(0f, pose.RightShoulderYaw); Equal(0f, pose.LeftShoulderYaw); Equal(0f, pose.HeadYaw);
                }
                StrikePose wound = BloodRageStrikeRules.Pose(phase, BloodRageStrikeRules.WindUpEnd);
                StrikePose through = BloodRageStrikeRules.Pose(phase, BloodRageStrikeRules.FollowThroughEnd);
                if (side != 0)
                {
                    // Right-hand sweeps travel right to left: the torso winds right (+yaw) and swings left.
                    Check(Math.Sign(BloodRageStrikeRules.TotalYaw(wound)) == side);
                    Check(Math.Sign(BloodRageStrikeRules.TotalYaw(through)) == -side);
                    Check(Math.Abs(BloodRageStrikeRules.TotalYaw(through)) >= 35f);
                    // Hips lead the chain; every segment twists the same way.
                    Check(Math.Sign(wound.HipsYaw) == Math.Sign(wound.ChestYaw) && Math.Sign(wound.SpineYaw) == Math.Sign(wound.Spine1Yaw));
                    // The striking shoulder comes forward through the strike, further than the other one.
                    float strikeYaw = side > 0 ? through.RightShoulderYaw : through.LeftShoulderYaw;
                    float otherYaw = side > 0 ? through.LeftShoulderYaw : through.RightShoulderYaw;
                    Check(Math.Sign(strikeYaw) == -side && Math.Abs(strikeYaw) > Math.Abs(otherYaw));
                    // The head undoes most, not all, of the twist so the eyes stay on the target.
                    float counter = through.NeckYaw + through.HeadYaw;
                    Check(Math.Sign(counter) == -Math.Sign(BloodRageStrikeRules.TotalYaw(through)));
                    Check(Math.Abs(counter) < Math.Abs(BloodRageStrikeRules.TotalYaw(through)));
                }
                else
                {
                    Equal(0f, BloodRageStrikeRules.TotalYaw(through));
                    Check(through.HipsPitch + through.ChestPitch > 10f);
                }
                // Weight shifts from the rear foot to the lead foot across the strike.
                int lead = BloodRageStrikeRules.LeadSide(phase);
                Check(Math.Sign(wound.HipsRoll) == lead && Math.Sign(through.HipsRoll) == -lead);
                // Impact beat: lead knee plants deeper than the rear knee, thighs undo the pelvis twist.
                StrikePose impact = BloodRageStrikeRules.Pose(phase, BloodRageStrikeRules.DipCentre(phase));
                Check(impact.LeadKneeBend > impact.RearKneeBend && impact.LeadKneeBend > 10f);
                Check(impact.LeadThighPitch < 0f && impact.RearThighPitch > 0f);
                Equal(-impact.HipsYaw, impact.ThighCounterYaw);
                Equal(-impact.HipsPitch, impact.ThighCounterPitch);
                Equal(0f, BloodRageStrikeRules.Dip(phase, BloodRageStrikeRules.DipCentre(phase) + 0.3f));
                Equal(1f, BloodRageStrikeRules.Dip(phase, BloodRageStrikeRules.DipCentre(phase)));
            }
            // Drive is continuous across its segments and does not throw the torso past the hands.
            float previous = BloodRageStrikeRules.Drive(0f), max = 0f;
            for (int i = 1; i <= 1000; ++i)
            {
                float drive = BloodRageStrikeRules.Drive(i / 1000f);
                Check(Math.Abs(drive - previous) < 0.05f);
                previous = drive;
                max = Math.Max(max, drive);
            }
            Equal(1f, max);
            Equal(-1f, BloodRageStrikeRules.Drive(BloodRageStrikeRules.WindUpEnd));
            Equal(1f, BloodRageStrikeRules.Drive(BloodRageStrikeRules.FollowThroughEnd));
            // The chest and claws cross the strike line together; the hips lead them slightly.
            Check(BloodRageStrikeRules.FollowThroughEnd > BloodRageStrikeRules.Impact);
            for (int i = 0; i <= 100; ++i)
            {
                float t = BloodRageCombatRules.HitStart + (BloodRageStrikeRules.FollowThroughEnd - BloodRageCombatRules.HitStart) * i / 100f;
                Equal(2f * BloodRageStrikeRules.Sweep(t) - 1f, BloodRageStrikeRules.Drive(t));
                StrikePose pose = BloodRageStrikeRules.Pose(0, t);
                Check(pose.HipsYaw / 18f <= pose.ChestYaw / 12f + 0.0001f);
            }
        }),
        ("Primary weight transfer stays inside the capsule and blends back to rest", () =>
        {
            for (int phase = 0; phase < 4; ++phase)
            {
                Equal(0f, BloodRageStrikeRules.PoseWeight(0f));
                Equal(0f, BloodRageStrikeRules.PoseWeight(1f));
                Equal(1f, BloodRageStrikeRules.PoseWeight(BloodRageCombatRules.HitStart));
                Equal(1f, BloodRageStrikeRules.PoseWeight(BloodRageCombatRules.HitEnd));
                foreach (float t in new[] { 0f, 1f })
                {
                    StrikePose rest = BloodRageStrikeRules.Pose(phase, t);
                    Equal(0f, rest.HipsSide); Equal(0f, rest.HipsDrop);
                }
                for (int i = 0; i <= 100; ++i)
                {
                    StrikePose pose = BloodRageStrikeRules.Pose(phase, i / 100f);
                    Check(Math.Abs(pose.HipsSide) <= 0.0451f);
                    Check(pose.HipsDrop <= 0f && pose.HipsDrop >= -0.1001f);
                }
                Check(BloodRageStrikeRules.Pose(phase, BloodRageStrikeRules.DipCentre(phase)).HipsDrop < -0.05f);
            }
        }),
        ("Claw sweep accelerates through contact without reversing or escaping the hit window", () =>
        {
            float start = BloodRageCombatRules.HitStart, end = BloodRageStrikeRules.FollowThroughEnd;
            Equal(0f, BloodRageStrikeRules.Sweep(start));
            Equal(1f, BloodRageStrikeRules.Sweep(end));
            float last = 0f;
            for (int i = 0; i <= 1000; i++)
            {
                float value = BloodRageStrikeRules.Sweep(i / 1000f);
                Check(float.IsFinite(value) && value >= last - 0.00001f && value >= 0f && value <= 1.00001f);
                last = value;
            }
            float early = BloodRageStrikeRules.Sweep(start + (end - start) * 0.1f);
            float middle = BloodRageStrikeRules.Sweep(start + (end - start) * 0.55f)
                - BloodRageStrikeRules.Sweep(start + (end - start) * 0.45f);
            Check(middle > early * 5f);
        }),
        ("Rage wings and glow follow every attack including the delayed secondary rake", () =>
        {
            for (int phase = 0; phase <= BloodRageCombatRules.Secondary; phase++)
            {
                float start = BloodRageCombatRules.HitWindowStart(phase);
                Check(BloodRagePresentationRules.WingStroke(phase, start) < 0f);
                Equal(0f, BloodRagePresentationRules.Accent(phase, start));
                float end = phase == BloodRageCombatRules.Secondary
                    ? BloodRageCombatRules.SecondaryRakeEnd : BloodRageCombatRules.HitWindowEnd(phase);
                Check(BloodRagePresentationRules.WingStroke(phase, end) > 0.9f);
                Check(BloodRagePresentationRules.Accent(phase, end) > 0.9f);
                foreach (float t in new[] { -1f, 0f, 1f, 2f, float.NaN })
                {
                    Equal(0f, BloodRagePresentationRules.WingStroke(phase, t));
                    Equal(0f, BloodRagePresentationRules.Accent(phase, t));
                }
                float previous = 0f;
                for (int i = 0; i <= 1000; i++)
                {
                    float t = i / 1000f;
                    float wing = BloodRagePresentationRules.WingStroke(phase, t);
                    float glow = BloodRagePresentationRules.Accent(phase, t);
                    Check(float.IsFinite(wing) && wing >= -0.351f && wing <= 1f);
                    Check(Math.Abs(wing - previous) < 0.04f);
                    Check(float.IsFinite(glow) && glow >= 0f && glow <= 1f);
                    previous = wing;
                }
            }
        }),
        ("Transformation holds its coil until the burst and fully releases its pose", () =>
        {
            Equal(0f, BloodRagePresentationRules.ActivationWeight(0f));
            Equal(0f, BloodRagePresentationRules.Release(BloodRagePresentationRules.ReleaseAt));
            Check(BloodRagePresentationRules.ActivationWeight(BloodRagePresentationRules.ReleaseAt) > 0.99f);
            Equal(1f, BloodRagePresentationRules.Release(0.5f));
            Equal(0f, BloodRagePresentationRules.ActivationWeight(BloodRagePresentationRules.ActivationDuration));
            Equal(0f, BloodRagePresentationRules.ActivationWeight(100f));
            for (int i = 0; i <= 150; i++)
            {
                float weight = BloodRagePresentationRules.ActivationWeight(i / 100f);
                Check(float.IsFinite(weight) && weight >= 0f && weight <= 1f);
            }
        }),
        ("Lunge release preserves falling momentum and removes artificial upward propulsion", () =>
        {
            Equal(5.6f, BloodRageCombatRules.ReleaseVerticalVelocity(8f, 0.24f, -10f, 16f));
            Equal(-22.4f, BloodRageCombatRules.ReleaseVerticalVelocity(-20f, 0.24f, -10f, 0f));
            Equal(-30f, BloodRageCombatRules.ReleaseVerticalVelocity(-20f, 0.24f, -10f, -30f));
        }),
        ("Hit scheduling catches skipped windows and stops after recovery", () =>
        {
            Check(!BloodRageCombatRules.InHitWindow(-1f, 0.1f, 1f));
            Check(!BloodRageCombatRules.InHitWindow(0.1f, 0.35f, 1f));
            Check(BloodRageCombatRules.InHitWindow(0.35f, 0.45f, 1f));
            Check(BloodRageCombatRules.InHitWindow(0.1f, 1.5f, 1f));
            Check(!BloodRageCombatRules.InHitWindow(0.9f, 1.5f, 1f));
        }),
        ("Secondary only hits during the dash and downward swing, including skipped frames", () =>
        {
            float duration = BloodRageCombatRules.SecondaryDuration;
            int phase = BloodRageCombatRules.Secondary;
            float dash = BloodRageCombatRules.SecondaryDashAt, end = BloodRageCombatRules.SecondaryDashAt + BloodRageCombatRules.LungeDuration;
            Check(!BloodRageCombatRules.InHitWindow(-1f, dash - 0.03f, duration, phase));
            Check(!BloodRageCombatRules.InHitWindow(dash - 0.08f, dash - 0.01f, duration, phase));
            Check(BloodRageCombatRules.InHitWindow(dash - 0.01f, dash + 0.01f, duration, phase));
            Check(BloodRageCombatRules.InHitWindow(end - 0.08f, end - 0.01f, duration, phase));
            Check(!BloodRageCombatRules.InHitWindow(end + 0.01f, end + 0.12f, duration, phase));
            Check(BloodRageCombatRules.InHitWindow(0.1f, 0.7f, duration, phase));
            // Primary contact still starts earlier, without waiting for a hop.
            Check(BloodRageCombatRules.InHitWindow(0.1f, 0.15f, BloodRageCombatRules.Duration(0, 0.4f), 0));
        }),
        ("Secondary dash reaches further than aim assist never exceeds and the rake snaps inside the hit window", () =>
        {
            Check(BloodRageCombatRules.LungeDistance >= 6f);
            Check(BloodRageCombatRules.LungeDistance <= BloodRageCombatRules.TargetRange);
            // Fast rake: finishes before the dash ends and well inside the hit window, leaving recovery time.
            Check(BloodRageCombatRules.SecondaryRakeEnd > BloodRageCombatRules.HitWindowStart(BloodRageCombatRules.Secondary));
            Check(BloodRageCombatRules.SecondaryRakeEnd < BloodRageCombatRules.SecondarySwingEnd);
            Check(BloodRageCombatRules.SecondarySwingEnd < 0.8f);
            Check(BloodRageCombatRules.SecondaryHopAt < BloodRageCombatRules.SecondaryDashAt);
        }),
        ("Multiple targets award blood and experience only once per swing", () =>
        {
            var rewards = new BloodRageRewards();
            rewards.Reset(12);
            rewards.Open(1, 0);
            rewards.Expect(1, "non-donor", 8);
            rewards.Expect(1, "donor-a", 9);
            rewards.Expect(1, "donor-b", 10);
            Check(!rewards.Confirm(12, 1, "non-donor", 8, 1, false, out bool xp) && xp);
            Check(rewards.Confirm(12, 1, "donor-a", 9, 1, true, out xp) && !xp);
            Check(!rewards.Confirm(12, 1, "donor-a", 9, 1, true, out xp) && !xp);
            Check(!rewards.Confirm(12, 1, "donor-b", 10, 1, true, out xp) && !xp);
        }),
        ("Confirmed donor splashes are capped per swing and duplicates cannot replay them", () =>
        {
            var rewards = new BloodRageRewards();
            rewards.Reset(12); rewards.Open(1, 0);
            int splashes = 0, blood = 0;
            for (int i = 0; i < 8; ++i)
            {
                string target = "donor-" + i;
                rewards.Expect(1, target, 9);
                if (rewards.Confirm(12, 1, target, 9, 1, true, out _, out bool splash)) blood++;
                if (splash) splashes++;
                Check(!rewards.Confirm(12, 1, target, 9, 1, true, out _, out splash) && !splash);
            }
            Check(blood == 1 && splashes == 4);
        }),
        ("Four confirmed donor combo steps grant twenty blood with capacity clamp", () =>
        {
            var rewards = new BloodRageRewards();
            rewards.Reset(12);
            var blood = new VampireState(true, 0);
            for (int seq = 1; seq <= 4; ++seq)
            {
                rewards.Open(seq, 0); rewards.Expect(seq, "donor", 9);
                if (rewards.Confirm(12, seq, "donor", 9, 1, true, out _)) blood.AddBlood(BloodRageCombatRules.Reward, 100);
            }
            Equal(20, blood.Blood);
            blood = new VampireState(true, 98);
            Equal(2, blood.AddBlood(BloodRageCombatRules.Reward, 100));
        }),
        ("Rewards reject forged owners, unknown targets, expired replies and old sessions", () =>
        {
            var rewards = new BloodRageRewards();
            rewards.Reset(12); rewards.Open(1, 0); rewards.Expect(1, "donor", 9);
            Check(!rewards.Confirm(12, 1, "donor", 99, 1, true, out bool xp) && !xp);
            Check(!rewards.Confirm(12, 1, "other", 9, 1, true, out xp) && !xp);
            Check(!rewards.Confirm(13, 1, "donor", 9, 1, true, out xp) && !xp);
            Check(!rewards.Confirm(12, 2, "donor", 9, 1, true, out xp) && !xp);
            Check(!rewards.Confirm(12, 1, "donor", 9, 5.01f, true, out xp) && !xp);
            rewards.Reset(13); rewards.Open(1, 6); rewards.Expect(1, "donor", 9);
            Check(!rewards.Confirm(12, 1, "donor", 9, 7, true, out xp) && !xp);
            Check(rewards.Confirm(13, 1, "donor", 9, 7, true, out xp) && xp);
            rewards.Reset(0);
            Check(!rewards.Confirm(13, 1, "donor", 9, 7, true, out xp) && !xp);
        }),
        ("Owner accepts only live sequenced attacks within their hit timing", () =>
        {
            var ledger = new BloodRageAttackLedger();
            ledger.Begin(12, 100);
            Check(ledger.Attack(12, 1, 0, 0.64f, 100, 100));
            Check(!ledger.CanHit(12, 1, 0, 100));
            Check(ledger.CanHit(12, 1, 0, 100.3));
            Check(!ledger.CanHit(12, 1, 1, 100.3));
            Check(!ledger.CanHit(13, 1, 0, 100.3));
            Check(!ledger.CanHit(12, 1, 0, 104));
            Check(!ledger.Attack(12, 1, 0, 0.64f, 100, 100));
            Check(!ledger.Attack(12, 2, 1, 0.64f, 100.2, 100.2));
            Check(ledger.Attack(12, 2, 1, 0.64f, 100.64, 100.64));
            Check(!ledger.Attack(12, 3, 2, float.NaN, 101.3, 101.3));
            Check(!ledger.Attack(12, 3, 2, 0.64f, double.NaN, 101.3));
            ledger.Begin(0, 101.3);
            Check(!ledger.CanHit(12, 2, 1, 101.4));
        }),
        ("Missed and interrupted secondaries retain the one-second cooldown", () =>
        {
            var ledger = new BloodRageAttackLedger();
            ledger.Begin(12, 0);
            Check(ledger.Attack(12, 1, 4, BloodRageCombatRules.SecondaryDuration, 0, 0));
            Check(ledger.Cancel(12, 1, 0.2));
            Check(!ledger.CanHit(12, 1, 4, 0.4));
            Check(ledger.Attack(12, 2, 0, 0.64f, 0.2, 0.2));
            Check(!ledger.Attack(12, 3, 4, 1.1f, 0.9, 0.9));
            Check(ledger.Attack(12, 3, 4, 1.1f, 1, 1));
        }),
        ("Secondary cooldown scales with the owner's attack clock", () =>
        {
            var ledger = new BloodRageAttackLedger();
            ledger.Begin(12, 0);
            float duration = BloodRageCombatRules.SecondaryDuration / 0.5f;
            Check(ledger.Attack(12, 1, 4, duration, 0, 0));
            Check(!ledger.Attack(12, 2, 4, duration, 1.9, 1.9));
            Check(ledger.Attack(12, 2, 4, duration, 2, 2));
        }),
        ("Late join sessions retain their original expiry and duplicate begin does not reset attacks", () =>
        {
            var ledger = new BloodRageAttackLedger();
            ledger.Begin(12, 0);
            Check(ledger.Attack(12, 20, 1, 0.64f, 40, 40));
            ledger.Begin(12, 41);
            Check(!ledger.Attack(12, 20, 1, 0.64f, 41, 41));
            Check(!ledger.Attack(12, 21, 1, 0.64f, 93, 93));
        }),
        ("Victim deduplication covers both hands and survives attack-session changes", () =>
        {
            var ledger = new BloodRageAttackLedger();
            Check(ledger.AcceptVictim("attacker", 12, 1, 0));
            Check(!ledger.AcceptVictim("attacker", 12, 1, 1));
            ledger.Begin(77, 1);
            Check(!ledger.AcceptVictim("attacker", 12, 1, 1));
            Check(ledger.AcceptVictim("attacker", 12, 2, 1));
            Check(ledger.AcceptVictim("other-attacker", 12, 1, 1));
        })
    };
    private static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
    private static void Equal(float expected, float actual) => Check(Math.Abs(expected - actual) < 0.0001f);
}
