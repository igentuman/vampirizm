using HarmonyLib;
using UnityEngine;
using Vampirizm.Core;
using Vampirizm.Networking;

namespace Vampirizm.Abilities
{
    internal sealed class BatFormAbility
    {
        private static readonly AccessTools.FieldRef<Character, Rigidbody> Body =
            AccessTools.FieldRefAccess<Character, Rigidbody>("m_body");
        private static readonly AccessTools.FieldRef<Character, float> MaxAirAltitude =
            AccessTools.FieldRefAccess<Character, float>("m_maxAirAltitude");
        private static readonly System.Action<Player, bool> SetCrouch =
            AccessTools.MethodDelegate<System.Action<Player, bool>>(AccessTools.Method(typeof(Player), "SetCrouch"));
        private static readonly System.Action<Player> StopEmote =
            AccessTools.MethodDelegate<System.Action<Player>>(AccessTools.Method(typeof(Player), "StopEmote"));
        private readonly Player _player;
        private readonly VampireController _controller;
        private readonly ZNetView _view;
        private readonly BatFormVisual _visual;
        private bool _active;
        private bool _oldGravity;
        private bool _rise;
        private bool _descend;
        private bool _sprint;
        private bool _inputAllowed = true;
        private Vector3 _move;
        private float _drainTimer;
        private float _readyAt;
        private float _nextNoise;
        private float _nextFlap;
        private bool _remoteBat;
        private bool _remoteSynced;
        private long _remoteTransition;
        private bool? _transitionToBat;
        private float _transitionStartedAt;

        internal BatFormAbility(Player player, VampireController controller)
        {
            _player = player;
            _controller = controller;
            _view = player.GetComponent<ZNetView>();
            _visual = new BatFormVisual(player);
        }

        internal bool Active => _active;
        internal bool IsTransforming => _transitionToBat.HasValue;
        internal bool BlocksSit => _active || IsTransforming;
        internal bool OnCooldown => Time.time < _readyAt;

        internal void Toggle()
        {
            if (IsTransforming) return;
            if (_active)
            {
                BeginTransition(false);
                return;
            }

            var settings = Plugin.Instance.Settings;
            AbilityBlock block = AbilityRules.Check(_controller.IsActiveVampire, _controller.Level,
                settings.BatFormLevel.Value, IsBusy(), Time.time, _readyAt, _controller.State.Blood, settings.BatFormCost.Value);
            if (block != AbilityBlock.None)
            {
                string message = block == AbilityBlock.Locked
                    ? global::Localization.instance.Localize("$vampirizm_ability_locked",
                        global::Localization.instance.Localize("$vampirizm_action_batform"), Mathf.CeilToInt(settings.BatFormLevel.Value).ToString())
                    : block == AbilityBlock.Cooldown ? "$vampirizm_batform_cooldown"
                    : block == AbilityBlock.NoBlood ? "$vampirizm_ability_no_blood" : "$vampirizm_bat_busy";
                _player.Message(MessageHud.MessageType.TopLeft, message);
                return;
            }

            _controller.Invisibility.End();
            BeginTransition(true);
        }

        private void BeginTransition(bool bat)
        {
            _transitionToBat = bat;
            _transitionStartedAt = Time.time;
            var network = ZNet.instance;
            if (network != null)
            {
                long stamp = network.GetTime().Ticks;
                VampireNetwork.SetBatTransition(_view, bat ? stamp : -stamp);
            }
            _visual.Begin(bat, 0f);
        }

        private void EnterBatForm()
        {
            _active = true;
            _drainTimer = 0f;
            Rigidbody body = Body(_player);
            _oldGravity = body.useGravity;
            body.useGravity = false;
            MaxAirAltitude(_player) = _player.transform.position.y;
            ClearHumanPose();
            VampireNetwork.SetBatForm(_view, true);
            PlayTransformationSound(true);
            ScheduleAmbient();
            _player.Message(MessageHud.MessageType.TopLeft, "$vampirizm_batform_on");
        }

        internal void SetInputAllowed(bool allowed) => _inputAllowed = allowed;

