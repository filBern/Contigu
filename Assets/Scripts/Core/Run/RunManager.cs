using System.Collections.Generic;
using UnityEngine;

namespace Contigu.Core
{
    /// <summary>
    /// Orchestrates the run: quotas, piece budgets, boss round locking, and
    /// the win/lose transition into the shop.
    ///
    /// A round ends when its quota is reached (success), or when its piece
    /// budget runs out, or its hand is unplayable with no shuffles left to
    /// re-roll it (defeat). See <see cref="ShuffleHand"/>.
    /// </summary>
    public sealed partial class RunManager
    {
        public GridManager Grid { get; }
        public DeckManager Deck { get; }
        public UpgradeSystem Upgrades { get; }

        private readonly List<ModifierId> _activeModifiers = new List<ModifierId>();

        // Slots currently blighted by an alive Blightmoth (see ResolveBlightmothShuffleEffect): they stay in _activeModifiers but score nothing.
        private readonly HashSet<int> _blightedModifiers = new HashSet<int>();

        /// <summary>True when the modifier at <paramref name="index"/> is blighted and therefore has no effect.</summary>
        public bool IsModifierBlighted(int index)
        {
            return _blightedModifiers.Contains(index);
        }

        /// <summary>_activeModifiers with every blighted slot replaced by the effect-less ModifierId.Blighted placeholder, so slot order and indices stay intact for scoring.</summary>
        private IReadOnlyList<ModifierId> EffectiveModifiers()
        {
            if (_blightedModifiers.Count == 0)
            {
                return _activeModifiers;
            }
            var copy = new List<ModifierId>(_activeModifiers);
            foreach (int index in _blightedModifiers)
            {
                if (index >= 0 && index < copy.Count)
                {
                    copy[index] = ModifierId.Blighted;
                }
            }
            return copy;
        }

        /// <summary>True when <paramref name="id"/> is held in at least one slot that is not blighted.</summary>
        private bool HasEffectiveModifier(ModifierId id)
        {
            for (int i = 0; i < _activeModifiers.Count; i++)
            {
                if (_activeModifiers[i] == id && !_blightedModifiers.Contains(i))
                {
                    return true;
                }
            }
            return false;
        }

        private void RemapBlightAfterRemove(int removedIndex)
        {
            if (_blightedModifiers.Count == 0)
            {
                return;
            }
            var remapped = new List<int>();
            foreach (int index in _blightedModifiers)
            {
                if (index == removedIndex)
                {
                    continue;
                }
                remapped.Add(index > removedIndex ? index - 1 : index);
            }
            _blightedModifiers.Clear();
            for (int i = 0; i < remapped.Count; i++)
            {
                _blightedModifiers.Add(remapped[i]);
            }
        }

        // Parallel to _activeModifiers (same index == same slot). Every
        // mutation of _activeModifiers (add/remove/swap/move) must mirror the
        // same operation here - see AddActiveModifier/RemoveActiveModifierAt,
        // and the inline swaps in SwapModifiers/MoveModifier.
        private readonly List<int> _modifierLevels = new List<int>();

        // Also parallel to _activeModifiers: how many full rounds each fertilizer has been held (Autumn withers them, see AgeAndWitherModifiers).
        private readonly List<int> _modifierAges = new List<int>();

        // Maturation (see FertilizerGrowth), also parallel to _activeModifiers: growth steps, past harvests, and whether the fertilizer scored this round.
        private readonly List<int> _modifierGrowth = new List<int>();
        private readonly List<int> _modifierHarvests = new List<int>();
        private readonly List<bool> _modifierTriggered = new List<bool>();

        /// <summary>Growth steps of the fertilizer at <paramref name="index"/> (0 = fresh Bud).</summary>
        public int GetModifierGrowth(int index)
        {
            return index >= 0 && index < _modifierGrowth.Count ? _modifierGrowth[index] : 0;
        }

        /// <summary>How many times the fertilizer at <paramref name="index"/> has been harvested.</summary>
        public int GetModifierHarvests(int index)
        {
            return index >= 0 && index < _modifierHarvests.Count ? _modifierHarvests[index] : 0;
        }

        public GrowthStage GetModifierStage(int index)
        {
            return FertilizerGrowth.StageOf(GetModifierGrowth(index));
        }

        /// <summary>The effect factor the fertilizer's growth adds on top of its level (current stage + permanent harvest bonus).</summary>
        public float GetModifierGrowthBonus(int index)
        {
            return FertilizerGrowth.Bonus(GetModifierGrowth(index), GetModifierHarvests(index));
        }

        // Debug switch: tests of a fertilizer's own numbers turn the neighbors' effect off.
        private bool _rootsDisabled;

        /// <summary>Roots: the sap the fertilizer at <paramref name="index"/> receives from the Bloom/Fruit on its left (see <see cref="FertilizerGrowth.SapFrom"/>).</summary>
        public float GetModifierSapBonus(int index)
        {
            return !_rootsDisabled && index >= 1 && index < _activeModifiers.Count ? FertilizerGrowth.SapFrom(GetModifierGrowth(index - 1)) : 0f;
        }

        /// <summary>Number of neighbors (left and right) holding a fertilizer of the same category as the one at <paramref name="index"/> (0-2).</summary>
        public int GetModifierResonanceNeighbors(int index)
        {
            if (_rootsDisabled || index < 0 || index >= _activeModifiers.Count)
            {
                return 0;
            }
            var category = ModifierCatalog.Get(_activeModifiers[index]).Category;
            int count = 0;
            for (int n = index - 1; n <= index + 1; n += 2)
            {
                if (n >= 0 && n < _activeModifiers.Count && ModifierCatalog.Get(_activeModifiers[n]).Category == category)
                {
                    count++;
                }
            }
            return count;
        }

        public float GetModifierResonanceBonus(int index)
        {
            return GetModifierResonanceNeighbors(index) * FertilizerGrowth.ResonancePerNeighbor;
        }

        /// <summary>Everything the fertilizer at <paramref name="index"/> adds to its effect factor on top of its level: its own growth, and the roots (sap + resonance) its neighbors give it.</summary>
        public float GetModifierTotalBonus(int index)
        {
            return GetModifierGrowthBonus(index) + GetModifierSapBonus(index) + GetModifierResonanceBonus(index);
        }

        private List<float> ModifierBonuses()
        {
            var bonuses = new List<float>(_activeModifiers.Count);
            for (int i = 0; i < _activeModifiers.Count; i++)
            {
                bonuses.Add(GetModifierTotalBonus(i));
            }
            return bonuses;
        }

        /// <summary>Fertilizers harvested at the end of the round just cleared (their Pollen is already paid), in slot order. Presentation plays their harvest once the shop opens.</summary>
        public IReadOnlyList<ModifierId> LastHarvestedModifiers { get; private set; } = new List<ModifierId>();

        /// <summary>How each fertilizer grew at the end of the round just cleared (see <see cref="GrowthStep"/>).</summary>
        public IReadOnlyList<GrowthStep> LastGrowthSteps { get; private set; } = new List<GrowthStep>();

