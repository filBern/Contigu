using System.Collections.Generic;
using UnityEngine;

namespace Contigu.Core
{
    /// <summary>Choices inside a round: which pest to hit, a boost when a pest falls, and the garden tools (see <see cref="GardenTool"/>). Pacts live with the events (<see cref="PactCatalog"/>).</summary>
    public sealed partial class RunManager
    {
        // ---- Which pest to hit ----

        private int _targetEnemyIndex = -1;

        /// <summary>
        /// The index (in <see cref="CurrentEncounter"/>) of the pest the next placement's damage goes to: the one the player chose while it is alive,
        /// else the front alive pest. -1 when no pest is alive or the round has no encounter.
        /// </summary>
        public int EffectiveTargetIndex
        {
            get
            {
                if (!HasActiveEncounter) { return -1; }
                if (_targetEnemyIndex >= 0 && _targetEnemyIndex < _currentEncounter.Count && !_currentEncounter[_targetEnemyIndex].IsDead)
                {
                    return _targetEnemyIndex;
                }
                for (int i = 0; i < _currentEncounter.Count; i++)
                {
                    if (!_currentEncounter[i].IsDead) { return i; }
                }
                return -1;
            }
        }

        /// <summary>Chooses the pest the damage goes to (a living pest of this round). False when that pest is dead, does not exist or a card is waiting.</summary>
        public bool SetTargetEnemy(int index)
        {
            if (State != RunState.InProgress || HasPendingBoost || !HasActiveEncounter || index < 0 || index >= _currentEncounter.Count || _currentEncounter[index].IsDead)
            {
                return false;
            }
            _targetEnemyIndex = index;
            return true;
        }

        // ---- Boosts (a card when a pest falls) and the effects that last a round ----

        /// <summary>Whether a boost is offered when a pest falls. On in the game; off by default so tests and bots that never answer a card are not stopped by one.</summary>
        public bool BoostsEnabled { get; set; }

        private int _boostMultBurstLeft;
        private int _boostMultBurstAmount;
        private int _boostRootedMult;
        private int _boostSeeds;
        // A pact's +Mult for ONE coming round (keyed by that round's index so it expires by itself, like the event effects).
        private int _pactMultRound = -1;
        private int _pactMultAmount;

        private void ResetRoundChoices()
        {
            _targetEnemyIndex = -1;
            _boostMultBurstLeft = 0;
            _boostMultBurstAmount = 0;
            _boostRootedMult = 0;
            _boostSeeds = 0;
            if (PendingEvent != null && PendingEvent.Kind == EventKind.Boost) { PendingEvent = null; }
        }

        /// <summary>The +Mult boosts and pacts add to every seed (counted before the fertilizers, like a tile's own +Mult).</summary>
        private void ApplyRoundChoiceMult(PlacementResult placement, Vector2Int pos)
        {
            int mult = _boostRootedMult;
            if (_boostMultBurstLeft > 0)
            {
                mult += _boostMultBurstAmount;
                _boostMultBurstLeft--;
            }
            if (CurrentRoundIndex == _pactMultRound) { mult += _pactMultAmount; }
            if (mult != 0) { AddTileMult(placement, pos, mult); }
        }

        /// <summary>When a pest fell this placement and the round goes on, the garden offers a boost (a card to answer before the next seed).</summary>
        private void OfferBoostIfAPestFell(int aliveBefore)
        {
            if (!BoostsEnabled || State != RunState.InProgress || PendingEvent != null || !HasActiveEncounter)
            {
                return;
            }
            int alive = CountAliveEnemies();
            if (alive > 0 && alive < aliveBefore)
            {
                PendingEvent = BoostCatalog.BuildOffer(_rng, _tools.Count < GardenToolCatalog.Slots);
                LastEventResult = new List<string>();
            }
        }

        /// <summary>True while a boost card waits for an answer in the middle of a round (no seed can be planted and no tool used until it is chosen).</summary>
        public bool HasPendingBoost
        {
            get { return PendingEvent != null && PendingEvent.Kind == EventKind.Boost; }
        }

        // ---- Garden tools ----

        private readonly List<GardenTool> _tools = new List<GardenTool>();

        /// <summary>The tools on the belt (at most <see cref="GardenToolCatalog.Slots"/>).</summary>
        public IReadOnlyList<GardenTool> Tools { get { return _tools; } }

        /// <summary>The three tools a Tool Pack shows (keep one); empty when no pack is open.</summary>
        public IReadOnlyList<GardenTool> PendingPackTools { get; private set; } = System.Array.Empty<GardenTool>();

