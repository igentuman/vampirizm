using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Vampirizm.Building;

namespace Vampirizm.Hunts
{
    internal static class BloodHuntMenu
    {
        private const float MenuScale = 1.5f;
        private const float ScreenMargin = 16f;
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        private static RectTransform _panel;
        private static BloodAltarInteraction _altar;
        private static Button _start, _confirmResult;
        private static Button[] _rows;
        private static Text _status;
        private static int _selected;
        private static bool _inputBlocked;

        internal static void Open(BloodAltarInteraction altar)
        {
            if (_panel != null || BloodHuntClient.Profile == null || GUIManager.CustomGUIFront == null) return;
            _altar = altar;
            var profile = BloodHuntClient.Profile;
            int count = Mathf.Clamp(profile.Unlocked + 1, 1, HuntDefinition.All.Length);
            _selected = count - 1;
            var ui = GUIManager.Instance;
            _panel = ui.CreateWoodpanel(GUIManager.CustomGUIFront.transform, Center, Center, Vector2.zero,
                520, 158 + 56 * count, false).GetComponent<RectTransform>();
            FitPanel();
            var parent = _panel;
            var top = new Vector2(0.5f, 1f);
            Label(BloodHuntClient.Text("title"), parent, top, -30, 26, 420);
            _rows = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int type = i;
                _rows[i] = Button("", parent,
                    top, new Vector2(0, -76 - 56 * i), 450, 52, () => Select(type));
            }
            RefreshResults();

            _status = Label("", parent, Bottom, 77, 16, 480);
            _start = Button(BloodHuntClient.Text("start"), parent, Bottom, new Vector2(-105, 35), 195, 40,
                () => BloodHuntClient.Assign(_altar, _selected));
            Button(BloodHuntClient.Text("close"), parent, Bottom, new Vector2(105, 35), 195, 40, Close);
            GUIManager.BlockInput(true);
            _inputBlocked = true;
            Select(_selected);
        }

        private static void FitPanel()
        {
            var viewport = ((RectTransform)_panel.parent).rect;
            var panel = _panel.rect;
            float scale = Mathf.Min(MenuScale, Mathf.Min(
                (viewport.width - 2 * ScreenMargin) / panel.width,
                (viewport.height - 2 * ScreenMargin) / panel.height));
            _panel.localScale = Vector3.one * scale;
        }

        internal static void RefreshResults()
        {
            var profile = BloodHuntClient.Profile;
            if (_panel == null || profile == null) return;
            for (int i = 0; i < _rows.Length; i++)
            {
                var result = profile.GetResult(i);
                var stats = BloodHuntClient.Text("stats", (result?.Best ?? 0).ToString(),
                    (result?.Last ?? 0).ToString(), (result?.Attempts ?? 0).ToString());
                SetButtonText(_rows[i], BloodHuntClient.Title(HuntDefinition.All[i]) + "\n" + stats);
            }
        }

        private static void Select(int selected)
        {
            _selected = selected;
            for (int i = 0; i < _rows.Length; i++)
            {
                var colors = _rows[i].colors;
                colors.normalColor = i == selected ? new Color(1f, 0.73f, 0.43f) : Color.white;
                _rows[i].colors = colors;
            }
            EventSystem.current?.SetSelectedGameObject(_rows[selected].gameObject);
        }

        internal static bool IsOpen => _panel != null;

        internal static void Tick()
        {
            if (_panel == null)
            {
                if (_inputBlocked) Close();
                return;
            }
            if (_altar == null || !_altar.CanInteract(Player.m_localPlayer) ||
                Console.IsVisible() || TextViewer.instance?.IsVisible() == true)
            {
                Close();
                return;
            }

            FitPanel();
            var hunt = BloodHuntClient.Current;
            _start.interactable = BloodHuntClient.CanAssign;
            _status.text = BloodHuntClient.Assigning ? BloodHuntClient.Text("search") :
                hunt == null ? (BloodHuntClient.ServerEnabled
                    ? BloodHuntClient.Text("cost", HuntDefinition.ActivationCost(_selected).ToString())
                    : BloodHuntClient.Text("disabled")) :
                hunt.Phase == HuntPhase.Finished ? BloodHuntClient.Text(BloodHuntClient.EssenceRemaining > 0 ? "claim_status" : "confirm_status") :
                !BloodHuntClient.Here ? BloodHuntClient.Text("other_world") :
                hunt.Phase == HuntPhase.Assigned ? BloodHuntClient.Text("assigned") :
                BloodHuntClient.Text("progress", hunt.Kills.ToString(), hunt.Definition.Count.ToString());
        }

        internal static void Inventory()
        {
            var hunt = BloodHuntClient.Current;
            var front = GUIManager.CustomGUIFront;
            var player = Player.m_localPlayer;
            bool visible = hunt?.Phase == HuntPhase.Finished && front != null && player != null &&
                !player.IsDead() && !player.IsTeleporting() && !player.InCutscene() && InventoryGui.IsVisible() &&
                !IsOpen && !Menu.IsVisible() && !Console.IsVisible();
            if (_confirmResult == null && visible)
            {
                _confirmResult = Button("", front.transform, Bottom, new Vector2(0, 100), 310, 52, BloodHuntClient.ClaimRewards);
                _confirmResult.GetComponentInChildren<Text>().fontSize = 20;
            }
            if (_confirmResult == null) return;
            _confirmResult.gameObject.SetActive(visible);
            if (visible)
            {
                int remaining = BloodHuntClient.EssenceRemaining;
                SetButtonText(_confirmResult, remaining > 0
                    ? BloodHuntClient.Text("claim", remaining.ToString())
                    : BloodHuntClient.Text("confirm"));
            }
        }

        internal static void Reset()
        {
            Close();
            if (_confirmResult != null) Object.Destroy(_confirmResult.gameObject);
            _confirmResult = null;
        }

        internal static void Close()
        {
            if (_panel != null) Object.Destroy(_panel.gameObject);
            _panel = null;
            _altar = null;
            if (!_inputBlocked) return;
            _inputBlocked = false;
            GUIManager.BlockInput(false);
        }

        private static Text Label(string text, Transform parent, Vector2 anchor, float y, int size, float width)
        {
            var label = GUIManager.Instance.CreateText(text, parent, anchor, anchor, new Vector2(0, y),
                GUIManager.Instance.AveriaSerifBold, size, Color.white, true, Color.black, width, 34, false).GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private static Button Button(string text, Transform parent, Vector2 anchor, Vector2 position, float width, float height, UnityEngine.Events.UnityAction click)
        {
            var button = GUIManager.Instance.CreateButton(text, parent, anchor, anchor, position, width, height).GetComponent<Button>();
            button.onClick.AddListener(click);
            return button;
        }

        private static void SetButtonText(Button button, string text)
        {
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.text = text;
            else if (button.GetComponentInChildren<TMPro.TMP_Text>() is TMPro.TMP_Text tmp) tmp.text = text;
        }
    }
}