        /// <summary>
        /// End of a cleared round: a Fruit is harvested (Pollen, back to Bud, +permanent bonus, and a withering fertilizer's age is renewed); any other
        /// fertilizer that scored this round grows one step. Returns the Pollen paid.
        /// </summary>
        private int GrowModifiers()
        {
            var harvested = new List<ModifierId>();
            var steps = new List<GrowthStep>();
            int pollen = 0;
            for (int i = 0; i < _activeModifiers.Count; i++)
            {
                var step = new GrowthStep { Id = _activeModifiers[i], Before = _modifierGrowth[i], After = _modifierGrowth[i], Scored = _modifierTriggered[i] };
                if (FertilizerGrowth.StageOf(_modifierGrowth[i]) == GrowthStage.Fruit)
                {
                    harvested.Add(_activeModifiers[i]);
                    pollen += FertilizerGrowth.HarvestPollen;
                    AddRoundFertilizerPollen(_activeModifiers[i], FertilizerGrowth.HarvestPollen);
                    _modifierGrowth[i] = 0;
                    _modifierHarvests[i]++;
                    _modifierAges[i] = 0;
                    step.Harvested = true;
                    step.After = 0;
                }
                else if (_modifierTriggered[i])
                {
                    _modifierGrowth[i]++;
                    step.After = _modifierGrowth[i];
                }
                step.Harvests = _modifierHarvests[i];
                steps.Add(step);
                _modifierTriggered[i] = false;
            }
            LastGrowthSteps = steps;
            LastHarvestedModifiers = harvested;
            return pollen;
        }

        /// <summary>How many cleared rounds the fertilizer at <paramref name="index"/> has been held (0 for a fresh one).</summary>
        public int GetModifierAge(int index)
        {
            return index >= 0 && index < _modifierAges.Count ? _modifierAges[index] : 0;
        }

        /// <summary>Rounds the fertilizer at <paramref name="index"/> has left before it withers, or 0 when this challenge's fertilizers never wither.</summary>
        public int GetModifierRoundsLeft(int index)
        {
            if (_challenge.FertilizerLifespanRounds <= 0)
            {
                return 0;
            }
            return System.Math.Max(0, _challenge.FertilizerLifespanRounds - GetModifierAge(index));
        }

        /// <summary>The fertilizers that withered away at the end of the round just cleared (Autumn), in the order they were held — Presentation plays their farewell once the shop opens. Empty otherwise.</summary>
        public IReadOnlyList<ModifierId> LastWitheredModifiers { get; private set; } = new List<ModifierId>();

        /// <summary>What sprouted in place of each fertilizer in <see cref="LastWitheredModifiers"/> (same order, same slots).</summary>
        public IReadOnlyList<ModifierId> LastSproutedModifiers { get; private set; } = new List<ModifierId>();

        /// <summary>
        /// Autumn: every held fertilizer grows a round older when a round is cleared; any that reached the lifespan withers away now, and a
        /// random fertilizer you don't hold yet sprouts in its slot (the garden renews rather than emptying).
        /// </summary>
        private void AgeAndWitherModifiers()
        {
            var withered = new List<ModifierId>();
            var sprouted = new List<ModifierId>();
            if (_challenge.FertilizerLifespanRounds > 0)
            {
                for (int i = 0; i < _modifierAges.Count; i++)
                {
                    _modifierAges[i]++;
                }
                for (int i = 0; i < _activeModifiers.Count; i++)
                {
                    if (_modifierAges[i] < _challenge.FertilizerLifespanRounds)
                    {
                        continue;
                    }
                    withered.Add(_activeModifiers[i]);
                    RemoveActiveModifierAt(i);
                    var replacement = RollSproutedModifier();
                    if (replacement.HasValue)
                    {
                        AddActiveModifier(replacement.Value);
                        MoveModifier(_activeModifiers.Count - 1, i);
                        sprouted.Add(replacement.Value);
                    }
                    else
                    {
                        // Nothing left to sprout: the slot simply closes up, so the next one slides into index i.
                        i--;
                    }
                }
            }
            LastWitheredModifiers = withered;
            LastSproutedModifiers = sprouted;
        }

        /// <summary>A random usable fertilizer the player doesn't hold (null if there is none).</summary>
        private ModifierId? RollSproutedModifier()
        {
            var candidates = new List<ModifierId>();
            for (int i = 0; i < ModifierCatalog.All.Length; i++)
            {
                var id = ModifierCatalog.All[i].Id;
                if (!_activeModifiers.Contains(id) && id != ModifierId.Copieur && IsModifierUsableThisRun(id))
                {
                    candidates.Add(id);
                }
            }
            return candidates.Count == 0 ? (ModifierId?)null : candidates[_rng.Next(candidates.Count)];
        }

        /// <summary>Modifiers currently held by the player, persisting for the whole run. Capped at <see cref="EconomyConstants.MaxActiveModifiers"/>.</summary>
        public IReadOnlyList<ModifierId> ActiveModifiers
        {
            get { return _activeModifiers; }
        }

        /// <summary>The level of the modifier at <paramref name="index"/> in <see cref="ActiveModifiers"/> (1 if never leveled, or an out-of-range index).</summary>
        public int GetModifierLevel(int index)
        {
            return index >= 0 && index < _modifierLevels.Count ? _modifierLevels[index] : 1;
        }

        /// <summary>The scoring multiplier for modifier slot <paramref name="index"/> (see <see cref="ModifierLevelUtility"/>).</summary>
        private float GetModifierLevelFactor(int index)
        {
            return ModifierLevelUtility.LevelToFactor(GetModifierLevel(index)) + GetModifierTotalBonus(index);
        }

        private static void SwapAt<T>(List<T> list, int a, int b)
        {
            var temp = list[a];
            list[a] = list[b];
            list[b] = temp;
        }

        private static void MoveAt<T>(List<T> list, int from, int to)
        {
            var moved = list[from];
            list.RemoveAt(from);
            list.Insert(to, moved);
        }

        /// <summary>The only place that adds a slot to <see cref="_activeModifiers"/> - keeps a fresh slot's level in sync. Also grows the hand by one slot the moment QuatriemeEmplacement is gained (see DeckManager.SetEffectiveHandSize), rather than waiting for the next DrawNewHand.</summary>
        private void AddActiveModifier(ModifierId id)
        {
            _activeModifiers.Add(id);
            Stats.MaxFertilizersHeld = Mathf.Max(Stats.MaxFertilizersHeld, _activeModifiers.Count);
            _modifierLevels.Add(1);
            _modifierAges.Add(0);
            _modifierGrowth.Add(0);
            _modifierHarvests.Add(0);
            _modifierTriggered.Add(false);
            if (id == ModifierId.QuatriemeEmplacement)
            {
                Deck.SetEffectiveHandSize(DeckManager.MaxHandSize);
            }
        }

        /// <summary>The only place that removes a slot from <see cref="_activeModifiers"/> - keeps its level entry in sync. Shrinks the hand back by one slot once the LAST copy of QuatriemeEmplacement is gone (Copieur can duplicate a modifier id, so a second copy could still be held).</summary>
        private void RemoveActiveModifierAt(int index)
        {
            var id = _activeModifiers[index];
            _activeModifiers.RemoveAt(index);
            _modifierLevels.RemoveAt(index);
            _modifierAges.RemoveAt(index);
            _modifierGrowth.RemoveAt(index);
            _modifierHarvests.RemoveAt(index);
            _modifierTriggered.RemoveAt(index);
            RemapBlightAfterRemove(index);
            if (id == ModifierId.QuatriemeEmplacement && !_activeModifiers.Contains(ModifierId.QuatriemeEmplacement))
            {
                Deck.SetEffectiveHandSize(DeckManager.HandSize);
            }
        }

