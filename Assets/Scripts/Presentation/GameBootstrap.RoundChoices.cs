using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;

namespace Contigu.Presentation
{
    /// <summary>Choices inside a round: tapping a pest to aim the damage, the garden-tool belt, and the boost card offered when a pest falls.</summary>
    public sealed partial class GameBootstrap
    {
        private ToolBeltView _toolBeltView;
        private ActiveEffectsView _activeEffectsView;
        // The belt slot being used (-1 for none) and, for the Trowel, the tile already picked up.
        private int _activeToolSlot = -1;
        private Vector2Int? _trowelFrom;

        private void BuildToolBelt(Transform mainRoot)
        {
            _toolBeltView = gameObject.AddComponent<ToolBeltView>();
            _toolBeltView.Build(mainRoot, _tooltipView);
            _toolBeltView.ToolClicked += OnToolClicked;
            _gridView.ToolTapHandler = (x, y) => _activeToolSlot >= 0 && !_isPlayingPlacementSequence && TryUseToolOnCell(x, y);
            _activeEffectsView = gameObject.AddComponent<ActiveEffectsView>();
            _activeEffectsView.Build(mainRoot);
            _hudView.EnemyClicked += OnEnemyClicked;
        }

        private void RefreshToolBelt()
        {
            if (_toolBeltView == null || _run == null) { return; }
            _toolBeltView.Refresh(_run, _activeToolSlot);
            if (_activeEffectsView != null) { _activeEffectsView.Refresh(_run); }
            if (_run.State == RunState.InProgress && _run.Tools.Count > 0 && GamePrefs.ConsumeFirstTime(ToolTipPrefsKey))
            {
                _sprigView.Say("A garden tool! Tap it at the right of the garden to read what it does and use it before you plant a seed: cut a tile, move one, swap a seed or scare the pests. Each one works once.", SprigMood.Cheer, 9f);
            }
        }

        /// <summary>The first time a round has two pests alive, Sprig says they can be aimed at (once, never again).</summary>
        private void ShowTargetTipIfNeeded()
        {
            if (_run == null || !_run.HasActiveEncounter || !GamePrefs.IsFirstTime(TargetTipPrefsKey))
            {
                return;
            }
            int alive = 0;
            foreach (var enemy in _run.CurrentEncounter) { if (!enemy.IsDead) { alive++; } }
            if (alive >= 2 && GamePrefs.ConsumeFirstTime(TargetTipPrefsKey))
            {
                StartCoroutine(TargetTipAfterDelay());
            }
        }

        private System.Collections.IEnumerator TargetTipAfterDelay()
        {
            yield return new WaitForSecondsRealtime(4f);
            _sprigView.Say(MobileSetup.IsTouchDevice
                ? "You choose who takes the damage! Tap a pest in the top band to aim at it: take out the troublemakers first."
                : "You choose who takes the damage! Click a pest in the top band to aim at it: take out the troublemakers first.", SprigMood.Neutral, 9f);
        }

        // ---- Which pest to hit ----

        private void OnEnemyClicked(int index)
        {
            if (_run == null || _isPlayingPlacementSequence || _run.State != RunState.InProgress || _run.HasPendingBoost)
            {
                return;
            }
            if (!_run.SetTargetEnemy(index))
            {
                return;
            }
            SfxManager.Play(SfxId.PickUpPiece);
            _hudView.SetTarget(_run.EffectiveTargetIndex);
            SetStatusText("Aiming at " + _run.CurrentEncounter[index].Definition.Name + ": your next seeds hurt it.");
        }

        // ---- Garden tools ----

        private void CancelTool()
        {
            if (_toolBeltView != null) { _toolBeltView.UnpinAll(); }
            _activeToolSlot = -1;
            _trowelFrom = null;
            RefreshToolBelt();
        }

