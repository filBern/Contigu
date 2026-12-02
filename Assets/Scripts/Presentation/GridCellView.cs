using System.Collections;
using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Contigu.Presentation
{
    /// <summary>One clickable/hoverable/droppable cell inside <see cref="GridView"/>.</summary>
    public sealed class GridCellView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IDropHandler
    {
        private const float PulseDuration = 0.28f;
        private const float PulsePeakScale = 1.18f;
        private const float PulsePeakFraction = 0.4f;
        private const float PulseShakeDegrees = 5f;
        private const float PulseShakeWobbles = 2.5f;
        private const float ClearBurstDuration = 0.32f;
        private const int ClearBurstParticleCount = 6;
        private const float ClearBurstParticleSize = 10f;
        private const int ClearBurstPetalCount = 9;
        private const float ClearBurstPetalSize = 26f;
        private const float PetalBurstDuration = 1.0f;
        private const float PetalGravity = 520f;
        private const float ClearBurstTravelDistance = 42f;

        /// <summary>While true, this cell keeps drawing its ice whatever the model says (see GridView.SetFrozenHold).</summary>
        public bool HoldFrozen;

        public int X { get; private set; }
        public int Y { get; private set; }

        public Image Background { get; private set; }
        private Image _fillTile;
        private Image _badgeGolden;
        private Image _badgeSpecial;
        private Image _badgePoison;
        private PoisonBadgeView _poisonBadgeView;
        private Image _invalidMarker;
        private Text _effectLabel;
        private Image _badgeTraitOrigin;
        private TraitBadgeView _traitOriginBadgeView;
        // A GameObject, not an Image — wraps 4 border bars (see GridView.BuildLineClearBorder), toggled as one unit.
        private GameObject _lineClearOverlay;
        private TooltipView _tooltip;

        private GridView _owner;
        // Pulse animates this cell's own localScale; starting a new one stops the previous.
        private Coroutine _scaleCoroutine;

        // Which of this cell's visuals, if any, are currently an enemy-placed malus — set each time ApplyState
        // renders, read by SetMalusAlpha so GridView.FadeMalus can fade exactly those and nothing else.
        // What this cell's special flags mean, shown on hover (null when it has none).
        private string _infoName;
        private string _infoDescription;
        private bool _isShowingLockedObstacle;
        /// <summary>Locked/frozen look drawn over the empty-cell Background, so fading the malus out reveals an empty cell instead of nothing.</summary>
        private Image _lockedOverlay;
        private bool _isShowingPoisonBadge;
        private PieceTrait? _originTrait;
        // The cell whose tooltip a touch left open (see OnPointerClick): closed by a tap anywhere else.
        private static GridCellView _pinnedInfoCell;

        public void Init(GridView owner, int x, int y, Image background, Image fillTile, Image badgeGolden, Image badgeSpecial, Image badgePoison, Image invalidMarker, Text effectLabel, Image badgeTraitOrigin, GameObject lineClearOverlay, TooltipView tooltip)
        {
            _owner = owner;
            X = x;
            Y = y;
            Background = background;
            SpriteFlipbook.Attach(background, "Tiles");   // boiling-line flipbook of the piece tiles (Tiles/<Name>_1, _2); empty/special plots have no frames and stay still
            _fillTile = fillTile;
            _badgeGolden = badgeGolden;
            _badgeSpecial = badgeSpecial;
            _badgePoison = badgePoison;
            _poisonBadgeView = badgePoison.gameObject.AddComponent<PoisonBadgeView>();
            _invalidMarker = invalidMarker;
            _effectLabel = effectLabel;
            _badgeTraitOrigin = badgeTraitOrigin;
            _lineClearOverlay = lineClearOverlay;
            _tooltip = tooltip;
            var overlayGo = new GameObject("LockedOverlay", typeof(RectTransform));
            overlayGo.transform.SetParent(background.transform, false);
            overlayGo.transform.SetSiblingIndex(0);
            var overlayRect = (RectTransform)overlayGo.transform;
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            _lockedOverlay = overlayGo.AddComponent<Image>();
            _lockedOverlay.type = Image.Type.Sliced;
            _lockedOverlay.raycastTarget = false;
            _lockedOverlay.gameObject.SetActive(false);
            _traitOriginBadgeView = badgeTraitOrigin.gameObject.AddComponent<TraitBadgeView>();
        }

        /// <summary>
        /// Renders this cell from <paramref name="cell"/>'s current state, unless <paramref name="fillColorOverride"/>
        /// is given, in which case it's painted as filled with that color regardless of the cell's actual
        /// (possibly already-cleared) state — used to hold a just-completed line visually filled while its
        /// score plays out, before the clear animation empties it. <paramref name="originTraitOverride"/>
        /// follows the same convention for the trait-origin badge.
        /// <paramref name="suppressMalus"/> renders the cell's true fill state while hiding its locked-obstacle
        /// look and poison badge, used for a deferred cell whose lock/poison this same placement just added.
        /// <paramref name="forceShowLocked"/>/<paramref name="forceShowPoisoned"/> render as if still
        /// locked/poisoned even though the underlying state already released, until the real reveal, and keep
        /// the cell flagged for GridView.FadeMalus to fade out along with the rest.
        /// </summary>
        public void ApplyState(Cell cell, PieceColor? fillColorOverride = null, PieceTrait? originTraitOverride = null, bool suppressMalus = false, bool forceShowLocked = false, bool forceShowPoisoned = false, bool forceShowFrozen = false)
        {
            if (HoldFrozen)
            {
                // Ice the model already melted stays on screen until the placement sequence shatters it.
                forceShowLocked = true;
                forceShowFrozen = true;
                suppressMalus = false;
            }
            bool isFilled = fillColorOverride.HasValue || (cell.IsFilled && cell.FilledColor.HasValue);
            PieceColor? filledColor = fillColorOverride ?? cell.FilledColor;
            PieceTrait? originTrait = fillColorOverride.HasValue ? originTraitOverride : cell.OriginTrait;

            // A Bastion cell (see Cell.IsBastion) is locked AND filled at the same time — it renders like any
            // other filled tile rather than the empty "locked obstacle" look other locked cells get.
            // Also excluded while fillColorOverride is set (the "held" rendering during a score cascade),
            // so a lock added to a just-cleared cell this same placement doesn't break that illusion.
            bool renderAsLockedObstacle = (cell.IsLocked || forceShowLocked) && !cell.IsBastion && !fillColorOverride.HasValue && !suppressMalus;
            _isShowingLockedObstacle = renderAsLockedObstacle;

            _lockedOverlay.gameObject.SetActive(renderAsLockedObstacle);
            if (renderAsLockedObstacle)
            {
                Sprite lockedSprite = (cell.IsFrozen || forceShowFrozen) && VisualDefaults.FrozenTileSprite != null ? VisualDefaults.FrozenTileSprite : VisualDefaults.LockedTileSprite;
                _lockedOverlay.sprite = lockedSprite;
                _lockedOverlay.color = lockedSprite != null ? Color.white : VisualDefaults.LockedColor;
                // The empty cell underneath is what remains once the lock fades out.
                Background.sprite = VisualDefaults.EmptyTileSprite;
                Background.color = VisualDefaults.EmptyTileSprite != null ? Color.white : VisualDefaults.EmptyCellColor;
            }
            else if (isFilled)
            {
                // Shared card art tinted to the pure piece color — a golden cell's background is never
                // tinted itself, its golden status is conveyed by the badge/effect label instead.
                Background.sprite = VisualDefaults.GetTileSprite(filledColor.Value);
                Background.color = VisualDefaults.GetTileTint(filledColor.Value);
            }
            else if ((cell.IsPermanentMultiplier || cell.IsMultiplierZone) && VisualDefaults.BonusTileSprite != null)
            {
                // An empty plot that doubles what scores through it: its own big "x2" tile (a filled cell shows the x2 chip instead).
                Background.sprite = VisualDefaults.BonusTileSprite;
                Background.color = Color.white;
            }
            else if (cell.IsGolden)
            {
                Background.sprite = VisualDefaults.GoldenCellSprite;
                Background.color = VisualDefaults.GoldenCellSprite != null
                    ? Color.white
                    : Color.Lerp(VisualDefaults.EmptyCellColor, VisualDefaults.GoldenColor, 0.55f);
            }
            else
            {
                Background.sprite = VisualDefaults.EmptyTileSprite;
                // Notebook style: the empty plot is pale beige already (no dimming), a planted tile pops by its crayon color.
                Background.color = VisualDefaults.EmptyTileSprite != null ? Color.white : VisualDefaults.EmptyCellColor;
            }

            // Fallback overlay for a filled, non-obstacle cell when TileSprite itself failed to load.
            bool showFillTile = isFilled && !renderAsLockedObstacle && VisualDefaults.TileSprite == null && VisualDefaults.FillTileSprite != null;
            _fillTile.gameObject.SetActive(showFillTile);
            if (showFillTile)
            {
                _fillTile.sprite = VisualDefaults.FillTileSprite;
            }

            // A Seeder cell is golden too, but its own trait badge already says so — one marker, not three.
            bool seederCell = originTrait.HasValue && originTrait.Value.Kind == PieceTraitKind.Seeder;
            // An empty golden plot already IS its golden art: no extra badge or "+15" on top of it (the tooltip still says what it does).
            bool goldenArtShown = !renderAsLockedObstacle && !isFilled && cell.IsGolden && VisualDefaults.GoldenCellSprite != null
                && !((cell.IsPermanentMultiplier || cell.IsMultiplierZone) && VisualDefaults.BonusTileSprite != null);
            bool showGoldenBadge = cell.IsGolden && !seederCell && !goldenArtShown;
            _badgeGolden.gameObject.SetActive(showGoldenBadge);
            if (showGoldenBadge)
            {
                // The star of the empty golden plot's art (not the coin icon): the planted seed sits on that same plot.
                var badgeSprite = VisualDefaults.GoldenStarSprite != null ? VisualDefaults.GoldenStarSprite : VisualDefaults.GoldenTileSprite;
                if (badgeSprite != null)
                {
                    _badgeGolden.sprite = badgeSprite;
                    _badgeGolden.color = Color.white;
                }
                else
                {
                    _badgeGolden.sprite = null;
                    _badgeGolden.color = VisualDefaults.GoldenColor;
                }
            }

            // IsPermanentMultiplier reuses the same badge as IsMultiplierZone — shown here even while the
            // cell is empty, unlike every other badge in this method, since it's a property of the board
            // POSITION itself rather than whatever piece currently fills it (see Cell.IsPermanentMultiplier).
            bool bonusTileShown = !isFilled && !renderAsLockedObstacle && (cell.IsPermanentMultiplier || cell.IsMultiplierZone) && VisualDefaults.BonusTileSprite != null;
            bool showSpecial = (cell.IsTinted || cell.IsMultiplierZone || cell.IsPermanentMultiplier) && !bonusTileShown;
            _infoName = null;
            _infoDescription = null;
            if (cell.IsPermanentMultiplier)
            {
                _infoName = "Permanent Bonus Square";
                _infoDescription = "Doubles the whole score of any seed planted on this square, for the rest of the run.";
            }
            else if (cell.IsMultiplierZone)
            {
                _infoName = "Multiplier Zone";
                _infoDescription = "Doubles the whole placement's score - harvest included - when a seed is planted here.";
            }
            else if (cell.IsGolden)
            {
                _infoName = "Golden plot";
                _infoDescription = "+" + ScoringConstants.GoldenCellBonus + " points when a seed is planted here.";
            }
            else if (cell.IsTinted)
            {
                _infoName = "Tinted plot";
                _infoDescription = "Doubles the group and golden score of a seed planted here (not harvest).";
            }
            if (cell.IsPoisoned && (cell.IsPermanentMultiplier || cell.IsMultiplierZone || cell.IsTinted))
            {
                _infoDescription += "\nBlighted: this bonus is switched off while the blight lasts.";
            }
            _badgeSpecial.gameObject.SetActive(showSpecial);
            if (cell.IsMultiplierZone || cell.IsPermanentMultiplier)
            {
                // Multiplier wins the badge slot visually when a cell stacks both
                // modifiers; both bonuses still apply to scoring regardless.
                // The "x2" chip (same icon as the Multiplier trait) — a bare blue square told the player nothing.
                var multiplierIcon = PieceTraitVisualDefaults.GetBadgeSprite(PieceTraitKind.Multiplier);
                _badgeSpecial.sprite = multiplierIcon;
                _badgeSpecial.color = multiplierIcon != null ? Color.white : VisualDefaults.MultiplierOutline;
            }
            else if (cell.IsTinted)
            {
                _badgeSpecial.sprite = null;
                _badgeSpecial.color = VisualDefaults.GetColor(cell.TintedColor);
            }

            // Poisoner mechanic (see Cell.IsPoisoned/RunManager.ApplyPoisonScoreRule): points scored here
            // count negative instead of positive. Tooltip Init is lazy since the badge's own Init above
            // runs before _tooltip is assigned.
            bool showPoisonBadge = (cell.IsPoisoned || forceShowPoisoned) && !suppressMalus;
            _badgePoison.gameObject.SetActive(showPoisonBadge);
            _isShowingPoisonBadge = showPoisonBadge;
            if (showPoisonBadge)
            {
                _poisonBadgeView.Init(_tooltip, gameObject);
            }

            // Marks which deck upgrade originally enchanted this cell (see Cell.OriginTrait), independent
            // of the Golden/Tinted/MultiplierZone badges above.
            _originTrait = originTrait;
            bool showTraitOrigin = originTrait.HasValue;
            _badgeTraitOrigin.gameObject.SetActive(showTraitOrigin);
            if (showTraitOrigin)
            {
                ApplyTraitBadgeArt(originTrait.Value);
                _traitOriginBadgeView.Init(_tooltip, originTrait.Value, gameObject);
            }

            // The golden bonus is told by the star (and the tooltip), never as a "+18" over the seed.
            string effectText = BuildEffectLabel(cell, true);
            _effectLabel.text = effectText;
            _effectLabel.gameObject.SetActive(effectText.Length > 0);

            // Hover-only decorations — never part of a cell's actual state,
            // so every real render (including the one ClearHover triggers)
            // hides them again.
            _invalidMarker.gameObject.SetActive(false);
            _lineClearOverlay.SetActive(false);
        }

        /// <summary>Whether this cell is currently showing any malus visual — used by GridView.FadeMalus to collect just the cells worth animating.</summary>
        public bool IsShowingMalus()
        {
            return _isShowingLockedObstacle || _isShowingPoisonBadge;
        }

        /// <summary>Sets the alpha of just this cell's malus visuals (locked-obstacle look and/or poison badge), leaving its normal tile fill untouched otherwise.</summary>
        public void SetMalusAlpha(float alpha)
        {
            if (_isShowingLockedObstacle)
            {
                var c = _lockedOverlay.color;
                _lockedOverlay.color = new Color(c.r, c.g, c.b, alpha);
            }
            if (_isShowingPoisonBadge)
            {
                var c = _badgePoison.color;
                _badgePoison.color = new Color(c.r, c.g, c.b, alpha);
            }
        }

        /// <summary>Spells out a modifier cell's effect as text (golden's fixed bonus, tinted/multiplier's factor) instead of relying on badge color alone.</summary>
        private static string BuildEffectLabel(Cell cell, bool hideGolden)
        {
            bool isGolden = cell.IsGolden && !hideGolden;
            string multiplierPart = null;
            if (cell.IsTinted && cell.IsMultiplierZone)
            {
                multiplierPart = "x4";
            }
            else if (cell.IsTinted || cell.IsMultiplierZone)
            {
                multiplierPart = "x2";
            }

            if (isGolden && multiplierPart != null)
            {
                return "+" + ScoringConstants.GoldenCellBonus + " " + multiplierPart;
            }
            if (isGolden)
            {
                return "+" + ScoringConstants.GoldenCellBonus;
            }
            return multiplierPart ?? string.Empty;
        }

        /// <summary>
        /// Tints the cell green/red for valid/invalid placement preview, since the tile's own tinted card
        /// shape only appears once actually placed. When invalid, also shows a solid red marker.
        /// <paramref name="previewTrait"/> previews the same top-right trait-origin badge <see cref="ApplyState"/>
        /// shows once placed, on the cell that would carry the piece's enchantment. ClearHover's follow-up
        /// ApplyState call resets everything once the hover ends.
        /// </summary>
        /// <summary>Shows the trait's own icon on the origin badge, or the old flat trait color when that art is missing.</summary>
        private void ApplyTraitBadgeArt(PieceTrait trait)
        {
            var sprite = PieceTraitVisualDefaults.GetBadgeSprite(trait.Kind);
            _badgeTraitOrigin.sprite = sprite;
            _badgeTraitOrigin.color = sprite != null ? Color.white : PieceTraitVisualDefaults.GetBadgeColor(trait);
        }

        public void SetHoverTint(Color? overlay, bool isValid, PieceTrait? previewTrait = null, PieceColor? ghostColor = null)
        {
            if (isValid && ghostColor.HasValue)
            {
                // A see-through copy of the piece's own tile instead of a green wash: green over the brown soil
                // read as muddy olive, whereas the real tile art is unmistakable (and shows the color being placed).
                Background.sprite = VisualDefaults.GetTileSprite(ghostColor.Value);
                var tint = VisualDefaults.GetTileTint(ghostColor.Value);
                Background.color = new Color(tint.r, tint.g, tint.b, 0.8f);
            }
            else if (overlay.HasValue)
            {
                Background.color = Color.Lerp(Background.color, overlay.Value, 0.6f);
            }

            _invalidMarker.gameObject.SetActive(!isValid);

            if (isValid && previewTrait.HasValue)
            {
                var trait = previewTrait.Value;
                _badgeTraitOrigin.gameObject.SetActive(true);
                ApplyTraitBadgeArt(trait);
            }
        }

        /// <summary>
        /// Gold border marking this cell as part of a row/column that would clear if the hovered piece were
        /// placed here (see GridManager.PreviewClearedLineCells/GridView.OnCellHoverEnter). A separate overlay
        /// layer rather than folding into SetHoverTint's own green/red Lerp, since a cleared line's pre-existing
        /// cells need to keep showing their true fill color underneath. Reset by the next ApplyState render.
        /// </summary>
        public void SetLineClearPreview(bool active)
        {
            _lineClearOverlay.SetActive(active);
        }

        /// <summary>Brief scale-up-then-back-down pulse, played when this cell scores points, or when it's previewed as part of the prospective group while hovering a valid placement (see GridView.OnCellHoverEnter).</summary>
        public void Pulse(bool shake = false)
        {
            if (_scaleCoroutine != null)
            {
                StopCoroutine(_scaleCoroutine);
                ((RectTransform)transform).localRotation = Quaternion.identity;
            }
            _scaleCoroutine = StartCoroutine(PulseRoutine(shake));
        }

        private Coroutine _badgePulseCoroutine;

        /// <summary>Pulses just this tile's upgrade badge (when it shows one) and returns true; false when there is no visible badge, so the caller can pulse the whole tile instead.</summary>
        public bool PulseTraitBadge()
        {
            if (_badgeTraitOrigin == null || !_badgeTraitOrigin.gameObject.activeInHierarchy)
            {
                return false;
            }
            if (_badgePulseCoroutine != null)
            {
                StopCoroutine(_badgePulseCoroutine);
                _badgeTraitOrigin.rectTransform.localScale = Vector3.one;
            }
            _badgePulseCoroutine = StartCoroutine(BadgePulseRoutine());
            return true;
        }

        private IEnumerator BadgePulseRoutine()
        {
            var rt = _badgeTraitOrigin.rectTransform;
            const float duration = 0.4f;
            const float peak = 1.9f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                float scale = p < 0.35f ? Mathf.Lerp(1f, peak, p / 0.35f) : Mathf.Lerp(peak, 1f, (p - 0.35f) / 0.65f);
                rt.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
            _badgePulseCoroutine = null;
        }

        private IEnumerator PulseRoutine(bool shake)
        {
            var rt = (RectTransform)transform;
            float t = 0f;
            while (t < PulseDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / PulseDuration);
                float scale = p < PulsePeakFraction
                    ? Mathf.Lerp(1f, PulsePeakScale, p / PulsePeakFraction)
                    : Mathf.Lerp(PulsePeakScale, 1f, (p - PulsePeakFraction) / (1f - PulsePeakFraction));
                rt.localScale = new Vector3(scale, scale, 1f);
                if (shake)
                {
                    // A quick wobble that dies out with the pulse.
                    rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * PulseShakeWobbles * Mathf.PI * 2f) * PulseShakeDegrees * (1f - p));
                }
                yield return null;
            }
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            _scaleCoroutine = null;
        }

        private const float UprootDuration = 0.4f;

        /// <summary>
        /// A tile pulled out by a Pruner Sprout: it jolts up, then spins and shrinks away. <paramref name="atShrink"/> fires when it starts to shrink
        /// (the caller puts its burst there), <paramref name="onDone"/> once it is gone (the caller redraws the plot empty).
        /// </summary>
        public void PlayUproot(System.Action atShrink, System.Action onDone)
        {
            StartCoroutine(UprootRoutine(atShrink, onDone));
        }

        private IEnumerator UprootRoutine(System.Action atShrink, System.Action onDone)
        {
            var rt = (RectTransform)transform;
            const float jolt = 0.25f;
            bool burst = false;
            float t = 0f;
            while (t < UprootDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / UprootDuration);
                if (p < jolt)
                {
                    float k = p / jolt;
                    float s = Mathf.Lerp(1f, 1.2f, k);
                    rt.localScale = new Vector3(s, s, 1f);
                    rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -9f, k));
                }
                else
                {
                    if (!burst)
                    {
                        burst = true;
                        if (atShrink != null)
                        {
                            atShrink();
                        }
                    }
                    float k = (p - jolt) / (1f - jolt);
                    float s = Mathf.Lerp(1.2f, 0f, k * k);
                    rt.localScale = new Vector3(s, s, 1f);
                    rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-9f, 50f, k));
                }
                yield return null;
            }
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            if (onDone != null)
            {
                onDone();
            }
        }

        private const float BurnDuration = 0.9f;

        /// <summary>A planted tile scorched by the Heatwave: it chars dark while flames flicker up from it (the caller refreshes the cell to empty afterwards).</summary>
        public void PlayBurn()
        {
            StartCoroutine(BurnRoutine());
        }

        private IEnumerator BurnRoutine()
        {
            var flameSprite = VisualDefaults.GetAmbientSprite("Flame");
            var host = CreateSortingHost("Burn", 31);
            var flames = new List<Image>();
            var offsets = new List<float>();
            if (flameSprite != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    var flame = UIFactory.CreatePanel(host, "Flame", Color.white);
                    flame.raycastTarget = false;
                    flame.sprite = flameSprite;
                    flame.preserveAspect = true;
                    flame.rectTransform.sizeDelta = new Vector2(34f, 34f);
                    flame.rectTransform.anchoredPosition = new Vector2(-20f + i * 13f, -14f);
                    flames.Add(flame);
                    offsets.Add(Random.Range(0f, 6f));
                }
            }
            Color startColor = Background.color;
            float t = 0f;
            while (t < BurnDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / BurnDuration);
                float char01 = Mathf.Clamp01(p * 1.6f);
                Background.color = Color.Lerp(startColor, new Color(0.12f, 0.08f, 0.07f, 1f), char01);
                for (int i = 0; i < flames.Count; i++)
                {
                    float flicker = 1f + 0.25f * Mathf.Sin(t * 22f + offsets[i]);
                    flames[i].rectTransform.localScale = new Vector3(flicker, flicker * (1f + 0.5f * p), 1f);
                    var pos = flames[i].rectTransform.anchoredPosition;
                    pos.y = -14f + p * 26f + Mathf.Sin(t * 14f + offsets[i]) * 2f;
                    flames[i].rectTransform.anchoredPosition = pos;
                    flames[i].color = new Color(1f, 1f, 1f, p < 0.7f ? 1f : (1f - p) / 0.3f);
                }
                yield return null;
            }
            Destroy(host.gameObject);
        }

        private RectTransform CreateSortingHost(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var host = (RectTransform)go.transform;
            host.anchorMin = host.anchorMax = new Vector2(0.5f, 0.5f);
            host.sizeDelta = Vector2.zero;
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            return host;
        }

        /// <summary>A copy of this cell's tile flying (in an arc, spinning) to <paramref name="target"/> — the Hurricane carrying a tile away.</summary>
        public IEnumerator FlyTileTo(GridCellView target, PieceColor color, float duration)
        {
            var host = CreateSortingHost("TileFlight", 32);
            var ghost = UIFactory.CreatePanel(host, "Ghost", VisualDefaults.GetTileTint(color));
            ghost.raycastTarget = false;
            ghost.sprite = VisualDefaults.GetTileSprite(color);
            ghost.type = Image.Type.Sliced;
            ghost.rectTransform.sizeDelta = ((RectTransform)transform).rect.size;
            Vector3 from = transform.position;
            Vector3 to = target.transform.position;
            float arc = ((RectTransform)transform).rect.height * 1.4f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                host.position = Vector3.Lerp(from, to, p) + new Vector3(0f, Mathf.Sin(p * Mathf.PI) * arc, 0f);
                host.localRotation = Quaternion.Euler(0f, 0f, p * 540f);
                float scale = 1f + 0.18f * Mathf.Sin(p * Mathf.PI);
                host.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            Destroy(host.gameObject);
        }

        private const int IceShardCount = 9;
        private const float IceShatterDuration = 0.7f;
        private const float IceGravity = 640f;

        /// <summary>A frozen plot breaking: a bright flash and a spray of ice shards that fall with gravity (drawn above neighbouring cells).</summary>
        public void PlayIceShatter()
        {
            StartCoroutine(IceShatterRoutine());
        }

        private IEnumerator IceShatterRoutine()
        {
            var shardSprite = VisualDefaults.GetIconSprite("IceShard");
            var flashSprite = VisualDefaults.GetIconSprite("IceFlash");
            var parts = new List<Image>();
            var velocities = new List<Vector2>();
            var spins = new List<float>();
            var sorting = new GameObject("IceShatter", typeof(RectTransform));
            sorting.transform.SetParent(transform, false);
            var host = (RectTransform)sorting.transform;
            host.anchorMin = host.anchorMax = new Vector2(0.5f, 0.5f);
            host.sizeDelta = Vector2.zero;
            var canvas = sorting.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 31;

            Image flash = null;
            if (flashSprite != null)
            {
                flash = UIFactory.CreatePanel(host, "IceFlash", Color.white);
                flash.raycastTarget = false;
                flash.sprite = flashSprite;
                flash.rectTransform.sizeDelta = new Vector2(120f, 120f);
            }
            if (shardSprite != null)
            {
                for (int i = 0; i < IceShardCount; i++)
                {
                    var shard = UIFactory.CreatePanel(host, "IceShard", Color.white);
                    shard.raycastTarget = false;
                    shard.sprite = shardSprite;
                    shard.preserveAspect = true;
                    float size = Random.Range(18f, 34f);
                    shard.rectTransform.sizeDelta = new Vector2(size, size);
                    shard.rectTransform.anchoredPosition = new Vector2(Random.Range(-14f, 14f), Random.Range(-14f, 14f));
                    shard.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                    float angle = (360f / IceShardCount * i + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                    velocities.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) + 0.6f) * Random.Range(120f, 230f));
                    spins.Add(Random.Range(-420f, 420f));
                    parts.Add(shard);
                }
            }

            float t = 0f;
            while (t < IceShatterDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / IceShatterDuration);
                if (flash != null)
                {
                    float f = Mathf.Clamp01(1f - p * 3.2f);
                    flash.color = new Color(1f, 1f, 1f, f);
                    float s = 0.7f + p * 1.1f;
                    flash.rectTransform.localScale = new Vector3(s, s, 1f);
                }
                for (int i = 0; i < parts.Count; i++)
                {
                    var v = velocities[i];
                    v.y -= IceGravity * Time.deltaTime;
                    velocities[i] = v;
                    parts[i].rectTransform.anchoredPosition += v * Time.deltaTime;
                    parts[i].rectTransform.Rotate(0f, 0f, spins[i] * Time.deltaTime);
                    parts[i].color = new Color(1f, 1f, 1f, 1f - p * p);
                }
                yield return null;
            }
            Destroy(sorting);
        }

        /// <summary>
        /// Small radial burst of fading squares in <paramref name="color"/>, played as this cell empties.
        /// Self-contained fire-and-forget (unlike <see cref="Pulse"/> it's never re-triggered mid-flight) —
        /// spawns its own particle children rather than animating this cell's transform, so it plays
        /// independently of any concurrent Pulse.
        /// </summary>
        public void PlayClearBurst(Color color, PieceColor? petalColor = null)
        {
            StartCoroutine(ClearBurstRoutine(color, petalColor));
        }

        private IEnumerator ClearBurstRoutine(Color color, PieceColor? petalColor)
        {
            // A harvested tile bursts into petals of its own color (Icons/Petals); anything else keeps the plain squares.
            Sprite petal = petalColor.HasValue ? VisualDefaults.GetPetalSprite(petalColor.Value) : null;
            int count = petal != null ? ClearBurstPetalCount : ClearBurstParticleCount;
            float size = petal != null ? ClearBurstPetalSize : ClearBurstParticleSize;
            var particles = new Image[count];
            var directions = new Vector2[count];
            var spins = new float[count];
            for (int i = 0; i < count; i++)
            {
                var particle = UIFactory.CreatePanel(transform, "ClearBurst", petal != null ? Color.white : color);
                particle.raycastTarget = false;
                if (petal != null)
                {
                    particle.sprite = petal;
                    particle.preserveAspect = true;
                    particle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                    spins[i] = Random.Range(-260f, 260f);
                    // Falling petals leave their own cell, so they get their own sorting layer to stay visible over the cells below.
                    var sorting = particle.gameObject.AddComponent<Canvas>();
                    sorting.overrideSorting = true;
                    sorting.sortingOrder = 30;
                }
                particle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                particle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                particle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                particle.rectTransform.anchoredPosition = Vector2.zero;
                particle.rectTransform.sizeDelta = new Vector2(size, size);

                // Evenly spread around the circle, with a little jitter so a
                // burst never looks like a perfectly mechanical rosette.
                float angle = (360f / count) * i + Random.Range(-15f, 15f);
                directions[i] = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                particles[i] = particle;
            }

            if (petal != null)
            {
                // Petals launch outward and up, then fall under gravity while spinning, fading out only near the end.
                var velocities = new Vector2[count];
                var positions = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    velocities[i] = directions[i] * Random.Range(110f, 210f) + Vector2.up * Random.Range(60f, 140f);
                }
                float elapsed = 0f;
                while (elapsed < PetalBurstDuration)
                {
                    float dt = Time.deltaTime;
                    elapsed += dt;
                    float p = Mathf.Clamp01(elapsed / PetalBurstDuration);
                    float alpha = p < 0.55f ? 1f : 1f - (p - 0.55f) / 0.45f;
                    for (int i = 0; i < count; i++)
                    {
                        velocities[i].y -= PetalGravity * dt;
                        velocities[i].x *= 1f - 1.2f * dt; // light air drag so they drift rather than shoot off
                        positions[i] += velocities[i] * dt;
                        var rt = particles[i].rectTransform;
                        rt.anchoredPosition = positions[i];
                        rt.localRotation *= Quaternion.Euler(0f, 0f, spins[i] * dt);
                        float scale = Mathf.Lerp(1f, 0.6f, p);
                        rt.localScale = new Vector3(scale, scale, 1f);
                        particles[i].color = new Color(1f, 1f, 1f, alpha);
                    }
                    yield return null;
                }
            }
            else
            {
                float t = 0f;
                while (t < ClearBurstDuration)
                {
                    t += Time.deltaTime;
                    float p = Mathf.Clamp01(t / ClearBurstDuration);
                    for (int i = 0; i < particles.Length; i++)
                    {
                        var rt = particles[i].rectTransform;
                        rt.anchoredPosition = directions[i] * ClearBurstTravelDistance * p;
                        float scale = Mathf.Lerp(1f, 0.2f, p);
                        rt.localScale = new Vector3(scale, scale, 1f);
                        if (petal != null)
                        {
                            rt.localRotation *= Quaternion.Euler(0f, 0f, spins[i] * Time.deltaTime);
                        }
                        var c = particles[i].color;
                        particles[i].color = new Color(c.r, c.g, c.b, 1f - p);
                    }
                    yield return null;
                }

            }

            for (int i = 0; i < particles.Length; i++)
            {
                Destroy(particles[i].gameObject);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_owner != null) _owner.OnCellHoverEnter(X, Y);
            // Explains a special plot (bonus square, golden, tinted, multiplier zone); stays quiet while a seed is being placed.
            if (_tooltip != null && _infoName != null && MobileSetup.PassiveHoverAllowed && (_owner == null || !_owner.HasSelectedShape))
            {
                _tooltip.Show(_infoName, DescriptionTextFormatter.Colorize(_infoDescription, 14), (RectTransform)transform);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_owner != null) _owner.OnCellHoverExit(X, Y);
            if (_tooltip != null && _infoName != null && _pinnedInfoCell != this)
            {
                _tooltip.Hide();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            ClosePinnedInfo();
            if (eventData != null && eventData.pointerId >= 0)
            {
                // A garden tool in hand (Shears, Trowel) takes the tap first: it is how a finger uses it on a tile.
                if (_owner != null && _owner.TryToolTap(X, Y))
                {
                    return;
                }
                // Touch: a tap only shows everything this tile carries (its plot, upgrade and blight), until a tap elsewhere.
                // Pieces are placed by dragging them here (OnDrop), never by tapping.
                if (ShowAllInfo())
                {
                    _pinnedInfoCell = this;
                }
                return;
            }
            if (_owner != null) _owner.OnCellClicked(X, Y);
        }

        /// <summary>Closes the tooltip a touch left open on a tile, if any.</summary>
        public static void ClosePinnedInfo()
        {
            if (_pinnedInfoCell != null)
            {
                if (_pinnedInfoCell._tooltip != null)
                {
                    _pinnedInfoCell._tooltip.Hide();
                }
                _pinnedInfoCell = null;
            }
        }

        /// <summary>A press that lands anywhere but on the tile whose tooltip is pinned closes it.</summary>
        public static void ClosePinnedInfoOnOutsideTap()
        {
            if (_pinnedInfoCell == null || EventSystem.current == null)
            {
                return;
            }
            if (_pinnedInfoCell == null || !_pinnedInfoCell.gameObject.activeInHierarchy)
            {
                ClosePinnedInfo();
                return;
            }
            Vector2 position;
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                position = Input.GetTouch(0).position;
            }
            else if (Input.GetMouseButtonDown(0))
            {
                position = Input.mousePosition;
            }
            else
            {
                return;
            }
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, results);
            foreach (var hit in results)
            {
                if (hit.gameObject.transform.IsChildOf(_pinnedInfoCell.transform))
                {
                    return;
                }
            }
            ClosePinnedInfo();
        }

        /// <summary>One tooltip for the whole tile: its plot bonus, the upgrade it carries and any blight, each with its own name and effect.</summary>
        private bool ShowAllInfo()
        {
            if (_tooltip == null)
            {
                return false;
            }
            var names = new List<string>();
            var descriptions = new List<string>();
            if (_infoName != null)
            {
                names.Add(_infoName);
                descriptions.Add(DescriptionTextFormatter.Colorize(_infoDescription, 14));
            }
            if (_isShowingPoisonBadge)
            {
                names.Add(PoisonBadgeView.TooltipName);
                descriptions.Add(DescriptionTextFormatter.Colorize(PoisonBadgeView.TooltipDescription, 14));
            }
            if (_originTrait.HasValue)
            {
                var trait = _originTrait.Value;
                names.Add(PieceTraitVisualDefaults.GetName(trait.Kind));
                descriptions.Add(TileUpgradePreview.Append(DescriptionTextFormatter.Colorize(PieceTraitVisualDefaults.GetDescription(trait), 14), trait.Kind));
            }
            if (names.Count == 0)
            {
                return false;
            }
            if (names.Count == 1)
            {
                _tooltip.Show(names[0], descriptions[0], (RectTransform)transform);
                return true;
            }
            var all = new System.Text.StringBuilder();
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0)
                {
                    all.Append("\n\n");
                }
                all.Append("<size=17>").Append(names[i].ToUpperInvariant()).Append("</size>\n").Append(descriptions[i]);
            }
            _tooltip.Show("This tile", all.ToString(), (RectTransform)transform);
            return true;
        }

        /// <summary>Fired by Unity's EventSystem when a drag (see HandSlotDragHandler) is released over this cell — reuses the exact same placement path as a plain click.</summary>
        public void OnDrop(PointerEventData eventData)
        {
            if (_owner != null) _owner.OnCellClicked(X, Y);
        }
    }
}
