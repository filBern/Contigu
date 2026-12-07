using System;
using UnityEngine;
using UnityEngine.UI;
using Contigu.Core;

namespace Contigu.Presentation
{
    /// <summary>
    /// A card in the style of Reign: the situation above, one tall card in the middle that the player drags to the left or to the right; while it leans, the
    /// side it leans to shows its words on the card and lights a dot over each thing it changes (green gains, red costs), with no luck; two buttons under the
    /// card take a side for a finger that does not drag. Nothing hints which side is best. After the choice, what happened, then Continue. Used for the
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
            _card.sizeDelta = new Vector2(1100f, 780f);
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
        private const float CardWidth = 380f, CardHeight = 440f, CardTop = 204f;

        // What a card can change, as the icons of the row at the top (like the four of Reign): each lights a dot while the card leans to a side that touches it.
        private static readonly string[] CategoryNames = { "Pollen", "Seeds", "Pests", "Fertilizers", "Mult", "Tools" };
        private static readonly string[] CategoryIcons = { "Icons/Pollen", "Icons/Workshop/SeedPack", "Enemies/Basic", "Icons/Workshop/FertilizerPack", "Icons/Growth/Stage_Bloom", "Icons/Workshop/ToolPack" };

        private SwipeCard _swipe;
        private Text _hint;
        private Image _preview;
        private Text _previewLabel, _previewLines;
        private Image[,] _dots;       // [category, 0 = gain, 1 = cost]
        private int _previewSide = -1;