        private void OnToolClicked(int slot)
        {
            if (_run == null || _isPlayingPlacementSequence || slot < 0 || slot >= _run.Tools.Count)
            {
                return;
            }
            if (!_run.CanUseTools)
            {
                SetStatusText("Answer the garden's card first.");
                return;
            }
            if (_activeToolSlot == slot)
            {
                // The Scarecrow acts on a second tap (the first one only reads what it does); every other tool is put back.
                if (_run.Tools[slot] == GardenTool.Scarecrow)
                {
                    if (_run.UseScarecrow())
                    {
                        SfxManager.Play(SfxId.Overlay);
                        SetStatusText("The scarecrow stands guard: the pests skip their next Shuffle trick.");
                    }
                    else
                    {
                        SetStatusText("No pest to scare right now.");
                    }
                    CancelTool();
                    RefreshAll(false);
                    return;
                }
                CancelTool();
                SetStatusText("Tool put back.");
                return;
            }
            if (_toolBeltView != null) { _toolBeltView.UnpinAll(); }
            _trowelFrom = null;
            var tool = _run.Tools[slot];
            switch (tool)
            {
                case GardenTool.Scarecrow:
                    SetStatusText(MobileSetup.IsTouchDevice ? "Scarecrow: tap it again to scare the pests." : "Scarecrow: click it again to scare the pests.");
                    break;
                case GardenTool.Shears:
                    SetStatusText(MobileSetup.IsTouchDevice ? "Shears: tap a planted tile to cut it out." : "Shears: click a planted tile to cut it out.");
                    break;
                case GardenTool.Trowel:
                    SetStatusText(MobileSetup.IsTouchDevice ? "Trowel: tap the tile to move." : "Trowel: click the tile to move.");
                    break;
                default:
                    SetStatusText(MobileSetup.IsTouchDevice ? "Watering Can: tap the seed you want to swap." : "Watering Can: click the seed you want to swap.");
                    break;
            }
            _handView.ClearSelection();
            _gridView.SetSelectedShape(null);
            _activeToolSlot = slot;
            RefreshToolBelt();
            SfxManager.Play(SfxId.PickUpPiece);
            // On a touch screen there is no hover: the tooltip stays up while the tool is armed.
            if (MobileSetup.IsTouchDevice && _toolBeltView != null) { _toolBeltView.PinTooltip(slot, "Tap the tool again to put it back"); }
        }

        /// <summary>A grid tap while a tool is in hand: returns true when the tap was used by the tool (so no seed is planted).</summary>
        private bool TryUseToolOnCell(int x, int y)
        {
            if (_activeToolSlot < 0 || _run == null)
            {
                return false;
            }
            if (_activeToolSlot >= _run.Tools.Count)
            {
                CancelTool();
                return false;
            }
            var tool = _run.Tools[_activeToolSlot];
            var pos = new Vector2Int(x, y);
            if (tool == GardenTool.Shears)
            {
                if (_run.UseShears(pos))
                {
                    _gridView.RefreshCells(new List<Vector2Int> { pos });
                    if (!MotionSettings.Reduced) { _gridView.PlayClearBurst(x, y, UITheme.Danger); }
                    SfxManager.Play(SfxId.Crumble);
                    SetStatusText("Snip! The tile is gone.");
                    CancelTool();
                    RefreshAll(false);
                }
                else
                {
                    SetStatusText("That tile cannot be cut (empty, locked or a Bastion).");
                }
                return true;
            }
            if (tool == GardenTool.Trowel)
            {
                if (!_trowelFrom.HasValue)
                {
                    if (_run.Grid.CanCutTile(pos) && !_run.Grid.GetCell(pos).IsFrozen)
                    {
                        _trowelFrom = pos;
                        if (!MotionSettings.Reduced) { _gridView.PulseCell(x, y); }
                        SetStatusText(MobileSetup.IsTouchDevice ? "Trowel: now tap the empty plot to move it to." : "Trowel: now click the empty plot to move it to.");
                    }
                    else
                    {
                        SetStatusText("Pick a planted tile (not locked) to move.");
                    }
                    return true;
                }
                var from = _trowelFrom.Value;
                if (_run.CanUseTools && _run.Grid.CanMoveTile(from, pos))
                {
                    StartCoroutine(TrowelRoutine(from, pos));
                }
                else
                {
                    _trowelFrom = null;
                    SetStatusText("It needs an empty, unlocked plot. Pick the tile again.");
                }
                return true;
            }
            // Watering Can: a plot tap does nothing (the seed is chosen in the hand).
            SetStatusText("Watering Can: pick one of your seeds.");
            return true;
        }

        /// <summary>A hand-slot selection while the Watering Can is in hand: returns true when it was used (so the seed is not picked up).</summary>
        private bool TryUseToolOnHandSlot(int handIndex)
        {
            if (_activeToolSlot < 0 || _run == null || _activeToolSlot >= _run.Tools.Count || _run.Tools[_activeToolSlot] != GardenTool.WateringCan)
            {
                return false;
            }
            if (!_run.CanUseTools || !_run.Deck.Hand[handIndex].HasValue || _run.IsHandSlotLocked(handIndex))
            {
                CancelTool();
                _handView.ClearSelection();
                SetStatusText("That slot cannot be watered right now.");
                return true;
            }
            _handView.ClearSelection();
            _gridView.SetSelectedShape(null);
            StartCoroutine(WateringCanRoutine(handIndex));
            return true;
        }