        public bool HasFreeToolSlot { get { return _tools.Count < GardenToolCatalog.Slots; } }

        /// <summary>Puts a tool on the belt. False when the belt is full.</summary>
        public bool GrantTool(GardenTool tool)
        {
            if (!HasFreeToolSlot) { return false; }
            _tools.Add(tool);
            return true;
        }

        private GardenTool? GrantRandomTool()
        {
            if (!HasFreeToolSlot) { return null; }
            var tool = GardenToolCatalog.All[_rng.Next(GardenToolCatalog.All.Length)];
            _tools.Add(tool);
            return tool;
        }

        private IReadOnlyList<GardenTool> RollPackTools()
        {
            var pool = new List<GardenTool>(GardenToolCatalog.All);
            var result = new List<GardenTool>();
            for (int n = 0; n < EconomyConstants.PackChoiceCount && pool.Count > 0; n++)
            {
                int k = _rng.Next(pool.Count);
                result.Add(pool[k]);
                pool.RemoveAt(k);
            }
            return result;
        }

        /// <summary>Tool Pack: puts tool <paramref name="index"/> of <see cref="PendingPackTools"/> on the belt for free. False (the pack stays open) when the belt is full.</summary>
        public bool ResolvePackToolChoice(int index)
        {
            if (PendingUpgrade == null || PendingUpgrade.Id != UpgradeId.ToolPack || index < 0 || index >= PendingPackTools.Count || !HasFreeToolSlot)
            {
                return false;
            }
            _tools.Add(PendingPackTools[index]);
            PendingPackTools = System.Array.Empty<GardenTool>();
            PendingUpgrade = null;
            return true;
        }

        /// <summary>Whether a tool may be used right now: in a round, nothing waiting to be answered.</summary>
        public bool CanUseTools
        {
            get { return State == RunState.InProgress && PendingEvent == null && PiecesRemainingThisRound > 0; }
        }

        private bool TakeTool(GardenTool tool)
        {
            if (!CanUseTools) { return false; }
            int i = _tools.IndexOf(tool);
            if (i < 0) { return false; }
            _tools.RemoveAt(i);
            return true;
        }

        /// <summary>Shears: cuts the planted tile at <paramref name="pos"/> out of the garden (no score, no harvest). False (nothing used) for an empty, locked or Bastion plot.</summary>
        public bool UseShears(Vector2Int pos)
        {
            if (!CanUseTools || !_tools.Contains(GardenTool.Shears) || !GridManager.InBounds(pos.x, pos.y) || !Grid.CanCutTile(pos))
            {
                return false;
            }
            Grid.CutTile(pos);
            return TakeTool(GardenTool.Shears);
        }

        /// <summary>Trowel: moves the planted tile at <paramref name="from"/> to the empty plot <paramref name="to"/>, with everything it carries. False (nothing used) when it cannot.</summary>
        public bool UseTrowel(Vector2Int from, Vector2Int to)
        {
            if (!CanUseTools || !_tools.Contains(GardenTool.Trowel) || !GridManager.InBounds(from.x, from.y) || !GridManager.InBounds(to.x, to.y) || !Grid.MoveTile(from, to))
            {
                return false;
            }
            return TakeTool(GardenTool.Trowel);
        }

        /// <summary>Watering Can: swaps the seed in hand slot <paramref name="handIndex"/> for a new one from the bag (the old one goes back to the bottom of the draw pile).</summary>
        public bool UseWateringCan(int handIndex)
        {
            if (!CanUseTools || !_tools.Contains(GardenTool.WateringCan) || handIndex < 0 || handIndex >= Deck.Hand.Count || !Deck.Hand[handIndex].HasValue || IsHandSlotLocked(handIndex))
            {
                return false;
            }
            Deck.RedrawHandSlot(handIndex);
            return TakeTool(GardenTool.WateringCan);
        }

        /// <summary>Scarecrow: every pest skips its next Shuffle trick. False when no pest is alive.</summary>
        public bool UseScarecrow()
        {
            if (!CanUseTools || !_tools.Contains(GardenTool.Scarecrow) || !HasActiveEncounter || CountAliveEnemies() == 0)
            {
                return false;
            }
            for (int i = 0; i < _currentEncounter.Count; i++)
            {
                if (!_currentEncounter[i].IsDead) { _currentEncounter[i].SkipNextShuffle = true; }
            }
            return TakeTool(GardenTool.Scarecrow);
        }
    }
}