        internal void SetControls(Vector3 movedir, bool run)
        {
            if (!_active) return;
            _move = _inputAllowed ? movedir : Vector3.zero;
            _move.y = 0f;
            _sprint = _inputAllowed && run;
            _rise = _inputAllowed && (ZInput.GetButton("Jump") || ZInput.GetButton("JoyJump"));
            _descend = _inputAllowed && (ZInput.GetButton("Crouch") || ZInput.GetButton("JoyCrouch"));
        }

        internal void Update(float dt)
        {
            if (_player != Player.m_localPlayer && !_active && !IsTransforming)
            {
                UpdateRemoteVisual();
                if (_remoteBat) UpdateAmbient(false);
                return;
            }
            if (!_active && !IsTransforming) return;
            if (!_controller.IsActiveVampire || !_controller.CanChange || _player.IsDead() ||
                _player.IsTeleporting() || _player.IsStaggering() || _player.IsSwimming())
            {
                End();
                return;
            }

            if (_transitionToBat is bool bat)
            {
                float elapsed = Time.time - _transitionStartedAt;
                if (bat != _active && elapsed >= BatFormVisual.RevealAt(bat))
                {
                    if (bat)
                    {
                        if (IsBusy())
                        {
                            End();
                            _player.Message(MessageHud.MessageType.TopLeft, "$vampirizm_bat_busy");
                            return;
                        }
                        if (!_controller.SpendBlood(Plugin.Instance.Settings.BatFormCost.Value))
                        {
                            End();
                            _player.Message(MessageHud.MessageType.TopLeft, "$vampirizm_ability_no_blood");
                            return;
                        }
                        EnterBatForm();
                    }
                    else LeaveBatForm(true);
                }
                if (elapsed >= BatFormVisual.Duration) ClearTransition();
            }

            if (!_active) return;
            float rate = Plugin.Instance.Settings.BatFormDrainPerMinute.Value;
            rate *= 2;
            if (rate > 0f)
            {
                _drainTimer += dt;
                if (_drainTimer >= 1f)
                {
                    float elapsed = _drainTimer;
                    _drainTimer = 0f;
                    if (!_controller.SpendBlood(rate * elapsed / 60f) || _controller.State.Blood <= 0f)
                    {
                        FinishWhenOutOfBlood();
                        return;
                    }
                }
            }
            else if (_controller.State.Blood <= 0f)
            {
                FinishWhenOutOfBlood();
                return;
            }
            UpdateAmbient(true);
        }

        private void FinishWhenOutOfBlood()
        {
            // Complete the current reveal before starting the reverse animation.
            if (!IsTransforming) BeginTransition(false);
        }

        internal void UpdateVisual()
        {
            if (_visual.Update() && _player != Player.m_localPlayer) PlayTransformationSound(false);
        }

        internal void FixedStep(float dt)
        {
            if (!_active) return;
            Rigidbody body = Body(_player);
            body.useGravity = false;
            body.angularVelocity = Vector3.zero;
            MaxAirAltitude(_player) = _player.transform.position.y;
            if (_controller.Drain.Active)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }
            float vertical = (_rise ? 1f : 0f) - (_descend ? 1f : 0f);
            bool sprinting = _sprint && (_move != Vector3.zero || vertical != 0f) && _player.HaveStamina();
            if (sprinting) _player.UseStamina(dt*2);

            var settings = Plugin.Instance.Settings;
            float speed = settings.BatFormSpeed.Value * (sprinting ? settings.BatSprintMultiplier.Value : 1f);
            Vector3 forward = GameCamera.instance != null ? GameCamera.instance.transform.forward : _player.GetLookDir();
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = _player.transform.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 horizontal = (forward * _move.z + right * _move.x) * speed;
            body.linearVelocity = new Vector3(horizontal.x, vertical * speed, horizontal.z);
        }

        internal void End()
        {
            ClearTransition();
            if (_active) LeaveBatForm(false);
            _remoteBat = _remoteSynced = false;
            _remoteTransition = 0L;
            _visual.Reset();
        }

        private void ClearTransition()
        {
            if (!IsTransforming) return;
            _transitionToBat = null;
            VampireNetwork.SetBatTransition(_view, 0L);
        }