        /// <summary>The Watering Can's moment: it flies from the belt to the slot, tilts and pours; the old seed is swapped in the middle of the pour, and the new one pops in.</summary>
        private System.Collections.IEnumerator WateringCanRoutine(int handIndex)
        {
            var run = _run;
            _isPlayingPlacementSequence = true;
            _handView.SetInteractable(false);
            var slotRect = _handView.GetSlotPreviewTransform(handIndex);
            var belt = _toolBeltView != null ? _toolBeltView.GetCardTransform(_activeToolSlot) : null;
            if (!MotionSettings.Reduced && slotRect != null && belt != null)
            {
                bool arrived = false;
                var above = slotRect.position + new Vector3(-30f, 70f, 0f) * FeedbackLayerScale();
                _feedbackLayer.SpawnToolFlight(Resources.Load<Sprite>("Icons/Tools/WateringCan"), belt.position, above, 35f, 0.4f, () => arrived = true);
                float waited = 0f;
                while (!arrived && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
                if (_run != run) { _isPlayingPlacementSequence = false; yield break; }
                _feedbackLayer.SpawnWaterDrops(slotRect.position, 12);
                SfxManager.Play(SfxId.Overlay);
                yield return new WaitForSeconds(0.32f);
            }
            if (_run != run) { _isPlayingPlacementSequence = false; yield break; }   // another run started meanwhile: leave it alone
            bool ok = _run.UseWateringCan(handIndex);
            CancelTool();
            _handView.Refresh();
            if (ok)
            {
                SfxManager.Play(SfxId.SlotPop);
                _handView.PopSlot(handIndex);
                SetStatusText("Fresh water: a new seed sprouts in that slot.");
            }
            else
            {
                SetStatusText("That slot cannot be watered right now.");
            }
            _isPlayingPlacementSequence = false;
            _handView.SetInteractable(true);
            RefreshAll(false);
        }

        /// <summary>The Trowel's moment: it flies from the belt to the tile, scoops it, and the tile arcs over to its new plot (the Hurricane's flight), where it lands with a pulse.</summary>
        private System.Collections.IEnumerator TrowelRoutine(Vector2Int from, Vector2Int to)
        {
            var run = _run;
            _isPlayingPlacementSequence = true;
            _handView.SetInteractable(false);
            var belt = _toolBeltView != null ? _toolBeltView.GetCardTransform(_activeToolSlot) : null;
            var fromCell = _gridView.GetCellTransform(from.x, from.y);
            PieceColor color = _run.Grid.GetCell(from).FilledColor ?? default(PieceColor);
            bool animate = !MotionSettings.Reduced && belt != null && fromCell != null;
            if (animate)
            {
                bool arrived = false;
                var above = fromCell.position + new Vector3(0f, 55f, 0f) * FeedbackLayerScale();
                _feedbackLayer.SpawnToolFlight(Resources.Load<Sprite>("Icons/Tools/Trowel"), belt.position, above, -20f, 0.38f, () => arrived = true);
                float waited = 0f;
                while (!arrived && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
                SfxManager.Play(SfxId.PickUpPiece);
                yield return new WaitForSeconds(0.12f);
            }
            if (_run != run) { _isPlayingPlacementSequence = false; yield break; }
            bool ok = _run.UseTrowel(from, to);
            CancelTool();
            if (ok)
            {
                if (animate)
                {
                    yield return _gridView.PlayTileFlights(new List<(Vector2Int From, Vector2Int To, PieceColor Color)> { (from, to, color) }, 0.55f);
                }
                else
                {
                    _gridView.RefreshCells(new List<Vector2Int> { from, to });
                }
                SfxManager.Play(SfxId.ValidDrop);
                SetStatusText("The tile is replanted.");
            }
            else
            {
                SetStatusText("The tile could not be moved.");
            }
            _isPlayingPlacementSequence = false;
            _handView.SetInteractable(true);
            RefreshAll(false);
        }

        private float FeedbackLayerScale()
        {
            return _mainRoot != null ? _mainRoot.lossyScale.x : 1f;
        }

        // ---- A boost when a pest falls ----

        /// <summary>Called when a placement sequence ends: if a boost card is waiting, shows it. The garden stays frozen until it is chosen.</summary>
        private void ShowPendingBoost()
        {
            if (_run == null || !_run.HasPendingBoost || _eventView.IsVisible)
            {
                return;
            }
            _handView.SetInteractable(false);
            if (GamePrefs.ConsumeFirstTime(BoostTipPrefsKey))
            {
                _sprigView.Say("A pest has fallen! The garden gives something back: swipe for one of two gifts, each with a price.", SprigMood.Cheer, 7f);
            }
            _eventView.Show(_run, () =>
            {
                _handView.SetInteractable(true);
                RefreshAll();
                RefreshToolBelt();
                SetStatusText("A boost is yours for the rest of the round.");
                if (_run.LastEventResult.Count > 0) { _sprigView.Say(string.Join(" ", _run.LastEventResult), SprigMood.Cheer, 5f); }
            });
        }
    }
}