        /// <summary>
        /// Swaps the modifiers at two positions in <see cref="ActiveModifiers"/>.
        /// Modifier order determines scoring order (see PlacementResult.Mult's
        /// ordered fold). A no-op for an out-of-range or identical pair.
        /// </summary>
        public void SwapModifiers(int indexA, int indexB)
        {
            if (!IsValidModifierIndex(indexA) || !IsValidModifierIndex(indexB) || indexA == indexB)
            {
                return;
            }

            var temp = _activeModifiers[indexA];
            _activeModifiers[indexA] = _activeModifiers[indexB];
            _activeModifiers[indexB] = temp;

            // Level travels with the modifier, not the slot position.
            var tempLevel = _modifierLevels[indexA];
            _modifierLevels[indexA] = _modifierLevels[indexB];
            _modifierLevels[indexB] = tempLevel;
            var tempAge = _modifierAges[indexA];
            _modifierAges[indexA] = _modifierAges[indexB];
            _modifierAges[indexB] = tempAge;
            SwapAt(_modifierGrowth, indexA, indexB);
            SwapAt(_modifierHarvests, indexA, indexB);
            SwapAt(_modifierTriggered, indexA, indexB);

            // The blight travels with the modifier too.
            bool blightA = _blightedModifiers.Remove(indexA);
            bool blightB = _blightedModifiers.Remove(indexB);
            if (blightA) { _blightedModifiers.Add(indexB); }
            if (blightB) { _blightedModifiers.Add(indexA); }
        }

        /// <summary>
        /// Moves the modifier at <paramref name="fromIndex"/> to <paramref
        /// name="toIndex"/>, shifting the modifiers in between by one position.
        /// A no-op for an out-of-range or identical pair.
        /// </summary>
        public void MoveModifier(int fromIndex, int toIndex)
        {
            if (!IsValidModifierIndex(fromIndex) || !IsValidModifierIndex(toIndex) || fromIndex == toIndex)
            {
                return;
            }

            var moved = _activeModifiers[fromIndex];
            _activeModifiers.RemoveAt(fromIndex);
            _activeModifiers.Insert(toIndex, moved);

            // Level travels with the modifier, not the slot position.
            var movedLevel = _modifierLevels[fromIndex];
            _modifierLevels.RemoveAt(fromIndex);
            _modifierLevels.Insert(toIndex, movedLevel);
            var movedAge = _modifierAges[fromIndex];
            _modifierAges.RemoveAt(fromIndex);
            _modifierAges.Insert(toIndex, movedAge);
            MoveAt(_modifierGrowth, fromIndex, toIndex);
            MoveAt(_modifierHarvests, fromIndex, toIndex);
            MoveAt(_modifierTriggered, fromIndex, toIndex);

            if (_blightedModifiers.Count > 0)
            {
                bool movedWasBlighted = _blightedModifiers.Contains(fromIndex);
                RemapBlightAfterRemove(fromIndex);
                var shifted = new List<int>();
                foreach (int index in _blightedModifiers)
                {
                    shifted.Add(index >= toIndex ? index + 1 : index);
                }
                _blightedModifiers.Clear();
                for (int i = 0; i < shifted.Count; i++)
                {
                    _blightedModifiers.Add(shifted[i]);
                }
                if (movedWasBlighted)
                {
                    _blightedModifiers.Add(toIndex);
                }
            }
        }

        /// <summary>
        /// Sells the modifier at <paramref name="index"/> in <see
        /// cref="ActiveModifiers"/> for Lueur. Refunds <see
        /// cref="ModifierPricing"/>'s base catalog price minus 1, never the
        /// escalated price actually paid. No-op (returns false) for an
        /// out-of-range index.
        /// </summary>
        public bool SellModifier(int index, out int refundedLueur)
        {
            if (!IsValidModifierIndex(index))
            {
                refundedLueur = 0;
                return false;
            }

            var id = _activeModifiers[index];
            refundedLueur = ModifierPricing.GetPrice(id) - 1;
            RemoveActiveModifierAt(index);
            Lueur += refundedLueur;
            return true;
        }

        private bool IsValidModifierIndex(int index)
        {
            return index >= 0 && index < _activeModifiers.Count;
        }

        /// <summary>The last modifier actually added by a shop purchase this run (never Copieur itself) - null until the first purchase.</summary>
        private ModifierId? _lastPurchasedModifierId;

        /// <summary>
        /// Currency earned by clearing lines with diverse colors (see
        /// GridManager.PlacementResult.LueurEarned), persists for the whole run,
        /// and is spent in the between-round shop.
        /// </summary>
        public int Lueur { get; private set; }

        /// <summary>How many hand shuffles the player has left this run. Persists across rounds, never reset by StartRound.</summary>
        public int ShufflesRemaining { get; private set; }

        private readonly ShopSlot[] _blisterSlots = new ShopSlot[EconomyConstants.ShopBlisterSlotCount];
        private readonly ShopSlot[] _upgradeSlots = new ShopSlot[EconomyConstants.ShopUpgradeSlotCount];
        // How many times each Workshop item was bought this visit: it is never "sold", each purchase just makes the next one of it dearer.
        private readonly int[] _upgradeBuys = new int[EconomyConstants.ShopUpgradeSlotCount];

        /// <summary>How many slot purchases have happened in the current shop visit - raises the price of every other slot still on offer (see GetBlisterSlotPrice/GetUpgradeSlotPrice). Reset to 0 each time the shop opens. Separate from <see cref="_rerollsThisVisit"/>: a slot purchase no longer escalates the reroll price.</summary>
        private int _purchasesThisVisit;

        /// <summary>How many times the shop has been rerolled this visit - drives only GetRerollPrice's escalation. Reset to 0 each time the shop opens.</summary>
        private int _rerollsThisVisit;

        /// <summary>The "Blister" section - a modifier or upgrade, drawn from one shared bag, always fully revealed. Never touched by RerollShop.</summary>
        public IReadOnlyList<ShopSlot> ShopBlisterSlots
        {
            get { return _blisterSlots; }
        }

        /// <summary>The "Workshop" section (it replaced the Casino): 2 packs, a Compost service and a Forge, all shown plainly. The only section RerollShop touches.</summary>
        public IReadOnlyList<ShopSlot> ShopUpgradeSlots
        {
            get { return _upgradeSlots; }
        }

        /// <summary>
        /// Non-null while a purchased Upgrade slot still needs a follow-up from
        /// the player before the shop can be used again: a sub-choice (Bank
        /// pool) or a tile choice (Grid pool, see
        /// <see cref="PendingUpgradeTileCandidates"/>). Cleared once <see
        /// cref="ResolveUpgradeSubChoice"/> or <see
        /// cref="ResolveUpgradeTileChoice"/> succeeds.
        /// </summary>
        public UpgradeDefinition PendingUpgrade { get; private set; }

        /// <summary>Candidate deck token indices for <see cref="PendingUpgrade"/> - only populated for a Grid-pool upgrade; empty for a Bank-pool one, which needs a sub-choice instead.</summary>
        public IReadOnlyList<int> PendingUpgradeTileCandidates { get; private set; }