        private void LeaveBatForm(bool announce)
        {
            _controller.Drain.End();
            _active = false;
            if (Plugin.Instance != null)
                _readyAt = Time.time + Plugin.Instance.Settings.BatFormCooldown.Value;
            _move = Vector3.zero;
            _rise = _descend = _sprint = false;
            _drainTimer = 0f;
            if (_player == null) return;

            Rigidbody body = Body(_player);
            // Valheim measures the fall from its highest point until ground contact.
            MaxAirAltitude(_player) = _player.transform.position.y;
            if (body != null)
            {
                body.useGravity = _oldGravity;
                body.linearVelocity = new Vector3(0f, Mathf.Min(0f, body.linearVelocity.y), 0f);
            }
            ClearHumanPose();
            VampireNetwork.SetBatForm(_view, false);
            if (announce)
            {
                PlayTransformationSound(true);
                _player.Message(MessageHud.MessageType.TopLeft, "$vampirizm_batform_off");
            }
        }

        private void PlayTransformationSound(bool local)
        {
            var settings = Plugin.Instance?.Settings;
            if (settings != null) EffectSpawner.SpawnAll(settings.BatTransformSounds.Value, _player.GetCenterPoint(), local);
        }

        private void ScheduleAmbient()
        {
            var settings = Plugin.Instance.Settings;
            _nextNoise = Time.time + Jitter(settings.BatNoiseInterval.Value);
            _nextFlap = Time.time + Jitter(settings.BatFlapInterval.Value);
        }

        private void UpdateAmbient(bool local)
        {
            var settings = Plugin.Instance.Settings;
            if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + Jitter(settings.BatNoiseInterval.Value);
                EffectSpawner.SpawnRandom(settings.BatNoiseSounds.Value, _player.GetCenterPoint(), local);
            }
            if (Time.time >= _nextFlap)
            {
                _nextFlap = Time.time + Jitter(settings.BatFlapInterval.Value);
                EffectSpawner.SpawnRandom(settings.BatFlapSounds.Value, _player.GetCenterPoint(), local);
            }
        }

        private static float Jitter(float interval) => interval * Random.Range(0.5f, 1.5f);

        private bool IsBusy()
            => !_controller.CanChange || _controller.BloodRage.Active || _controller.Drain.Active || _controller.Dash.Active || _active ||
               _player.InAttack() || _player.InDodge() || _player.IsStaggering() || _player.IsAttached() ||
               _player.IsSwimming() || _player.IsTeleporting() || _player.InEmote() || _player.IsKnockedBack();

        private void ClearHumanPose()
        {
            SetCrouch(_player, false);
            _player.GetZAnim()?.SetBool("crouching", false);
            if (_view != null && _view.IsValid() && _view.IsOwner()) StopEmote(_player);
        }

        private void UpdateRemoteVisual()
        {
            if (_player == null || _player == Player.m_localPlayer || _view == null || !_view.IsValid()) return;
            ZDO zdo = _view.GetZDO();
            bool bat = zdo.GetBool(VampireNetwork.BatFormKey);
            long transition = zdo.GetLong(VampireNetwork.BatTransitionKey);
            if (!_remoteSynced || transition != _remoteTransition)
            {
                if (transition != 0L && transition != long.MinValue && ZNet.instance != null)
                {
                    // Align once with the sender. The game clock can be adjusted mid-animation.
                    long elapsedTicks = ZNet.instance.GetTime().Ticks - System.Math.Abs(transition);
                    float elapsed = Mathf.Max(0f, elapsedTicks / (float)System.TimeSpan.TicksPerSecond);
                    if (elapsed < BatFormVisual.Duration) _visual.Begin(transition > 0L, elapsed);
                    else _visual.SetImmediate(bat);
                }
                else if (transition != 0L || !_remoteSynced || (_remoteTransition > 0L) != bat ||
                    !_visual.HasModel(bat)) _visual.SetImmediate(bat);
            }
            else if (transition == 0L && bat != _remoteBat) _visual.SetImmediate(bat);

            if (bat && (!_remoteSynced || !_remoteBat)) ScheduleAmbient();
            _remoteBat = bat;
            _remoteSynced = true;
            _remoteTransition = transition;
        }
    }
}
