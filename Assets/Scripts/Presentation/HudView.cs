using System.Collections;
using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Contigu.Presentation
{
    /// <summary>
    /// Two full-width progress bars flush against the top and bottom edges of the screen: the top bar tracks
    /// round score against the round's quota, the bottom bar tracks remaining piece budget for the round.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        public const float BarHeight = 68f;
        private static readonly Dictionary<EnemyId, Sprite> _enemySpriteCache = new Dictionary<EnemyId, Sprite>();
        private RectTransform _scoreFillRect;
        private Text _scoreLabel;
        private RectTransform _piecesFillRect;
        private Text _piecesLabel;
        private RectTransform _piecesAnchor;
        private Coroutine _lowPiecesPulseCoroutine;
        private const float LowPiecesWarningRatio = 0.2f;
        private const float LowPiecesPulseAmplitude = 0.1f;
        private const float LowPiecesPulseSpeed = 4f;
        private RectTransform _lueurContainer;
        private Text _lueurLabel;
        // Always-visible top-left "Round X/Y" readout — unlike the score bar's own round label, this one
        // keeps showing during an encounter (when _isEncounterMode hides the score bar entirely).
        private Text _roundChipLabel;
        private Image _weatherChipIcon;
        // Defaults match round 1 so the first SetScores call (before Refresh's own SetRound runs) never shows a stale 0/0.
        private int _roundNumber = 1;
        private int _roundCount = RunConfig.RoundCount;

        /// <summary>True while the score bar is hidden in favor of the enemy icon row. While true, SetScores is a no-op.</summary>
        private bool _isEncounterMode;

        /// <summary>The ScoreBar's own root, hidden entirely during an encounter round. Captured by climbing from _scoreFillRect's parent rather than widening BuildBar's signature just for this.</summary>
        private GameObject _scoreBarRoot;

        private const int MaxEnemyIcons = 6;
        private const float EnemyIconSize = 90f;   // 72 before: the enemies are drawn 25% bigger
        private const float EnemySlotWidth = 100f;
        private const float EnemyIconTopPadding = EnemyHpBarTopMargin + EnemyHpBarHeight + 4f;   // under the HP bar
        // The HP bar sits above each icon (4 top margin + 18 bar height + 4 gap before the icon), with the HP text in its middle:
        // the icon's top padding is derived from it.
        private const float EnemyHpBarTopMargin = 4f;
        private const float EnemyHpBarHeight = 18f;   // thick enough to hold the HP text in its middle
        // The band = HP bar + portrait + a little room below (the HP text no longer takes a line under the portrait).
        // GameBootstrap's status text position derives from this directly (see BuildUI), so the two stay in sync.
        public const float EnemyBandHeight = EnemyIconTopPadding + EnemyIconSize + 6f;
        private GameObject _enemyBandRoot;
        private readonly List<GameObject> _enemySlots = new List<GameObject>();
        private readonly List<Image> _enemyHpBarBackgrounds = new List<Image>();
        private readonly List<RectTransform> _enemyHpBarFills = new List<RectTransform>();

        /// <summary>
        /// True once a slot's death has actually been revealed (icon tinted dead-gray by
        /// <see cref="SetEnemyHpDisplay"/>, not merely true in Core). <see cref="SetEncounter"/> reads this
        /// instead of EnemyInstance.IsDead so a kill stays alive-looking until the HP drain animation finishes.
        /// Reset to all-false when a new round's encounter arrives.
        /// </summary>
        private readonly bool[] _enemySlotRevealedDead = new bool[MaxEnemyIcons];

        /// <summary>Which EnemyInstance list <see cref="_enemySlotRevealedDead"/> was last reset for — compared by reference, never by value.</summary>
        private IReadOnlyList<EnemyInstance> _lastEncounterRefForDeathReveal;
        private readonly List<Image> _enemyIconImages = new List<Image>();
        private readonly List<Text> _enemyIconLabels = new List<Text>();
        private readonly List<EnemyIconView> _enemyIconViews = new List<EnemyIconView>();
        private readonly List<Image> _enemyTargetMarks = new List<Image>();

        /// <summary>Raised with the slot index when the player taps a pest's portrait: that pest becomes the target of the damage.</summary>
        public event System.Action<int> EnemyClicked;
        // Shield overlay per enemy slot (Reclaimer's first-hit shield, see EnemyInstance.HasShield); _shieldHeld keeps it on screen
        // after the model already spent it, until the presentation layer breaks it (BreakShield).
        private readonly List<Image> _enemyShieldImages = new List<Image>();
        // Per-slot idle animation / countdown (see Update, PlayEnemyAct).
        private readonly List<RectTransform> _enemyIconBackgrounds = new List<RectTransform>();
        private readonly List<Vector2> _enemyIconBasePositions = new List<Vector2>();
        private readonly List<EnemyId?> _slotEnemyIds = new List<EnemyId?>();
        private readonly List<GameObject> _enemyTickBadges = new List<GameObject>();
        private readonly List<Text> _enemyTickLabels = new List<Text>();
        private readonly float[] _enemyActPunch = new float[MaxEnemyIcons];
        private readonly float[] _enemyHurtShake = new float[MaxEnemyIcons];
        private int _enemyTickCountdown = 6;
        private readonly List<bool> _shieldHeld = new List<bool>();
        /// <summary>One slot's active hurt-flash or effect-pulse coroutine, if any — stopped and replaced rather than left to run alongside a newly triggered one on the same icon (see PlayEnemyHurtEffect/PlayEnemyEffectPulse).</summary>
        private readonly Coroutine[] _enemyIconEffectCoroutines = new Coroutine[MaxEnemyIcons];
        private TooltipView _tooltip;

        public void Build(Transform parent, Transform lueurParent, TooltipView tooltip)
        {
            _tooltip = tooltip;
            BuildBar(parent, "ScoreBar", UITheme.ButtonSelected, top: true, out _scoreFillRect, out _scoreLabel);
            _scoreBarRoot = _scoreFillRect.parent.gameObject;
            BuildBar(parent, "PiecesBar", UITheme.Success, top: false, out _piecesFillRect, out _piecesLabel);
            BuildEnemyBand(parent);
            // Built after the score bar/enemy band so it renders as a later sibling, on top of either —
            // both of them occupy the full top edge and hide/show depending on HasActiveEncounter (see
            // Refresh), so without its own always-visible readout the round number disappears entirely
            // during an encounter (the score bar, the only other place it showed, gets hidden then).
            BuildRoundChip(parent);

            // Lueur is a whole-run currency (see RunManager.Lueur), shown as a rotated-square "diamond" icon
            // plus number in a horizontal layout group that sizes to its contents.
            _lueurContainer = UIFactory.CreateUIObject("LueurContainer", lueurParent);
            var lueurLayout = _lueurContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
            lueurLayout.spacing = 12f;
            lueurLayout.padding = new RectOffset(20, 22, 6, 8);
            // A golden planter behind the Pollen (gold bed, pale-gold soil), like the boxes of the left column, so it reads as a real counter and not a loose icon.
            var lueurPill = _lueurContainer.gameObject.AddComponent<Image>();
            lueurPill.sprite = UISprites.Garden("GoldLight") ?? UISprites.CardBackground;
            lueurPill.type = Image.Type.Sliced;
            lueurPill.color = Color.white;
            lueurLayout.childAlignment = TextAnchor.MiddleCenter;
            lueurLayout.childControlWidth = true;
            lueurLayout.childControlHeight = true;
            lueurLayout.childForceExpandWidth = false;
            lueurLayout.childForceExpandHeight = false;
            var lueurFitter = _lueurContainer.gameObject.AddComponent<ContentSizeFitter>();
            lueurFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            lueurFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var lueurIcon = UIFactory.CreatePanel(_lueurContainer, "LueurIcon", VisualDefaults.GoldenColor);
            lueurIcon.rectTransform.sizeDelta = new Vector2(35f, 35f);
            if (VisualDefaults.PollenSprite != null)
            {
                lueurIcon.sprite = VisualDefaults.PollenSprite;
                lueurIcon.color = Color.white;
                SpriteFlipbook.Attach(lueurIcon, "Icons");   // the scribbled ball is redrawn three ways, over and over
                lueurIcon.preserveAspect = true;
            }
            else
            {
                lueurIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            // Plain Image has no ILayoutElement, so without this the HorizontalLayoutGroup gives it zero width.
            var lueurIconLayout = lueurIcon.gameObject.AddComponent<LayoutElement>();
            lueurIconLayout.preferredWidth = 46f;
            lueurIconLayout.preferredHeight = 46f;

            _lueurLabel = UIFactory.CreateText(_lueurContainer, "LueurLabel", "", Mathf.RoundToInt(58f / UITheme.TextScale), UITheme.Ink);
            _lueurLabel.alignment = TextAnchor.MiddleCenter;
            // A fixed width for the number (room for three digits): the pill behind it never grows or shrinks while the count rolls up.
            var lueurLabelLayout = _lueurLabel.gameObject.AddComponent<LayoutElement>();
            lueurLabelLayout.minWidth = 100f;
            _lueurContainer.gameObject.AddComponent<PollenFx>().Init(lueurIcon.rectTransform, _lueurLabel);
            // The pill behind the Pollen is also what catches the pointer for the tooltip below (a GameObject holds only one Image).
            _lueurContainer.gameObject.AddComponent<HoverTooltip>().Init(tooltip, "Pollen",
                "Your money. You earn it by harvesting lines with several colors, from seeds left unplanted at the end of a round, and from some fertilizers. Spend it in the shop between rounds.", "Currency", UITheme.TextMuted);
        }

        /// <summary>Builds a flat track rectangle plus a solid-color fill rectangle, rather than a sprite-based slider, so the bar fully follows UITheme colors.</summary>
        private static void BuildBar(Transform parent, string name, Color fillColor, bool top,
            out RectTransform fillRect, out Text label)
        {
            float edgeY = top ? 1f : 0f;
            var bg = UIFactory.CreatePanel(parent, name, UITheme.PanelLight);
            UIFactory.AddThickOutline(bg, UITheme.Border);
            // Stretched full-width and flush against the top or bottom edge (zero anchoredPosition means no gap).
            bg.rectTransform.anchorMin = new Vector2(0f, edgeY);
            bg.rectTransform.anchorMax = new Vector2(1f, edgeY);
            bg.rectTransform.pivot = new Vector2(0.5f, edgeY);
            bg.rectTransform.anchoredPosition = Vector2.zero;
            bg.rectTransform.sizeDelta = new Vector2(0f, BarHeight);

            // The fill's right edge is driven directly by anchorMax.x (see SetRatio), a layout resize rather than Image.Type.Filled.
            var fillImg = UIFactory.CreatePanel(bg.transform, "Fill", fillColor);
            var rt = fillImg.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var text = UIFactory.CreateText(bg.transform, "Label", "", 32, UITheme.TextPrimary);
            UIFactory.StretchFull(text.rectTransform);

            fillRect = rt;
            label = text;
        }

        /// <summary>
        /// Small always-visible chip in the top-left corner showing "Round X/Y" — unlike the score bar's own
        /// round label (folded into SetScores), this one keeps showing during an encounter, when SetScores is
        /// a no-op and the score bar itself is hidden behind the enemy band.
        /// </summary>
        private void BuildRoundChip(Transform parent)
        {
            var chip = UIFactory.CreatePanel(parent, "RoundChip", UITheme.PanelLight);
            UIFactory.AddThickOutline(chip, UITheme.Border);
            chip.rectTransform.anchorMin = new Vector2(0f, 1f);
            chip.rectTransform.anchorMax = new Vector2(0f, 1f);
            chip.rectTransform.pivot = new Vector2(0f, 1f);
            chip.rectTransform.anchoredPosition = new Vector2(16f, -16f);
            chip.rectTransform.sizeDelta = new Vector2(150f, 40f);

            _roundChipLabel = UIFactory.CreateText(chip.transform, "RoundChipLabel", "Round " + _roundNumber + "/" + _roundCount, 24, UITheme.TextPrimary);
            UIFactory.StretchFull(_roundChipLabel.rectTransform);
            // The round now sits in the banner of the left column's score card: no second readout up here (the label stays, hidden, so SetRound keeps working).
            chip.gameObject.SetActive(false);

            // This round's weather, as a card of its own (placed in the left column by GameBootstrap): big icon, name and what it does.
            // A planter whose bed follows the weather (wood for clear skies, red for a harsh one, green for the others; see WeatherPlot).
            var card = UIFactory.CreateSlicedImage(parent, "WeatherCard", UISprites.Garden("WoodLight") ?? UISprites.CardBackground);
            _weatherCardImage = card;
            card.color = Color.white;
            UIFactory.AddDropShadow(card, 6f, 0.4f);
            WeatherCard = card.rectTransform;
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            card.rectTransform.sizeDelta = new Vector2(280f, WeatherCardHeight);
            // No tooltip: the card already says everything the tooltip used to.

            // The icon in a dark rounded frame on the left (this frame is what pulses when the weather's effect triggers).
            var frame = UIFactory.CreateSlicedImage(card.transform, "WeatherIconFrame", UISprites.CardBackground);
            // No dark frame around the icon any more (invisible, kept as the thing that pulses when the weather's effect triggers).
            frame.color = new Color(1f, 1f, 1f, 0f);
            frame.raycastTarget = false;
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            frame.rectTransform.pivot = new Vector2(0f, 0.5f);
            frame.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            frame.rectTransform.sizeDelta = new Vector2(54f, 54f);
            _weatherChipIcon = UIFactory.CreatePanel(frame.transform, "WeatherIcon", Color.white);
            _weatherChipIcon.preserveAspect = true;
            _weatherChipIcon.raycastTarget = false;
            UIFactory.StretchFull(_weatherChipIcon.rectTransform);
            _weatherChipIcon.rectTransform.offsetMin = Vector2.zero;
            _weatherChipIcon.rectTransform.offsetMax = Vector2.zero;

            _weatherNameLabel = UIFactory.CreateText(card.transform, "WeatherName", "", 21, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            _weatherNameLabel.raycastTarget = false;
            _weatherNameLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _weatherNameLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _weatherNameLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _weatherNameLabel.rectTransform.offsetMin = new Vector2(76f, -34f);
            _weatherNameLabel.rectTransform.offsetMax = new Vector2(-8f, -6f);
            _weatherNameLabel.resizeTextForBestFit = true;
            _weatherNameLabel.resizeTextMinSize = 12;
            _weatherNameLabel.resizeTextMaxSize = UITheme.Scaled(21);
            _weatherNameLabel.verticalOverflow = VerticalWrapMode.Truncate;

            _weatherEffectLabel = UIFactory.CreateText(card.transform, "WeatherEffect", "", 12, UITheme.TextMuted, TextAnchor.UpperLeft);
            _weatherEffectLabel.raycastTarget = false;
            _weatherEffectLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _weatherEffectLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _weatherEffectLabel.rectTransform.offsetMin = new Vector2(76f, 6f);
            _weatherEffectLabel.rectTransform.offsetMax = new Vector2(-8f, -34f);
            // Best fit only shrinks the text when its height is bounded (with "overflow" a long description just runs out of the card).
            _weatherEffectLabel.verticalOverflow = VerticalWrapMode.Truncate;
            _weatherEffectLabel.resizeTextForBestFit = true;
            _weatherEffectLabel.resizeTextMinSize = 9;
            _weatherEffectLabel.resizeTextMaxSize = UITheme.Scaled(15);
            _weatherEffectLabel.fontSize = UITheme.Scaled(15);
            _weatherEffectLabel.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>Height of the weather card in the left column.</summary>
        public const float WeatherCardHeight = 96f;
        private static readonly Color WeatherCalmTint = new Color(1f, 0.969f, 0.910f, 1f);
        private static readonly Color WeatherHarshTint = new Color(1f, 0.84f, 0.78f, 1f);
        private static readonly Color WeatherGoodTint = new Color(0.86f, 0.96f, 0.84f, 1f);
        /// <summary>The tint of a weather card: neutral for clear skies, red-ish for a harsh weather, green-ish for the others (shared with the shop's "Coming up" box).</summary>
        /// <summary>The planter of a weather card in the left column: wood for clear skies, red for a harsh weather, green for the others.</summary>
        internal static Sprite WeatherPlot(WeatherId weather)
        {
            string name = weather == WeatherId.Clear ? "WoodLight" : WeatherCatalog.IsHarsh(weather) ? "RedLight" : "GreenLight";
            return UISprites.Garden(name) ?? UISprites.Garden("WoodLight") ?? UISprites.CardBackground;
        }

        internal static Color WeatherTint(WeatherId weather)
        {
            return weather == WeatherId.Clear ? WeatherCalmTint : WeatherCatalog.IsHarsh(weather) ? WeatherHarshTint : WeatherGoodTint;
        }

        private Image _weatherCardImage;
        private Text _weatherNameLabel;
        private Text _weatherEffectLabel;

        /// <summary>The weather card: GameBootstrap sizes it to the left column and puts it between the score card and the fertilizers.</summary>
        public RectTransform WeatherCard { get; private set; }

        private Coroutine _weatherPulseCoroutine;

        /// <summary>Pulse + shake of the weather icon, played whenever the weather's effect triggers.</summary>
        public void PulseWeather()
        {
            if (_weatherChipIcon == null || !_weatherChipIcon.gameObject.activeInHierarchy)
            {
                return;
            }
            if (_weatherPulseCoroutine != null)
            {
                StopCoroutine(_weatherPulseCoroutine);
            }
            _weatherPulseCoroutine = StartCoroutine(WeatherPulseRoutine());
        }

        private System.Collections.IEnumerator WeatherPulseRoutine()
        {
            const float duration = 0.6f;
            var rt = (RectTransform)_weatherChipIcon.transform.parent;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                float scale = 1f + 0.45f * Mathf.Sin(Mathf.Min(1f, p * 1.6f) * Mathf.PI);
                rt.localScale = new Vector3(scale, scale, 1f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * 42f) * 14f * (1f - p));
                yield return null;
            }
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            _weatherPulseCoroutine = null;
        }

        /// <summary>Shows this round's weather on the weather card.</summary>
        public void SetWeather(WeatherId weather, PieceColor? color = null, float intensity = 1f)
        {
            if (_weatherChipIcon == null)
            {
                return;
            }
            _weatherChipIcon.sprite = VisualDefaults.GetWeatherSprite(weather);
            _weatherChipIcon.enabled = _weatherChipIcon.sprite != null;
            string weatherName = VisualDefaults.GetWeatherName(weather, color);
            string weatherDescription = VisualDefaults.GetWeatherDescription(weather, color, intensity);
            // Same colored keywords as everywhere else: the flower's color on its name, Pollen / pts / Mult in theirs.
            _weatherNameLabel.supportRichText = true;
            _weatherEffectLabel.supportRichText = true;
            _weatherNameLabel.text = DescriptionTextFormatter.ColorizeFlowers(weatherName);
            // "Pollen" in a weather's effect is the Pollen icon (see InlineIconLabel).
            InlineIconLabel.Set(_weatherEffectLabel, weather == WeatherId.Clear ? "Nothing to plan around today." : DescriptionTextFormatter.ColorizeOnLight(weatherDescription, 13), VisualDefaults.PollenSprite);
            _weatherCardImage.sprite = WeatherPlot(weather);
            _weatherCardImage.color = Color.white;
        }

        /// <summary>
        /// A light band flush against the top edge holding a row of small square portraits, one per enemy
        /// slot up to <see cref="MaxEnemyIcons"/>, left-to-right in targeting order (leftmost always takes
        /// damage first, see RunManager.ApplyDamageToEncounter), each with an HP readout below its icon.
        /// Built once, hidden until SetEncounter populates and shows the slots the current encounter needs.
        /// </summary>
        private void BuildEnemyBand(Transform parent)
        {
            // A plain dark slate band: the golden Pollen and the cream chips read on it, and nothing competes with the pests.
            // Notebook style: the hand-drawn "Card" sprite (its own outline) tinted warm white, no engine outline.
            var band = UIFactory.CreateSlicedImage(parent, "EnemyBand", UISprites.CardBackground);
            band.color = new Color(1f, 0.96f, 0.88f, 1f);
            band.rectTransform.anchorMin = new Vector2(0f, 1f);
            band.rectTransform.anchorMax = new Vector2(1f, 1f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.anchoredPosition = Vector2.zero;
            band.rectTransform.sizeDelta = new Vector2(0f, EnemyBandHeight);
            _enemyBandRoot = band.gameObject;

            var row = UIFactory.CreateUIObject("EnemyIconRow", band.transform);
            row.anchorMin = new Vector2(0.5f, 0.5f);
            row.anchorMax = new Vector2(0.5f, 0.5f);
            row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = Vector2.zero;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            var fitter = row.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < MaxEnemyIcons; i++)
            {
                var slot = UIFactory.CreateUIObject("EnemySlot" + i, row);
                // Explicit size (not just the LayoutElement's preferred size) so the
                // icon/label below, anchored relative to this rect, don't depend on
                // Unity's implicit zero-size default rect for a freshly created
                // RectTransform — childControlHeight/Width is false on the row's
                // HorizontalLayoutGroup, so nothing else would ever set this.
                float slotHeight = EnemyBandHeight - 2f;
                slot.sizeDelta = new Vector2(EnemySlotWidth, slotHeight);
                var slotLayoutElement = slot.gameObject.AddComponent<LayoutElement>();
                slotLayoutElement.preferredWidth = EnemySlotWidth;
                slotLayoutElement.preferredHeight = slotHeight;

                // Small HP bar directly above the portrait — same flat track+fill construction as
                // HudView's own score/pieces bars (see BuildBar), just scaled down to fit this slot.
                var hpBarBackground = UIFactory.CreatePanel(slot, "EnemyHpBarBg" + i, UITheme.PanelLight);
                UIFactory.AddThickOutline(hpBarBackground, UITheme.Border, 1.5f);
                hpBarBackground.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                hpBarBackground.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                hpBarBackground.rectTransform.pivot = new Vector2(0.5f, 1f);
                hpBarBackground.rectTransform.anchoredPosition = new Vector2(0f, -EnemyHpBarTopMargin);
                hpBarBackground.rectTransform.sizeDelta = new Vector2(EnemyIconSize, EnemyHpBarHeight);

                var hpBarFill = UIFactory.CreatePanel(hpBarBackground.transform, "EnemyHpBarFill" + i, UITheme.Danger);
                var hpBarFillRect = hpBarFill.rectTransform;
                hpBarFillRect.anchorMin = new Vector2(0f, 0f);
                hpBarFillRect.anchorMax = new Vector2(1f, 1f);
                hpBarFillRect.offsetMin = Vector2.zero;
                hpBarFillRect.offsetMax = Vector2.zero;

                // Plain background panel behind the sprite — no outline (see README for why one was tried and
                // dropped: even moved here off the sprite itself, the player still read it as an unwanted box
                // around each portrait).
                // The target mark: a hand-drawn reticle (ring and four red arrow heads, 3 boiling-line drawings) around the pest the damage goes to (hidden on the others).
                var targetMark = UIFactory.CreatePanel(slot, "EnemyTarget" + i, Color.white);
                targetMark.sprite = Resources.Load<Sprite>("Icons/TargetMark");
                targetMark.preserveAspect = true;
                targetMark.raycastTarget = false;
                SpriteFlipbook.Attach(targetMark, "Icons", 1.33f); // the reticle boils 33 % faster than the other drawings
                targetMark.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                targetMark.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                targetMark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                targetMark.rectTransform.anchoredPosition = new Vector2(0f, -(EnemyIconTopPadding + EnemyIconSize * 0.5f));
                // Just a little wider than the portrait (it was +44 and its ring hid the HP bar above).
                targetMark.rectTransform.sizeDelta = new Vector2(EnemyIconSize + 14f, EnemyIconSize + 14f);
                targetMark.gameObject.SetActive(false);
                _enemyTargetMarks.Add(targetMark);

                var iconBackground = UIFactory.CreatePanel(slot, "EnemyIconBackground" + i, new Color(1f, 1f, 1f, 0f));
                iconBackground.raycastTarget = false;
                iconBackground.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                iconBackground.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                iconBackground.rectTransform.pivot = new Vector2(0.5f, 1f);
                iconBackground.rectTransform.anchoredPosition = new Vector2(0f, -EnemyIconTopPadding);
                iconBackground.rectTransform.sizeDelta = new Vector2(EnemyIconSize, EnemyIconSize);

                var icon = UIFactory.CreatePanel(iconBackground.transform, "EnemyIcon" + i, Color.white);
                icon.preserveAspect = true;
                UIFactory.StretchFull(icon.rectTransform);
                // Faux 3D: the portrait is a block (see Design/Enemies/add_depth.py); a soft shadow under it sets it down on the board.
                UIFactory.AddDropShadow(icon, 5f, 0.45f);

                // Hover tooltip with this enemy's On-Shuffle effect — Init'd fresh each SetEncounter call below.
                var iconView = icon.gameObject.AddComponent<EnemyIconView>();
                int slotIndex = i;
                iconView.Clicked += () => { if (EnemyClicked != null) { EnemyClicked(slotIndex); } };

                var shieldImage = UIFactory.CreatePanel(iconBackground.transform, "EnemyShield" + i, Color.white);
                shieldImage.raycastTarget = false;
                shieldImage.preserveAspect = true;
                shieldImage.sprite = Resources.Load<Sprite>("Icons/Shield");
                SpriteFlipbook.Attach(shieldImage, "Icons");
                UIFactory.StretchFull(shieldImage.rectTransform);
                // Linework shield (notebook style), a little smaller than the portrait so it does not bury the pest.
                shieldImage.rectTransform.offsetMin = new Vector2(12f, 12f);
                shieldImage.rectTransform.offsetMax = new Vector2(-12f, -12f);
                shieldImage.gameObject.SetActive(false);
                _enemyShieldImages.Add(shieldImage);
                _shieldHeld.Add(false);
                _enemyIconBackgrounds.Add(iconBackground.rectTransform);
                _enemyIconBasePositions.Add(iconBackground.rectTransform.anchoredPosition);
                _slotEnemyIds.Add(null);

                // Countdown to a timed enemy trick (Bramble, Blightmoth), top-right corner of the portrait.
                var tickBadge = UIFactory.CreatePanel(iconBackground.transform, "EnemyTickBadge" + i, UITheme.Danger);
                tickBadge.raycastTarget = false;
                UIFactory.AddThickOutline(tickBadge, UITheme.Border, 1.5f);
                tickBadge.rectTransform.anchorMin = new Vector2(1f, 1f);
                tickBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
                tickBadge.rectTransform.pivot = new Vector2(1f, 1f);
                tickBadge.rectTransform.anchoredPosition = new Vector2(2f, 2f);
                tickBadge.rectTransform.sizeDelta = new Vector2(22f, 22f);
                var tickLabel = UIFactory.CreateText(tickBadge.transform, "TickLabel", "", 15, UITheme.TextPrimary);
                tickLabel.raycastTarget = false;
                UIFactory.StretchFull(tickLabel.rectTransform);
                tickBadge.gameObject.SetActive(false);
                _enemyTickBadges.Add(tickBadge.gameObject);
                _enemyTickLabels.Add(tickLabel);

                // The HP text sits in the middle of its bar (a child of the bar's track, drawn over the fill).
                var label = UIFactory.CreateText(hpBarBackground.transform, "Hp", "", 14, UITheme.TextOnBackground);
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                var labelOutline = label.gameObject.AddComponent<Outline>();
                labelOutline.effectColor = UITheme.TextHalo;
                labelOutline.effectDistance = new Vector2(1.5f, -1.5f);
                UIFactory.StretchFull(label.rectTransform);

                // Draw order inside the slot: portrait, then the reticle over it (it was hidden behind the big pests), then the HP bar over both.
                targetMark.transform.SetAsLastSibling();
                hpBarBackground.transform.SetAsLastSibling();

                slot.gameObject.SetActive(false);
                _enemySlots.Add(slot.gameObject);
                SpriteFlipbook.Attach(icon);
                _enemyIconImages.Add(icon);
                _enemyIconLabels.Add(label);
                _enemyIconViews.Add(iconView);
                _enemyHpBarBackgrounds.Add(hpBarBackground);
                _enemyHpBarFills.Add(hpBarFillRect);
            }
            _enemyBandRoot.SetActive(false);
        }

        /// <summary>Resizes a bar's fill rect so its right edge sits at <paramref name="ratio"/> (0-1) of the bar's width.</summary>
        private static void SetRatio(RectTransform fillRect, float ratio)
        {
            var max = fillRect.anchorMax;
            max.x = Mathf.Clamp01(ratio);
            fillRect.anchorMax = max;
        }

        /// <summary>The Pollen count text, shared with the shop so there is only ever one counter (see ShopView.UseSharedLueur).</summary>
        public Text LueurLabel
        {
            get { return _lueurLabel; }
        }

        /// <summary>Anchor for the Lueur readout — the presentation layer flies each Lueur group's popup toward this point (see GameBootstrap.PlayPlacementSequence).</summary>
        public RectTransform LueurLabelTransform
        {
            get { return _lueurContainer; }
        }

        /// <summary>Anchor on the pieces bar — the presentation layer flies each round-end "unused piece -> Lueur" popup from this point (see GameBootstrap.PlayRoundEndLueurBonusSequence).</summary>
        public RectTransform PiecesBarTransform
        {
            get { return _piecesAnchor != null ? _piecesAnchor : _piecesLabel.rectTransform; }
        }

        /// <summary>Marks the pest the damage goes to (-1 for none).</summary>
        public void SetTarget(int index)
        {
            if (_targetHeld) return;
            for (int i = 0; i < _enemyTargetMarks.Count; i++)
            {
                _enemyTargetMarks[i].gameObject.SetActive(i == index && i < _enemySlots.Count && _enemySlots[i].activeSelf);
            }
        }

        private bool _targetHeld;

        /// <summary>Keeps the reticle where it is (on a pest about to die) until ReleaseTarget, so it doesn't jump before the tally and the death fade-out end.</summary>
        public void HoldTarget() { _targetHeld = true; }

        public void ReleaseTarget(RunManager run)
        {
            if (!_targetHeld) return;
            _targetHeld = false;
            SetTarget(run != null && run.HasActiveEncounter ? run.EffectiveTargetIndex : -1);
        }

        public void Refresh(RunManager run)
        {
            SetRound(run.CurrentRoundNumber, run.IsEndless ? 0 : run.Challenge.RoundCount);
            SetWeather(run.CurrentWeather, run.CurrentWeatherColor, run.WeatherIntensity);
            _enemyTickCountdown = run.PlacementsUntilEnemyTick;
            SetPieces(run.PiecesRemainingThisRound, run.CurrentBudget);
            if (run.HasActiveEncounter)
            {
                SetEncounter(run.CurrentEncounter);
                SetTarget(run.EffectiveTargetIndex);
            }
            else
            {
                if (_isEncounterMode)
                {
                    _isEncounterMode = false;
                    _scoreBarRoot.SetActive(true);
                    _enemyBandRoot.SetActive(false);
                }
                SetScores(run.RoundScore, run.CurrentQuota);
            }
            SetLueur(run.Lueur);
        }

        /// <summary>Which round is in progress, folded into the score bar's label by SetScores. Stored rather than passed to SetScores directly since it doesn't change across a single placement's score cascade.</summary>
        public void SetRound(int roundNumber, int roundCount)
        {
            _roundNumber = roundNumber;
            _roundCount = roundCount;
            if (_roundChipLabel != null)
            {
                _roundChipLabel.text = _roundCount > 0 ? "Round " + _roundNumber + "/" + _roundCount : "Round " + _roundNumber + " (Endless)";
            }
        }

        /// <summary>Updates just the Lueur label, letting the presentation layer animate it up progressively instead of jumping straight to the final value.</summary>
        public void SetLueur(int lueur)
        {
            NumberRoll.Set(_lueurLabel, lueur);
        }

        /// <summary>Updates just the score bar, letting the presentation layer animate it in sync with score popups. No-op while <see cref="_isEncounterMode"/> is set.</summary>
        public void SetScores(int roundScore, int quota)
        {
            if (_isEncounterMode)
            {
                return;
            }
            string roundLabel = "Round " + _roundNumber + "/" + _roundCount;
            _scoreLabel.text = roundLabel + "  -  " + roundScore + " / " + quota;
            _scoreFillRect.GetComponent<Image>().color = UITheme.ButtonSelected;
            SetRatio(_scoreFillRect, quota > 0 ? (float)roundScore / quota : 0f);
        }

        /// <summary>
        /// Hides the quota bar and shows the enemy band instead, with one icon per enemy in
        /// <paramref name="encounter"/>, left-to-right in targeting order (leftmost always takes damage
        /// first, see RunManager.ApplyDamageToEncounter). Each icon shows that identity's sprite
        /// (<see cref="EnemyIconSprite"/>) with a current/max HP label below it. A slot whose death has
        /// already been revealed (see <see cref="_enemySlotRevealedDead"/>) is hidden outright rather than
        /// dimmed, so HorizontalLayoutGroup re-centers the remaining icons. Caps at <see cref="MaxEnemyIcons"/>.
        /// </summary>
        public void SetEncounter(IReadOnlyList<EnemyInstance> encounter)
        {
            if (!_isEncounterMode)
            {
                _isEncounterMode = true;
                _scoreBarRoot.SetActive(false);
                _enemyBandRoot.SetActive(true);
            }
            if (!ReferenceEquals(encounter, _lastEncounterRefForDeathReveal))
            {
                _lastEncounterRefForDeathReveal = encounter;
                System.Array.Clear(_enemySlotRevealedDead, 0, _enemySlotRevealedDead.Length);
                for (int h = 0; h < _shieldHeld.Count; h++)
                {
                    _shieldHeld[h] = false;
                }
                // A slot can be mid hurt-flash/effect-pulse when a new encounter takes it over (round
                // transition) — reset scale/overlay rather than let a stale animation finish on the wrong enemy.
                for (int i = 0; i < _enemyIconImages.Count; i++)
                {
                    ResetEnemyIconEffect(i);
                }
            }

            for (int i = 0; i < _enemySlots.Count; i++)
            {
                bool show = i < encounter.Count && !_enemySlotRevealedDead[i];
                _enemySlots[i].SetActive(show);
                if (!show)
                {
                    continue;
                }

                var enemy = encounter[i];
                _slotEnemyIds[i] = enemy.Definition.Id;
                bool hasTimedTrick = !enemy.IsDead && RunManager.HasTimedTrick(enemy.Definition.Id);
                _enemyTickBadges[i].SetActive(hasTimedTrick);
                if (hasTimedTrick)
                {
                    _enemyTickLabels[i].text = _enemyTickCountdown.ToString();
                }
                _enemyShieldImages[i].gameObject.SetActive(!enemy.IsDead && (enemy.HasShield || _shieldHeld[i]) && _enemyShieldImages[i].sprite != null);
                _enemyShieldImages[i].color = Color.white;
                _enemyShieldImages[i].rectTransform.localScale = Vector3.one;
                // Deliberately skips color/alpha for an already-dead enemy: this runs after every placement,
                // and re-applying the dead-gray tint here would erase whatever FadeOutEnemySlot is fading to.
                if (!enemy.IsDead)
                {
                    _enemyIconImages[i].sprite = IsEnraged(enemy) ? EnemyEnragedSprite(enemy.Definition.Id) : EnemyIconSprite(enemy.Definition.Id);
                    _enemyIconImages[i].color = EnemyIconColor(enemy.Definition.Id, false);
                    _enemyIconLabels[i].color = UITheme.TextOnBackground;
                    // FadeOutEnemySlot leaves a dead enemy's HP bar fully transparent; a later round reusing the slot must restore it
                    // (otherwise the bar stayed invisible for every slot that had held an earlier enemy).
                    _enemyHpBarBackgrounds[i].color = UITheme.PanelLight;
                    _enemyHpBarFills[i].GetComponent<Image>().color = UITheme.Danger;
                }
                // CurrentMaxHp, not Definition.MaxHp — Reclaimer's ceiling can grow past the shared Definition's value.
                _enemyIconLabels[i].text = enemy.CurrentHp + "/" + enemy.CurrentMaxHp;
                SetRatio(_enemyHpBarFills[i], enemy.CurrentMaxHp > 0 ? (float)enemy.CurrentHp / enemy.CurrentMaxHp : 0f);
                _enemyIconViews[i].Init(_tooltip, IsEnraged(enemy) ? enemy.Definition.Name + " (ENRAGED)" : enemy.Definition.Name, HaterDescription(enemy) + (hasTimedTrick ? "\nNext timed trick in " + _enemyTickCountdown + (_enemyTickCountdown == 1 ? " seed." : " seeds.") : ""), IsEnraged(enemy) ? "Wounded, it stops being shy. Its feathers bristle and its eyes burn red." : enemy.Definition.Lore, null, enemy.Definition.Role);
            }
        }

        /// <summary>Color Hater/Shape Hater's tooltip names the specific color/shape this instance was randomly assigned on spawn, rather than the Definition's generic text. Every other enemy's description is returned unchanged.</summary>
        private static string HaterDescription(EnemyInstance enemy)
        {
            if (enemy.Definition.Id == EnemyId.ColorHater && enemy.HatedColor.HasValue)
            {
                return "Hates " + VisualDefaults.GetColorName(enemy.HatedColor.Value) + ".\nPoints scored on " + VisualDefaults.GetColorName(enemy.HatedColor.Value) + " plots are cancelled for the whole round.";
            }
            if (enemy.Definition.Id == EnemyId.ShapeHater && enemy.HatedShape.HasValue)
            {
                return "Hates the " + VisualDefaults.GetShapeName(enemy.HatedShape.Value) + " shape.\nPoints scored on plots planted by that shape are cancelled for the whole round.";
            }
            if (enemy.Definition.Id == EnemyId.Reclaimer && !enemy.HasShield)
            {
                return "The shield is gone.\nHeals by the amount of points lost on blighted plots.\nAt full HP, it gains max HP instead.";
            }
            if (IsEnraged(enemy))
            {
                return "ENRAGED (below half HP): each Shuffle it takes 2 random seeds from your hand instead of 1.\nStolen seeds come back after a later Shuffle.";
            }
            return enemy.Definition.Description;
        }

        /// <summary>
        /// Overrides just one enemy slot's HP label and dead/alive tint, letting the presentation layer hold
        /// a slot's HP at its pre-placement value through the score cascade and animate it down in sync with
        /// the combo total. <paramref name="isDead"/> lets the caller keep the icon tinted alive throughout
        /// the drain and flip it to dead/gray only once the displayed HP reaches 0, instead of the model's
        /// already-dead state leaking into the icon early. No-op if <paramref name="index"/> is out of range
        /// or its slot isn't shown.
        /// </summary>
        public void SetEnemyHpDisplay(int index, int hp, int maxHp, EnemyId identity, bool isDead)
        {
            if (index < 0 || index >= _enemyIconLabels.Count || !_enemySlots[index].activeSelf)
            {
                return;
            }
            _enemyIconLabels[index].text = hp + "/" + maxHp;
            _enemyIconImages[index].color = EnemyIconColor(identity, isDead);
            // The portrait follows the HP being shown, not the model's already-updated HP, so the Crow only turns enraged once the bar visibly crosses 50%.
            if (identity == EnemyId.Thief && !isDead)
            {
                _enemyIconImages[index].sprite = hp * 2 <= maxHp ? EnemyEnragedSprite(identity) : EnemyIconSprite(identity);
            }
            SetRatio(_enemyHpBarFills[index], maxHp > 0 ? (float)hp / maxHp : 0f);
            if (isDead)
            {
                // The exact moment this kill is first visually revealed — see _enemySlotRevealedDead's own doc comment.
                _enemySlotRevealedDead[index] = true;
            }
        }

        /// <summary>A short punch on an enemy's portrait the moment its trick lands on the board (see GameBootstrap.PlayEnemyEffectsSequentially).</summary>
        public void PlayEnemyAct(int index)
        {
            if (index >= 0 && index < _enemyActPunch.Length)
            {
                _enemyActPunch[index] = 1f;
            }
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = 0; i < _enemyIconBackgrounds.Count; i++)
            {
                if (!_enemySlots[i].activeInHierarchy || !_slotEnemyIds[i].HasValue)
                {
                    continue;
                }
                float t = now + i * 1.37f;
                float rot = 0f;
                float bob = 0f;
                float scale = 1f;
                switch (_slotEnemyIds[i].Value)
                {
                    case EnemyId.Basic: rot = Mathf.Sin(t * 1.2f) * 2f; break;
                    case EnemyId.Locker: scale = 1f + Mathf.Sin(t * 2f) * 0.03f; break;
                    case EnemyId.Poisoner: bob = Mathf.Sin(t * 1.8f) * 2.5f; rot = Mathf.Sin(t * 0.9f) * 1.5f; break;
                    case EnemyId.HeavyLocker: bob = Mathf.Sin(t * 0.7f) * 1.5f; scale = 1f + Mathf.Sin(t * 1.4f) * 0.015f; break;
                    case EnemyId.Plague: scale = 1f + Mathf.Sin(t * 1.5f) * 0.04f; rot = Mathf.Sin(t * 0.6f) * 2f; break;
                    case EnemyId.Thief: rot = Mathf.Sin(t * 3f) * 3f; bob = Mathf.Abs(Mathf.Sin(t * 3f)) * 1.5f; break;
                    case EnemyId.Reclaimer: rot = Mathf.Sin(t * 0.9f) * 3f; break;
                    case EnemyId.Leech: rot = Mathf.Sin(t * 5f) * 4f; break;
                    case EnemyId.ColorHater: rot = Mathf.Sin(t * 0.8f) * 5f; break;
                    case EnemyId.ShapeHater: rot = Mathf.Sin(t * 0.8f) * 3f; scale = 1f + Mathf.Sin(t * 1.6f) * 0.02f; break;
                    case EnemyId.Blightmoth: rot = Mathf.Sin(t * 7f) * 3f; bob = Mathf.Sin(t * 4f) * 2.5f; break;
                    case EnemyId.Hoarfrost: rot = Mathf.Sin(t * 0.7f) * 6f; scale = 1f + Mathf.Sin(t * 2.2f) * 0.025f; break;
                    case EnemyId.Locust: rot = Mathf.Sin(t * 6f) * 3f; bob = Mathf.Abs(Mathf.Sin(t * 3.2f)) * 3f; break;
                    case EnemyId.Rotgrub: rot = Mathf.Sin(t * 1.4f) * 4f; scale = 1f + Mathf.Sin(t * 2.6f) * 0.035f; break;
                    case EnemyId.Fruitworm: bob = Mathf.Sin(t * 2.4f) * 3f; rot = Mathf.Sin(t * 1.2f) * 2.5f; break;
                    case EnemyId.Whitefly: rot = Mathf.Sin(t * 9f) * 2.5f; bob = Mathf.Sin(t * 5f) * 2f; scale = 1f + Mathf.Sin(t * 3f) * 0.02f; break;
                }
                float punch = _enemyActPunch[i];
                float shake = 0f;
                if (punch > 0f)
                {
                    scale *= 1f + 0.3f * Mathf.Sin(punch * Mathf.PI);
                    shake = Mathf.Sin(punch * 40f) * 4f * punch;
                    _enemyActPunch[i] = Mathf.Max(0f, punch - Time.deltaTime * 2.5f);
                }
                float hurt = _enemyHurtShake[i];
                if (hurt > 0f)
                {
                    // A quick left-right jolt that dies out, on top of the hurt flash/shrink.
                    shake += Mathf.Sin(hurt * 50f) * 6f * hurt;
                    rot += Mathf.Sin(hurt * 38f) * 5f * hurt;
                    _enemyHurtShake[i] = Mathf.Max(0f, hurt - Time.deltaTime * 3f);
                }
                var rt = _enemyIconBackgrounds[i];
                rt.localRotation = Quaternion.Euler(0f, 0f, rot);
                rt.localScale = new Vector3(scale, scale, 1f);
                rt.anchoredPosition = _enemyIconBasePositions[i] + new Vector2(shake, bob);
            }
        }

        /// <summary>Keeps this slot's shield drawn although the model already spent it, until <see cref="BreakShield"/> plays.</summary>
        public void HoldShield(int index)
        {
            if (index >= 0 && index < _shieldHeld.Count)
            {
                _shieldHeld[index] = true;
            }
        }

        /// <summary>Shatters this slot's shield: the overlay flashes and fades while shards fly outward.</summary>
        public void BreakShield(int index)
        {
            if (index < 0 || index >= _shieldHeld.Count)
            {
                return;
            }
            _shieldHeld[index] = false;
            var shield = _enemyShieldImages[index];
            if (shield.sprite == null || !shield.gameObject.activeInHierarchy)
            {
                shield.gameObject.SetActive(false);
                return;
            }
            StartCoroutine(BreakShieldRoutine(shield));
        }

        private System.Collections.IEnumerator BreakShieldRoutine(Image shield)
        {
            const float duration = 0.55f;
            const int shardCount = 6;
            var shardSprite = Resources.Load<Sprite>("Icons/ShieldShard");
            var shards = new RectTransform[shardCount];
            var shardImages = new Image[shardCount];
            var velocities = new Vector2[shardCount];
            var spins = new float[shardCount];
            for (int i = 0; i < shardCount; i++)
            {
                var img = UIFactory.CreatePanel(shield.transform.parent, "ShieldShard" + i, Color.white);
                img.raycastTarget = false;
                img.sprite = shardSprite;
                img.preserveAspect = true;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(EnemyIconSize * 0.34f, EnemyIconSize * 0.34f);
                rt.anchoredPosition = Vector2.zero;
                float angle = (360f / shardCount * i + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
                velocities[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(110f, 170f);
                spins[i] = Random.Range(-360f, 360f);
                shards[i] = rt;
                shardImages[i] = img;
                img.gameObject.SetActive(shardSprite != null);
            }

            SfxManager.Play(SfxId.InvalidDrop);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                float scale = 1f + 0.35f * p;
                shield.rectTransform.localScale = new Vector3(scale, scale, 1f);
                shield.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - p * 2.2f));
                for (int i = 0; i < shardCount; i++)
                {
                    shards[i].anchoredPosition = velocities[i] * p + new Vector2(0f, -90f * p * p);
                    shards[i].localRotation = Quaternion.Euler(0f, 0f, spins[i] * p);
                    shardImages[i].color = new Color(1f, 1f, 1f, 1f - p * p);
                }
                yield return null;
            }
            for (int i = 0; i < shardCount; i++)
            {
                Destroy(shards[i].gameObject);
            }
            shield.gameObject.SetActive(false);
            shield.color = Color.white;
            shield.rectTransform.localScale = Vector3.one;
        }

        /// <summary>Anchor for a feedback popup on a given enemy slot's icon — used for Thief's steal effect. Null if out of range or that slot isn't shown.</summary>
        public RectTransform GetEnemyIconTransform(int index)
        {
            if (index < 0 || index >= _enemyIconImages.Count || !_enemySlots[index].activeSelf)
            {
                return null;
            }
            return _enemyIconImages[index].rectTransform;
        }

        /// <summary>
        /// Fades a defeated enemy's icon and HP label to fully transparent over <paramref name="duration"/>
        /// seconds, then deactivates the slot: HorizontalLayoutGroup excludes an inactive child from layout,
        /// so remaining icons re-center automatically. SetEncounter won't reactivate it again this round (see
        /// _enemySlotRevealedDead). Meant to be yielded directly by the caller's own coroutine, not run
        /// through StartCoroutine.
        /// </summary>
        public IEnumerator FadeOutEnemySlot(int index, float duration)
        {
            if (index < 0 || index >= _enemySlots.Count || !_enemySlots[index].activeSelf)
            {
                yield break;
            }
            ResetEnemyIconEffect(index);
            PlayDeathExplosion(index);
            var icon = _enemyIconImages[index];
            var label = _enemyIconLabels[index];
            var hpBarBg = _enemyHpBarBackgrounds[index];
            var hpBarFill = _enemyHpBarFills[index].GetComponent<Image>();
            Color iconStart = icon.color;
            Color labelStart = label.color;
            Color hpBarBgStart = hpBarBg.color;
            Color hpBarFillStart = hpBarFill.color;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float alpha = 1f - Mathf.Clamp01(t / duration);
                icon.color = new Color(iconStart.r, iconStart.g, iconStart.b, iconStart.a * alpha);
                label.color = new Color(labelStart.r, labelStart.g, labelStart.b, labelStart.a * alpha);
                hpBarBg.color = new Color(hpBarBgStart.r, hpBarBgStart.g, hpBarBgStart.b, hpBarBgStart.a * alpha);
                hpBarFill.color = new Color(hpBarFillStart.r, hpBarFillStart.g, hpBarFillStart.b, hpBarFillStart.a * alpha);
                yield return null;
            }
            icon.color = new Color(iconStart.r, iconStart.g, iconStart.b, 0f);
            label.color = new Color(labelStart.r, labelStart.g, labelStart.b, 0f);
            hpBarBg.color = new Color(hpBarBgStart.r, hpBarBgStart.g, hpBarBgStart.b, 0f);
            hpBarFill.color = new Color(hpBarFillStart.r, hpBarFillStart.g, hpBarFillStart.b, 0f);
            _enemySlots[index].SetActive(false);
        }

        /// <summary>Alive enemies show their sprite art untinted; a defeated one dims to near-transparent gray regardless of identity. Takes <paramref name="isDead"/> explicitly so SetEnemyHpDisplay's animated calls can report death on their own schedule, independent of the model's already-updated state.</summary>
        private static Color EnemyIconColor(EnemyId identity, bool isDead)
        {
            if (isDead)
            {
                return new Color(0.5f, 0.5f, 0.5f, 0.35f);
            }
            return Color.white;
        }

        /// <summary>True for enemies with a low-HP stage change. Only the Crow (Thief) has one: below half HP it steals 2 seeds per Shuffle (mirrors RunManager.ResolveThiefShuffleEffect). Has its own portrait, Enemies/&lt;EnemyId&gt;Enraged.png.</summary>
        private static bool IsEnraged(EnemyInstance enemy)
        {
            return enemy.Definition.Id == EnemyId.Thief && enemy.CurrentHp * 2 <= enemy.CurrentMaxHp;
        }

        private static Sprite EnemyEnragedSprite(EnemyId identity)
        {
            var key = (EnemyId)(-1 - (int)identity);
            if (!_enemySpriteCache.TryGetValue(key, out var sprite))
            {
                sprite = Resources.Load<Sprite>("Enemies/" + identity + "Enraged") ?? EnemyIconSprite(identity);
                _enemySpriteCache[key] = sprite;
            }
            return sprite;
        }

        /// <summary>Loads each enemy's portrait from Assets/Resources/Enemies/&lt;EnemyId&gt;.png, cached after the first lookup per identity. Internal (not private) so ShopView can reuse the same cache/lookup for its upcoming-encounter preview instead of duplicating it.</summary>
        internal static Sprite EnemyIconSprite(EnemyId identity)
        {
            if (!_enemySpriteCache.TryGetValue(identity, out var sprite))
            {
                sprite = Resources.Load<Sprite>("Enemies/" + identity);
                _enemySpriteCache[identity] = sprite;
            }
            return sprite;
        }

        private const float HurtEffectDuration = 0.25f;
        private const float HurtEffectShrinkScale = 0.82f;
        private const float HurtEffectPeakFraction = 0.4f;

        private const float EffectPulseDuration = 0.3f;
        private const float EffectPulsePeakScale = 1.22f;
        private const float EffectPulsePeakFraction = 0.4f;

        /// <summary>Brief shrink, played when this enemy's slot takes damage. Called right as the damage amount itself is revealed on the icon — not at the start of the hit's travel — see GameBootstrap.DrainComboIntoDamage's SpawnFlyingDamageOrb onArrival callback/DrainSecondaryEnemyHits. No-op if index is out of range or that slot isn't shown.</summary>
        public void PlayEnemyHurtEffect(int index)
        {
            if (index >= 0 && index < _enemyHurtShake.Length)
            {
                _enemyHurtShake[index] = 1f;
            }
            StartEnemyIconEffect(index, HurtEffectRoutine(index));
        }

        /// <summary>Scale-up pulse, played whenever this enemy's own effect resolves (On-Shuffle lock/poison, Thief's steal, Leech's heal). No-op if index is out of range or that slot isn't shown.</summary>
        public void PlayEnemyEffectPulse(int index)
        {
            StartEnemyIconEffect(index, EffectPulseRoutine(index));
        }

        /// <summary>Shared guard + restart logic for the two effects above — only one plays per icon at a time, so a retrigger mid-animation (e.g. a fast multi-hit combo) cleanly restarts rather than stacking.</summary>
        private void StartEnemyIconEffect(int index, IEnumerator routine)
        {
            if (index < 0 || index >= _enemySlots.Count || !_enemySlots[index].activeSelf)
            {
                return;
            }
            if (_enemyIconEffectCoroutines[index] != null)
            {
                StopCoroutine(_enemyIconEffectCoroutines[index]);
            }
            _enemyIconEffectCoroutines[index] = StartCoroutine(routine);
        }

        /// <summary>Snaps a slot's icon back to its resting scale, and stops whichever of the two effect coroutines is currently running on it, if any.</summary>
        private void ResetEnemyIconEffect(int index)
        {
            if (_enemyIconEffectCoroutines[index] != null)
            {
                StopCoroutine(_enemyIconEffectCoroutines[index]);
                _enemyIconEffectCoroutines[index] = null;
            }
            _enemyIconImages[index].rectTransform.localScale = Vector3.one;
        }

        private IEnumerator HurtEffectRoutine(int index)
        {
            var rt = _enemyIconImages[index].rectTransform;
            float t = 0f;
            while (t < HurtEffectDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / HurtEffectDuration);
                float wave = p < HurtEffectPeakFraction
                    ? p / HurtEffectPeakFraction
                    : 1f - (p - HurtEffectPeakFraction) / (1f - HurtEffectPeakFraction);
                float scale = Mathf.Lerp(1f, HurtEffectShrinkScale, wave);
                rt.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
            _enemyIconEffectCoroutines[index] = null;
        }

        private IEnumerator EffectPulseRoutine(int index)
        {
            var rt = _enemyIconImages[index].rectTransform;
            float t = 0f;
            while (t < EffectPulseDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / EffectPulseDuration);
                float scale = p < EffectPulsePeakFraction
                    ? Mathf.Lerp(1f, EffectPulsePeakScale, p / EffectPulsePeakFraction)
                    : Mathf.Lerp(EffectPulsePeakScale, 1f, (p - EffectPulsePeakFraction) / (1f - EffectPulsePeakFraction));
                rt.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
            _enemyIconEffectCoroutines[index] = null;
        }

        private const int DeathExplosionParticleCount = 8;
        private const float DeathExplosionParticleSize = 12f;
        private const float DeathExplosionTravelDistance = 50f;
        private const float DeathExplosionDuration = 0.3f;

        /// <summary>
        /// Red explosion burst played as an enemy's icon starts fading out dead — the same radial
        /// fading-squares burst GridCellView.PlayClearBurst plays when a grid cell empties, reused here on
        /// the icon's own transform since it isn't a grid cell. Self-contained fire-and-forget: it spawns its
        /// own particle children and runs independently of FadeOutEnemySlot's alpha fade alongside it.
        /// </summary>
        private void PlayDeathExplosion(int index)
        {
            StartCoroutine(DeathExplosionRoutine(_enemyIconImages[index].transform));
        }

        private IEnumerator DeathExplosionRoutine(Transform parent)
        {
            var particles = new Image[DeathExplosionParticleCount];
            var directions = new Vector2[DeathExplosionParticleCount];
            for (int i = 0; i < DeathExplosionParticleCount; i++)
            {
                var particle = UIFactory.CreatePanel(parent, "DeathExplosion", UITheme.Danger);
                particle.raycastTarget = false;
                particle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                particle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                particle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                particle.rectTransform.anchoredPosition = Vector2.zero;
                particle.rectTransform.sizeDelta = new Vector2(DeathExplosionParticleSize, DeathExplosionParticleSize);

                float angle = (360f / DeathExplosionParticleCount) * i + UnityEngine.Random.Range(-15f, 15f);
                directions[i] = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                particles[i] = particle;
            }

            float t = 0f;
            while (t < DeathExplosionDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / DeathExplosionDuration);
                for (int i = 0; i < particles.Length; i++)
                {
                    var rt = particles[i].rectTransform;
                    rt.anchoredPosition = directions[i] * DeathExplosionTravelDistance * p;
                    float scale = Mathf.Lerp(1f, 0.2f, p);
                    rt.localScale = new Vector3(scale, scale, 1f);
                    var c = particles[i].color;
                    particles[i].color = new Color(c.r, c.g, c.b, 1f - p);
                }
                yield return null;
            }

            for (int i = 0; i < particles.Length; i++)
            {
                Destroy(particles[i].gameObject);
            }
        }

        /// <summary>
        /// Updates just the pieces bar, used by GameBootstrap.PlayRoundEndLueurBonusSequence to count it down
        /// one unused piece at a time instead of jumping straight to empty. Once the remaining fraction drops
        /// to <see cref="LowPiecesWarningRatio"/> or below, the bar tints to UITheme.Danger and its label gets
        /// a slow breathing pulse (same technique as HandView.SetShufflePulsing) — a clear "you're running
        /// out" cue the player doesn't have to do the ratio math on themselves.
        /// </summary>
        /// <summary>
        /// The seeds-left counter now lives in the hand column (see HandView.SeedsLeftBox): the bar along the bottom of the screen is hidden and
        /// every update of the pieces count goes to that box instead, anchor of the round-end popups included.
        /// </summary>
        public void UsePiecesDisplay(Text label, RectTransform fill, RectTransform anchor)
        {
            if (_piecesFillRect != null && _piecesFillRect.parent != null)
            {
                _piecesFillRect.parent.gameObject.SetActive(false);
            }
            _piecesLabel = label;
            _piecesFillRect = fill;
            _piecesAnchor = anchor;
        }

        private static readonly Color PiecesYellow = new Color(0.96f, 0.78f, 0.20f, 1f);

        public void SetPieces(int piecesRemaining, int budget)
        {
            _piecesLabel.text = piecesRemaining + " / " + budget;
            float ratio = budget > 0 ? (float)piecesRemaining / budget : 0f;
            SetRatio(_piecesFillRect, ratio);
            bool isLow = budget > 0 && ratio <= LowPiecesWarningRatio;
            // Three states for the box and its bar: more than two thirds of the seeds left (green), between a third and two thirds (yellow), under a third (red).
            string bed = ratio > 2f / 3f ? "GreenLight" : ratio > 1f / 3f ? "GoldLight" : "RedLight";
            var fillColor = ratio > 2f / 3f ? UITheme.Success : ratio > 1f / 3f ? PiecesYellow : UITheme.Danger;
            _piecesFillRect.GetComponent<Image>().color = fillColor;
            var boxImage = _piecesAnchor != null ? _piecesAnchor.GetComponent<Image>() : null;
            if (boxImage != null)
            {
                boxImage.sprite = UISprites.Garden(bed) ?? boxImage.sprite;
            }
            if (isLow)
            {
                if (_lowPiecesPulseCoroutine == null)
                {
                    _lowPiecesPulseCoroutine = StartCoroutine(PulseLowPiecesLabel());
                }
            }
            else if (_lowPiecesPulseCoroutine != null)
            {
                StopCoroutine(_lowPiecesPulseCoroutine);
                _lowPiecesPulseCoroutine = null;
                _piecesLabel.transform.localScale = Vector3.one;
            }
        }

        private IEnumerator PulseLowPiecesLabel()
        {
            while (true)
            {
                float scale = 1f + LowPiecesPulseAmplitude * Mathf.Sin(Time.time * LowPiecesPulseSpeed);
                _piecesLabel.transform.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
        }
    }
}
