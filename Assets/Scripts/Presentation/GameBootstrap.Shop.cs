using System.Collections.Generic;
using Contigu.Core;
using Contigu.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Contigu.Presentation
{
    /// <summary>Shop purchases and the upgrade sub-choices that follow them.</summary>
    public sealed partial class GameBootstrap
    {
        private void OnBlisterBuyRequested(int index)
        {
            if (index < 0 || index >= _run.ShopBlisterSlots.Count || _run.ShopBlisterSlots[index] == null)
            {
                return;
            }
            var slot = _run.ShopBlisterSlots[index];
            // A Modifier-kind slot applies outright, no follow-up screen
            // needed. An Upgrade-kind slot needs the same reveal/sub-choice
            // dispatch a Casino purchase does (see
            // HandleUpgradePurchaseResult) — its identity was already
            // visible before buying, but what happens next is unchanged.
            bool isUpgrade = slot.Kind == ShopSlotKind.Upgrade;
            var revealedUpgrade = isUpgrade ? slot.HiddenUpgrade : null;

            if (!_run.BuyBlisterSlot(index))
            {
                return;
            }
            _shopView.PlayPurchasePop();

            // A fertilizer does not shrink away: its sack flies from the shelf to its slot in the fertilizer panel.
            if (!isUpgrade && !MotionSettings.Reduced)
            {
                var card = _shopView.GetBlisterItem(index);
                Vector3? from = card != null ? WorldCenter(card) : (Vector3?)null;
                float fromWidth = card != null ? WorldWidth(card) : 0f;
                RefreshAll();
                _shopView.Refresh(_run);
                if (from.HasValue)
                {
                    StartCoroutine(FlyFertilizerToSlot(slot.ModifierId, from.Value, fromWidth));
                }
                return;
            }
            _purchaseAnimating = true; // Skip/Esc stay quiet until the choice screen is up

            // Lets the bought card shrink/fade away in place before the row rebuilds without it (see
            // ShopView.PlayBlisterRemoval) — the follow-up dispatch (reveal overlay or plain refresh) only
            // runs once that's done, so it never pops in mid-animation.
            _shopView.PlayBlisterRemoval(index, () =>
            {
                _purchaseAnimating = false;
                if (isUpgrade)
                {
                    HandleUpgradePurchaseResult(revealedUpgrade);
                }
                else
                {
                    RefreshAll();
                    _shopView.Refresh(_run);
                }
            });
        }

        private void OnUpgradeBuyRequested(int index)
        {
            if (index < 0 || index >= _run.ShopUpgradeSlots.Count || _run.ShopUpgradeSlots[index] == null)
            {
                return;
            }
            // HiddenUpgrade stays readable on the ShopSlot object itself
            // after purchase (RunManager only flips Purchased, never clears
            // it) — grabbed here so the Joker case (applies immediately,
            // leaves PendingUpgrade null) still has something to reveal.
            var revealedUpgrade = _run.ShopUpgradeSlots[index].HiddenUpgrade;

            if (!_run.BuyUpgradeSlot(index))
            {
                return;
            }
            _shopView.PlayPurchasePop();
            HandleUpgradePurchaseResult(revealedUpgrade);
        }

        /// <summary>
        /// Shared post-purchase reveal/follow-up dispatch for an upgrade
        /// just bought, whichever shop section it came from — the
        /// resolution logic only depends on RunManager.PendingUpgrade/
        /// LastRandomModifierGranted, never on which section triggered it.
        /// </summary>
        private void HandleUpgradePurchaseResult(UpgradeDefinition revealedUpgrade)
        {
            var pending = _run.PendingUpgrade;
            // Deferred until the carousel is dismissed (see
            // OnModifierCarouselDismissed) so the panel doesn't spoil the
            // reveal. Core has already granted it — only the panel's own
            // refresh needs to wait; everything else updates immediately.
            bool willShowModifierCarousel = pending == null && revealedUpgrade.Id == UpgradeId.RandomModifier && _run.LastRandomModifierGranted.HasValue;
            RefreshAll(refreshModifierPanel: !willShowModifierCarousel);
            _shopView.Refresh(_run);

            if (pending == null)
            {
                // A Bank upgrade with no sub-choice (Joker or Random
                // Modifier) — already applied; still shows the reveal card.
                // No reveal at all if the gamble didn't pay off
                // (LastRandomModifierGranted null — already at the cap).
                if (revealedUpgrade.Id == UpgradeId.JokerPiece)
                {
                    _upgradeRevealView.Show(revealedUpgrade, _run.LastJokerShapeAdded, PieceColor.Joker);
                }
                else if (revealedUpgrade.Id == UpgradeId.PermanentBonusSquare)
                {
                    // Applies instantly with nothing else to show — so say what happened and where.
                    if (_run.LastPermanentBonusPosition.HasValue)
                    {
                        _upgradeRevealView.ShowBoard(revealedUpgrade, _run.LastPermanentBonusPosition.Value);
                    }
                }
                else if (revealedUpgrade.Id == UpgradeId.PieceMastery && _run.LastShapeMasteryGranted.HasValue)
                {
                    var grantedShape = _run.LastShapeMasteryGranted.Value;
                    _shapeCarouselView.Show(grantedShape, _run.GetShapeMasteryLevel(grantedShape));
                }
                else if (revealedUpgrade.Id == UpgradeId.ColorMastery && _run.LastColorMasteryGranted.HasValue)
                {
                    var grantedColor = _run.LastColorMasteryGranted.Value;
                    _colorCarouselView.Show(grantedColor, _run.GetColorMasteryLevel(grantedColor));
                }
                else if (_run.LastRandomModifierGranted.HasValue)
                {
                    _modifierCarouselView.Show(_run.LastRandomModifierGranted.Value, "Random fertilizer");
                }
                return;
            }
            if (pending.Id == UpgradeId.SproutPack || pending.Id == UpgradeId.Forge)
            {
                ShowPackOfUpgrades(revealedUpgrade);
            }
            else if (pending.Id == UpgradeId.FertilizerPack)
            {
                ShowPackOfModifiers(revealedUpgrade);
            }
            else if (pending.Id == UpgradeId.ToolPack)
            {
                ShowPackOfTools(revealedUpgrade);
            }
            else if (pending.Id == UpgradeId.Transplant)
            {
                ShowTransplantSources(pending);
            }
            else if (pending.Id == UpgradeId.SeedPack || pending.Id == UpgradeId.WildPack)
            {
                ShowSeedPack(ShelfStage.ForWorkshop(pending));
            }
            else if (pending.Id == UpgradeId.MasteryPack)
            {
                ShowMasteries(ShelfStage.ForWorkshop(pending));
            }
            else if (pending.Id == UpgradeId.Compost)
            {
                ShowCompost(pending);
            }
            else if (pending.Pool == UpgradePool.Grid)
            {
                ShowTileChoiceInShop(pending, revealedUpgrade != null && revealedUpgrade.Pool == UpgradePool.Workshop ? revealedUpgrade.Id : (UpgradeId?)null);
            }
            else if (pending.Id == UpgradeId.RandomPiece)
            {
                ShowSeedPack(ShelfStage.ForUpgrade(pending, null));
            }
            else if (pending.Id == UpgradeId.PieceMastery || pending.Id == UpgradeId.ColorMastery)
            {
                ShowMasteries(ShelfStage.ForUpgrade(pending, null));
            }
            else if (pending.Id == UpgradeId.ModifierUpgrade)
            {
                ShowModifierUpgradeChoice(pending);
            }
            else
            {
                ShowTypeShelf(pending, _run.PendingUpgradeTypeCandidates, TypeChoiceTitle(pending), null);
            }
        }

        /// <summary>Seed-type choice (Propagate a cutting, Replace, Recolor) on the shop's shelves, like every other choice; Replace and Recolor chain a second shelf screen.</summary>
        private void ShowTypeShelf(UpgradeDefinition def, IReadOnlyList<(ShapeId Shape, PieceColor Color)> candidateTypes, string title, (ShapeId Shape, PieceColor Color)? replacing)
        {
            var candidates = new List<(ShapeId Shape, PieceColor Color)>(candidateTypes);
            var entries = new List<ChoiceEntry>();
            foreach (var candidate in candidates)
            {
                var shape = PieceShapeCatalog.Get(candidate.Shape);
                var color = candidate.Color;
                var traits = RepresentativeTraits(candidate.Shape, color);
                int level = _run.GetColorMasteryLevel(color) + _run.GetShapeMasteryLevel(candidate.Shape) - 1;
                entries.Add(new ChoiceEntry
                {
                    Columns = ShapePreviewFactory.ColumnsOf(shape),
                    Rows = ShapePreviewFactory.RowsOf(shape),
                    BuildVisual = (host, size) => BuildSeedVisual(host, shape, color, traits, _tooltipView),
                    Name = VisualDefaults.GetColorName(color) + " " + VisualDefaults.GetShapeName(candidate.Shape),
                    Body = "Mastery level " + level
                });
            }
            ShowShelfChoice(ShelfStage.ForUpgrade(def, null), title, entries, true, index => OnTypeChosen(def, candidates[index], replacing));
        }

        private static string TypeChoiceTitle(UpgradeDefinition def)
        {
            switch (def.Id)
            {
                case UpgradeId.DuplicatePiece: return "Choose a seed to duplicate";
                case UpgradeId.ReplacePiece: return "Choose the seed to remove";
                case UpgradeId.RecolorPiece: return "Choose a seed to recolor";
                default: return "Choose a seed type";
            }
        }

        /// <summary>The copy the upgrade will really act on (the plainest one, see DeckManager.IndexOfPlainestCopy) is the one shown.</summary>
        private IReadOnlyList<PieceTrait> RepresentativeTraits(ShapeId shape, PieceColor color)
        {
            int idx = _run.Deck.IndexOfPlainestCopy(shape, color);
            return idx >= 0 ? _run.Deck.Deck[idx].Traits : null;
        }

        private void OnTypeChosen(UpgradeDefinition def, (ShapeId Shape, PieceColor Color) chosen, (ShapeId Shape, PieceColor Color)? replacing)
        {
            if (replacing.HasValue)
            {
                OnSubChoiceConfirmed(new UpgradeSubChoice(replacing.Value.Shape, replacing.Value.Color, addShape: chosen.Shape, addColor: chosen.Color));
                return;
            }
            if (def.Id == UpgradeId.RecolorPiece)
            {
                ShowRecolorShelf(def, chosen.Shape, chosen.Color);
                return;
            }
            if (def.Id == UpgradeId.ReplacePiece)
            {
                var next = _run.Upgrades.GetReplacementCandidateTypesFor(_run.Deck, chosen.Shape, chosen.Color);
                ShowTypeShelf(def, next, "Choose the seed to add instead", chosen);
                return;
            }
            OnSubChoiceConfirmed(new UpgradeSubChoice(chosen.Shape, chosen.Color));
        }

        private void ShowRecolorShelf(UpgradeDefinition def, ShapeId shapeId, PieceColor fromColor)
        {
            var shape = PieceShapeCatalog.Get(shapeId);
            var targets = new List<PieceColor>();
            var entries = new List<ChoiceEntry>();
            var baseColors = PieceColorUtility.BaseColors;
            for (int i = 0; i < baseColors.Count; i++)
            {
                var target = baseColors[i];
                if (target == fromColor)
                {
                    continue;
                }
                targets.Add(target);
                entries.Add(new ChoiceEntry
                {
                    Columns = ShapePreviewFactory.ColumnsOf(shape),
                    Rows = ShapePreviewFactory.RowsOf(shape),
                    BuildVisual = (host, size) => BuildSeedVisual(host, shape, target, null, _tooltipView),
                    Name = VisualDefaults.GetColorName(target)
                });
            }
            ShowShelfChoice(ShelfStage.ForUpgrade(def, null), "Choose the target color", entries, true, index => OnSubChoiceConfirmed(new UpgradeSubChoice(shapeId, fromColor, targets[index])));
        }

        /// <summary>The seed choice replaces the shop's shelves on the same screen (same backdrop, same tablets) instead of opening a separate overlay.</summary>
        private void ShowTileChoiceInShop(UpgradeDefinition upgrade, UpgradeId? source = null)
        {
            _shopView.SetSelectionMode(true);
            _tileChoiceView.SetShelfLayout(_shopView.GetShelfLayout());
            _tileChoiceView.Show(_run, _run.Deck, _run.PendingUpgradeTileCandidates, EconomyConstants.ShopTileChoiceCount, upgrade, source);
        }

        /// <summary>Gives the shelf choice the shop's own shelf positions and puts the shop's shelves away while it is shown.</summary>
        private void ShowShelfChoice(ChoiceSource source, string title, List<ChoiceEntry> entries, bool needsConfirm, System.Action<int> onChosen, bool destroyChosen = false, bool celebrateChosen = false, bool flyToSource = false, Sprite carriedGlyph = null)
        {
            _shopView.SetSelectionMode(true);
            _shelfChoiceView.SetShelfLayout(_shopView.GetShelfLayout());
            _shelfChoiceView.Show(source, title, entries, needsConfirm, onChosen, destroyChosen, celebrateChosen, flyToSource, carriedGlyph);
        }

        private static void BuildSeedVisual(RectTransform host, PieceShape shape, PieceColor color, IReadOnlyList<PieceTrait> traits, TooltipView tooltip)
        {
            float tile = ShapePreviewFactory.UniformTile(host.sizeDelta.x);
            ShapePreviewFactory.BuildWithTraits(host, shape, color, traits, tooltip, host.parent.gameObject, tile);
        }

        private void ShowPackOfUpgrades(UpgradeDefinition pack)
        {
            var entries = new List<ChoiceEntry>();
            foreach (var upgrade in _run.PendingPackUpgrades)
            {
                var sprite = UpgradeVisualDefaults.GetGlyph(upgrade.Id);
                string body = TileUpgradePreview.Append(DescriptionTextFormatter.Colorize(upgrade.Description, 14), upgrade.Id);
                entries.Add(new ChoiceEntry
                {
                    BuildVisual = (host, size) => BuildSpriteVisual(host, sprite),
                    Name = upgrade.Name,
                    Body = body,
                    Subtitle = Loc.T("choice.sproutTag", UpgradeVisualDefaults.GetRarityLabel(upgrade.Rarity)),
                    Upgrade = upgrade,
                    FillCell = true
                });
            }
            ShowShelfChoice(ShelfStage.ForWorkshop(pack), Loc.T("choice.sproutPackHint"), entries, true, OnPackOptionChosen, flyToSource: true);
        }

        /// <summary>Fertilizer Upgrade: the owned fertilizers stand on the shop's shelf like every other choice (pick one, then Confirm).</summary>
        private void ShowModifierUpgradeChoice(UpgradeDefinition pending)
        {
            var entries = new List<ChoiceEntry>();
            var ids = new List<ModifierId>(_run.ActiveModifiers);
            for (int i = 0; i < ids.Count; i++)
            {
                var def = ModifierCatalog.Get(ids[i]);
                int level = _run.GetModifierLevel(i);
                int growth = _run.GetModifierGrowth(i);
                int harvests = _run.GetModifierHarvests(i);
                entries.Add(new ChoiceEntry
                {
                    BuildVisual = (host, size) =>
                    {
                        var badge = ModifierBadgeFactory.Create(host, def, size, _tooltipView, showBackground: false, attachTooltip: false);
                        badge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.anchoredPosition = Vector2.zero;
                        // Its stage (Bud / Bloom / Fruit) and, for a Fruit, its halo: the same look as on the panel.
                        GrowthVisuals.AttachStage(badge, growth, harvests, size * 0.36f, size * 1.7f, _tooltipView, DescriptionTextFormatter.EffectUnitOf(def.Description));
                        if (FertilizerGrowth.StageOf(growth) == GrowthStage.Fruit)
                        {
                            // A ripe Fruit (harvested at the end of the next round) breathes and lets a small fruit rise from time to time.
                            var ripe = badge.gameObject.AddComponent<RipeFruitLoop>();
                            ripe.Puff = at => _feedbackLayer.SpawnRipePuff(at, GrowthVisuals.StageSprite(GrowthStage.Fruit), VisualDefaults.PollenSprite);
                        }
                        if (level > 1)
                        {
                            // Same level pill as the fertilizer panel (bottom-right), scaled to the sack.
                            float pill = size * 0.4f;
                            var levelBg = UIFactory.CreatePanel(badge.transform, "LevelBg", UITheme.Success);
                            levelBg.raycastTarget = false;
                            levelBg.rectTransform.anchorMin = levelBg.rectTransform.anchorMax = new Vector2(1f, 0f);
                            levelBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                            levelBg.rectTransform.anchoredPosition = new Vector2(-pill * 0.45f, pill * 0.45f);
                            levelBg.rectTransform.sizeDelta = new Vector2(pill, pill);
                            var levelLabel = UIFactory.CreateText(levelBg.transform, "Level", "Lv" + level, Mathf.RoundToInt(pill * 0.5f), UITheme.TextPrimary);
                            levelLabel.raycastTarget = false;
                            UIFactory.StretchFull(levelLabel.rectTransform);
                        }
                    },
                    Name = level > 1 ? def.Name + " (Lv " + level + ")" : def.Name,
                    Body = DescriptionTextFormatter.Colorize(def.Description, 14),
                    Subtitle = "Level " + level + " > " + (level + 1),
                    FillCell = true
                });
            }
            ShowShelfChoice(ShelfStage.ForUpgrade(pending, null), "Choose a fertilizer to upgrade", entries, true, OnModifierUpgradeChoiceConfirmed);
        }

        private void ShowPackOfModifiers(UpgradeDefinition pack)
        {
            var entries = new List<ChoiceEntry>();
            foreach (var id in _run.PendingPackModifiers)
            {
                var def = ModifierCatalog.Get(id);
                var captured = def;
                entries.Add(new ChoiceEntry
                {
                    BuildVisual = (host, size) =>
                    {
                        var badge = ModifierBadgeFactory.Create(host, captured, size, _tooltipView, showBackground: false, attachTooltip: false);
                        badge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                        badge.rectTransform.anchoredPosition = Vector2.zero;
                    },
                    Name = def.Name,
                    Body = DescriptionTextFormatter.Colorize(def.Description, 14),
                    Subtitle = Loc.T("choice.fertilizerTag", ModifierVisualDefaults.GetCategoryLabel(def.Category)),
                    Modifier = def,
                    FillCell = true
                });
            }
            bool full = _run.ActiveModifiers.Count >= EconomyConstants.MaxActiveModifiers;
            ShowShelfChoice(ShelfStage.ForWorkshop(pack), Loc.T(full ? "choice.fertilizerPackFullHint" : "choice.fertilizerPackHint", EconomyConstants.MaxActiveModifiers), entries, true, OnPackOptionChosen);
        }

        /// <summary>Tool Pack: three garden tools stand on the shelf; the chosen one goes on the belt (which holds <see cref="GardenToolCatalog.Slots"/>).</summary>
        private void ShowPackOfTools(UpgradeDefinition pack)
        {
            var entries = new List<ChoiceEntry>();
            foreach (var tool in _run.PendingPackTools)
            {
                var sprite = Resources.Load<Sprite>("Icons/Tools/" + tool);
                entries.Add(new ChoiceEntry
                {
                    BuildVisual = (host, size) => BuildSpriteVisual(host, sprite),
                    Name = GardenToolCatalog.Name(tool),
                    Body = GardenToolCatalog.Description(tool),
                    Subtitle = "Garden tool - one use",
                    FillCell = true
                });
            }
            ShowShelfChoice(ShelfStage.ForWorkshop(pack), "Pick one tool for your belt", entries, true, OnPackOptionChosen);
        }

        private static void BuildSpriteVisual(RectTransform host, Sprite sprite)
        {
            var image = UIFactory.CreatePanel(host, "Icon", Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            UIFactory.AddDropShadow(image, 4f);
            ShopView.PlaceShopGlyph(image.rectTransform);   // 50% bigger, standing on the shelf
        }

        private void ShowSeedPack(ChoiceSource source)
        {
            var entries = new List<ChoiceEntry>();
            foreach (var token in _run.PendingUpgradePieceCandidates)
            {
                var t = token;
                entries.Add(new ChoiceEntry { Columns = ShapePreviewFactory.ColumnsOf(PieceShapeCatalog.Get(t.Shape)), Rows = ShapePreviewFactory.RowsOf(PieceShapeCatalog.Get(t.Shape)), BuildVisual = (host, size) => BuildSeedVisual(host, PieceShapeCatalog.Get(t.Shape), t.Color, t.Traits, _tooltipView) });
            }
            ShowShelfChoice(source, Loc.T("choice.pickSeed"), entries, true, OnPieceChoiceConfirmed);
        }

        private void ShowMasteries(ChoiceSource source)
        {
            var entries = new List<ChoiceEntry>();
            foreach (var option in _run.PendingMasteryOptions)
            {
                var o = option;
                string name;
                int levelNow;
                if (o.Shape.HasValue)
                {
                    name = VisualDefaults.GetShapeName(o.Shape.Value);
                    levelNow = _run.GetShapeMasteryLevel(o.Shape.Value);
                }
                else
                {
                    name = VisualDefaults.GetColorName(o.Color.Value);
                    levelNow = _run.GetColorMasteryLevel(o.Color.Value);
                }
                var masteryShape = PieceShapeCatalog.Get(o.Shape ?? ShapeId.Single);
                entries.Add(new ChoiceEntry
                {
                    // Like seeds, mastery pieces stand on the shelf with the shop's common tile size.
                    Columns = ShapePreviewFactory.ColumnsOf(masteryShape),
                    Rows = ShapePreviewFactory.RowsOf(masteryShape),
                    BuildVisual = (host, size) =>
                    {
                        if (o.Shape.HasValue)
                        {
                            ShapePreviewFactory.BuildMono(host, PieceShapeCatalog.Get(o.Shape.Value), new Color(0.55f, 0.55f, 0.55f));
                        }
                        else
                        {
                            ShapePreviewFactory.Build(host, PieceShapeCatalog.Get(ShapeId.Single), o.Color.Value, null, null, null);
                        }
                    },
                    Name = name,
                    Body = Loc.T("choice.masteryBody", levelNow, levelNow + o.Gain, o.Gain, levelNow + o.Gain - 1),
                    Subtitle = Loc.T("choice.masteryTag"),
                    CelebrationText = "LV. " + (levelNow + o.Gain)
                });
            }
            ShowShelfChoice(source, Loc.T("choice.pickMastery"), entries, true, OnMasteryOptionChosen, celebrateChosen: true);
        }

        /// <summary>Transplant, step 1: the seeds that carry a movable upgrade, each shown with just that upgrade.</summary>
        private void ShowTransplantSources(UpgradeDefinition pending)
        {
            var sources = new List<RunManager.TransplantSource>(_run.PendingTransplantSources);
            var upgradeNames = new List<string>();
            var upgradeGlyphs = new List<Sprite>();
            var entries = new List<ChoiceEntry>();
            foreach (var source in sources)
            {
                var token = _run.Deck.Deck[source.DeckIndex];
                var shape = PieceShapeCatalog.Get(token.Shape);
                var trait = token.Traits[source.TraitIndex];
                var only = new List<PieceTrait> { trait };
                upgradeNames.Add(PieceTraitVisualDefaults.GetName(trait.Kind));
                upgradeGlyphs.Add(PieceTraitVisualDefaults.GetBadgeSprite(trait.Kind));
                entries.Add(new ChoiceEntry
                {
                    Columns = ShapePreviewFactory.ColumnsOf(shape),
                    Rows = ShapePreviewFactory.RowsOf(shape),
                    BuildVisual = (host, size) => BuildSeedVisual(host, shape, token.Color, only, _tooltipView),
                    Name = PieceTraitVisualDefaults.GetName(trait.Kind),
                    Body = "Moves to another seed of your bag."
                });
            }
            ShowShelfChoice(ShelfStage.ForWorkshop(pending), "Choose the upgrade to move", entries, true, index =>
            {
                if (_run.ResolveTransplantSource(index))
                {
                    ShowTransplantTargets(pending, upgradeNames[index], upgradeGlyphs[index]);
                }
                else
                {
                    SetStatusText("No other seed has a free tile for it: pick another upgrade or skip.");
                    ShowTransplantSources(pending);
                }
            }, flyToSource: true);
        }

        /// <summary>Transplant, step 2: the seeds that can receive the chosen upgrade.</summary>
        private void ShowTransplantTargets(UpgradeDefinition pending, string upgradeName, Sprite glyph)
        {
            var deckIndices = new List<int>(_run.PendingUpgradeTileCandidates);
            var entries = new List<ChoiceEntry>();
            foreach (var deckIndex in deckIndices)
            {
                var t = _run.Deck.Deck[deckIndex];
                entries.Add(new ChoiceEntry { Columns = ShapePreviewFactory.ColumnsOf(PieceShapeCatalog.Get(t.Shape)), Rows = ShapePreviewFactory.RowsOf(PieceShapeCatalog.Get(t.Shape)), BuildVisual = (host, size) => BuildSeedVisual(host, PieceShapeCatalog.Get(t.Shape), t.Color, t.Traits, _tooltipView) });
            }
            ShowShelfChoice(ShelfStage.ForWorkshop(pending), "Choose the seed that receives " + upgradeName, entries, true, index =>
            {
                _run.ResolveTransplantTarget(deckIndices[index]);
                _shopView.SetSelectionMode(false);
                RefreshAll();
                _shopView.Refresh(_run);
                SetStatusText(upgradeName + " moved to a new seed.");
            }, carriedGlyph: glyph);
        }

        private void ShowCompost(UpgradeDefinition pending)
        {
            var deckIndices = new List<int>(_run.PendingUpgradeTileCandidates);
            var entries = new List<ChoiceEntry>();
            foreach (var deckIndex in deckIndices)
            {
                var t = _run.Deck.Deck[deckIndex];
                entries.Add(new ChoiceEntry { Columns = ShapePreviewFactory.ColumnsOf(PieceShapeCatalog.Get(t.Shape)), Rows = ShapePreviewFactory.RowsOf(PieceShapeCatalog.Get(t.Shape)), BuildVisual = (host, size) => BuildSeedVisual(host, PieceShapeCatalog.Get(t.Shape), t.Color, t.Traits, _tooltipView) });
            }
            ShowShelfChoice(ShelfStage.ForWorkshop(pending), Loc.T("choice.pickCompost"), entries, true, index =>
            {
                _run.ResolveCompostChoice(deckIndices[index]);
                _shopView.SetSelectionMode(false);
                RefreshAll();
                _shopView.Refresh(_run);
            }, destroyChosen: true);
        }

        private void OnPackOptionChosen(int index)
        {
            var packId = _run.PendingUpgrade != null ? _run.PendingUpgrade.Id : UpgradeId.SproutPack;
            if (packId == UpgradeId.SproutPack || packId == UpgradeId.Forge)
            {
                if (_run.ResolvePackUpgradeChoice(index))
                {
                    var chosen = _run.PendingUpgrade;
                    ShowTileChoiceInShop(chosen, packId);
                }
                return;
            }
            if (packId == UpgradeId.ToolPack)
            {
                if (_run.ResolvePackToolChoice(index))
                {
                    SfxManager.Play(SfxId.Buy);
                    SetStatusText("A new tool joins your belt.");
                }
                else
                {
                    SetStatusText("Your tool belt is full: use a tool first.");
                    ShowPackOfTools(_run.PendingUpgrade);
                    return;
                }
                _shopView.SetSelectionMode(false);
                RefreshAll();
                _shopView.Refresh(_run);
                return;
            }
            if (_run.ActiveModifiers.Count >= EconomyConstants.MaxActiveModifiers)
            {
                // Every slot is full: the pack stays open, the player sells a fertilizer (left panel) and chooses again.
                SetStatusText("Your garden holds " + EconomyConstants.MaxActiveModifiers + " fertilizers: sell one first, then choose.");
                ShowPackOfModifiers(_run.PendingUpgrade);
                return;
            }
            var chosenId = _run.PendingPackModifiers[index];
            var source = _shelfChoiceView.LastChosenPreview;
            var sourceCenter = source != null ? WorldCenter(source) : (Vector3?)null;
            float sourceWidth = source != null ? WorldWidth(source) : 0f;
            _run.ResolvePackModifierChoice(index);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
            if (sourceCenter.HasValue && !MotionSettings.Reduced)
            {
                StartCoroutine(FlyFertilizerToSlot(chosenId, sourceCenter.Value, sourceWidth));
            }
        }

        private static Vector3 WorldCenter(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        private static float WorldWidth(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Mathf.Abs(corners[2].x - corners[0].x);
        }

        /// <summary>
        /// The fertilizer picked in a Fertilizer Pack flies from where it stood on the shelf to its place in the fertilizer panel on an arc, shrinking to the
        /// slot's size, and the slot pops when it lands. The real badge stays hidden until then.
        /// </summary>
        private System.Collections.IEnumerator FlyFertilizerToSlot(ModifierId id, Vector3 from, float fromWidth)
        {
            int slotIndex = -1;
            for (int i = 0; i < _run.ActiveModifiers.Count; i++)
            {
                if (_run.ActiveModifiers[i] == id) { slotIndex = i; }
            }
            var target = slotIndex >= 0 ? _modifierPanelView.GetBadgeTransform(id, slotIndex) : null;
            var definition = ModifierCatalog.Get(id);
            if (target == null || definition == null)
            {
                yield break;
            }
            var hide = target.gameObject.GetComponent<CanvasGroup>();
            if (hide == null)
            {
                hide = target.gameObject.AddComponent<CanvasGroup>();
            }
            hide.alpha = 0f;

            var layer = UIFactory.CreateUIObject("FertilizerFlight", _mainRoot);
            UIFactory.StretchFull(layer);
            layer.SetAsLastSibling();
            const float FlyingSize = 90f;
            var flying = ModifierBadgeFactory.Create(layer, definition, FlyingSize, _tooltipView, showBackground: false, attachTooltip: false);
            flying.raycastTarget = false;
            var flyRect = flying.rectTransform;
            flyRect.anchorMin = flyRect.anchorMax = new Vector2(0.5f, 0.5f);
            flyRect.pivot = new Vector2(0.5f, 0.5f);
            float flyWorldWidth = Mathf.Max(0.0001f, WorldWidth(flyRect));
            float startScale = fromWidth > 0f ? fromWidth / flyWorldWidth : 1f;
            flyRect.position = from;
            flyRect.localScale = Vector3.one * startScale;
            SfxManager.Play(SfxId.PickUpPiece);

            float Duration = UITweaks.Current.fertilizerFlightSeconds;
            float t = 0f;
            float arc = Mathf.Abs(WorldWidth(target)) * 1.6f;
            while (t < Duration)
            {
                t += GameSpeed.AnimationDelta;
                float p = Mathf.Clamp01(t / Duration);
                float eased = p * p * (3f - 2f * p);
                // The end is read every frame: the panel may still be moving into place as the shop rebuilds.
                var to = WorldCenter(target);
                float endScale = WorldWidth(target) / flyWorldWidth;
                var pos = Vector3.Lerp(from, to, eased) + new Vector3(0f, Mathf.Sin(p * Mathf.PI) * arc, 0f);
                flyRect.position = pos;
                // A little swell in the middle of the flight, then down to the slot's size; a slight tumble.
                float scale = Mathf.Lerp(startScale, endScale, eased) * (1f + 0.25f * Mathf.Sin(p * Mathf.PI));
                flyRect.localScale = Vector3.one * scale;
                flyRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * Mathf.PI * 2f) * 14f);
                yield return null;
            }
            Destroy(layer.gameObject);
            if (target != null)
            {
                hide.alpha = 1f;
            }
            _modifierPanelView.Pulse(id);
            SfxManager.Play(SfxId.SlotPop);
        }

        // ------------------------------------------------------------ abandoning a purchase (Esc / the "Cancel purchase" button)

        private float _abandonArmedAt = -10f;

        /// <summary>
        /// Skips the choice in progress: nothing is taken and the Pollen is not refunded, but the purchase counts as made.
        /// </summary>
        /// <summary>True from the click that buys a Blister item until its card has finished leaving the shelf.</summary>
        private bool _purchaseAnimating;

        private void RequestAbandonPurchase()
        {
            if (_run == null || _run.State != RunState.AwaitingShop || _run.PendingUpgrade == null || _purchaseAnimating)
            {
                return;
            }
            // Skipping counts as having taken the purchase: the Pollen is spent and the item's next price rises, one click.
            _abandonArmedAt = -10f;
            _run.AbandonPending();
            _shelfChoiceView.Hide();
            _tileChoiceView.Hide();
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
        }

        /// <summary>Shows the "Skip" button above every overlay while a choice is pending in the shop.</summary>
        private void UpdateAbandonButton()
        {
            bool show = _run != null && _run.State == RunState.AwaitingShop && _run.PendingUpgrade != null && !_purchaseAnimating;
            if (_abandonButton.gameObject.activeSelf != show)
            {
                _abandonButton.gameObject.SetActive(show);
                _abandonLabel.text = Loc.T("choice.abandon");
                _abandonArmedAt = -10f;
            }
            if (show)
            {
                if (Time.unscaledTime - _abandonArmedAt > 4f && _abandonLabel.text != Loc.T("choice.abandon"))
                {
                    _abandonLabel.text = Loc.T("choice.abandon");
                }
                var rect = _abandonButton.transform;
                if (rect.GetSiblingIndex() != rect.parent.childCount - 1)
                {
                    rect.SetAsLastSibling();
                }
            }
        }

        private void OnSubChoiceConfirmed(UpgradeSubChoice subChoice)
        {
            _run.ResolveUpgradeSubChoice(subChoice);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
        }

        private void OnTileChoiceConfirmed(IReadOnlyList<int> chosenDeckIndices)
        {
            _run.ResolveUpgradeTileChoice(chosenDeckIndices);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
        }

        private void OnPieceChoiceConfirmed(int candidateIndex)
        {
            var source = _shelfChoiceView.LastChosenPreview;
            _run.ResolveUpgradePieceChoice(candidateIndex);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
            var bag = _shopView.SeedBagButton;
            if (source != null && bag != null && !MotionSettings.Reduced)
            {
                StartCoroutine(FlySeedToBag(source, bag));
            }
        }

        /// <summary>The seed won in a pack is copied where it stood and flies into the Seed bag button, which punches and shows "+1" as it lands.</summary>
        private System.Collections.IEnumerator FlySeedToBag(RectTransform source, RectTransform bag)
        {
            float fromWidth = WorldWidth(source);
            var from = WorldCenter(source);
            var layer = UIFactory.CreateUIObject("SeedFlight", _mainRoot);
            UIFactory.StretchFull(layer);
            layer.SetAsLastSibling();
            // A copy of the seed as it was drawn on the shelf (the shelf screen is already gone).
            var copy = Instantiate(source.gameObject, layer, false);
            foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true)) { graphic.raycastTarget = false; }
            var rect = (RectTransform)copy.transform;
            copy.SetActive(true);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.position = from;
            float ownWidth = Mathf.Max(0.0001f, WorldWidth(rect));
            float startScale = fromWidth > 0f ? fromWidth / ownWidth : 1f;
            rect.localScale = Vector3.one * startScale;
            SfxManager.Play(SfxId.PickUpPiece);

            const float Duration = 0.6f;
            float t = 0f;
            while (t < Duration)
            {
                t += GameSpeed.AnimationDelta;
                float p = Mathf.Clamp01(t / Duration);
                float eased = p * p * (3f - 2f * p);
                var to = WorldCenter(bag);
                float arc = Mathf.Abs(from.y - to.y) * 0.2f + 30f * rect.lossyScale.y;
                rect.position = Vector3.Lerp(from, to, eased) + new Vector3(0f, Mathf.Sin(p * Mathf.PI) * arc, 0f);
                // It shrinks to about the size of the button's text while it falls into the bag.
                float endScale = Mathf.Clamp(WorldWidth(bag) * 0.28f / ownWidth, 0.1f, 1f);
                rect.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, eased);
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * Mathf.PI * 2f) * 12f);
                yield return null;
            }
            Destroy(layer.gameObject);

            // Landing: the Seed bag button punches and a "+1" rises from it.
            SfxManager.Play(SfxId.SlotPop);
            var plus = UIFactory.CreateText(_mainRoot, "SeedPlusOne", "+1 seed", 30, VisualDefaults.GoldenColor);
            plus.raycastTarget = false;
            plus.rectTransform.anchorMin = plus.rectTransform.anchorMax = plus.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            plus.rectTransform.sizeDelta = new Vector2(220f, 44f);
            plus.rectTransform.position = WorldCenter(bag);
            var outline = plus.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.075f, 0.129f, 0.18f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);
            plus.rectTransform.SetAsLastSibling();
            var baseScale = bag.localScale;
            var plusStart = plus.rectTransform.position;
            const float PunchDuration = 0.5f;
            t = 0f;
            while (t < PunchDuration)
            {
                t += GameSpeed.AnimationDelta;
                float p = Mathf.Clamp01(t / PunchDuration);
                bag.localScale = baseScale * (1f + 0.16f * Mathf.Sin(Mathf.Min(1f, p / 0.5f) * Mathf.PI));
                plus.rectTransform.position = plusStart + new Vector3(0f, 70f * p * bag.lossyScale.y, 0f);
                var c = plus.color;
                c.a = p < 0.6f ? 1f : 1f - (p - 0.6f) / 0.4f;
                plus.color = c;
                yield return null;
            }
            bag.localScale = baseScale;
            Destroy(plus.gameObject);
        }

        private void OnMasteryOptionChosen(int optionIndex)
        {
            _run.ResolveMasteryChoice(optionIndex);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
        }

        private void OnModifierUpgradeChoiceConfirmed(int slotIndex)
        {
            _run.ResolveModifierUpgradeChoice(slotIndex);
            _shopView.SetSelectionMode(false);
            RefreshAll();
            _shopView.Refresh(_run);
        }

        private void OnRerollRequested()
        {
            if (_run.RerollShop())
            {
                NotePledgeBroken(Pledge.NoReroll, _run.Stats.RerollsUsed == 1);
            }
            _shopView.Refresh(_run);
            _shopView.PlayRerollFlip();
            _hudView.Refresh(_run);
        }

        private void OnLeaveShopRequested()
        {
            if (!_run.LeaveShop())
            {
                return;
            }
            SaveCheckpoint();
            _shopView.HideShopMenuNow();   // the Menu button (sorting 100) would stay visible over the page turn
            // Turn the page (see PageTurn): the round is set up behind it, then revealed.
            PageTurn.Play(this, _mainRoot.GetComponentInParent<Canvas>().rootCanvas.transform, () =>
            {
                _shopView.Hide();
                RefreshAll();
                SetStatusText(GetCurrentRoundStatus());
                _roundBannerView.Play(_run);
                PlayRoundIntro();
                ShowFirstEncounterIntros();
                ShowTargetTipIfNeeded();
                if (_run.CurrentWeather != WeatherId.Clear)
                {
                    _hudView.PulseWeather();
                }
            });
        }
    }
}
