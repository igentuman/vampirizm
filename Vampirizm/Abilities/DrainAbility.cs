using HarmonyLib;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Feeding;
using Vampirizm.Networking;
using Vampirizm.Skills;

namespace Vampirizm.Abilities
{
    internal sealed class DrainAbility
    {
        private const float RangeTolerance = 0.75f;
        private const float BatBiteReach = 1f;
        private const float SignificantHitFraction = 0.1f;
        private static readonly int SightMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "blocker");
        private static readonly AccessTools.FieldRef<Character, Vector3> LookDir = AccessTools.FieldRefAccess<Character, Vector3>("m_lookDir");
        private static readonly System.Action<Player> StopEmote =
            AccessTools.MethodDelegate<System.Action<Player>>(AccessTools.Method(typeof(Player), "StopEmote"));
        private static readonly AccessTools.FieldRef<Character, Animator> AnimatorRef = AccessTools.FieldRefAccess<Character, Animator>("m_animator");

        private readonly Player _player;
        private readonly ZNetView _view;
        private readonly VampireController _controller;
        private readonly DrainTracker _tracker = new DrainTracker();
        private readonly DrainApproach _approach;
        private Character _batApproachTarget;
        private Character _target;
        private bool _active;
        private bool _emote;
        private float _emoteSpeed;
        private bool _draining;
        private float _started;
        private float _nextTick;
        private float _sentAt;
        private float _cooldownUntil;
        private float _lastHealth;

        internal DrainAbility(Player player, VampireController controller)
        {
            _player = player;
            _view = player.GetComponent<ZNetView>();
            _controller = controller;
            _approach = new DrainApproach(player);
        }

        internal bool Active => _active || _approach.Active || _batApproachTarget != null;

        internal void Input(bool pressed)
        {
            if (pressed && !Active) TryStart();
        }

        private void TryStart()
        {
            var settings = Plugin.Instance.Settings;
            if (Time.time < _cooldownUntil)
            {
                _player.Message(MessageHud.MessageType.TopLeft, "$vampirizm_bite_cooldown");
                return;
            }
            if (!CanBite()) return;
            bool batForm = _controller.BatForm.Active;
            float range = batForm ? DrainRules.BatRange : settings.BiteRange.Value;
            Character target = FindTarget(range, batForm);
            if (target == null)
            {
                _player.Message(MessageHud.MessageType.Center, "$vampirizm_bite_no_target");
                return;
            }
            if (!(target is Player) && BloodRules.IsFull(_controller.State.Blood, _controller.Capacity))
            {
                _player.Message(MessageHud.MessageType.Center, "$vampirizm_blood_full");
                return;
            }

            _approach.Begin(target, batForm);
            if (batForm) _batApproachTarget = target;
            else StartBite(target);
        }

        private bool CanBite()
            => _controller.CanChange && !_controller.Dash.Active && !_player.InAttack() && !_player.InDodge() &&
               !_player.IsKnockedBack() && !_player.IsAttached() && !_player.IsStaggering() && !_player.IsTeleporting();

        private void StartBite(Character target)
        {
            var settings = Plugin.Instance.Settings;
            if (target is Player human)
            {
                DrainNetwork.RequestBite(human, _player.GetZDOID(), _player.GetPlayerName());
                PlayAnimation();
                _cooldownUntil = Time.time + settings.BiteCooldown.Value;
                return;
            }
            _target = target;
            _active = true;
            _draining = true;
            _emoteSpeed = 0f;
            _tracker.Start(Random.Range(1, int.MaxValue));
            _started = Time.time;
            _nextTick = Time.time;
            _lastHealth = _player.GetHealth();
            VampireNetwork.SetDrinkTarget(_view, target.GetZDOID());
            string emote = settings.BiteEmote.Value.Trim().ToLowerInvariant();
            _emote = emote.Length > 0 && !_controller.BatForm.Active && _player.StartEmote(emote, IsOneShot(emote));
            if (!_emote) PlayAnimation();
        }

