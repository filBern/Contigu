using System;
using UnityEngine;
using UnityEngine.UI;
using Contigu.Core;

namespace Contigu.Presentation
{
    /// <summary>
    /// The garden-tool belt: up to <see cref="GardenToolCatalog.Slots"/> one-use tools shown as big tappable cards at the bottom of the garden during a round
    /// (hidden when the belt is empty or outside a round). Tapping one asks GameBootstrap to use it; the selected one is gold.
    /// </summary>
    public sealed class ToolBeltView : MonoBehaviour
    {
        private const float CardSize = 84f;
        private const float Gap = 14f;

        private RectTransform _root;
        private readonly Image[] _backgrounds = new Image[GardenToolCatalog.Slots];
        private readonly Image[] _icons = new Image[GardenToolCatalog.Slots];
        private readonly Text[] _labels = new Text[GardenToolCatalog.Slots];
        private readonly Button[] _buttons = new Button[GardenToolCatalog.Slots];

        /// <summary>Raised with the belt slot the player tapped.</summary>
        public event Action<int> ToolClicked;

        private TooltipView _tooltip;
        private readonly HoverTooltip[] _hovers = new HoverTooltip[GardenToolCatalog.Slots];

        public void Build(Transform parent, TooltipView tooltip)
        {
            _tooltip = tooltip;
            _root = UIFactory.CreateUIObject("ToolBelt", parent);
            // A vertical belt in the free margin at the right edge, level with the hand column (the grid fills the middle, the columns the sides).
            _root.anchorMin = _root.anchorMax = new Vector2(1f, 0.5f);
            _root.pivot = new Vector2(1f, 0.5f);
            _root.anchoredPosition = new Vector2(-8f, 0f);
            float step = CardSize + 24f + Gap;
            _root.sizeDelta = new Vector2(CardSize + 12f, step * GardenToolCatalog.Slots - Gap);
            for (int i = 0; i < GardenToolCatalog.Slots; i++)
            {
                int idx = i;
                var card = UIFactory.CreateSlicedImage(_root, "Tool" + i, UISprites.CardBackground);
                card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                card.rectTransform.pivot = new Vector2(0.5f, 1f);
                card.rectTransform.anchoredPosition = new Vector2(0f, -i * step);
                card.rectTransform.sizeDelta = new Vector2(CardSize, CardSize);
                UIFactory.AddDropShadow(card, 3f);
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = card;
                button.onClick.AddListener(() => { if (ToolClicked != null) { ToolClicked(idx); } });
                _hovers[i] = card.gameObject.AddComponent<HoverTooltip>();
                var icon = UIFactory.CreatePanel(card.transform, "Icon", Color.white);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                UIFactory.StretchFull(icon.rectTransform);
                icon.rectTransform.offsetMin = new Vector2(8f, 8f);
                icon.rectTransform.offsetMax = new Vector2(-8f, -8f);
                var label = UIFactory.CreateText(_root, "Label" + i, "", 14, UITheme.TextOnBackground, TextAnchor.UpperCenter);
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                label.rectTransform.pivot = new Vector2(0.5f, 1f);
                label.rectTransform.anchoredPosition = new Vector2(0f, -(i * step + CardSize + 2f));
                label.rectTransform.sizeDelta = new Vector2(CardSize + 12f, 22f);
                _backgrounds[i] = card;
                _icons[i] = icon;
                _labels[i] = label;
                _buttons[i] = button;
            }
            _root.gameObject.SetActive(false);
        }

        /// <summary>Touch: keeps the tooltip of belt slot <paramref name="slot"/> up after the finger lifts (the tool is armed); <see cref="UnpinAll"/> takes it down.</summary>
        public void PinTooltip(int slot, string footer)
        {
            if (slot >= 0 && slot < _hovers.Length && _hovers[slot] != null) { _hovers[slot].Pin(footer); }
        }

        /// <summary>The card of belt slot <paramref name="slot"/> (the place a used tool flies out from); null when there is none.</summary>
        public RectTransform GetCardTransform(int slot)
        {
            return slot >= 0 && slot < _backgrounds.Length && _backgrounds[slot] != null ? _backgrounds[slot].rectTransform : null;
        }

        public void UnpinAll()
        {
            for (int i = 0; i < _hovers.Length; i++) { if (_hovers[i] != null) { _hovers[i].Unpin(); } }
        }

        /// <summary>Shows the belt of <paramref name="run"/> during a round; <paramref name="selected"/> is the slot being used (-1 for none).</summary>
        public void Refresh(RunManager run, int selected)
        {
            if (_root == null) { return; }
            bool show = run != null && run.State == RunState.InProgress && run.Tools.Count > 0;
            _root.gameObject.SetActive(show);
            if (!show) { return; }
            for (int i = 0; i < GardenToolCatalog.Slots; i++)
            {
                bool has = i < run.Tools.Count;
                _backgrounds[i].gameObject.SetActive(has);
                _labels[i].gameObject.SetActive(has);
                if (!has) { continue; }
                var tool = run.Tools[i];
                _icons[i].sprite = Resources.Load<Sprite>("Icons/Tools/" + tool);
                _labels[i].text = GardenToolCatalog.Name(tool);
                _hovers[i].Init(_tooltip, GardenToolCatalog.Name(tool), GardenToolCatalog.Description(tool), "Garden tool - one use", UITheme.TextMuted);
                _backgrounds[i].color = i == selected ? UITheme.ButtonSelected : Color.white;
                _buttons[i].interactable = run.CanUseTools;
            }
        }
    }
}
