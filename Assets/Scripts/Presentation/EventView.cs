using System;
using UnityEngine;
using UnityEngine.UI;
using Contigu.Core;

namespace Contigu.Presentation
{
    /// <summary>
    /// A card in the style of Reign: the situation above, one tall card in the middle that the player drags to the left or to the right; while it leans, the
    /// side it leans to shows its words on the card (green gains, red costs, no luck). Nothing hints which side is best. After the choice, what happened, then Continue. Used for the
    /// story events (every third round), the pacts (end of a round) and the boosts (when a pest falls).
    /// </summary>
    public sealed class EventView : MonoBehaviour
    {
        private RectTransform _root;
        private RectTransform _card;
        private RunManager _run;
        private Action _onResolved;
        private CanvasGroup _group;
        private Coroutine _intro;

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
            _group = overlay.gameObject.AddComponent<CanvasGroup>();
            _root.gameObject.SetActive(false);
            return _root;
        }

        public void Rebind(RunManager run)
        {
            _run = run;
        }

        public void Hide()
        {
            if (_intro != null) { StopCoroutine(_intro); _intro = null; }
            if (_group != null) { _group.alpha = 1f; }
            if (_card != null) { _card.anchoredPosition = Vector2.zero; _card.localRotation = Quaternion.identity; }
            if (_root != null) { _root.gameObject.SetActive(false); }
        }