        internal void Update()
        {
            if (!_controller.IsActiveVampire || !_controller.CanChange) _approach.End();
            _approach.Update();
            if (_batApproachTarget != null && !_approach.Active)
            {
                Character target = _batApproachTarget;
                _batApproachTarget = null;
                if (_controller.IsActiveVampire && _controller.BatForm.Active && !_player.IsSwimming() && CanBite())
                {
                    if (IsCandidate(target, BatBiteReach, out _)) StartBite(target);
                    else _player.Message(MessageHud.MessageType.Center, "$vampirizm_bite_escaped");
                }
            }
            if (!_active) return;
            string reason = InterruptReason();
            if (reason != null)
            {
                End(reason);
                return;
            }
            FaceTarget();
            UpdateEmoteSpeed();
            var settings = Plugin.Instance.Settings;
            if (!_draining)
            {
                if (Time.time - _started > settings.BiteMaxDuration.Value) End("");
                return;
            }
            float interval = settings.BiteInterval.Value;
            if (_tracker.Awaiting)
            {
                if (Time.time - _sentAt > DrainNetwork.Timeout(interval)) StopDraining("$vampirizm_bite_lost");
                return;
            }
            if (Time.time < _nextTick) return;
            _sentAt = Time.time;
            DrainNetwork.RequestDrain(_target, _player, _tracker.Session, _tracker.Next());
        }

        internal void OnResult(int session, int tick, DrainStatus status, float blood, bool xpAllowed, bool died)
        {
            if (!_active || !_tracker.Confirm(session, tick)) return;
            if (status == DrainStatus.Expired || status == DrainStatus.Stale)
            {
                StopDraining(null);
                return;
            }
            if (status != DrainStatus.Ok)
            {
                End(StatusMessage(status));
                return;
            }
            var settings = Plugin.Instance.Settings;
            float accepted = _controller.AddBlood(blood);
            float xp = DrainRules.Experience(accepted, settings.XpPerBlood.Value, xpAllowed);
            if (xp > 0f) _player.RaiseSkill(VampirismSkill.Type, xp);
            if (!_emote && tick > DrainRules.ClaimTick) PlayAnimation();
            float duration = settings.BiteMaxDuration.Value;
            float interval = settings.BiteInterval.Value;
            if (died) End("$vampirizm_bite_victim_died");
            else if (BloodRules.IsFull(_controller.State.Blood, _controller.Capacity)) StopDraining("$vampirizm_blood_full");
            else if (tick >= DrainRules.SessionTicks(duration, interval)) StopDraining(null);
            else _nextTick = _started + DrainRules.TickOffset(tick + 1, duration, interval);
        }

        private void StopDraining(string message)
        {
            _draining = false;
            if (!string.IsNullOrEmpty(message)) _player.Message(MessageHud.MessageType.Center, message);
        }

        private void UpdateEmoteSpeed()
        {
            if (!_emote || !_player.InEmote()) return;
            var settings = Plugin.Instance.Settings;
            if (_emoteSpeed <= 0f)
            {
                _emoteSpeed = settings.BiteEmoteSpeed.Value;
                Animator animator = AnimatorRef(_player);
                float remaining = settings.BiteMaxDuration.Value - (Time.time - _started);
                if (_emoteSpeed <= 0f && animator != null && remaining > 0.1f)
                {
                    AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                    float left = state.length * (1f - Mathf.Repeat(state.normalizedTime, 1f));
                    _emoteSpeed = left > 0f ? Mathf.Clamp(left / remaining, 0.05f, 2f) : 1f;
                }
                if (_emoteSpeed <= 0f) _emoteSpeed = 1f;
            }
            _player.GetZAnim().SetSpeed(_emoteSpeed);
        }