        /// <summary>Candidate piece types for <see cref="PendingUpgrade"/>'s sub-choice - only populated for a Bank-pool upgrade that needs one (Retirer/Dupliquer/Recolorer); empty otherwise.</summary>
        public IReadOnlyList<(ShapeId Shape, PieceColor Color)> PendingUpgradeTypeCandidates { get; private set; }

        /// <summary>Candidate freshly-rolled pieces (trait included) for <see cref="PendingUpgrade"/>'s sub-choice - only populated for "Random Piece"; empty otherwise, since these tokens don't exist in the deck yet.</summary>
        public IReadOnlyList<PieceToken> PendingUpgradePieceCandidates { get; private set; }

        /// <summary>The 3 tile upgrades a Sprout Pack revealed (empty otherwise) — pick one with <see cref="ResolvePackUpgradeChoice"/> (or skip the pack).</summary>
        public IReadOnlyList<UpgradeDefinition> PendingPackUpgrades { get; private set; } = System.Array.Empty<UpgradeDefinition>();

        /// <summary>The 3 fertilizers a Fertilizer Pack revealed (empty otherwise) — keep one with <see cref="ResolvePackModifierChoice"/> (or skip the pack).</summary>
        public IReadOnlyList<ModifierId> PendingPackModifiers { get; private set; } = System.Array.Empty<ModifierId>();

        /// <summary>How many Compost services were bought in this shop visit (each one makes the next dearer; reset when the shop opens).</summary>
        private int _compostsBought;

        /// <summary>The run's records so far (biggest placement, harvests, Pollen earned…), shown on the end screens.</summary>
        public RunStats Stats { get; private set; } = new RunStats();

        /// <summary>How the round that just ended went (valid once <see cref="State"/> is AwaitingShop or RunVictory).</summary>
        public RoundSummary LastRoundSummary { get; private set; }

        /// <summary>The optional rules the player took on for this run (see <see cref="Pledge"/>).</summary>
        public Pledge Pledges { get; private set; }

        /// <summary>Whether the pledge is still kept as things stand (Lean Bag is judged on the bag as it is now: it only counts at the end).</summary>
        public bool IsPledgeKept(Pledge pledge)
        {
            switch (pledge)
            {
                case Pledge.NoShuffle: return Stats.ShufflesUsed == 0;
                case Pledge.NoReroll: return Stats.RerollsUsed == 0;
                case Pledge.LeanBag: return Deck.DeckCount <= PledgeCatalog.LeanBagMaxSeeds;
                case Pledge.Minimalist: return Stats.MaxFertilizersHeld <= PledgeCatalog.MinimalistMaxFertilizers;
                default: return true;
            }
        }

        /// <summary>How many of the chosen pledges are kept right now (shown on the end screen).</summary>
        public int PledgesKept
        {
            get
            {
                int kept = 0;
                foreach (var pledge in PledgeCatalog.All)
                {
                    if ((Pledges & pledge) != Pledge.None && IsPledgeKept(pledge)) { kept++; }
                }
                return kept;
            }
        }

        /// <summary>Which authored roster each round plays (see EncounterCatalog.RollSchedule); null reads as the authored order.</summary>
        private int[] _rosterSchedule;

        private int _roundPlacements;
        private int _roundBestPlacement;
        private int _roundLines;
        /// <summary>Crop Rotation's counter: placements this round whose shape differed from the one before.</summary>
        private int _shapeChangesThisRound;
        private ShapeId? _lastShapeThisRound;

        /// <summary>Twin Bloom's counter: how many placements in a row (this round) were the same color as the one before, the first of the streak excluded.</summary>
        private int _sameColorStreak;
        private PieceColor? _lastColorThisRound;

        /// <summary>Late Bloom Sprout: how many times each tile (by plot) has triggered since the last harvest.</summary>
        private readonly Dictionary<Vector2Int, int> _lateBloomTriggers = new Dictionary<Vector2Int, int>();

        /// <summary>Heirloom Sprout: the seeds added to the bag when the most recent round was cleared.</summary>
        private List<(Vector2Int Position, ShapeId Shape, PieceColor Color)> _heirloomSeedsThisClear = new List<(Vector2Int, ShapeId, PieceColor)>();

        /// <summary>True while the hand is being refilled after a placement whose seed carried a Seedsack Sprout.</summary>
        private bool _refillQuiet;
        private int _roundPollen;
        private int _roundLinesPollen;
        private int _roundTilePollen;
        private readonly Dictionary<ModifierId, int> _roundFertilizerPollen = new Dictionary<ModifierId, int>();

        /// <summary>Where the most recent Permanent Bonus Square landed — read once by the presentation layer to show the player which square was marked. Null before any such purchase.</summary>
        public Vector2Int? LastPermanentBonusPosition { get; private set; }

        /// <summary>Piece/Color Mastery's two offered levelings while <see cref="PendingUpgrade"/> is one of them (empty otherwise) — the player picks one (see <see cref="ResolveMasteryChoice"/>) instead of getting a random result.</summary>
        public IReadOnlyList<MasteryOption> PendingMasteryOptions { get; private set; } = System.Array.Empty<MasteryOption>();

        /// <summary>The shape most recently rolled by a Joker purchase - read once by the presentation layer right after the purchase. Meaningless before any Joker purchase this run.</summary>
        public ShapeId LastJokerShapeAdded { get; private set; }


        /// <summary>The modifier most recently granted by a "Random Modifier" purchase - read once by the presentation layer. Null if the gamble granted nothing (already at the cap, or every modifier already held). Meaningless before any such purchase this run.</summary>
        public ModifierId? LastRandomModifierGranted { get; private set; }

        /// <summary>The shape most recently leveled up by a "Piece Mastery" purchase - read once by the presentation layer. Null before any such purchase this run.</summary>
        public ShapeId? LastShapeMasteryGranted { get; private set; }

        /// <summary>
        /// Current level per exact shape, from "Piece Mastery" purchases - 1
        /// (no bonus) for any shape never leveled up. Independent of any held
        /// modifier slot, keyed directly by <see cref="ShapeId"/>.
        /// </summary>
        private readonly Dictionary<ShapeId, int> _shapeMasteryLevels = new Dictionary<ShapeId, int>();

        /// <summary>Current level of <paramref name="shape"/> (1 if never leveled up).</summary>
        public int GetShapeMasteryLevel(ShapeId shape)
        {
            return _shapeMasteryLevels.TryGetValue(shape, out var level) ? level : 1;
        }

        /// <summary>Piece Mastery's exact sibling, keyed by PieceColor instead of ShapeId.</summary>
        public PieceColor? LastColorMasteryGranted { get; private set; }

        /// <summary>Current level per color, from "Color Mastery" purchases - 1 (no bonus) for any color never leveled up.</summary>
        private readonly Dictionary<PieceColor, int> _colorMasteryLevels = new Dictionary<PieceColor, int>();

        /// <summary>Current level of <paramref name="color"/> (1 if never leveled up).</summary>
        public int GetColorMasteryLevel(PieceColor color)
        {
            return _colorMasteryLevels.TryGetValue(color, out var level) ? level : 1;
        }

        /// <summary>How many times each modifier has actually fired (scored at least one point) so far this run. Read via <see cref="GetModifierUsageCount"/>.</summary>
        private readonly Dictionary<ModifierId, int> _modifierUsageCounts = new Dictionary<ModifierId, int>();

