using System;
using UnityEngine;
using UnityEngine.UI;
using Contigu.Core;

namespace Contigu.Presentation
{
    /// <summary>
    /// A card in the style of Reign: a situation on a card the player swipes to the left or to the right (or taps a side). Each side states what it gives
    /// (in green) and what it costs (in red), with no luck; nothing hints which side is best. After the choice, what happened, then Continue. Used for the
    /// story events (every third round), the pacts (end of a round) and the boosts (when a pest falls).
    /// </summary>
    public sealed class EventView : MonoBehaviour
    {
        private RectTransform _root;
        private RectTransform _card;
        private RunManager _run;
        private Action _onResolved;

        public bool IsVisible
        {
            get { return _root != null && _root.gameObject.activeSelf; }
        }

        public RectTransform Build(Transform parent)
        {
            var overlay = UIFactory.CreatePanel(parent, "EventOverlay", new Color(UITheme.Background.r, UITheme.Background.g, UITheme.Background.b, 0.97f));
            _root = overlay.rectTransform;
            UIFactory.StretchFull(_root);
            _card = UIFactory.CreateUIObject("Card", _root);
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(1100f, 720f);
            _root.gameObject.SetActive(false);
            return _root;
        }

        public void Rebind(RunManager run)
        {
            _run = run;
        }

        public void Hide()
        {
            if (_root != null) { _root.gameObject.SetActive(false); }
        }

        /// <summary>Shows the run's pending event; <paramref name="onResolved"/> runs once the player has chosen and pressed Continue.</summary>
        public void Show(RunManager run, Action onResolved)
        {
            _run = run;
            _onResolved = onResolved;
            if (_run == null || _run.PendingEvent == null)
            {
                if (_onResolved != null) { _onResolved(); }
                return;
            }
            SfxManager.Play(SfxId.Overlay);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            BuildChoices();
        }

        private void Clear()
        {
            for (int i = _card.childCount - 1; i >= 0; i--) { Destroy(_card.GetChild(i).gameObject); }
        }

        private Text AddText(string name, string content, int size, Color color, float top, float height, TextAnchor anchor = TextAnchor.UpperCenter)
        {
            var text = UIFactory.CreateText(_card, name, content, size, color, anchor);
            text.raycastTarget = false;
            text.rectTransform.anchorMin = new Vector2(0f, 1f);
            text.rectTransform.anchorMax = new Vector2(1f, 1f);
            text.rectTransform.pivot = new Vector2(0.5f, 1f);
            text.rectTransform.anchoredPosition = new Vector2(0f, -top);
            text.rectTransform.sizeDelta = new Vector2(-60f, height);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = text.fontSize;
            return text;
        }

        private static readonly Color GainColor = new Color(0.10f, 0.42f, 0.22f);
        private static readonly Color CostColor = new Color(0.72f, 0.17f, 0.13f);
        private const float CardWidth = 640f, CardHeight = 280f, PanelWidth = 530f, PanelHeight = 232f;

        private SwipeCard _swipe;
        private Image[] _sidePanels;
        private Text _hint;

        private static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }

        /// <summary>The side's effects as rich text: the pluses in green first, then the minuses in red (and the reason when the side cannot be taken now).</summary>
        private string SideText(int side)
        {
            var sb = new System.Text.StringBuilder();
            string why = _run.IsEventOptionAvailable(side) ? null : _run.EventOptionBlockedReason(side);
            if (!string.IsNullOrEmpty(why)) { sb.Append("<i>").Append(why).Append("</i>\n"); }
            var lines = _run.EventOptionLines(side);
            for (int pass = 0; pass < 2; pass++)
            {
                bool wantGain = pass == 0;
                foreach (var line in lines)
                {
                    if (line.IsGain != wantGain) { continue; }
                    sb.Append("<color=#").Append(Hex(wantGain ? GainColor : CostColor)).Append(">").Append(wantGain ? "+ " : "- ").Append(line.Text).Append("</color>\n");
                }
            }
            return sb.ToString().TrimEnd('\n');
        }