        /// <summary>Appearance: the page fades in while the card drops in from above and settles with a small bounce; the swipe unlocks once it has landed.</summary>
        private System.Collections.IEnumerator Intro(bool unlockSwipe)
        {
            const float Fade = 0.22f, Drop = 0.5f;
            float t = 0f;
            _group.alpha = 0f;
            while (t < Drop)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Clamp01(t / Fade);
                float p = Mathf.Clamp01(t / Drop);
                float c1 = 1.70158f, c3 = c1 + 1f;
                float eased = 1f + c3 * Mathf.Pow(p - 1f, 3f) + c1 * Mathf.Pow(p - 1f, 2f);   // ease-out-back
                _card.anchoredPosition = new Vector2(0f, (1f - eased) * 700f);
                _card.localRotation = Quaternion.Euler(0f, 0f, (1f - eased) * -6f);
                yield return null;
            }
            _group.alpha = 1f;
            _card.anchoredPosition = Vector2.zero;
            _card.localRotation = Quaternion.identity;
            if (unlockSwipe && _swipe != null) { _swipe.Interactable = true; }
            _intro = null;
        }

        /// <summary>Leaving: the page turns (doodles pop over the screen), and the card goes away under it; the shop is revealed as the doodles pop back out.</summary>
        private void Leave()
        {
            var canvas = _root != null ? _root.GetComponentInParent<Canvas>() : null;
            PageTurn.Play(this, canvas != null ? canvas.rootCanvas.transform : null, () =>
            {
                Hide();
                Clear();
                if (_onResolved != null) { _onResolved(); }
            });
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
            if (_group != null) { _group.alpha = 1f; }
            if (!MotionSettings.Reduced && _swipe != null)
            {
                bool unlock = _swipe.Interactable;
                _swipe.Interactable = false;
                _intro = StartCoroutine(Intro(unlock));
            }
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
        private const float CardWidth = 400f, CardHeight = 500f, CardTop = 128f;

        private SwipeCard _swipe;
        private Text _hint;
        private Image _preview;
        private Text _previewLabel, _previewLines;
        private CanvasGroup _previewGroup;
        private int _previewSide = -1;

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
            BuildDoodles(e.Id);   // first: they sit under everything else, the card included
            AddText("Kicker", e.Kind == EventKind.Pact ? "The round is won... one more thing before the shop" : e.Kind == EventKind.Boost ? "A pest has fallen..." : "Something happens...", 20, UITheme.TextMuted, 2f, 30f);

            // The situation, above the card.
            var story = AddText("Story", e.Story, 28, UITheme.TextPrimary, 40f, 78f);
            story.rectTransform.sizeDelta = new Vector2(-260f, 74f);

            // The card to drag: the garden speaking (Sprig), and its name underneath.
            var card = UIFactory.CreateSlicedImage(_card, "SwipeCard", UISprites.CardBackground);
            Place(card, top, new Vector2(0.5f, 1f), new Vector2(0f, -CardTop), new Vector2(CardWidth, CardHeight));
            // Each card has its own scene (3 drawings, boiling line); the card's paper is tinted by its kind, and a few doodles sit around it.
            card.color = e.Kind == EventKind.Pact ? new Color(0.93f, 0.90f, 1f) : e.Kind == EventKind.Boost ? new Color(0.92f, 1f, 0.92f) : Color.white;
            var art = UIFactory.CreatePanel(card.transform, "Art", Color.white);
            art.sprite = string.IsNullOrEmpty(e.Art) ? null : Resources.Load<Sprite>("Scenes/" + e.Art);
            if (art.sprite == null) { art.sprite = SprigView.Portrait(e.Kind == EventKind.Boost ? SprigMood.Cheer : e.Kind == EventKind.Pact ? SprigMood.Happy : SprigMood.Neutral); }
            else { SpriteFlipbook.Attach(art, "Scenes"); }
            art.preserveAspect = true;
            art.raycastTarget = false;
            art.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            art.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            art.rectTransform.offsetMin = new Vector2(-170f, 66f);
            art.rectTransform.offsetMax = new Vector2(170f, -20f);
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
            _preview = UIFactory.CreatePanel(card.transform, "Preview", new Color(UITheme.Background.r, UITheme.Background.g, UITheme.Background.b, 0.97f));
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
            _previewGroup = _preview.gameObject.AddComponent<CanvasGroup>();
            _previewGroup.blocksRaycasts = false;
            SetPreviewAlpha(0f);

            _swipe = card.gameObject.AddComponent<SwipeCard>();
            _swipe.Threshold = 110f;
            _swipe.CanCommit = side => _run != null && _run.IsEventOptionAvailable(side < 0 ? 0 : 1);
            _swipe.Refused = side => ShowHint(_run.EventOptionBlockedReason(side < 0 ? 0 : 1) ?? "Not possible right now.", true);
            _swipe.Committed = side => Choose(side < 0 ? 0 : 1);
            _swipe.Progress = LeanTowards;

            _hint = AddText("Hint", "Drag the card to the left or to the right.", 18, UITheme.TextMuted, CardTop + CardHeight + 6f, 28f);

            if (_run.NoEventSideAvailable)
            {
                // Neither side can be taken (it asks for what the run does not have): the card may pass, so nothing is ever stuck on it.
                _swipe.Interactable = false;
                ShowHint("Neither side is possible right now.", true);
                var pass = UIFactory.CreateButton(_card, "LetItPass", "Let it pass", UISprites.Garden("Gold") ?? UISprites.CardBackground, 22);
                var pr = pass.GetComponent<RectTransform>();
                pr.anchorMin = pr.anchorMax = top;
                pr.pivot = new Vector2(0.5f, 1f);
                pr.anchoredPosition = new Vector2(0f, -(CardTop + CardHeight + 44f));
                pr.sizeDelta = new Vector2(280f, MobileSetup.TouchMin(60f));
                pass.onClick.AddListener(() =>
                {
                    if (_run != null && _run.DismissBlockedEvent())
                    {
                        Leave();
                    }
                });
            }
        }

        /// <summary>A few faint notebook doodles around the card (always the same for a given card), so the stage is not a blank page.</summary>
        private void BuildDoodles(int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                var doodle = UIFactory.CreatePanel(_card, "Doodle" + i, new Color(1f, 1f, 1f, 0.42f));
                doodle.sprite = Resources.Load<Sprite>("Icons/Doodles/Doodle_" + rng.Next(8));
                doodle.preserveAspect = true;
                doodle.raycastTarget = false;
                float side = i % 2 == 0 ? -1f : 1f;
                float size = 70f + rng.Next(0, 60);
                float x = side * (CardWidth * 0.5f + size * 0.75f + 30f + rng.Next(0, 170));   // clear of the card, even tilted
                float y = -(CardTop + 30f + rng.Next(0, (int)CardHeight - 90));
                Place(doodle, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
                doodle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rng.Next(-25, 25));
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
            // A CanvasGroup, not the text colors: the rich-text color tags of the lines carry their own opaque color.
            if (_previewGroup != null) { _previewGroup.alpha = a; }
        }

        /// <summary>The card leans (-1 left, +1 right, 0 at rest): the side it leans to speaks on the card.</summary>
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
            }
            if (strength <= 0f) { _previewSide = -1; }
            SetPreviewAlpha(strength);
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
            _previewGroup = null;
            _hint = null;
            // No result screen: straight back to the shop (or the round); what happened is told by the caller's status line (LastEventResult).
            Leave();
        }
    }
}