        /// <summary>How many times <paramref name="id"/> has fired this run (0 if never, or not currently held).</summary>
        public int GetModifierUsageCount(ModifierId id)
        {
            return _modifierUsageCounts.TryGetValue(id, out var count) ? count : 0;
        }

        /// <summary>How many trait-carrying pieces have been placed so far this run - Experience's driver. Permanent for the whole run.</summary>
        private int _specialPiecesPlayedCount;

        /// <summary>
        /// The current effective state of a progressive/incremental modifier,
        /// formatted for its tooltip - null for a modifier whose bonus doesn't
        /// grow or shrink over the round/run. Gradient/Repetition/Densite/
        /// Epuisement/Solidarite/Multitude report a plain number; Repetition's
        /// is a preview of its own next placement's value (see
        /// GridManager.RepetitionCurrentMultiplier), the others report their
        /// own last placement's value. CartesEnchantees/Experience/Densite are
        /// additive contributors to the same "+Mult" pool as
        /// Solidarite/MultUn (see PlacementResult.ProgressiveAdditiveMult), so
        /// they show "+N Mult" rather than "xN".
        ///
        /// <paramref name="index"/> is this slot's own position in <see
        /// cref="ActiveModifiers"/> (optional, -1 by default) - when given,
        /// the value is scaled by that slot's level factor (see
        /// ModifierLevelUtility), matching the scaling applied at score time.
        /// Left at -1 (factor 1) by a caller that doesn't know its own slot
        /// index.
        /// </summary>
        public string GetProgressiveModifierStateText(ModifierId id, int index = -1)
        {
            float levelFactor = index >= 0 ? GetModifierLevelFactor(index) : 1f;
            switch (id)
            {
                case ModifierId.Gradient:
                    return "Currently x" + FormatMultDisplay(Grid.GradientCurrentMultiplier * levelFactor);
                case ModifierId.Repetition:
                    return "Currently x" + FormatMultDisplay(Grid.RepetitionCurrentMultiplier * levelFactor);
                case ModifierId.Densite:
                    return "Currently +" + FormatMultDisplay(Grid.FilledCellCount / (float)ScoringConstants.DensiteFilledCellsPerMultStep * levelFactor) + " Mult";
                case ModifierId.Epuisement:
                    return "Currently +" + ScoringConstants.PointsToMult(Mathf.RoundToInt(Grid.EpuisementCurrentBonus * levelFactor)) + " Mult";
                case ModifierId.Solidarite:
                    return "Currently +" + FormatMultDisplay((_activeModifiers.Count / ScoringConstants.SolidariteModifierCountDivisor) * levelFactor) + " Mult";
                case ModifierId.Multitude:
                    return "Currently +" + FormatMultDisplay(Deck.DeckCount / (float)ScoringConstants.MultitudeCardsPerMult * levelFactor) + " Mult";
                case ModifierId.CartesEnchantees:
                    return "Currently +" + FormatMultDisplay((1 + CountUpgradedDeckCards()) / (float)ScoringConstants.CartesEnchanteesUpgradedCardsPerMultStep * levelFactor) + " Mult";
                case ModifierId.Experience:
                    return "Currently +" + FormatMultDisplay((1 + _specialPiecesPlayedCount) / (float)ScoringConstants.ExperienceSpecialPiecesPlayedPerMultStep * levelFactor) + " Mult";
                case ModifierId.Hate:
                    return "Currently +" + FormatMultDisplay(PiecesRemainingThisRound * ScoringConstants.HasteMultPerSeedLeft * levelFactor) + " Mult";
                case ModifierId.Tourbillon:
                    return "Currently +" + FormatMultDisplay(ShufflesRemaining * ScoringConstants.WhirlwindMultPerShuffle * levelFactor) + " Mult";
                case ModifierId.Exterminateur:
                    return "Currently +" + FormatMultDisplay(CountDefeatedEnemies() * ScoringConstants.PestControlMultPerKill * levelFactor) + " Mult";
                case ModifierId.Epines:
                    return AnyEnemyHasActiveMalus() ? "Active: +" + FormatMultDisplay(ScoringConstants.ThornsMultBonus * levelFactor) + " Mult" : "Inactive: no enemy lock or blight right now";
                case ModifierId.Barometre:
                    return CurrentWeather != WeatherId.Clear ? "Active: +" + FormatMultDisplay(ScoringConstants.BarometerMultBonus * levelFactor) + " Mult" : "Inactive: calm skies";
                case ModifierId.ChasseurTempete:
                    return WeatherCatalog.IsHarsh(CurrentWeather) ? "Active: x" + ScoringConstants.StormChaserMultiplier : "Inactive: the weather isn't harsh";
                case ModifierId.Polyvalence:
                    return "Currently +" + FormatMultDisplay(CountDistinctModifierCategoriesHeld() * ScoringConstants.PolyvalenceMultPerCategory * levelFactor) + " Mult";
                default:
                    return GetNewModifierStateText(id, levelFactor);
            }
        }

        /// <summary>Whole number when <paramref name="value"/> is (near enough) an integer, one decimal otherwise - matches ComboView's mult pill formatting.</summary>
        private static string FormatMultDisplay(float value)
        {
            float rounded = Mathf.Round(value);
            if (Mathf.Abs(value - rounded) < 0.05f)
            {
                return Mathf.RoundToInt(value).ToString();
            }
            // Invariant culture - "F1" would otherwise use a comma decimal
            // separator under a French system locale, and this string is never
            // parsed back.
            return value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        }

        private readonly IRandomProvider _rng;
        private readonly ChallengeDefinition _challenge;

        /// <summary>The challenge this run was started with (see ChallengeCatalog).</summary>
        public ChallengeDefinition Challenge
        {
            get { return _challenge; }
        }

        /// <summary>0-based index into <see cref="ChallengeDefinition"/>'s Quotas/PieceBudgets arrays.</summary>
        public int CurrentRoundIndex { get; private set; }

        public int RoundScore { get; private set; }
        public int TotalScore { get; private set; }
        public int PiecesRemainingThisRound { get; private set; }

        /// <summary>How much Lueur the round that just ended converted its unused piece budget into (see EvaluateRoundEnd) - 0 until the first round ends, read once by GameBootstrap right after transitioning to AwaitingShop.</summary>
        public int LastRoundEndLueurBonus { get; private set; }
        /// <summary>The Pollen the fertilizers harvested (Fruit stage) at the end of the last cleared round; already in <see cref="Lueur"/> but not in <see cref="LastRoundEndLueurBonus"/>.</summary>
        public int LastRoundGrowthPollen { get; private set; }

        public RunState State { get; private set; }

        /// <summary>The randomly rolled boss rule for this round; None on non-boss rounds, and always None while <see cref="HasActiveEncounter"/> is true - the two systems never run at once.</summary>
        public BossEffect CurrentBossEffect { get; private set; }

        private IReadOnlyList<EnemyInstance> _currentEncounter = System.Array.Empty<EnemyInstance>();

        /// <summary>
        /// This round's enemies, in their authored order. Empty for any round
        /// EncounterCatalog has nothing authored for - see <see
        /// cref="HasActiveEncounter"/>, which RunManager actually branches on.
        /// </summary>
        public IReadOnlyList<EnemyInstance> CurrentEncounter
        {
            get { return _currentEncounter; }
        }