        private void BuildChoices()
        {
            Clear();
            var e = _run.PendingEvent;
            AddText("Kicker", e.Kind == EventKind.Pact ? "The round is won... one more thing before the shop" : e.Kind == EventKind.Boost ? "A pest has fallen..." : "Something happens...", 20, UITheme.TextMuted, 6f, 34f);
            AddText("Title", e.Title, 40, UITheme.Ink, 40f, 60f);

            // The card to swipe: the situation.
            var card = UIFactory.CreateSlicedImage(_card, "SwipeCard", UISprites.CardBackground);
            var cardRect = card.rectTransform;
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 1f);
            cardRect.pivot = new Vector2(0.5f, 1f);
            cardRect.anchoredPosition = new Vector2(0f, -112f);
            cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);
            var story = UIFactory.CreateText(card.transform, "Story", e.Story, 28, UITheme.TextPrimary, TextAnchor.MiddleCenter);
            story.raycastTarget = false;
            story.rectTransform.anchorMin = Vector2.zero;
            story.rectTransform.anchorMax = Vector2.one;
            story.rectTransform.offsetMin = new Vector2(40f, 28f);
            story.rectTransform.offsetMax = new Vector2(-40f, -28f);
            story.verticalOverflow = VerticalWrapMode.Truncate;
            story.resizeTextForBestFit = true;
            story.resizeTextMinSize = 14;
            story.resizeTextMaxSize = story.fontSize;
            _swipe = card.gameObject.AddComponent<SwipeCard>();
            _swipe.Threshold = 150f;
            _swipe.CanCommit = side => _run != null && _run.IsEventOptionAvailable(side < 0 ? 0 : 1);
            _swipe.Refused = side => ShowHint(_run.EventOptionBlockedReason(side < 0 ? 0 : 1) ?? "Not possible right now.", true);
            _swipe.Committed = side => Choose(side < 0 ? 0 : 1);
            _swipe.Progress = LeanTowards;

            // The two sides, under the card: left and right, both always readable (a tap on one takes it, for a finger that does not swipe).
            _sidePanels = new Image[2];
            for (int side = 0; side < 2; side++)
            {
                var option = e.Options[side];
                bool available = _run.IsEventOptionAvailable(side);
                var button = UIFactory.CreateButton(_card, "Side" + side, "", UISprites.Garden("WoodLight") ?? UISprites.CardBackground, 14);
                PlotButtonDecor.Suppress(button);
                var rect = button.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(side == 0 ? -(PanelWidth + 20f) * 0.5f : (PanelWidth + 20f) * 0.5f, -(112f + CardHeight + 44f));
                rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
                button.interactable = available;
                _sidePanels[side] = button.GetComponent<Image>();
                var label = button.GetComponentInChildren<Text>();
                label.text = option.Label;
                label.alignment = TextAnchor.UpperCenter;
                label.fontSize = UITheme.Scaled(30);
                label.resizeTextMaxSize = UITheme.Scaled(30);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(20f, 10f);
                label.rectTransform.offsetMax = new Vector2(-20f, -12f);
                var detail = UIFactory.CreateText(button.transform, "Effects", SideText(side), 24, UITheme.Ink, TextAnchor.UpperCenter);
                detail.supportRichText = true;
                detail.raycastTarget = false;
                detail.rectTransform.anchorMin = Vector2.zero;
                detail.rectTransform.anchorMax = Vector2.one;
                detail.rectTransform.offsetMin = new Vector2(20f, 34f);
                detail.rectTransform.offsetMax = new Vector2(-20f, -58f);
                detail.verticalOverflow = VerticalWrapMode.Truncate;
                detail.resizeTextForBestFit = true;
                detail.resizeTextMinSize = 12;
                detail.resizeTextMaxSize = detail.fontSize;
                var caption = UIFactory.CreateText(button.transform, "Caption", side == 0 ? "< swipe left" : "swipe right >", 16, UITheme.TextMuted, TextAnchor.LowerCenter);
                caption.raycastTarget = false;
                caption.rectTransform.anchorMin = Vector2.zero;
                caption.rectTransform.anchorMax = Vector2.one;
                caption.rectTransform.offsetMin = new Vector2(20f, 8f);
                caption.rectTransform.offsetMax = new Vector2(-20f, -8f);
                int captured = side;
                button.onClick.AddListener(() => { if (_swipe != null) { _swipe.Commit(captured == 0 ? -1 : 1); } });
            }

            _hint = AddText("Hint", "Swipe the card to the left or to the right.", 18, UITheme.TextMuted, 112f + CardHeight + 8f, 30f);

            if (_run.NoEventSideAvailable)
            {
                // Neither side can be taken (it asks for what the run does not have): the card may pass, so nothing is ever stuck on it.
                _swipe.Interactable = false;
                ShowHint("Neither side is possible right now.", true);
                var pass = UIFactory.CreateButton(card.transform, "LetItPass", "Let it pass", UISprites.Garden("Gold") ?? UISprites.CardBackground, 22);
                var pr = pass.GetComponent<RectTransform>();
                pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
                pr.pivot = new Vector2(0.5f, 0f);
                pr.anchoredPosition = new Vector2(0f, 14f);
                pr.sizeDelta = new Vector2(260f, MobileSetup.TouchMin(60f));
                pass.onClick.AddListener(() =>
                {
                    if (_run != null && _run.DismissBlockedEvent())
                    {
                        Hide();
                        if (_onResolved != null) { _onResolved(); }
                    }
                });
            }
        }

        private void ShowHint(string text, bool warning)
        {
            if (_hint == null) { return; }
            _hint.text = text;
            _hint.color = warning ? CostColor : UITheme.TextMuted;
        }

        /// <summary>The side the card leans to lights up under it (-1 left, +1 right, 0 at rest).</summary>
        private void LeanTowards(float lean)
        {
            if (_sidePanels == null) { return; }
            for (int side = 0; side < 2 && side < _sidePanels.Length; side++)
            {
                if (_sidePanels[side] == null) { continue; }
                float k = side == 0 ? Mathf.Max(0f, -lean) : Mathf.Max(0f, lean);
                _sidePanels[side].color = Color.Lerp(Color.white, UITheme.ButtonSelected, k);
            }
        }

        private void Choose(int index)
        {
            if (_run == null || !_run.ResolveEvent(index))
            {
                return;
            }
            SfxManager.Play(SfxId.LueurGain);
            _swipe = null;
            _sidePanels = null;
            _hint = null;
            Clear();
            AddText("Kicker", "And so...", 20, UITheme.TextMuted, 6f, 34f);
            float y = 60f;
            foreach (var line in _run.LastEventResult)
            {
                AddText("Result", line, 30, UITheme.Ink, y, 56f);
                y += 62f;
            }
            var next = UIFactory.CreateButton(_card, "Continue", "Continue", UISprites.Garden("Gold") ?? UISprites.CardBackground, 22);
            var rect = next.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 24f);
            rect.sizeDelta = new Vector2(320f, MobileSetup.TouchMin(64f));
            next.onClick.AddListener(() =>
            {
                Hide();
                if (_onResolved != null) { _onResolved(); }
            });
        }
    }
}
