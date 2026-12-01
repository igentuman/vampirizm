using System;
using Jotunn.Managers;
using Newtonsoft.Json;
using UnityEngine;
using Vampirizm.Building;
using Vampirizm.Core;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntClient
    {
        private const string ProfileKey = "vampirizm_blood_hunts_1";
        private static Player _player;
        private static long _character;
        private static HuntProfile _profile;
        private static bool _corrupt;
        private static bool _inside;
        internal static bool ServerEnabled { get; private set; } = true;
        private static float _nextSync, _receivedAt, _assignUntil, _nextBloodNotice;
        private static string _unsavedReceipt;
        private static bool _unsavedPayment;

        internal static HuntProfile Profile => _corrupt ? null : _profile;
        internal static HuntSnapshot Current => Profile?.Current;
        internal static bool Here => Current != null && ZNet.instance != null && Current.World == ZNet.instance.GetWorldUID();
        internal static bool Assigning => Time.unscaledTime < _assignUntil;
        internal static bool CanAssign => Profile != null && Current == null && !Assigning && ServerEnabled;
        internal static float Remaining => Mathf.Max(0f, (Current?.Remaining ?? 0) - (Time.unscaledTime - _receivedAt));

        internal static void Tick()
        {
            var player = Player.m_localPlayer;
            if (player == null || player.GetPlayerID() == 0 || ZRoutedRpc.instance == null)
            {
                BloodHuntMenu.Close();
                return;
            }

            LoadProfile(player);
            if (Profile == null) return;
            if (Time.unscaledTime >= _nextSync)
            {
                _nextSync = Time.unscaledTime + 1.5f;
                Sync();
            }

            bool inside = AtAssignedHunt(player);
            if (inside && !_inside && EnvMan.IsDay()) Notify("night");
            if (!inside) _nextBloodNotice = 0f;
            _inside = inside;
            BloodHuntPresentation.Tick(player);
            BloodHuntMenu.Tick();
        }

        private static bool AtAssignedHunt(Player player)
            => player != null && Here && Current.Phase == HuntPhase.Assigned &&
                !player.IsDead() && !player.IsTeleporting() &&
                Utils.DistanceXZ(player.transform.position, Current.Center) <= BloodHuntTerrain.Radius;

        private static void Sync()
        {
            _profile.Receipts.TryGetValue(ZNet.instance.GetWorldUID(), out string receipt);
            BloodHuntNetwork.Sync(receipt != _unsavedReceipt ? receipt : null);
            if (Here && Current.Phase == HuntPhase.Active && !Current.Definition.Sea)
                BloodHuntNetwork.RequestTrail(Current.Id, BloodHuntPresentation.TrailOffset(Current.Id));
        }

        private static void LoadProfile(Player player)
        {
            if (_player == player) return;
            _player = player;
            if (_character != player.GetPlayerID())
            {
                _character = player.GetPlayerID();
                _profile = new HuntProfile();
                _corrupt = false;
                _receivedAt = Time.unscaledTime;
                if (player.m_customData.TryGetValue(ProfileKey, out string data))
                {
                    try { _profile = JsonConvert.DeserializeObject<HuntProfile>(data) ?? new HuntProfile(); }
                    catch (JsonException exception)
                    {
                        _corrupt = true;
                        Plugin.Warn("Could not read the character's blood hunts: " + exception.Message);
                    }
                }
            }
            StoreProfile();
            _nextSync = 0f;
        }

        private static void StoreProfile()
        {
            if (Profile != null && _player != null)
                _player.m_customData[ProfileKey] = JsonConvert.SerializeObject(_profile);
        }

        internal static void Receive(HuntSnapshot snapshot, bool enabled)
        {
            ServerEnabled = enabled;
            if (Profile == null) return;
            if (snapshot == null)
            {
                if (Here && Current.Phase != HuntPhase.Finished)
                {
                    _profile.Current = null;
                    StoreProfile();
                }
                return;
            }
            if (snapshot.Type < 0 || snapshot.Type >= HuntDefinition.All.Length || snapshot.World != ZNet.instance.GetWorldUID() ||
                (Current != null && !Here)) return;
            if (_profile.Receipts.TryGetValue(snapshot.World, out string receipt) && receipt == snapshot.Id) return;
            if (Here && Current.Id == snapshot.Id && Current.Phase > snapshot.Phase) return;

            bool resultChanged = snapshot.Phase == HuntPhase.Finished &&
                (Current?.Phase != HuntPhase.Finished || Current.Id != snapshot.Id || Current.Kills != snapshot.Kills);
            _profile.Current = snapshot;
            _receivedAt = Time.unscaledTime;
            _assignUntil = 0f;
            StoreProfile();
            if (resultChanged) BloodHuntMenu.RefreshResults();
        }

        internal static void Assign(BloodAltarInteraction altar, int type)
        {
            if (!CanAssign || type < 0 || type > _profile.Unlocked || altar == null ||
                !altar.CanInteract(_player) || !altar.View.IsValid()) return;

            _assignUntil = Time.unscaledTime + 5f;
            BloodHuntNetwork.Assign(altar.View.GetZDO().m_uid, type, _profile);
        }

        internal static void PayForActivation(string attempt)
        {
            var player = Player.m_localPlayer;
            if (_player != player || !AtAssignedHunt(player) || Current.Id != attempt) return;

            if (_profile.PaidAttempt != attempt)
            {
                var controller = VampireController.Local;
                if (controller == null || !controller.CanChange || !controller.State.IsVampire) return;

                int cost = HuntDefinition.ActivationCost(Current.Type);
                if (!controller.SpendBlood(cost))
                {
                    if (Time.unscaledTime >= _nextBloodNotice)
                    {
                        _nextBloodNotice = Time.unscaledTime + 8f;
                        player.Message(MessageHud.MessageType.Center, Text("no_blood", cost.ToString()));
                    }
                    return;
                }

                _profile.PaidAttempt = attempt;
                _unsavedPayment = true;
                StoreProfile();
            }

            // Save the debit and its receipt together before the world activates the hunt.
            if (_unsavedPayment)
            {
                try { Game.instance.SavePlayerProfile(setLogoutPoint: false); }
                catch (Exception exception) { Plugin.Warn("Could not save blood hunt payment: " + exception.Message); }
            }
            if (!_unsavedPayment) BloodHuntNetwork.ConfirmPayment(attempt);
        }

        internal static void ConfirmResult()
        {
            if (Current?.Phase != HuntPhase.Finished || _player == null || _player.IsDead()) return;

            _unsavedReceipt = Current.Id;
            _profile.ConfirmResult();
            StoreProfile();
            try { Game.instance.SavePlayerProfile(setLogoutPoint: false); }
            catch (Exception exception) { Plugin.Warn("Could not save blood hunt result: " + exception.Message); }
            if (_unsavedReceipt == null) Sync();
            _nextSync = 0f;
            Notify("claimed");
        }

        internal static void ProfileSaved(PlayerProfile profile)
        {
            if (Game.instance != null && Game.instance.GetPlayerProfile() == profile)
            {
                _unsavedReceipt = null;
                _unsavedPayment = false;
            }
        }

        internal static void Reset()
        {
            BloodHuntMenu.Reset();
            BloodHuntPresentation.Reset();
            _player = null;
            _character = 0;
            _profile = null;
            _corrupt = _inside = false;
            ServerEnabled = true;
            _nextSync = _receivedAt = _assignUntil = _nextBloodNotice = 0f;
            _unsavedReceipt = null;
            _unsavedPayment = false;
        }

        internal static void Notify(string key)
        {
            _assignUntil = 0f;
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, Text(key));
        }

        internal static string Text(string key, params string[] args)
            => global::Localization.instance.Localize("$vampirizm_hunt_" + key, args);

        internal static string Title(HuntDefinition definition) => Text("name", Text(definition.Key));

        internal static void RegisterLocalization()
        {
            var localization = LocalizationManager.Instance.GetLocalization();
            localization.AddTranslation("English", new System.Collections.Generic.Dictionary<string, string>
            {
                ["vampirizm_hunt_title"] = "Blood Hunt",
                ["vampirizm_hunt_open"] = "Open Blood Hunt",
                ["vampirizm_hunt_name"] = "Hunt $1",
                ["vampirizm_hunt_bear"] = "the Bear",
                ["vampirizm_hunt_serpent"] = "the Sea Serpent",
                ["vampirizm_hunt_ulv"] = "the Ulv",
                ["vampirizm_hunt_berserker"] = "the Fuling Berserker",
                ["vampirizm_hunt_asksvin"] = "the Asksvin",
                ["vampirizm_hunt_moose"] = "the Moose",
                ["vampirizm_hunt_stats"] = "Best $1 · Last $2 · Attempts $3",
                ["vampirizm_hunt_start"] = "Start hunt",
                ["vampirizm_hunt_cost"] = "Activation cost $1 blood points",
                ["vampirizm_hunt_no_blood"] = "You need $1 blood points to begin this hunt",
                ["vampirizm_hunt_close"] = "Close",
                ["vampirizm_hunt_confirm"] = "Confirm result",
                ["vampirizm_hunt_confirm_status"] = "Confirm the result in your inventory",
                ["vampirizm_hunt_claimed"] = "Blood hunt result recorded",
                ["vampirizm_hunt_search"] = "Finding a hunting ground…",
                ["vampirizm_hunt_assigned"] = "Hunting ground marked on the map",
                ["vampirizm_hunt_night"] = "Return at night to begin the hunt",
                ["vampirizm_hunt_other_world"] = "Your hunt is in another world",
                ["vampirizm_hunt_progress"] = "Targets killed $1 / $2",
                ["vampirizm_hunt_disabled"] = "The server has disabled new blood hunts",
                ["vampirizm_hunt_prefab"] = "The hunt target or its blood essence is unavailable in this game version",
                ["vampirizm_hunt_no_site"] = "No suitable hunting ground found",
                ["vampirizm_hunt_retry"] = "Wait a moment before trying again"
            });
            localization.AddTranslation("Russian", new System.Collections.Generic.Dictionary<string, string>
            {
                ["vampirizm_hunt_title"] = "Кровавая охота",
                ["vampirizm_hunt_open"] = "Открыть меню кровавых охот",
                ["vampirizm_hunt_name"] = "Охота на $1",
                ["vampirizm_hunt_bear"] = "медведя",
                ["vampirizm_hunt_serpent"] = "морского змея",
                ["vampirizm_hunt_ulv"] = "ульва",
                ["vampirizm_hunt_berserker"] = "фулинга-берсерка",
                ["vampirizm_hunt_asksvin"] = "пеплозавра",
                ["vampirizm_hunt_moose"] = "лося",
                ["vampirizm_hunt_stats"] = "Лучший $1 · Последний $2 · Попыток $3",
                ["vampirizm_hunt_start"] = "Начать охоту",
                ["vampirizm_hunt_cost"] = "Для активации нужно $1 очков крови",
                ["vampirizm_hunt_no_blood"] = "Для начала охоты нужно $1 очков крови",
                ["vampirizm_hunt_close"] = "Закрыть",
                ["vampirizm_hunt_confirm"] = "Подтвердить результат",
                ["vampirizm_hunt_confirm_status"] = "Подтвердите результат в инвентаре",
                ["vampirizm_hunt_claimed"] = "Результат кровавой охоты сохранён",
                ["vampirizm_hunt_search"] = "Поиск места для охоты…",
                ["vampirizm_hunt_assigned"] = "Место охоты отмечено на карте",
                ["vampirizm_hunt_night"] = "Приходите ночью, чтобы начать охоту",
                ["vampirizm_hunt_other_world"] = "Ваша охота проходит в другом мире",
                ["vampirizm_hunt_progress"] = "Убито целей $1 из $2",
                ["vampirizm_hunt_disabled"] = "Сервер отключил назначение новых кровавых охот",
                ["vampirizm_hunt_prefab"] = "Цель или её кровавая эссенция недоступна в этой версии игры",
                ["vampirizm_hunt_no_site"] = "Подходящее место для охоты не найдено",
                ["vampirizm_hunt_retry"] = "Подождите немного перед следующей попыткой"
            });
        }
    }
}
