using System;
using System.Collections;
using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Contigu.Presentation
{
    /// <summary>
    /// Renders the 8x8 <see cref="GridManager"/> as a grid of clickable cells and
    /// previews the footprint of the currently selected hand piece on hover.
    /// </summary>
    public sealed class GridView : MonoBehaviour
    {
        public event Action<int, int> CellClicked;

        /// <summary>Set by the owner: called with the plot of a touch tap, returns true when a garden tool in hand used the tap (so the plot's tooltip stays quiet).</summary>
        public Func<int, int, bool> ToolTapHandler;

        public bool TryToolTap(int x, int y)
        {
            return ToolTapHandler != null && ToolTapHandler(x, y);
        }

        /// <summary>Fires whenever the hovered footprint's validity changes, including to false when hover leaves the grid — used by <see cref="HandView"/> to hide its drag ghost while a valid footprint tint is already shown.</summary>
        public event Action<bool> HoverValidityChanged;

        private GridManager _grid;
        private GridCellView[,] _cells;
        private PieceShape _selectedShape;
        private PieceColor? _selectedColor;
        private IReadOnlyList<PieceTrait> _selectedTraits;
        private readonly List<Vector2Int> _hoveredFootprint = new List<Vector2Int>();
        // Separate from _hoveredFootprint: tracks whole rows/columns that would clear, mostly cells outside the piece's own footprint.
        private readonly List<Vector2Int> _lineClearPreviewCells = new List<Vector2Int>();
        private TooltipView _tooltip;
        private RectTransform _container;
        private float _cellStride;

        /// <summary>True while a hand piece is selected/being dragged — cell info tooltips stay out of the way then.</summary>
        public bool HasSelectedShape
        {
            get { return _selectedShape != null; }
        }

        private GridLayoutGroup _layout;
        private int _builtSize;
        private float _builtCellSize;
        private float _fullFootprint;

        private const float CellSpacing = 2f;

        public RectTransform Build(Transform parent, GridManager grid, float cellSize, TooltipView tooltip)
        {
            _grid = grid;
            _tooltip = tooltip;

            var container = UIFactory.CreateUIObject("GridContainer", parent);
            _container = container;
            _layout = container.gameObject.AddComponent<GridLayoutGroup>();
            _layout.spacing = new Vector2(CellSpacing, CellSpacing);
            _layout.startCorner = GridLayoutGroup.Corner.LowerLeft;
            _layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            _layout.childAlignment = TextAnchor.LowerLeft;
            _layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;

            // The footprint the full-size plot takes: a smaller plot (Greenhouse) gets bigger cells so it fills the same space.
            _fullFootprint = GridManager.Size * cellSize + (GridManager.Size - 1) * CellSpacing;

            // Invisible, full-grid-size raycast target on the container itself: a child cell's Image always wins the raycast
            // when the pointer is precisely on it, so this only catches pointer events landing in the inter-cell spacing gap.
            // See GridGapCatcher/OnGapPointerEnter/OnGapPointerClick for resolving a gap point to its nearest cell.
            var gapCatcherImage = container.gameObject.AddComponent<Image>();
            gapCatcherImage.color = new Color(0f, 0f, 0f, 0f);
            var gapCatcher = container.gameObject.AddComponent<GridGapCatcher>();
            gapCatcher.Init(this);

            BuildCells();
            Refresh();
            return container;
        }

        /// <summary>(Re)creates every cell for the current <see cref="GridManager.Size"/>, scaling their size so the plot keeps the same footprint on screen.</summary>
        private void Update()
        {
            GridCellView.ClosePinnedInfoOnOutsideTap();
        }

        private void BuildCells()
        {
            for (int i = _container.childCount - 1; i >= 0; i--)
            {
                var old = _container.GetChild(i);
                old.SetParent(null, false);
                Destroy(old.gameObject);
            }
            int size = GridManager.Size;
            float cellSize = (_fullFootprint - (size - 1) * CellSpacing) / size;
            _builtSize = size;
            _builtCellSize = cellSize;
            _cells = new GridCellView[size, size];
            _cellStride = cellSize + CellSpacing;
            _container.sizeDelta = new Vector2(_fullFootprint, _fullFootprint);
            _layout.cellSize = new Vector2(cellSize, cellSize);
            _layout.constraintCount = size;

            // Instantiated bottom row (y=0) first so LowerLeft start corner
            // produces an on-screen layout where y increases upward.
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    CreateCell(_container, x, y);
                }
            }
        }

        private void CreateCell(Transform parent, int x, int y)
        {
            var cellGo = UIFactory.CreateUIObject("Cell_" + x + "_" + y, parent);
            var background = cellGo.gameObject.AddComponent<Image>();
            background.color = Color.white;
            // Sliced so the rounded card border sprite stays sharp at cell size instead of stretching.
            background.type = Image.Type.Sliced;

            // Overlay for a filled cell's "block" look, above Background but below every badge (see GridCellView.ApplyState).
            var fillTile = UIFactory.CreatePanel(cellGo, "FillTile", Color.white);
            UIFactory.StretchFull(fillTile.rectTransform);
            fillTile.gameObject.SetActive(false);

            // Gold border on cells of a row/column that would clear if the hovered piece landed here
            // (see GridManager.PreviewClearedLineCells). Built from 4 thin bars rather than Outline/Shadow,
            // since those rely on the base Graphic's alpha and would obscure the cell's own fill color.
            var lineClearOverlay = BuildLineClearBorder(cellGo);

            var badgeGolden = UIFactory.CreatePanel(cellGo, "BadgeGolden", Color.yellow);
            UIFactory.SetAnchor(badgeGolden.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f));
            badgeGolden.rectTransform.pivot = new Vector2(0f, 1f);
            float goldenBadgeSize = Mathf.Max(16f, _builtCellSize * 0.27f);
            badgeGolden.rectTransform.sizeDelta = new Vector2(goldenBadgeSize, goldenBadgeSize);
            badgeGolden.rectTransform.anchoredPosition = new Vector2(3f, -3f);
            // Dark outline so the badge stays readable regardless of the cell's
            // fill color (a plain gold square can blend into a light piece color).
            var badgeGoldenOutline = badgeGolden.gameObject.AddComponent<Outline>();
            badgeGoldenOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            badgeGoldenOutline.effectDistance = new Vector2(1.5f, -1.5f);
            badgeGolden.gameObject.SetActive(false);

            // Marks which deck upgrade originally enchanted this cell (see Cell.OriginTrait).
            var badgeTraitOrigin = UIFactory.CreatePanel(cellGo, "BadgeTraitOrigin", Color.cyan);
            UIFactory.SetAnchor(badgeTraitOrigin.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f));
            badgeTraitOrigin.rectTransform.pivot = new Vector2(1f, 1f);
            // Proportional to the plot (about a third of it, like the badges on the hand's pieces), never smaller than 20.
            float traitBadgeSize = Mathf.Max(25f, _builtCellSize * 0.425f);   // 25% bigger than before (0.34 / 20): the icon stands alone, without a medallion
            badgeTraitOrigin.rectTransform.sizeDelta = new Vector2(traitBadgeSize, traitBadgeSize);
            // Flush in the plot's top-right corner (it floated 3 units in from it), and without the black rim of the old chips: the badge art is its own medallion now.
            badgeTraitOrigin.rectTransform.anchoredPosition = Vector2.zero;
            badgeTraitOrigin.gameObject.SetActive(false);

            var badgeSpecial = UIFactory.CreatePanel(cellGo, "BadgeSpecial", Color.magenta);
            UIFactory.SetAnchor(badgeSpecial.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f));
            badgeSpecial.rectTransform.pivot = new Vector2(1f, 0f);
            badgeSpecial.rectTransform.sizeDelta = new Vector2(20f, 20f);
            badgeSpecial.rectTransform.anchoredPosition = new Vector2(-3f, 3f);
            var badgeSpecialOutline = badgeSpecial.gameObject.AddComponent<Outline>();
            badgeSpecialOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            badgeSpecialOutline.effectDistance = new Vector2(1.5f, -1.5f);
            badgeSpecial.gameObject.SetActive(false);

            // Poisoner mechanic (see Cell.IsPoisoned/RunManager.ResolvePoisonerShuffleEffect).
            var badgePoison = UIFactory.CreatePanel(cellGo, "BadgePoison", UITheme.Danger);
            UIFactory.SetAnchor(badgePoison.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f));
            badgePoison.rectTransform.pivot = new Vector2(0f, 0f);
            badgePoison.rectTransform.sizeDelta = new Vector2(34f, 34f);
            var poisonSprite = PieceTraitVisualDefaults.GetPoisonSprite();
            if (poisonSprite != null)
            {
                badgePoison.sprite = poisonSprite;
                badgePoison.color = Color.white;
            }
            badgePoison.rectTransform.anchoredPosition = new Vector2(2f, 2f);
            var badgePoisonOutline = badgePoison.gameObject.AddComponent<Outline>();
            badgePoisonOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            badgePoisonOutline.effectDistance = new Vector2(1.5f, -1.5f);
            badgePoison.gameObject.SetActive(false);

            // Shown instead of the color-icon preview while hovering an invalid placement.
            var invalidMarker = UIFactory.CreatePanel(cellGo, "InvalidMarker", UITheme.Danger);
            UIFactory.SetAnchor(invalidMarker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            invalidMarker.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            invalidMarker.rectTransform.anchoredPosition = Vector2.zero;
            // A hand-drawn red X (Icons/InvalidMark, with its own ink outline); the flat red square with an engine outline is the fallback.
            var invalidSprite = Resources.Load<Sprite>("Icons/InvalidMark");
            if (invalidSprite != null)
            {
                invalidMarker.sprite = invalidSprite;
                invalidMarker.color = Color.white;
                invalidMarker.preserveAspect = true;
                invalidMarker.rectTransform.sizeDelta = new Vector2(38f, 38f);
            }
            else
            {
                invalidMarker.rectTransform.sizeDelta = new Vector2(20f, 20f);
                var invalidMarkerOutline = invalidMarker.gameObject.AddComponent<Outline>();
                invalidMarkerOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                invalidMarkerOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            invalidMarker.gameObject.SetActive(false);

            // Spells out a modifier cell's effect ("+18", "x2", "x4") as text.
            var effectLabel = UIFactory.CreateText(cellGo, "EffectLabel", "", 11, UITheme.Ink, TextAnchor.LowerCenter);
            effectLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            effectLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            effectLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            effectLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            effectLabel.rectTransform.sizeDelta = new Vector2(-4f, 14f);
            effectLabel.gameObject.SetActive(false);

            var cellView = cellGo.gameObject.AddComponent<GridCellView>();
            cellView.Init(this, x, y, background, fillTile, badgeGolden, badgeSpecial, badgePoison, invalidMarker, effectLabel, badgeTraitOrigin, lineClearOverlay, _tooltip);
            _cells[x, y] = cellView;
        }

        /// <summary>4 thin bars forming a hollow border around the cell's edges, toggled as one unit by GridCellView.SetLineClearPreview.</summary>
        private static GameObject BuildLineClearBorder(Transform parent)
        {
            const float BarThickness = 3f;
            var borderColor = new Color(VisualDefaults.GoldenColor.r, VisualDefaults.GoldenColor.g, VisualDefaults.GoldenColor.b, 0.9f);

            var wrapper = UIFactory.CreateUIObject("LineClearOverlay", parent);
            UIFactory.StretchFull(wrapper);

            // Notebook style: one hand-drawn hollow frame (ink line + orange line, Icons/LineClearFrame, 9-sliced); the four plain gold bars below are the fallback.
            var frameSprite = Resources.Load<Sprite>("Icons/LineClearFrame");
            if (frameSprite != null)
            {
                var frame = UIFactory.CreatePanel(wrapper, "Frame", Color.white);
                frame.sprite = frameSprite;
                frame.type = Image.Type.Sliced;
                frame.fillCenter = false;
                frame.raycastTarget = false;
                UIFactory.StretchFull(frame.rectTransform);
                return wrapper.gameObject;
            }

            var top = UIFactory.CreatePanel(wrapper, "Top", borderColor);
            top.raycastTarget = false;
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.rectTransform.sizeDelta = new Vector2(0f, BarThickness);
            top.rectTransform.anchoredPosition = Vector2.zero;

            var bottom = UIFactory.CreatePanel(wrapper, "Bottom", borderColor);
            bottom.raycastTarget = false;
            bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottom.rectTransform.sizeDelta = new Vector2(0f, BarThickness);
            bottom.rectTransform.anchoredPosition = Vector2.zero;

            var left = UIFactory.CreatePanel(wrapper, "Left", borderColor);
            left.raycastTarget = false;
            left.rectTransform.anchorMin = new Vector2(0f, 0f);
            left.rectTransform.anchorMax = new Vector2(0f, 1f);
            left.rectTransform.pivot = new Vector2(0f, 0.5f);
            left.rectTransform.sizeDelta = new Vector2(BarThickness, 0f);
            left.rectTransform.anchoredPosition = Vector2.zero;

            var right = UIFactory.CreatePanel(wrapper, "Right", borderColor);
            right.raycastTarget = false;
            right.rectTransform.anchorMin = new Vector2(1f, 0f);
            right.rectTransform.anchorMax = new Vector2(1f, 1f);
            right.rectTransform.pivot = new Vector2(1f, 0.5f);
            right.rectTransform.sizeDelta = new Vector2(BarThickness, 0f);
            right.rectTransform.anchoredPosition = Vector2.zero;

            wrapper.gameObject.SetActive(false);
            return wrapper.gameObject;
        }

        /// <summary>Points this view at a different (e.g. freshly restarted) GridManager instance.</summary>
        public void Rebind(GridManager grid)
        {
            _grid = grid;
            _lastHoverOrigin = null;
            if (GridManager.Size != _builtSize)
            {
                // A challenge with another plot size (Greenhouse): rebuild the cells at the new size. Anything that remembered old cells goes first.
                _hoveredFootprint.Clear();
                _lineClearPreviewCells.Clear();
                BuildCells();
            }
            ClearHover();
            Refresh();
        }

        public void Refresh()
        {
            for (int x = 0; x < GridManager.Size; x++)
            {
                for (int y = 0; y < GridManager.Size; y++)
                {
                    _cells[x, y].ApplyState(_grid.GetCell(x, y));
                }
            }
        }

        /// <summary>
        /// Same as <see cref="Refresh"/>, except cells at <paramref name="heldCells"/> are painted as still
        /// filled with their given color instead of their actual (already-cleared) grid state, so a
        /// just-completed line stays visually filled while its score plays out, before
        /// <see cref="ClearCellVisual"/> empties each cell in turn.
        /// <paramref name="deferredNewMalusCells"/> render with their true fill state but their lock/poison
        /// badge hidden (suppressMalus) until the end-of-sequence <see cref="Refresh"/> reveals it, so a
        /// malus applied by this same placement doesn't appear before the score finishes counting.
        /// <paramref name="deferredReleasedLockedCells"/>/<paramref name="deferredReleasedPoisonedCells"/>
        /// render as still locked/poisoned (forceShowLocked/forceShowPoisoned) even though the underlying
        /// state already released, until the same final reveal.
        /// A cell that is both deferred and in <paramref name="heldCells"/> always gets the held-filled
        /// treatment, so its clear animation stays in step with its neighbors — but with its new lock/poison
        /// still hidden, so it doesn't appear before the line actually breaks.
        /// </summary>
        public void RefreshHoldingClearedCells(IReadOnlyList<Vector2Int> heldCells, IReadOnlyList<PieceColor> heldColors, IReadOnlyList<PieceTrait?> heldTraits, IReadOnlyList<Vector2Int> deferredNewMalusCells = null, IReadOnlyList<Vector2Int> deferredReleasedLockedCells = null, IReadOnlyList<Vector2Int> deferredReleasedPoisonedCells = null, IReadOnlyList<Vector2Int> heldFrozenCells = null)
        {
            var overrideColor = new Dictionary<Vector2Int, PieceColor>();
            var overrideTrait = new Dictionary<Vector2Int, PieceTrait?>();
            foreach (var held in _worldHeldColors)
            {
                overrideColor[held.Key] = held.Value;
                overrideTrait[held.Key] = null;
            }
            for (int i = 0; i < heldCells.Count; i++)
            {
                overrideColor[heldCells[i]] = heldColors[i];
                overrideTrait[heldCells[i]] = heldTraits[i];
            }

            var deferredNew = ToSet(deferredNewMalusCells);
            var releasedLocked = ToSet(deferredReleasedLockedCells);
            var releasedPoisoned = ToSet(deferredReleasedPoisonedCells);
            var heldFrozen = ToSet(heldFrozenCells);

            for (int x = 0; x < GridManager.Size; x++)
            {
                for (int y = 0; y < GridManager.Size; y++)
                {
                    var pos = new Vector2Int(x, y);
                    if (_worldHiddenCells.Contains(pos))
                    {
                        _cells[x, y].ApplyState(new Cell { IsPermanentMultiplier = _grid.GetCell(x, y).IsPermanentMultiplier });
                    }
                    else if (_worldFrozenShown.Contains(pos))
                    {
                        _cells[x, y].ApplyState(_grid.GetCell(x, y), forceShowLocked: true, forceShowFrozen: true);
                    }
                    // A frozen plot whose row just completed keeps its ice until it shatters (see GridCellView.PlayIceShatter).
                    else if (heldFrozen.Contains(pos))
                    {
                        _cells[x, y].ApplyState(_grid.GetCell(x, y), forceShowLocked: true, forceShowFrozen: true);
                    }
                    // The held-fill override always wins over a deferred skip, even for a cell in both sets.
                    else if (overrideColor.TryGetValue(pos, out var color))
                    {
                        // A cell both held (its line is still on screen) and newly poisoned/locked by this placement's
                        // shuffle keeps its fill but not its new malus — the badge would otherwise show before the line breaks.
                        _cells[x, y].ApplyState(_grid.GetCell(x, y), color, overrideTrait[pos], suppressMalus: deferredNew.Contains(pos), forceShowLocked: releasedLocked.Contains(pos), forceShowPoisoned: releasedPoisoned.Contains(pos));
                    }
                    else if (releasedLocked.Contains(pos) || releasedPoisoned.Contains(pos))
                    {
                        _cells[x, y].ApplyState(_grid.GetCell(x, y), forceShowLocked: releasedLocked.Contains(pos), forceShowPoisoned: releasedPoisoned.Contains(pos));
                    }
                    else if (deferredNew.Contains(pos))
                    {
                        _cells[x, y].ApplyState(_grid.GetCell(x, y), suppressMalus: true);
                    }
                    else
                    {
                        _cells[x, y].ApplyState(_grid.GetCell(x, y));
                    }
                }
            }
        }

        /// <summary>
        /// Re-renders every cell from the grid's actual current state, except <paramref name="stillSuppressedCells"/>
        /// — those keep rendering with their lock/poison hidden (<c>suppressMalus</c>). Used mid-reveal, when
        /// one enemy's new lock/poison has already been shown but another's hasn't yet (see
        /// GameBootstrap.PlayEnemyEffectsSequentially, which reveals one enemy's cells at a time instead of
        /// the whole group at once).
        /// </summary>
        public void RefreshSuppressingCells(IReadOnlyList<Vector2Int> stillSuppressedCells)
        {
            var suppressed = ToSet(stillSuppressedCells);
            for (int x = 0; x < GridManager.Size; x++)
            {
                for (int y = 0; y < GridManager.Size; y++)
                {
                    var pos = new Vector2Int(x, y);
                    _cells[x, y].ApplyState(_grid.GetCell(x, y), suppressMalus: suppressed.Contains(pos));
                }
            }
        }

        private static HashSet<Vector2Int> ToSet(IReadOnlyList<Vector2Int> positions)
        {
            var set = new HashSet<Vector2Int>();
            if (positions != null)
            {
                for (int i = 0; i < positions.Count; i++)
                {
                    set.Add(positions[i]);
                }
            }
            return set;
        }

        /// <summary>
        /// Re-renders one cell from the grid's actual current state — used to visually empty a single cell
        /// of a line as it clears. <paramref name="suppressMalus"/> keeps a lock/poison this same placement
        /// just added (e.g. a poison-contamination target that happens to sit in the line being cleared)
        /// hidden — shown as a plain cleared cell instead — until GameBootstrap's own circle-then-reveal
        /// (PlayEnemyEffectsSequentially) is ready to show it for real.
        /// </summary>
        /// <summary>Empties a cleared cell's visual. <paramref name="keepLocked"/>/<paramref name="keepPoisoned"/> keep a lock/poison badge the model already released (e.g. by the auto-refill's shuffle) on screen until the end-of-sequence reveal.</summary>
        /// <summary>A Pruner Sprout pulls the tile out: it jolts, spins and shrinks away with a burst of its color, then the plot is drawn empty.</summary>
        public void PlayUproot(int x, int y, PieceColor color)
        {
            if (!GridManager.InBounds(x, y))
            {
                return;
            }
            _cells[x, y].PlayUproot(() => PlayClearBurst(x, y, VisualDefaults.GetColor(color), color), () => RefreshCell(x, y));
        }

        public void ClearCellVisual(int x, int y, bool suppressMalus = false, bool keepLocked = false, bool keepPoisoned = false)
        {
            RefreshCell(x, y, suppressMalus, keepLocked, keepPoisoned);
        }

        private void RefreshCell(int x, int y, bool suppressMalus = false, bool keepLocked = false, bool keepPoisoned = false)
        {
            if (GridManager.InBounds(x, y))
            {
                _cells[x, y].ApplyState(_grid.GetCell(x, y), suppressMalus: suppressMalus, forceShowLocked: keepLocked, forceShowPoisoned: keepPoisoned);
            }
        }

        /// <summary>Instantly sets every cell's malus alpha with no animation — used around Refresh() so FadeMalus can fade from/to a clean state.</summary>
        public void SetMalusAlpha(float alpha)
        {
            for (int x = 0; x < GridManager.Size; x++)
            {
                for (int y = 0; y < GridManager.Size; y++)
                {
                    _cells[x, y].SetMalusAlpha(alpha);
                }
            }
        }

        /// <summary>
        /// Fades every currently-shown malus (locked-obstacle cells and poison badges) one cell at a time,
        /// each taking <paramref name="duration"/> seconds, rather than all at once. Only changes visibility,
        /// never which cells are a malus. The set of cells to fade is captured once up front via
        /// IsShowingMalus(), as a snapshot.
        /// </summary>
        public System.Collections.IEnumerator FadeMalus(float from, float to, float duration)
        {
            var malusCells = new List<GridCellView>();
            for (int x = 0; x < GridManager.Size; x++)
            {
                for (int y = 0; y < GridManager.Size; y++)
                {
                    if (_cells[x, y].IsShowingMalus())
                    {
                        malusCells.Add(_cells[x, y]);
                    }
                }
            }
            for (int i = 0; i < malusCells.Count; i++)
            {
                yield return FadeOneCellMalus(malusCells[i], from, to, duration);
            }
        }

        private static System.Collections.IEnumerator FadeOneCellMalus(GridCellView cell, float from, float to, float duration)
        {
            cell.SetMalusAlpha(from);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                cell.SetMalusAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            cell.SetMalusAlpha(to);
        }

        /// <summary>Sets just <paramref name="cells"/>' malus alpha, leaving every other cell's untouched — the scoped sibling of <see cref="SetMalusAlpha(float)"/>, used to zero a newly revealed cell's badge right after ApplyState paints it at full alpha, before <see cref="FadeMalusForCells"/> fades it back in.</summary>
        public void SetMalusAlphaForCells(IReadOnlyList<Vector2Int> cells, float alpha)
        {
            if (cells == null)
            {
                return;
            }
            for (int i = 0; i < cells.Count; i++)
            {
                var pos = cells[i];
                if (GridManager.InBounds(pos.x, pos.y))
                {
                    _cells[pos.x, pos.y].SetMalusAlpha(alpha);
                }
            }
        }

        /// <summary>
        /// Fades only <paramref name="cells"/>' malus visuals together over <paramref name="duration"/> seconds
        /// — unlike <see cref="FadeMalus"/>'s blanket sweep (every currently-shown malus cell on the board,
        /// one after another), this touches nothing outside the given list. Used to reveal a placement's own
        /// deferred lock/poison changes (a new cell gained, or the contamination/Shuffle-move's own released
        /// cell) without every pre-existing, untouched poison badge on the board flickering out and back in
        /// along with it.
        /// </summary>
        public System.Collections.IEnumerator FadeMalusForCells(IReadOnlyList<Vector2Int> cells, float from, float to, float duration)
        {
            if (cells == null || cells.Count == 0)
            {
                yield break;
            }
            var targets = new List<GridCellView>();
            for (int i = 0; i < cells.Count; i++)
            {
                var pos = cells[i];
                if (GridManager.InBounds(pos.x, pos.y))
                {
                    targets.Add(_cells[pos.x, pos.y]);
                }
            }
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
                for (int i = 0; i < targets.Count; i++)
                {
                    targets[i].SetMalusAlpha(alpha);
                }
                yield return null;
            }
            for (int i = 0; i < targets.Count; i++)
            {
                targets[i].SetMalusAlpha(to);
            }
        }

        public void SetSelectedShape(PieceShape shape, PieceColor? color = null, IReadOnlyList<PieceTrait> traits = null)
        {
            _selectedShape = shape;
            _selectedColor = color;
            _selectedTraits = traits;
            _lastHoverOrigin = null;
            ClearHover();
        }

        /// <summary>
        /// Same state reset as <see cref="SetSelectedShape"/>(null), but without ClearHover's per-cell
        /// <see cref="RefreshCell"/> calls, which would read live grid state and leak a lock/poison change
        /// early, before the score cascade starts. Used by OnCellClicked right before its own
        /// RefreshHoldingClearedCells call, which redraws every cell anyway.
        /// </summary>
        public void ClearSelectionStateOnly()
        {
            _selectedShape = null;
            _selectedColor = null;
            _selectedTraits = null;
            _lastHoverOrigin = null;
            _hoveredFootprint.Clear();
            _lineClearPreviewCells.Clear();
        }

        /// <summary>The last placement origin actually rendered (not the raw x/y hovered — several raw cells can resolve to the same origin via GetPlacementOrigin's snap logic). Null forces the next call to redo the work.</summary>
        private Vector2Int? _lastHoverOrigin;

        public void OnCellHoverEnter(int x, int y)
        {
            if (_selectedShape == null)
            {
                ClearHover();
                _lastHoverOrigin = null;
                HoverValidityChanged?.Invoke(false);
                return;
            }

            var origin = GetPlacementOrigin(x, y);
            if (_lastHoverOrigin.HasValue && _lastHoverOrigin.Value == origin)
            {
                // Resolved placement spot hasn't changed; skip redoing tint/pulse so the previewed group doesn't restart its pulse animation every frame.
                return;
            }
            _lastHoverOrigin = origin;
            ClearHover();

            bool valid = _grid.CanPlace(_selectedShape, origin.x, origin.y);
            var overlay = valid ? UITheme.HoverValid : UITheme.HoverInvalid;
            var offsets = _selectedShape.Cells;
            var footprint = new HashSet<Vector2Int>();
            for (int i = 0; i < offsets.Count; i++)
            {
                int cx = origin.x + offsets[i].x;
                int cy = origin.y + offsets[i].y;
                if (GridManager.InBounds(cx, cy))
                {
                    // Only the one cell matching the selected piece's own
                    // enchanted local index previews the trait badge.
                    PieceTrait? cellTrait = null;
                    for (int t = 0; _selectedTraits != null && t < _selectedTraits.Count; t++)
                    {
                        if (_selectedTraits[t].LocalCellIndex == i)
                        {
                            cellTrait = _selectedTraits[t];
                        }
                    }
                    _cells[cx, cy].SetHoverTint(overlay, valid, cellTrait, _selectedColor);
                    _hoveredFootprint.Add(new Vector2Int(cx, cy));
                    footprint.Add(new Vector2Int(cx, cy));
                }
            }

            // Also pulses every pre-existing cell that would be pulled into the same scored group as this
            // placement, so the player sees the full scoring extent, not just the piece's footprint.
            // Only meaningful for a valid placement — GridManager.PreviewGroup assumes CanPlace already passed.
            // Pulse() is self-resetting, so there's nothing to undo in ClearHover.
            if (valid)
            {
                var previewGroup = _grid.PreviewGroup(_selectedShape, _selectedColor.Value, origin.x, origin.y);
                for (int i = 0; i < previewGroup.Count; i++)
                {
                    var pos = previewGroup[i];
                    if (footprint.Contains(pos))
                    {
                        continue;
                    }
                    _cells[pos.x, pos.y].Pulse();
                }

                // Highlights every cell of any row/column this placement would clear. Unlike Pulse() above,
                // this tint needs explicit cleanup (see ClearHover), so cells touched here are tracked in _lineClearPreviewCells.
                var clearedLineCells = _grid.PreviewClearedLineCells(_selectedShape, origin.x, origin.y);
                for (int i = 0; i < clearedLineCells.Count; i++)
                {
                    var pos = clearedLineCells[i];
                    _cells[pos.x, pos.y].SetLineClearPreview(true);
                    _lineClearPreviewCells.Add(pos);
                }
            }

            HoverValidityChanged?.Invoke(valid);
        }

        // How far (in cells, each direction) GetPlacementOrigin looks for a nearby spot the hovered piece would fit.
        private const int SnapSearchRadius = 2;

        /// <summary>
        /// Shifts by half the shape's bounding box (rounded down) so the piece centers on the cursor's cell
        /// instead of hanging up-and-right of it (shapes store their origin at the bounding box's bottom-left,
        /// see PieceShapeCatalog). If that spot doesn't fit, snaps to the closest spot within
        /// <see cref="SnapSearchRadius"/> cells that does, falling back to the unsnapped spot otherwise.
        /// </summary>
        private Vector2Int GetPlacementOrigin(int x, int y)
        {
            if (_selectedShape == null)
            {
                return new Vector2Int(x, y);
            }
            int maxX = 0;
            int maxY = 0;
            var offsets = _selectedShape.Cells;
            for (int i = 0; i < offsets.Count; i++)
            {
                if (offsets[i].x > maxX) maxX = offsets[i].x;
                if (offsets[i].y > maxY) maxY = offsets[i].y;
            }
            var naiveOrigin = new Vector2Int(x - maxX / 2, y - maxY / 2);
            if (_grid.CanPlace(_selectedShape, naiveOrigin.x, naiveOrigin.y))
            {
                return naiveOrigin;
            }
            return FindNearestValidOrigin(naiveOrigin) ?? naiveOrigin;
        }

        /// <summary>Closest origin (by straight-line distance) within SnapSearchRadius cells of <paramref name="naiveOrigin"/> where the selected shape actually fits, or null if nothing in that radius does.</summary>
        private Vector2Int? FindNearestValidOrigin(Vector2Int naiveOrigin)
        {
            Vector2Int? best = null;
            int bestDistSq = int.MaxValue;
            for (int dy = -SnapSearchRadius; dy <= SnapSearchRadius; dy++)
            {
                for (int dx = -SnapSearchRadius; dx <= SnapSearchRadius; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }
                    int candidateX = naiveOrigin.x + dx;
                    int candidateY = naiveOrigin.y + dy;
                    if (!_grid.CanPlace(_selectedShape, candidateX, candidateY))
                    {
                        continue;
                    }
                    int distSq = dx * dx + dy * dy;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        best = new Vector2Int(candidateX, candidateY);
                    }
                }
            }
            return best;
        }

        public void OnCellHoverExit(int x, int y)
        {
            _lastHoverOrigin = null;
            ClearHover();
            HoverValidityChanged?.Invoke(false);
        }

        /// <summary>Fired by GridGapCatcher when the pointer is within the grid's bounds but not over any cell — resolves to the nearest cell.</summary>
        public void OnGapPointerEnter(Vector2 localPoint)
        {
            var cell = NearestCell(localPoint);
            OnCellHoverEnter(cell.x, cell.y);
        }

        /// <summary>Fired by GridGapCatcher for a click or drag-drop landing in the gap between cells — same nearest-cell fallback as OnGapPointerEnter.</summary>
        public void OnGapPointerClick(Vector2 localPoint)
        {
            var cell = NearestCell(localPoint);
            OnCellClicked(cell.x, cell.y);
        }

        /// <summary>
        /// <paramref name="localPoint"/> is relative to the grid container's RectTransform. Each cell owns a
        /// slot of width/height <see cref="_cellStride"/> (cellSize plus spacing); dividing the offset from the
        /// container's bottom-left corner by that stride assigns gap pixels to the nearest cell, then clamps
        /// to the grid's bounds.
        /// </summary>
        private Vector2Int NearestCell(Vector2 localPoint)
        {
            var rect = _container.rect;
            float gx = localPoint.x - rect.xMin;
            float gy = localPoint.y - rect.yMin;
            int cellX = Mathf.Clamp(Mathf.FloorToInt(gx / _cellStride), 0, GridManager.Size - 1);
            int cellY = Mathf.Clamp(Mathf.FloorToInt(gy / _cellStride), 0, GridManager.Size - 1);
            return new Vector2Int(cellX, cellY);
        }

        private void ClearHover()
        {
            for (int i = 0; i < _hoveredFootprint.Count; i++)
            {
                var pos = _hoveredFootprint[i];
                RefreshCell(pos.x, pos.y);
            }
            _hoveredFootprint.Clear();

            for (int i = 0; i < _lineClearPreviewCells.Count; i++)
            {
                var pos = _lineClearPreviewCells[i];
                RefreshCell(pos.x, pos.y);
            }
            _lineClearPreviewCells.Clear();
        }

        public void OnCellClicked(int x, int y)
        {
            var origin = GetPlacementOrigin(x, y);
            CellClicked?.Invoke(origin.x, origin.y);
        }

        /// <summary>World/screen anchored position of a cell's center, for spawning floating score popups.</summary>
        private const float IntroStep = 0.045f;
        private const float IntroPop = 0.3f;

        /// <summary>A new round: the plots pop in one diagonal step after the other, from the top-left corner.</summary>
        public void PlayRoundIntro()
        {
            if (MotionSettings.Reduced)
            {
                return;
            }
            StartCoroutine(RoundIntroRoutine());
        }

        private System.Collections.IEnumerator RoundIntroRoutine()
        {
            int size = GridManager.Size;
            var cells = new RectTransform[size, size];
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    cells[x, y] = GetCellTransform(x, y);
                    if (cells[x, y] != null) { cells[x, y].localScale = Vector3.zero; }
                }
            }
            float t = 0f;
            float total = (2 * size - 2) * IntroStep + IntroPop;
            while (t < total)
            {
                t += GameSpeed.AnimationDelta;
                for (int x = 0; x < size; x++)
                {
                    for (int y = 0; y < size; y++)
                    {
                        if (cells[x, y] == null) { continue; }
                        float p = Mathf.Clamp01((t - (x + y) * IntroStep) / IntroPop);
                        float s = p < 0.65f ? Mathf.Lerp(0f, 1.12f, p / 0.65f) : Mathf.Lerp(1.12f, 1f, (p - 0.65f) / 0.35f);
                        cells[x, y].localScale = new Vector3(s, s, 1f);
                    }
                }
                yield return null;
            }
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    if (cells[x, y] != null) { cells[x, y].localScale = Vector3.one; }
                }
            }
        }

        public RectTransform GetCellTransform(int x, int y)
        {
            if (!GridManager.InBounds(x, y))
            {
                return null;
            }
            return _cells[x, y].GetComponent<RectTransform>();
        }

        /// <summary>Plays a brief pulse on one cell — used when it scores points.</summary>
        public void PulseCell(int x, int y)
        {
            if (GridManager.InBounds(x, y))
            {
                _cells[x, y].Pulse(true);
            }
        }

        /// <summary>Pulses only the upgrade badge of one tile (a tile upgrade scoring); falls back to pulsing the whole tile when it has no visible badge.</summary>
        public void PulseTraitBadge(int x, int y)
        {
            if (GridManager.InBounds(x, y) && !_cells[x, y].PulseTraitBadge())
            {
                _cells[x, y].Pulse(true);
            }
        }

        /// <summary>The Heatwave scorching one planted tile (see GridCellView.PlayBurn).</summary>
        public void PlayBurn(int x, int y)
        {
            if (GridManager.InBounds(x, y))
            {
                _cells[x, y].PlayBurn();
            }
        }

        /// <summary>Keeps (or stops keeping) frozen plots drawn as ice though the model already broke them, through every refresh, until their shatter at the end of the placement sequence.</summary>
        public void SetFrozenHold(IReadOnlyList<Vector2Int> cells, bool hold)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (GridManager.InBounds(cells[i].x, cells[i].y))
                {
                    _cells[cells[i].x, cells[i].y].HoldFrozen = hold;
                }
            }
        }

        /// <summary>Draws cells as empty plots (keeping their frame in the grid) so a flying tile can arrive there later; <see cref="RefreshCells"/> restores their real state.</summary>
        public void ShowCellsAsEmpty(IReadOnlyList<Vector2Int> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (!GridManager.InBounds(cells[i].x, cells[i].y))
                {
                    continue;
                }
                var real = _grid.GetCell(cells[i].x, cells[i].y);
                var empty = new Cell { IsPermanentMultiplier = real.IsPermanentMultiplier };
                _cells[cells[i].x, cells[i].y].ApplyState(empty);
            }
        }

        /// <summary>
        /// Hurricane: every blown tile lifts off its (held) source and flies to its new plot, which reappears when it lands. The sources are redrawn
        /// empty as the tiles lift off. With <paramref name="cat"/> a ginger cat dashes across the plots instead, and each tile is flung as it passes.
        /// </summary>
        public IEnumerator PlayTileFlights(IReadOnlyList<(Vector2Int From, Vector2Int To, PieceColor Color)> moves, float duration, bool cat = false)
        {
            float lead = cat ? duration * 0.7f : 0f;
            RectTransform catRect = cat ? SpawnCat(lead + duration * 0.3f) : null;
            for (int i = 0; i < moves.Count; i++)
            {
                var move = moves[i];
                float delay = cat ? lead * move.From.x / Mathf.Max(1, GridManager.Size - 1) : 0f;
                StartCoroutineOn(_cells[move.From.x, move.From.y], FlyAfter(move, delay, duration));
            }
            yield return new WaitForSeconds(lead + duration);
            for (int i = 0; i < moves.Count; i++)
            {
                _worldHiddenCells.Remove(moves[i].To); // the destination was kept empty through every redraw until the tile lands
                RefreshCell(moves[i].To.x, moves[i].To.y);
                _cells[moves[i].To.x, moves[i].To.y].Pulse(true);
            }
            if (catRect != null)
            {
                Destroy(catRect.gameObject);
            }
        }

        private IEnumerator FlyAfter((Vector2Int From, Vector2Int To, PieceColor Color) move, float delay, float duration)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }
            RefreshCell(move.From.x, move.From.y);
            yield return _cells[move.From.x, move.From.y].FlyTileTo(_cells[move.To.x, move.To.y], move.Color, duration);
        }

        /// <summary>The Greenhouse cat bounding left to right across the plots (leaves the rest of the screen to the ambient cat).</summary>
        private RectTransform SpawnCat(float runTime)
        {
            var sprite = VisualDefaults.GetAmbientSprite("Cat");
            if (sprite == null)
            {
                return null;
            }
            var host = new GameObject("WeatherCat", typeof(RectTransform), typeof(Canvas));
            host.transform.SetParent(_container, false);
            var canvas = host.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 40;
            var image = UIFactory.CreatePanel(host.transform, "Cat", Color.white);
            image.raycastTarget = false;
            image.sprite = sprite;
            image.preserveAspect = true;
            var rt = (RectTransform)host.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            float size = _builtCellSize * 1.3f;
            rt.sizeDelta = new Vector2(size, size);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            StartCoroutine(CatRun(rt, runTime));
            return rt;
        }

        private IEnumerator CatRun(RectTransform cat, float runTime)
        {
            float half = _container.rect.width * 0.5f;
            float y = UnityEngine.Random.Range(-_container.rect.height * 0.25f, _container.rect.height * 0.25f);
            float t = 0f;
            while (t < runTime && cat != null)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / runTime);
                cat.anchoredPosition = new Vector2(Mathf.Lerp(-half - 40f, half + 40f, p), y + Mathf.Abs(Mathf.Sin(p * 14f)) * 26f);
                cat.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * 14f) * 6f);
                yield return null;
            }
        }

        private static void StartCoroutineOn(MonoBehaviour host, IEnumerator routine)
        {
            host.StartCoroutine(routine);
        }

        /// <summary>The ice of a frozen plot breaking free: a flash and a spray of ice shards (see GridCellView.PlayIceShatter).</summary>
        public void PlayIceShatter(int x, int y)
        {
            if (GridManager.InBounds(x, y))
            {
                _cells[x, y].PlayIceShatter();
            }
        }

        /// <summary>Plays a small radial burst on one cell, in <paramref name="color"/> — used right as it empties, whether from completing a line/column or from a trait effect destroying it (see GridCellView.PlayClearBurst).</summary>
        public void PlayClearBurst(int x, int y, Color color, PieceColor? petalColor = null)
        {
            if (GridManager.InBounds(x, y))
            {
                _cells[x, y].PlayClearBurst(color, petalColor);
            }
        }

        // A resident enemy's grid change (see RunManager.LastWorldGridChange), kept off-screen until its reveal: the old look keeps being drawn by every redraw.
        private readonly Dictionary<Vector2Int, PieceColor> _worldHeldColors = new Dictionary<Vector2Int, PieceColor>();
        private readonly HashSet<Vector2Int> _worldHiddenCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _worldFrozenShown = new HashSet<Vector2Int>();

        /// <summary>Keeps showing a world enemy's grid change as it was before it happened (call before the next redraw), until <see cref="PlayWorldGridChange"/> or <see cref="ReleaseWorldHold"/>.</summary>
        public void HoldWorldChange(WorldGridChange change)
        {
            ReleaseWorldHold();
            switch (change.Kind)
            {
                case WorldGridChangeKind.Freeze:
                    _worldHiddenCells.Add(change.A);
                    if (change.HasB)
                    {
                        _worldFrozenShown.Add(change.B);
                    }
                    break;
                case WorldGridChangeKind.Recolor:
                    _worldHeldColors[change.A] = change.ColorA;
                    break;
                case WorldGridChangeKind.Swap:
                    _worldHeldColors[change.A] = change.ColorA;
                    _worldHeldColors[change.B] = change.ColorB;
                    break;
            }
        }

        /// <summary>Keeps these plots drawn empty until the hold is released (Sower Sprout's freshly planted tiles appear at the end of the score count).</summary>
        public void HoldHiddenCells(IEnumerable<Vector2Int> cells)
        {
            foreach (var cell in cells)
            {
                _worldHiddenCells.Add(cell);
            }
        }

        public void ReleaseWorldHold()
        {
            _worldHeldColors.Clear();
            _worldHiddenCells.Clear();
            _worldFrozenShown.Clear();
        }

        /// <summary>Reveals a held world-enemy change: ice settling on a plot, or the Chameleon-style crossfade for a recolored/swapped tile.</summary>
        public System.Collections.IEnumerator PlayWorldGridChange(WorldGridChange change)
        {
            ReleaseWorldHold();
            var cells = new List<Vector2Int> { change.A };
            if (change.HasB)
            {
                cells.Add(change.B);
            }
            RefreshCells(cells);
            switch (change.Kind)
            {
                case WorldGridChangeKind.Freeze:
                    _cells[change.A.x, change.A.y].Pulse(true);
                    yield return new WaitForSeconds(0.25f);
                    break;
                case WorldGridChangeKind.Recolor:
                    yield return PlayTileCrossfade(new List<(Vector2Int, PieceColor)> { (change.A, change.ColorA) });
                    break;
                default:
                    yield return PlayTileCrossfade(new List<(Vector2Int, PieceColor)> { (change.A, change.ColorA), (change.B, change.ColorB) });
                    break;
            }
            for (int i = 0; i < cells.Count; i++)
            {
                _cells[cells[i].x, cells[i].y].Pulse(true);
            }
        }

        private const float ChameleonTransitionDuration = 0.4f;

        /// <summary>
        /// Chameleon Tile (RunManager.ResolveChameleonColor): lerps <paramref name="cells"/>' fill together
        /// from <paramref name="from"/> to <paramref name="to"/> instead of letting them snap straight to the
        /// resolved color — by the time this placement's own ApplyState call ran, the cells already show
        /// <paramref name="to"/>, so this starts by forcing them back to <paramref name="from"/> and animates
        /// forward from there. Meant to be yielded before any score/Lueur pulse reads these cells' color.
        /// </summary>
        public System.Collections.IEnumerator PlayChameleonColorTransition(IReadOnlyList<Vector2Int> cells, PieceColor from, PieceColor to, bool refreshAtEnd = true)
        {
            var list = new List<(Vector2Int Pos, PieceColor From)>();
            for (int i = 0; i < cells.Count; i++)
            {
                list.Add((cells[i], from));
            }
            return PlayTileCrossfade(list, refreshAtEnd);
        }

        /// <summary>
        /// Crossfade of each cell from its own previous color's painted tile to the one it now shows: the OLD tile is laid over the new
        /// one and faded out, so the switch is clean instead of a muddy tint. Shared by the Chameleon, Fruitworm and Whitefly.
        /// </summary>
        /// <param name="refreshAtEnd">False when the cells are being held on screen (a line this very placement completed): re-rendering them from the grid's real state would empty them before the score is counted.</param>
        public System.Collections.IEnumerator PlayTileCrossfade(IReadOnlyList<(Vector2Int Pos, PieceColor From)> cells, bool refreshAtEnd = true)
        {
            var overlays = new List<Image>();
            var tints = new List<Color>();
            var refresh = new List<Vector2Int>();
            for (int i = 0; i < cells.Count; i++)
            {
                var pos = cells[i].Pos;
                if (!GridManager.InBounds(pos.x, pos.y))
                {
                    continue;
                }
                refresh.Add(pos);
                Color fromTint = VisualDefaults.GetTileTint(cells[i].From);
                var background = _cells[pos.x, pos.y].Background;
                var overlay = UIFactory.CreatePanel(background.transform, "ChameleonFrom", fromTint);
                overlay.raycastTarget = false;
                overlay.sprite = VisualDefaults.GetTileSprite(cells[i].From);
                overlay.type = background.type;
                UIFactory.StretchFull(overlay.rectTransform);
                overlays.Add(overlay);
                tints.Add(fromTint);
            }

            float t = 0f;
            while (t < ChameleonTransitionDuration)
            {
                t += Time.deltaTime;
                float alpha = 1f - Mathf.Clamp01(t / ChameleonTransitionDuration);
                for (int i = 0; i < overlays.Count; i++)
                {
                    if (overlays[i] != null)
                    {
                        overlays[i].color = new Color(tints[i].r, tints[i].g, tints[i].b, tints[i].a * alpha);
                    }
                }
                yield return null;
            }
            for (int i = 0; i < overlays.Count; i++)
            {
                if (overlays[i] != null)
                {
                    Destroy(overlays[i].gameObject);
                }
            }
            // Re-render the true state so no tint/sprite from the crossfade (or an earlier hover preview) can linger.
            if (refreshAtEnd)
            {
                RefreshCells(refresh);
            }
        }

        /// <summary>Re-renders just these cells from the grid's actual current state.</summary>
        public void RefreshCells(IReadOnlyList<Vector2Int> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                RefreshCell(cells[i].x, cells[i].y);
            }
        }

        private Coroutine _shakeCoroutine;

        /// <summary>
        /// Short, decaying 2D shake on the whole grid's own container — for a big moment (a big Combo, a
        /// boss kill) rather than per-cell, unlike every other juice effect above. Scoped to the grid alone,
        /// not the whole screen, so the HUD/hand stay readable and clickable throughout. Retriggering while
        /// already shaking restarts from this call's own magnitude/duration rather than stacking offsets.
        /// </summary>
        public void PlayShake(float duration, float magnitude)
        {
            if (_shakeCoroutine != null)
            {
                StopCoroutine(_shakeCoroutine);
            }
            _shakeCoroutine = StartCoroutine(ShakeRoutine(duration, magnitude));
        }

        private System.Collections.IEnumerator ShakeRoutine(float duration, float magnitude)
        {
            Vector2 originalPos = _container.anchoredPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float progress = Mathf.Clamp01(t / duration);
                float damping = 1f - progress;
                // Random.insideUnitCircle rather than a sine wave (see HandView.ShakeSlot) — a 2D rattle
                // reads as an impact better than a clean side-to-side slot shake does.
                Vector2 offset = UnityEngine.Random.insideUnitCircle * magnitude * damping;
                _container.anchoredPosition = originalPos + offset;
                yield return null;
            }
            _container.anchoredPosition = originalPos;
            _shakeCoroutine = null;
        }
    }
}
