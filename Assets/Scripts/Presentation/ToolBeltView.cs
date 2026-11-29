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

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateUIObject("ToolBelt", parent);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.anchoredPosition = new Vector2(0f, 10f);
            float width = CardSize * GardenToolCatalog.Slots + Gap * (GardenToolCatalog.Slots - 1);
            _root.sizeDelta = new Vector2(width, CardSize + 22f);
            for (int i = 0; i < GardenToolCatalog.Slots; i++)
            {
                int idx = i;
                var card = UIFactory.CreateSlicedImage(_root, "Tool" + i, UISprites.CardBackground);
                card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0f, 1f);
                card.rectTransform.pivot = new Vector2(0f, 1f);
                card.rectTransform.anchoredPosition = new Vector2(i * (CardSize + Gap), 0f);
                card.rectTransform.sizeDelta = new Vector2(CardSize, CardSize);
                UIFactory.AddDropShadow(card, 3f);
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = card;
                button.onClick.AddListener(() => { if (ToolClicked != null) { ToolClicked(idx); } });
                var icon = UIFactory.CreatePanel(card.transform, "Icon", Color.white);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                UIFactory.StretchFull(icon.rectTransform);
                icon.rectTransform.offsetMin = new Vector2(8f, 8f);
                icon.rectTransform.offsetMax = new Vector2(-8f, -8f);
                var label = UIFactory.CreateText(_root, "Label" + i, "", 14, UITheme.TextOnBackground, TextAnchor.UpperCenter);
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 1f);
                label.rectTransform.pivot = new Vector2(0.5f, 1f);
                label.rectTransform.anchoredPosition = new Vector2(i * (CardSize + Gap) + CardSize * 0.5f, -(CardSize + 2f));
                label.rectTransform.sizeDelta = new Vector2(CardSize + Gap, 20f);
                _backgrounds[i] = card;
                _icons[i] = icon;
                _labels[i] = label;
                _buttons[i] = button;
            }
            _root.gameObject.SetActive(false);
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
                _backgrounds[i].color = i == selected ? UITheme.ButtonSelected : Color.white;
                _buttons[i].interactable = run.CanUseTools;
            }
        }
    }
}