        private static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }

        private static int CategoryOf(EventEffect effect)
        {
            switch (effect.Kind)
            {
                case EventEffectKind.Pollen:
                case EventEffectKind.PollenHalf: return 0;
                case EventEffectKind.NextRoundSeeds:
                case EventEffectKind.RoundSeeds:
                case EventEffectKind.RemoveSeeds:
                case EventEffectKind.AddJoker: return 1;
                case EventEffectKind.NextRoundEnemyHp: return 2;
                case EventEffectKind.GrantFertilizer:
                case EventEffectKind.LoseFertilizer:
                case EventEffectKind.LevelUpFertilizer: return 3;
                case EventEffectKind.RoundMultBurst:
                case EventEffectKind.RoundMultRooted:
                case EventEffectKind.NextRoundMult: return 4;
                default: return 5;   // Shuffles, tools
            }
        }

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

        private static RectTransform Place(Graphic g, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = g.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private void BuildChoices()
        {
            Clear();
            _previewSide = -1;
            var e = _run.PendingEvent;
            var top = new Vector2(0.5f, 1f);
            AddText("Kicker", e.Kind == EventKind.Pact ? "The round is won... one more thing before the shop" : e.Kind == EventKind.Boost ? "A pest has fallen..." : "Something happens...", 20, UITheme.TextMuted, 2f, 30f);

            // The row of what a card can change; a dot lights over each one the leaning side touches.
            _dots = new Image[CategoryNames.Length, 2];
            float step = 120f, x0 = -step * (CategoryNames.Length - 1) * 0.5f;
            for (int c = 0; c < CategoryNames.Length; c++)
            {
                float cx = x0 + c * step;
                var icon = UIFactory.CreatePanel(_card, "Category" + c, Color.white);
                icon.sprite = Resources.Load<Sprite>(CategoryIcons[c]);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Place(icon, top, new Vector2(0.5f, 1f), new Vector2(cx, -48f), new Vector2(46f, 46f));
                var caption = UIFactory.CreateText(_card, "CategoryName" + c, CategoryNames[c], 14, UITheme.TextMuted, TextAnchor.UpperCenter);
                caption.raycastTarget = false;
                caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = top;
                caption.rectTransform.pivot = new Vector2(0.5f, 1f);
                caption.rectTransform.anchoredPosition = new Vector2(cx, -96f);
                caption.rectTransform.sizeDelta = new Vector2(step, 20f);
                for (int k = 0; k < 2; k++)
                {
                    var dot = UIFactory.CreatePanel(_card, "Dot" + c + "_" + k, k == 0 ? GainColor : CostColor);
                    dot.raycastTarget = false;
                    Place(dot, top, new Vector2(0.5f, 1f), new Vector2(cx + (k == 0 ? -12f : 12f), -34f), new Vector2(12f, 12f));
                    dot.gameObject.SetActive(false);
                    _dots[c, k] = dot;
                }
            }

            // The situation, above the card.
            var story = AddText("Story", e.Story, 28, UITheme.TextPrimary, 126f, 74f);
            story.rectTransform.sizeDelta = new Vector2(-260f, 74f);

            // The card to drag: the garden speaking (Sprig), and its name underneath.
            var card = UIFactory.CreateSlicedImage(_card, "SwipeCard", UISprites.CardBackground);
            Place(card, top, new Vector2(0.5f, 1f), new Vector2(0f, -CardTop), new Vector2(CardWidth, CardHeight));
            var mood = e.Kind == EventKind.Boost ? SprigMood.Cheer : e.Kind == EventKind.Pact ? SprigMood.Happy : SprigMood.Neutral;
            var art = UIFactory.CreatePanel(card.transform, "Art", Color.white);
            art.sprite = SprigView.Portrait(mood);
            art.preserveAspect = true;
            art.raycastTarget = false;
            art.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            art.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            art.rectTransform.offsetMin = new Vector2(-150f, 70f);
            art.rectTransform.offsetMax = new Vector2(150f, -24f);
            var nameplate = UIFactory.CreateText(card.transform, "Nameplate", e.Title, 28, UITheme.Ink, TextAnchor.MiddleCenter);
            nameplate.raycastTarget = false;
            nameplate.rectTransform.anchorMin = Vector2.zero;
            nameplate.rectTransform.anchorMax = new Vector2(1f, 0f);
            nameplate.rectTransform.pivot = new Vector2(0.5f, 0f);
            nameplate.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            nameplate.rectTransform.sizeDelta = new Vector2(-30f, 52f);
            nameplate.resizeTextForBestFit = true;
            nameplate.resizeTextMinSize = 14;
            nameplate.resizeTextMaxSize = nameplate.fontSize;

            // What the leaning side says, on the top of the card (it fades in as the card leans, like the words of Reign).
            _preview = UIFactory.CreatePanel(card.transform, "Preview", new Color(UITheme.Background.r, UITheme.Background.g, UITheme.Background.b, 0f));
            _preview.raycastTarget = false;
            Place(_preview, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(CardWidth - 16f, 172f));
            _previewLabel = UIFactory.CreateText(_preview.transform, "Label", "", 30, UITheme.Ink, TextAnchor.UpperCenter);
            _previewLabel.raycastTarget = false;
            _previewLabel.rectTransform.anchorMin = Vector2.zero;
            _previewLabel.rectTransform.anchorMax = Vector2.one;
            _previewLabel.rectTransform.offsetMin = new Vector2(14f, 100f);
            _previewLabel.rectTransform.offsetMax = new Vector2(-14f, -8f);
            _previewLabel.resizeTextForBestFit = true;
            _previewLabel.resizeTextMinSize = 14;
            _previewLabel.resizeTextMaxSize = _previewLabel.fontSize;
            _previewLines = UIFactory.CreateText(_preview.transform, "Lines", "", 20, UITheme.Ink, TextAnchor.UpperCenter);
            _previewLines.supportRichText = true;
            _previewLines.raycastTarget = false;
            _previewLines.rectTransform.anchorMin = Vector2.zero;
            _previewLines.rectTransform.anchorMax = Vector2.one;
            _previewLines.rectTransform.offsetMin = new Vector2(14f, 6f);
            _previewLines.rectTransform.offsetMax = new Vector2(-14f, -52f);
            _previewLines.verticalOverflow = VerticalWrapMode.Truncate;
            _previewLines.resizeTextForBestFit = true;
            _previewLines.resizeTextMinSize = 11;
            _previewLines.resizeTextMaxSize = _previewLines.fontSize;
            SetPreviewAlpha(0f);

            _swipe = card.gameObject.AddComponent<SwipeCard>();
            _swipe.Threshold = 110f;
            _swipe.CanCommit = side => _run != null && _run.IsEventOptionAvailable(side < 0 ? 0 : 1);
            _swipe.Refused = side => ShowHint(_run.EventOptionBlockedReason(side < 0 ? 0 : 1) ?? "Not possible right now.", true);
            _swipe.Committed = side => Choose(side < 0 ? 0 : 1);
            _swipe.Progress = LeanTowards;

            _hint = AddText("Hint", "Drag the card to the left or to the right.", 18, UITheme.TextMuted, CardTop + CardHeight + 6f, 28f);

            // Under the card: the two sides by name, for a finger that does not drag (a tap takes the side).
            float rowTop = CardTop + CardHeight + 40f;
            for (int side = 0; side < 2; side++)
            {
                bool available = _run.IsEventOptionAvailable(side);
                var button = UIFactory.CreateButton(_card, "Side" + side, "", UISprites.Garden("WoodLight") ?? UISprites.CardBackground, 14);
                PlotButtonDecor.Suppress(button);
                var rect = button.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = top;
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(side == 0 ? -230f : 230f, -rowTop);
                rect.sizeDelta = new Vector2(400f, MobileSetup.TouchMin(60f));
                button.interactable = available;
                var label = button.GetComponentInChildren<Text>();
                label.text = side == 0 ? "< " + e.Options[0].Label : e.Options[1].Label + " >";
                label.fontSize = UITheme.Scaled(24);
                label.resizeTextMaxSize = UITheme.Scaled(24);
                int captured = side;
                button.onClick.AddListener(() => { if (_swipe != null) { _swipe.Commit(captured == 0 ? -1 : 1); } });
            }

            if (_run.NoEventSideAvailable)
            {
                // Neither side can be taken (it asks for what the run does not have): the card may pass, so nothing is ever stuck on it.
                _swipe.Interactable = false;
                ShowHint("Neither side is possible right now.", true);
                var pass = UIFactory.CreateButton(_card, "LetItPass", "Let it pass", UISprites.Garden("Gold") ?? UISprites.CardBackground, 22);
                var pr = pass.GetComponent<RectTransform>();
                pr.anchorMin = pr.anchorMax = top;
                pr.pivot = new Vector2(0.5f, 1f);
                pr.anchoredPosition = new Vector2(0f, -(rowTop + 70f));
                pr.sizeDelta = new Vector2(280f, MobileSetup.TouchMin(60f));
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

        private void SetPreviewAlpha(float a)
        {
            if (_preview == null) { return; }
            var bg = _preview.color; bg.a = 0.95f * a; _preview.color = bg;
            var l = _previewLabel.color; l.a = a; _previewLabel.color = l;
            var t = _previewLines.color; t.a = a; _previewLines.color = t;
        }

        /// <summary>The card leans (-1 left, +1 right, 0 at rest): the side it leans to speaks on the card and lights its dots.</summary>
        private void LeanTowards(float lean)
        {
            if (_preview == null || _run == null || _run.PendingEvent == null) { return; }
            float strength = Mathf.Clamp01((Mathf.Abs(lean) - 0.12f) / 0.45f);
            int side = lean < 0f ? 0 : 1;
            if (strength > 0f && side != _previewSide)
            {
                _previewSide = side;
                _previewLabel.text = _run.PendingEvent.Options[side].Label;
                _previewLines.text = SideText(side);
                SetDots(side);
            }
            if (strength <= 0f) { _previewSide = -1; SetDots(-1); }
            SetPreviewAlpha(strength);
        }

        /// <summary>Lights, over the icons of what the side changes, a green dot for each gain and a red one for each cost (the bigger the dot, the bigger the change).</summary>
        private void SetDots(int side)
        {
            if (_dots == null) { return; }
            var size = new float[_dots.GetLength(0), 2];
            if (side >= 0)
            {
                foreach (var effect in _run.PendingEvent.Options[side].Outcomes[0].Effects)
                {
                    int c = CategoryOf(effect), k = effect.IsGain ? 0 : 1;
                    float big = Mathf.Abs(effect.Amount) >= BigChange(effect.Kind) ? 18f : 12f;
                    size[c, k] = Mathf.Max(size[c, k], big);
                }
            }
            for (int c = 0; c < _dots.GetLength(0); c++)
            {
                for (int k = 0; k < 2; k++)
                {
                    var dot = _dots[c, k];
                    if (dot == null) { continue; }
                    dot.gameObject.SetActive(size[c, k] > 0f);
                    if (size[c, k] > 0f) { dot.rectTransform.sizeDelta = new Vector2(size[c, k], size[c, k]); }
                }
            }
        }

        private static int BigChange(EventEffectKind kind)
        {
            switch (kind)
            {
                case EventEffectKind.Pollen: return 10;
                case EventEffectKind.NextRoundSeeds:
                case EventEffectKind.RoundSeeds:
                case EventEffectKind.RemoveSeeds: return 3;
                case EventEffectKind.NextRoundEnemyHp: return 20;
                case EventEffectKind.NextRoundMult:
                case EventEffectKind.RoundMultBurst: return 3;
                default: return 2;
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
            _preview = null;
            _dots = null;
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