        internal void End(string message = null)
        {
            _approach.End();
            _batApproachTarget = null;
            if (!_active) return;
            _active = false;
            DrainNetwork.RequestRelease(_target, _tracker.Session);
            _target = null;
            if (Plugin.Instance != null) _cooldownUntil = Time.time + Plugin.Instance.Settings.BiteCooldown.Value;
            VampireNetwork.SetDrinkTarget(_view, ZDOID.None);
            if (_emote && _view != null && _view.IsValid())
            {
                StopEmote(_player);
                _player.GetZAnim().SetSpeed(1f);
            }
            _emote = false;
            if (!string.IsNullOrEmpty(message) && _player != null) _player.Message(MessageHud.MessageType.Center, message);
        }

        private string InterruptReason()
        {
            var settings = Plugin.Instance.Settings;
            if (!_controller.IsActiveVampire || !_controller.CanChange || _player.IsTeleporting()) return "";
            if (_player.IsStaggering()) return "$vampirizm_bite_interrupted";
            float health = _player.GetHealth();
            bool significantHit = _lastHealth - health > _player.GetMaxHealth() * SignificantHitFraction;
            _lastHealth = health;
            if (significantHit) return "$vampirizm_bite_interrupted";
            if (_target == null || _target.IsDead() || !_target.GetComponent<ZNetView>().IsValid()) return "";
            float range = (_controller.BatForm.Active ? BatBiteReach : settings.BiteRange.Value) + RangeTolerance;
            if (DrainTargeting.DistanceSquared(_player, _target) > range * range ||
                !InSight(_target)) return "$vampirizm_bite_escaped";
            return null;
        }

        private Character FindTarget(float range, bool batForm)
        {
            Character best = null;
            float bestDistance = float.MaxValue;
            Vector3 forward = _player.GetLookDir();
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = _player.transform.forward;
            forward.Normalize();
            foreach (Character character in Character.GetAllCharacters())
            {
                if (!IsCandidate(character, range, out float distance) || distance >= bestDistance) continue;
                if (!batForm)
                {
                    Vector3 offset = character.transform.position - _player.transform.position;
                    offset.y = 0f;
                    float dot = offset.sqrMagnitude > 0.0001f ? Vector3.Dot(forward, offset.normalized) : 1f;
                    if (!DrainRules.IsInScan(distance, dot, range)) continue;
                }
                bestDistance = distance;
                best = character;
            }
            return best;
        }

        private bool IsCandidate(Character character, float range, out float distance)
        {
            distance = float.MaxValue;
            if (character == null || character == _player || character.IsDead()) return false;
            if (!(character is Player) && !DonorRegistry.CanFeed(character)) return false;
            var view = character.GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return false;
            distance = DrainTargeting.DistanceSquared(_player, character);
            return distance <= range * range && InSight(character);
        }

        private bool InSight(Character character) => !Physics.Linecast(_player.GetEyePoint(), character.GetCenterPoint(), SightMask);

        internal void FixedStep(float dt, Vector3 walkingVelocity) => _approach.FixedStep(dt, walkingVelocity);

        private void FaceTarget()
        {
            Vector3 direction = _target.GetCenterPoint() - _player.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            LookDir(_player) = direction.normalized;
            _player.transform.rotation = Quaternion.LookRotation(direction.normalized);
        }

        private void PlayAnimation() => _player.GetZAnim().SetTrigger("interact");

        private static bool IsOneShot(string emote)
            => !System.Enum.TryParse(emote, true, out Emotes parsed) || (parsed.GetAttributeOfType<Emote>()?.OneShot ?? true);

        private static string StatusMessage(DrainStatus status)
        {
            switch (status)
            {
                case DrainStatus.Busy: return "$vampirizm_bite_busy";
                case DrainStatus.NotDonor: return "$vampirizm_bite_forbidden";
                case DrainStatus.TooFar: return "$vampirizm_bite_escaped";
                case DrainStatus.Dead: return "$vampirizm_bite_victim_died";
                case DrainStatus.Expired: return null;
                default: return "$vampirizm_bite_lost";
            }
        }
    }
}