        /// <summary>
        /// True while this round is a combat encounter rather than a quota
        /// round - <see cref="EvaluateRoundEnd"/>'s victory condition becomes
        /// "every enemy dead" instead of reaching <see cref="CurrentQuota"/>,
        /// and every placement's score damages the front alive enemy (see
        /// <see cref="ApplyDamageToEncounter"/>) instead of only banking
        /// toward quota.
        /// </summary>
        public bool HasActiveEncounter
        {
            get { return _currentEncounter.Count > 0; }
        }

        /// <summary>The hand slot disabled for this boss round, or null for other boss effects.</summary>
        public int? BossLockedHandSlotIndex { get; private set; }

        /// <summary>The base color that scores no points this boss round, or null for other boss effects.</summary>
        public PieceColor? BossCursedColor { get; private set; }

        /// <summary>True once the player kept going past the challenge's final round (see <see cref="ContinueEndless"/>): rounds keep coming, ever harder, until the run is lost.</summary>
        public bool IsEndless { get; private set; }

        /// <summary>Whether a round follows the current one — always in Endless, otherwise until the challenge's final round.</summary>
        public bool HasNextRound
        {
            get { return IsEndless || CurrentRoundIndex + 1 < _challenge.RoundCount; }
        }

        /// <summary>
        /// Sets the process-wide rules this challenge changes before anything is built from them: the plot's side (Greenhouse) and the seed
        /// colors that exist (Orchard keeps a random 2 of the 4). Colors are drawn only when the challenge trims them, so every other
        /// challenge consumes exactly the randomness it always did.
        /// </summary>
        private void ConfigureChallengeWorld()
        {
            GridManager.SetSize(_challenge.GridSize);
            if (_challenge.ActiveColorCount >= PieceColorUtility.AllBaseColors.Count)
            {
                PieceColorUtility.ResetBaseColors();
                return;
            }
            var pool = new List<PieceColor>(PieceColorUtility.AllBaseColors);
            var chosen = new List<PieceColor>();
            while (chosen.Count < _challenge.ActiveColorCount)
            {
                int pick = _rng.Next(pool.Count);
                chosen.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            chosen.Sort();
            PieceColorUtility.SetActiveBaseColors(chosen);
        }

        public int CurrentRoundNumber
        {
            get { return CurrentRoundIndex + 1; }
        }

        /// <summary>
        /// Which enemies the round after this one will contain, read straight from EncounterCatalog (no RNG
        /// involved — Color/Shape Hater's own random pick happens at BuildEncounter time, not here) so the
        /// shop can preview them before the player leaves. CurrentRoundIndex only advances in AdvanceRound
        /// (see LeaveShop), so while the shop is open it still names the round that just ended, one behind
        /// the round being previewed. Empty if that round has no authored encounter (a plain quota round) or
        /// doesn't exist (last round of the run).
        /// </summary>
        public IReadOnlyList<EnemyId> UpcomingEncounterIds
        {
            get
            {
                int nextRoundIndex = CurrentRoundIndex + 1;
                if (!HasNextRound)
                {
                    return System.Array.Empty<EnemyId>();
                }
                return EncounterCatalog.GetEncounter(_challenge, nextRoundIndex, _rosterSchedule);
            }
        }

        /// <summary>The enemies round <paramref name="roundIndex"/> (0-based) will hold in this run, as scheduled at its start.</summary>
        public IReadOnlyList<EnemyId> UpcomingEncounterIdsForRound(int roundIndex)
        {
            return EncounterCatalog.GetEncounter(_challenge, roundIndex, _rosterSchedule);
        }

        /// <summary>This round's score target. Still read for display even once <see cref="HasActiveEncounter"/> makes "every enemy dead" the real win condition.</summary>
        public int CurrentQuota
        {
            get { return _challenge.QuotaFor(CurrentRoundIndex); }
        }

        public int CurrentBudget
        {
            get { return Mathf.Max(1, _challenge.BudgetFor(CurrentRoundIndex) + EventSeedsDeltaFor(CurrentRoundIndex) + _boostSeeds); }
        }

        /// <summary>Every BossRoundInterval-th round (4, 8, 12) (every RunConfig.BossRoundInterval).</summary>
        public bool IsBossRound
        {
            get { return (CurrentRoundIndex + 1) % RunConfig.BossRoundInterval == 0; }
        }

        public bool IsHandSlotLocked(int handIndex)
        {
            return BossLockedHandSlotIndex.HasValue && BossLockedHandSlotIndex.Value == handIndex;
        }

        /// <summary><paramref name="challenge"/> defaults to ChallengeCatalog.Classic when omitted.</summary>
        public RunManager(IRandomProvider rng, ChallengeDefinition challenge = null, Pledge pledges = Pledge.None)
        {
            _rng = rng;
            Pledges = pledges;
            _challenge = challenge ?? ChallengeCatalog.Classic;
            ConfigureChallengeWorld();
            Grid = new GridManager();
            var startingDeck = _challenge.Id == ChallengeId.Marathon
                ? InitialDeckFactory.BuildMarathon()
                : InitialDeckFactory.Build(4 / PieceColorUtility.BaseColors.Count);
            Deck = new DeckManager(startingDeck, rng);
            Upgrades = new UpgradeSystem(rng);
            PendingUpgradeTileCandidates = System.Array.Empty<int>();
            PendingUpgradeTypeCandidates = System.Array.Empty<(ShapeId, PieceColor)>();
            PendingUpgradePieceCandidates = System.Array.Empty<PieceToken>();
            ShufflesRemaining = RunConfig.StartingShuffleCount + _challenge.ShuffleDelta;
            CurrentRoundIndex = 0;
            StartRound();
            RollWeatherForRun();
            // Rolled after round 1 (always the same opener) so it never shifts the first deck and hand draws.
            if (_challenge.UsesEncounters)
            {
                _rosterSchedule = EncounterCatalog.RollSchedule(_rng, _challenge.RoundCount);
            }
            // StartRound ran before the weather existed: a challenge whose first round isn't clear applies it now (a no-op under Clear).
            ApplyWeatherRoundStart();
            // The weather forecast only exists now, after the first StartRound took its snapshot.
            RoundStartSnapshot = CaptureSnapshot();
            CheckpointSnapshot = RoundStartSnapshot;
        }

        private void StartRound()
        {
            Grid.ResetForNewRound();
            _blightedModifiers.Clear();
            _currentEncounter = BuildEncounter(CurrentRoundIndex);
            ResetRoundChoices();
            ApplyWeatherRoundStart();
            if (HasActiveEncounter)
            {
                // The two systems never run at once - see HasActiveEncounter's own
                // doc comment.
                CurrentBossEffect = BossEffect.None;
                BossLockedHandSlotIndex = null;
                BossCursedColor = null;
                ApplyPlagueRoundStartFreeze();
            }
            else
            {
                RollBossEffectForRound();
            }
            // The boss round lock ratchets up gradually instead of all at once -
            // see ApplyBossLockTick, called from PlacePiece every
            // _challenge.BossLockPiecesInterval pieces.
            // The round's starting hand is dealt here, always (never carried over). Deliberately a plain
            // deal, not DrawFreshHand: this is not a Shuffle triggered mid-round, so no enemy here should
            // get an on-Shuffle tick before the player has placed a single piece against it.
            // Every round starts with a fresh hand: seeds left over from the previous round go back to the draw pile.
            Deck.RedealHand();
            RoundScore = 0;
            _roundPlacements = 0;
            _roundBestPlacement = 0;
            _roundLines = 0;
            _shapeChangesThisRound = 0;
            _lastShapeThisRound = null;
            _sameColorStreak = 0;
            _lastColorThisRound = null;
            _lateBloomTriggers.Clear();
            _heirloomSeedsThisClear = new List<(Vector2Int, ShapeId, PieceColor)>();
            _roundPollen = 0;
            _roundLinesPollen = 0;
            _roundTilePollen = 0;
            _roundFertilizerPollen.Clear();
            PiecesRemainingThisRound = CurrentBudget;
            LastRoundEndLueurBonus = 0;
            UnlocksStartRound();
            State = RunState.InProgress;
            RoundStartSnapshot = CaptureSnapshot();
            CheckpointSnapshot = RoundStartSnapshot;

            // Same stuck-check PlacePiece runs after a mid-round redraw (see
            // there) - covers a boss round's locked cells leaving zero legal
            // placements for the round's very first hand.
            EvaluateRoundEnd();
        }

        private void RollBossEffectForRound()
        {
            CurrentBossEffect = BossEffect.None;
            BossLockedHandSlotIndex = null;
            BossCursedColor = null;
            if ((CurrentRoundIndex + 1) % RunConfig.BossRoundInterval != 0)
            {
                return;
            }

            CurrentBossEffect = (BossEffect)(1 + _rng.Next(3));
            if (CurrentBossEffect == BossEffect.LockedHandSlot)
            {
                BossLockedHandSlotIndex = _rng.Next(Deck.Hand.Count);
            }
            else if (CurrentBossEffect == BossEffect.CursedColor)
            {
                var colors = PieceColorUtility.BaseColors;
                BossCursedColor = colors[_rng.Next(colors.Count)];
            }
        }

        /// <summary>
        /// <summary>
        /// Attempts to place the hand piece at <paramref name="handIndex"/>
        /// anchored at (x, y). No-ops (placement fails, state untouched) if
        /// the run isn't InProgress or the placement is invalid.
        /// </summary>
        public PlacementOutcome PlacePiece(int handIndex, int x, int y)
        {
            _deathReleasedCellsThisPlacement.Clear();
            ResetWorldEnemyReport();
            if (State != RunState.InProgress)
            {
                return new PlacementOutcome(PlacementResult.Failure("Run is not in progress"), State, RoundScore, TotalScore, PiecesRemainingThisRound);
            }
            if (HasPendingBoost)
            {
                return new PlacementOutcome(PlacementResult.Failure("Choose a boost first"), State, RoundScore, TotalScore, PiecesRemainingThisRound);
            }

            if (handIndex < 0 || handIndex >= Deck.Hand.Count || !Deck.Hand[handIndex].HasValue)
            {
                return new PlacementOutcome(PlacementResult.Failure("Invalid hand index"), State, RoundScore, TotalScore, PiecesRemainingThisRound);
            }

            if (IsHandSlotLocked(handIndex))
            {
                return new PlacementOutcome(PlacementResult.Failure("This hand slot is locked by the boss"), State, RoundScore, TotalScore, PiecesRemainingThisRound);
            }

            int aliveBeforePlacement = HasActiveEncounter ? CountAliveEnemies() : 0;   // before any tile effect (Venom can kill a pest too)
            var token = Deck.Hand[handIndex].Value;
            var rotation = Deck.HandRotations[handIndex];
            var shape = PieceShapeCatalog.GetRotated(token.Shape, rotation);

            if (!Grid.CanPlace(shape, x, y))
            {
                return new PlacementOutcome(PlacementResult.Failure("Invalid placement"), State, RoundScore, TotalScore, PiecesRemainingThisRound);
            }

            // A piece can carry several upgrades, each on its own cell: every one fires.
            var tokenTraits = new List<(PieceTrait Trait, Vector2Int Pos)>();
            foreach (var ownTrait in token.Traits)
            {
                tokenTraits.Add((ownTrait, new Vector2Int(x, y) + shape.Cells[ownTrait.LocalCellIndex]));
            }

            // Chameleon and Spark both need grid state read BEFORE Grid.PlacePiece
            // mutates it: Chameleon overrides the color the piece places as, and
            // Spark needs the no-clear streak as it stood before this placement
            // (Grid.PlacePiece updates that streak for the NEXT placement to
            // read).
            PieceColor placementColor = token.Color;
            PieceColor? chameleonOriginalColor = null;
            int sparkStreakBeforePlacement = 0;
            if (tokenTraits.Count > 0)
            {
                // Experience's driver - every trait kind counts as "special" (once per piece, however many upgrades it carries).
                _specialPiecesPlayedCount++;
            }
            for (int t = 0; t < tokenTraits.Count; t++)
            {
                var kind = tokenTraits[t].Trait.Kind;
                bool recolors = kind == PieceTraitKind.Chameleon
                    || ((kind == PieceTraitKind.Dominant || kind == PieceTraitKind.Heritage) && token.Color != PieceColor.Joker);
                if (recolors && placementColor == token.Color)
                {
                    placementColor = kind == PieceTraitKind.Chameleon
                        ? ResolveChameleonColor(shape, x, y, tokenTraits[t].Pos, token.Color)
                        : ResolveMajorityColor(kind == PieceTraitKind.Heritage, token.Color);
                    if (placementColor != token.Color)
                    {
                        // Recoloring also updates the deck copy, not just this placement.
                        // Must run before Deck.PlayFromHand below clears this slot (the one
                        // spot that still has both handIndex and the resolved color in
                        // scope together).
                        Deck.RecolorHandToken(handIndex, placementColor);
                        // Fed into the returned PlacementOutcome below so Presentation can animate
                        // the switch instead of letting it snap straight to the resolved color.
                        chameleonOriginalColor = token.Color;
                    }
                }
                else if (kind == PieceTraitKind.Spark)
                {
                    sparkStreakBeforePlacement = Grid.PlacementsSinceLastClear;
                }
            }

            // Tile upgrades are permanent: every upgraded tile already on the garden counts again whenever it is scored (see ApplyPersistentTraits).
            var persistentTraits = CollectPersistentTraits();
            int streakBeforePlacement = Grid.PlacementsSinceLastClear;

            // Crop Rotation reads this before scoring: a shape change counts for the placement that makes it.
            if (_lastShapeThisRound.HasValue && _lastShapeThisRound.Value != token.Shape)
            {
                _shapeChangesThisRound++;
            }
            _lastShapeThisRound = token.Shape;

            // Twin Bloom: the streak of same-colored seeds in a row, counted for the placement that extends it.
            if (_lastColorThisRound.HasValue && _lastColorThisRound.Value == token.Color)
            {
                _sameColorStreak++;
            }
            else
            {
                _sameColorStreak = 0;
            }
            _lastColorThisRound = token.Color;

            StampMasteryBonuses(shape, placementColor, x, y);
            var transientTraitCells = new List<Cell>();
            for (int t = 0; t < tokenTraits.Count; t++)
            {
                transientTraitCells.AddRange(ApplyTokenTrait(tokenTraits[t].Trait, tokenTraits[t].Pos, shape, x, y));
            }
            StampPersistentTraits(persistentTraits, shape, x, y, transientTraitCells);
            // Snapshot BEFORE Grid.PlacePiece, same reasoning as the
            // Chameleon/Spark reads above: a poisoned cell this placement clears
            // would read back "not poisoned" once Cell.ClearFill resets the flag.
            var poisonedPositions = HasActiveEncounter ? GetPoisonedPositionsSnapshot() : null;
            // Sower Sprouts plant their free tiles BEFORE the scoring, so a planted tile counts: it can join the group or complete a line.
            var prePlantedTiles = PlantSowerTiles(tokenTraits, persistentTraits, shape, placementColor, x, y);
            // Scythe Sprout: the row and column of each Scythe tile of this seed are harvested after the count even if they are not full.
            var forcedRows = new List<int>();
            var forcedColumns = new List<int>();
            for (int t = 0; t < tokenTraits.Count; t++)
            {
                if (tokenTraits[t].Trait.Kind == PieceTraitKind.Scythe)
                {
                    forcedRows.Add(tokenTraits[t].Pos.y);
                    forcedColumns.Add(tokenTraits[t].Pos.x);
                }
            }
            if (forcedRows.Count > 0) { Grid.SetForcedLines(forcedRows, forcedColumns); }
            var plantingFacts = ReadPlantingFacts(shape, x, y, placementColor);
            PlacementResult placement;
            try
            {
                placement = Grid.PlacePiece(shape, placementColor, x, y, EffectiveModifiers(), _modifierLevels, ModifierBonuses());
            }
            finally
            {
                Grid.ClearForcedLines();
            }
            placement.PrePlantedTiles = prePlantedTiles;
            ForgetBrokenIce();
            ClearTokenTraitCells(transientTraitCells);
            for (int t = 0; t < tokenTraits.Count; t++)
            {
                ApplyPostPlacementTraitBonus(tokenTraits[t].Trait, tokenTraits[t].Pos, sparkStreakBeforePlacement, placement);
            }
            for (int t = 0; t < tokenTraits.Count; t++)
            {
                if (tokenTraits[t].Trait.Kind == PieceTraitKind.Clone && !placement.ClonedSeed.HasValue)
                {
                    ApplyCloneEffect(token, tokenTraits[t].Pos, placement);
                }
            }
            ApplyPersistentTraitBonuses(persistentTraits, streakBeforePlacement, placement);
            ApplyNeighborCopyUpgrades(placement, streakBeforePlacement);
            ApplyHandSlotModifierBonus(handIndex, placement);
            ApplyDeckStateModifierBonuses(placement);
            ApplyWeatherPlacementBonus(placement, placementColor);
            ApplyRoundChoiceMult(placement, new Vector2Int(x, y));
            if (BossCursedColor.HasValue)
            {
                ApplyCursedColorScoreRule(placement, BossCursedColor.Value);
            }
            if (HasActiveEncounter)
            {
                ApplyHaterScoreRules(placement);
            }
            int poisonMagnitudeForReclaimer = 0;
            if (poisonedPositions != null && poisonedPositions.Count > 0)
            {
                // Mirror Ward Sprout: blight next to one scores normally.
                RemoveWardedPositions(poisonedPositions, tokenTraits);
            }
            if (poisonedPositions != null && poisonedPositions.Count > 0)
            {
                poisonMagnitudeForReclaimer = ApplyPoisonScoreRule(placement, poisonedPositions);
            }
            CountModifierUsage(placement);
            RemoveDepletedEpuisement();
            RoundScore = (int)System.Math.Min((long)int.MaxValue, (long)RoundScore + placement.TotalScore);
            TotalScore = (int)System.Math.Min((long)int.MaxValue, (long)TotalScore + placement.TotalScore);
            Stats.Record(placement, CurrentRoundIndex + 1, token.Shape, placementColor);
            _roundPlacements++;
            _roundBestPlacement = Mathf.Max(_roundBestPlacement, placement.TotalScore);
            _roundLines += placement.ClearedLineCount;
            if (placement.ClearedLineCount > 0)
            {
                _lateBloomTriggers.Clear();
            }
            _roundPollen += placement.LueurEarned + placement.ModifierLueurBonus;
            TallyRoundPollen(placement);
            // ModifierLueurBonus is a second, independent source of Lueur, on top
            // of the line-clearing LueurEarned above.
            Lueur += placement.LueurEarned + placement.ModifierLueurBonus;
            if (HasActiveEncounter)
            {
                // Wilt Sprout: on a turn where one scores, nothing heals or grows (a negative score would heal the front enemy).
                bool healingBlocked = placement.WiltedBy.Count > 0;
                ApplyDamageToEncounter(healingBlocked ? Mathf.Max(0, placement.TotalScore) : placement.TotalScore);
                if (placement.ClearedLineCount > 0 && !healingBlocked)
                {
                    HealLeech(placement.ClearedLineCount);
                }
                if (poisonMagnitudeForReclaimer > 0 && !healingBlocked)
                {
                    HealReclaimer(poisonMagnitudeForReclaimer);
                }
            }
            // Don't auto-refill yet - if this placement also ends the round,
            // drawing the next 3 pieces here would hand them out before the
            // player has picked this round's upgrade (see StartRound).
            Deck.PlayFromHand(handIndex, refillIfEmpty: false);
            PiecesRemainingThisRound--;
            ObservePlacementForUnlocks(placement, plantingFacts, token, shape, handIndex, poisonMagnitudeForReclaimer > 0);
            if (Deck.IsHandFullyEmpty())
            {
                ObserveHandEmptied(placement);
            }

            IReadOnlyList<Vector2Int> bossLockedCells = System.Array.Empty<Vector2Int>();
            bool cellLockActive = CurrentBossEffect == BossEffect.ProgressiveCellLock;
            if (cellLockActive)
            {
                int piecesPlayedThisRound = CurrentBudget - PiecesRemainingThisRound;
                if (piecesPlayedThisRound > 0 && piecesPlayedThisRound % _challenge.BossLockPiecesInterval == 0)
                {
                    bossLockedCells = ApplyBossLockTick();
                }
            }

            // Tricks that also fire on a timer (Bramble, Blightmoth), counted in seeds placed this round.
            if (HasActiveEncounter && PlacementsUntilEnemyTick == EnemyTickInterval)
            {
                ResolveEnemyTickEffects();
            }

            var weatherMovedTiles = ApplyHurricaneTick();

            EvaluateRoundEnd();
            OfferBoostIfAPestFell(aliveBeforePlacement);

            if (State == RunState.InProgress && Deck.IsHandFullyEmpty())
            {
                bool quiet = false;
                foreach (var ownTrait in token.Traits)
                {
                    if (ownTrait.Kind == PieceTraitKind.Seedsack)
                    {
                        quiet = true;
                    }
                }
                _refillQuiet = quiet && HasActiveEncounter;
                placement.QuietRefill = _refillQuiet;
                try
                {
                    DrawFreshHand();
                }
                finally
                {
                    _refillQuiet = false;
                }
                // EvaluateRoundEnd's stuck-check above deliberately skips an empty
                // hand - but the fresh hand just drawn might itself have no legal
                // placement anywhere on the board, so it needs its own check here.
                EvaluateRoundEnd();
            }

            placement.HeirloomSeeds = _heirloomSeedsThisClear;
            return new PlacementOutcome(placement, State, RoundScore, TotalScore, PiecesRemainingThisRound, bossLockedCells, chameleonOriginalColor, new List<Vector2Int>(_deathReleasedCellsThisPlacement), weatherMovedTiles);
        }
    }
}
