using System.Collections.Generic;
using Contigu.Core;
using NUnit.Framework;

namespace Contigu.Tests
{
    /// <summary>The Workshop that replaced the Casino: packs, Compost and Forge.</summary>
    public sealed class WorkshopTests
    {
        private static RunManager ShopRun(int seed = 4)
        {
            var run = new RunManager(new SystemRandomProvider(seed));
            run.DebugDisableWeather();
            run.DebugForceRoundComplete();
            Assert.AreEqual(RunState.AwaitingShop, run.State);
            run.DebugGrantLueur(1000);
            return run;
        }

        [Test]
        public void TheWorkshop_HoldsTwoDifferentPacks_Compost_AndTheForge()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var run = ShopRun(seed);
                var slots = run.ShopUpgradeSlots;
                Assert.AreEqual(4, slots.Count);
                Assert.IsTrue(System.Array.IndexOf(UpgradeCatalog.WorkshopPacks, slots[0].HiddenUpgrade) >= 0 || slots[0].HiddenUpgrade.Id == UpgradeId.WildPack);
                Assert.IsTrue(System.Array.IndexOf(UpgradeCatalog.WorkshopPacks, slots[1].HiddenUpgrade) >= 0 || slots[1].HiddenUpgrade.Id == UpgradeId.WildPack);
                Assert.AreNotSame(slots[0].HiddenUpgrade, slots[1].HiddenUpgrade);
                Assert.AreEqual(UpgradeId.Compost, slots[2].HiddenUpgrade.Id);
                Assert.AreEqual(UpgradeId.Forge, slots[3].HiddenUpgrade.Id);
            }
        }

        [Test]
        public void SeedPack_OffersThreeUpgradedSeeds_AndKeepsTheChosenOne()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.SeedPack);
            int before = run.Deck.DeckCount;
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(3, run.PendingUpgradePieceCandidates.Count);
            foreach (var token in run.PendingUpgradePieceCandidates)
            {
                Assert.IsTrue(token.Trait.HasValue);
            }
            Assert.IsTrue(run.ResolveUpgradePieceChoice(1));
            Assert.AreEqual(before + 1, run.Deck.DeckCount);
            Assert.IsNull(run.PendingUpgrade);
        }

        [Test]
        public void WildPack_OffersThreeWildSeeds_EachWithARegularUpgrade()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.WildPack);
            int before = run.Deck.DeckCount;
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(3, run.PendingUpgradePieceCandidates.Count);
            foreach (var token in run.PendingUpgradePieceCandidates)
            {
                Assert.AreEqual(PieceColor.Joker, token.Color);
                Assert.AreEqual(1, token.TraitCount);
                Assert.IsFalse(PieceTrait.IsIncompatibleWithJoker(token.Trait.Value.Kind), "a Wild Seed never carries an upgrade a Joker cannot use");
            }
            Assert.IsTrue(run.ResolveUpgradePieceChoice(2));
            Assert.AreEqual(before + 1, run.Deck.DeckCount);
            Assert.IsNull(run.PendingUpgrade);
        }

        [Test]
        public void WildSeeds_ComeFromTheSeedPackAboutOneTimeInEight_AndTheWildPackStaysRare()
        {
            var run = ShopRun();
            int total = 0;
            int wild = 0;
            for (int roll = 0; roll < 800; roll++)
            {
                foreach (var token in run.Upgrades.GetCandidatePiecesFor(UpgradeCatalog.SeedPack))
                {
                    total++;
                    if (token.Color == PieceColor.Joker) { wild++; }
                }
            }
            Assert.That(wild / (float)total, Is.InRange(0.09f, 0.15f));

            int visits = 0;
            int withWildPack = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                visits++;
                var slots = ShopRun(seed * 7919).ShopUpgradeSlots;
                int count = (slots[0].HiddenUpgrade.Id == UpgradeId.WildPack ? 1 : 0) + (slots[1].HiddenUpgrade.Id == UpgradeId.WildPack ? 1 : 0);
                Assert.LessOrEqual(count, 1, "never two Wild Packs");
                withWildPack += count;
            }
            Assert.That(withWildPack / (float)visits, Is.InRange(0.06f, 0.18f));
        }

        [Test]
        public void SproutPack_RevealsFiveUpgrades_ThenTheSeedToEnchant()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.SproutPack);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(EconomyConstants.SproutPackChoiceCount, run.PendingPackUpgrades.Count);
            var chosen = run.PendingPackUpgrades[2];
            Assert.IsFalse(run.ResolvePackUpgradeChoice(EconomyConstants.SproutPackChoiceCount));
            Assert.IsTrue(run.ResolvePackUpgradeChoice(2));
            Assert.AreSame(chosen, run.PendingUpgrade);
            Assert.Greater(run.PendingUpgradeTileCandidates.Count, 0);
            Assert.IsTrue(run.ResolveUpgradeTileChoice(new List<int> { run.PendingUpgradeTileCandidates[0] }));
            Assert.IsNull(run.PendingUpgrade);
        }

        [Test]
        public void FertilizerPack_RevealsThreeFertilizers_AndGivesTheChosenOneForFree()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.FertilizerPack);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(3, run.PendingPackModifiers.Count);
            var chosen = run.PendingPackModifiers[1];
            int pollen = run.Lueur;
            Assert.IsTrue(run.ResolvePackModifierChoice(1));
            CollectionAssert.Contains(run.ActiveModifiers, chosen);
            Assert.AreEqual(pollen, run.Lueur, "taking the fertilizer costs nothing more");
            Assert.IsNull(run.PendingUpgrade);
        }

        [Test]
        public void SkippingAPack_LeavesNothingPending_AndRefundsNothing()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.FertilizerPack);
            int pollen = run.Lueur;
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            int afterBuy = run.Lueur;
            Assert.Less(afterBuy, pollen);
            Assert.IsTrue(run.SkipPack());
            Assert.IsNull(run.PendingUpgrade);
            Assert.AreEqual(afterBuy, run.Lueur);
            Assert.AreEqual(0, run.ActiveModifiers.Count);
        }

        [Test]
        public void SeedPackSeeds_SometimesCarryMoreThanOneUpgrade_ButMostlyJustOne()
        {
            var run = ShopRun();
            int total = 0;
            int multi = 0;
            for (int roll = 0; roll < 600; roll++)
            {
                foreach (var token in run.Upgrades.GetCandidatePiecesFor(UpgradeCatalog.SeedPack))
                {
                    total++;
                    Assert.GreaterOrEqual(token.TraitCount, 1);
                    if (token.TraitCount > 1)
                    {
                        multi++;
                        var cells = new System.Collections.Generic.HashSet<int>();
                        foreach (var trait in token.Traits)
                        {
                            Assert.IsTrue(cells.Add(trait.LocalCellIndex), "extra upgrades sit on other tiles");
                        }
                    }
                }
            }
            Assert.Greater(multi, 0, "a few seeds carry two upgrades");
            Assert.Less(multi, total / 3, "but most carry only one");
        }

        [Test]
        public void BlisterSlots_AreAFertilizerAboutTwoTimesOutOfThree()
        {
            int total = 0;
            int fertilizers = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var run = ShopRun(seed);
                foreach (var slot in run.ShopBlisterSlots)
                {
                    total++;
                    if (slot.Kind == ShopSlotKind.Modifier)
                    {
                        fertilizers++;
                    }
                }
            }
            double share = fertilizers / (double)total;
            TestContext.WriteLine("Blister fertilizer share: " + share.ToString("0.00"));
            Assert.Greater(share, 0.55, "fertilizers are the most common Blister item");
            Assert.Less(share, 0.80, "but upgrades still show up");
        }

        [Test]
        public void AbandonPending_ClosesAnyChoice_WithoutRefund()
        {
            var run = ShopRun();
            Assert.IsFalse(run.AbandonPending());
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.SeedPack);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.IsNotNull(run.PendingUpgrade);
            Assert.Greater(run.PendingUpgradePieceCandidates.Count, 0);
            int afterBuy = run.Lueur;
            Assert.IsTrue(run.AbandonPending());
            Assert.IsNull(run.PendingUpgrade);
            Assert.AreEqual(0, run.PendingUpgradePieceCandidates.Count);
            Assert.AreEqual(afterBuy, run.Lueur);
        }

        [Test]
        public void FertilizerPack_CanBeOpenedWithAFullGarden_ButNothingIsTakenUntilOneIsSold()
        {
            var run = ShopRun();
            for (int i = 0; i < ModifierCatalog.All.Length && run.ActiveModifiers.Count < EconomyConstants.MaxActiveModifiers; i++)
            {
                run.DebugGrantModifier(ModifierCatalog.All[i].Id);
            }
            Assert.AreEqual(EconomyConstants.MaxActiveModifiers, run.ActiveModifiers.Count);
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.FertilizerPack);
            Assert.IsTrue(run.BuyUpgradeSlot(0), "the pack opens even with every slot full");
            Assert.AreEqual(3, run.PendingPackModifiers.Count);
            var chosen = run.PendingPackModifiers[0];
            Assert.IsFalse(run.ResolvePackModifierChoice(0), "no free slot: nothing is taken");
            Assert.IsNotNull(run.PendingUpgrade, "and the pack stays open");
            Assert.AreEqual(3, run.PendingPackModifiers.Count);
            Assert.IsTrue(run.SellModifier(0, out _));
            Assert.IsTrue(run.ResolvePackModifierChoice(0), "after a sale the choice goes through");
            CollectionAssert.Contains(run.ActiveModifiers, chosen);
            Assert.AreEqual(EconomyConstants.MaxActiveModifiers, run.ActiveModifiers.Count);
            Assert.IsNull(run.PendingUpgrade);
        }

        [Test]
        public void MasteryPack_OffersThreeDistinctMasteries_AndLevelsTheChosenOne()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.MasteryPack);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(3, run.PendingMasteryOptions.Count);
            var option = run.PendingMasteryOptions[0];
            Assert.IsTrue(run.ResolveMasteryChoice(0));
            if (option.Shape.HasValue)
            {
                Assert.AreEqual(1 + option.Gain, run.GetShapeMasteryLevel(option.Shape.Value));
            }
            else
            {
                Assert.AreEqual(1 + option.Gain, run.GetColorMasteryLevel(option.Color.Value));
            }
        }

        [Test]
        public void Compost_RemovesTheChosenSeed_AndStaysOnTheShelfAfterAReroll()
        {
            var run = ShopRun();
            int before = run.Deck.DeckCount;
            Assert.IsTrue(run.BuyUpgradeSlot(2));
            Assert.Greater(run.PendingUpgradeTileCandidates.Count, 0);
            Assert.IsTrue(run.ResolveCompostChoice(run.PendingUpgradeTileCandidates[0]));
            Assert.AreEqual(before - 1, run.Deck.DeckCount);

            var compostSlot = run.ShopUpgradeSlots[2];
            Assert.IsTrue(run.RerollShop());
            Assert.IsFalse(run.ShopUpgradeSlots[2].Purchased, "the Compost is never sold out");
            Assert.AreSame(compostSlot, run.ShopUpgradeSlots[2], "the reroll leaves the Workshop alone");
        }

        [Test]
        public void WorkshopItems_AreNeverSoldOut_EachPurchaseOnlyMakesTheNextOneDearer()
        {
            var run = ShopRun();
            int first = run.GetUpgradeSlotPrice(0);

            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.IsTrue(run.AbandonPending());

            Assert.IsFalse(run.ShopUpgradeSlots[0].Purchased, "no 'sold' on a Workshop item");
            int second = run.GetUpgradeSlotPrice(0);
            Assert.Greater(second, first, "buying it again costs more");
            Assert.IsTrue(run.BuyUpgradeSlot(0), "and it can be bought again");
        }

        [Test]
        public void Compost_RemovesExactlyTheChosenSeed_EvenAnUpgradedOne()
        {
            var run = ShopRun();
            run.Deck.TagSpecificTokens(new[] { 0 }, PieceTraitKind.Golden, new SystemRandomProvider(1));
            Assert.IsTrue(run.BuyUpgradeSlot(2));
            var candidates = run.PendingUpgradeTileCandidates;
            int upgradedBefore = 0;
            foreach (var token in run.Deck.Deck) { if (token.Trait.HasValue) { upgradedBefore++; } }
            int pick = candidates[0];
            bool pickedUpgraded = run.Deck.Deck[pick].Trait.HasValue;
            Assert.IsTrue(run.ResolveCompostChoice(pick));
            int upgradedAfter = 0;
            foreach (var token in run.Deck.Deck) { if (token.Trait.HasValue) { upgradedAfter++; } }
            Assert.AreEqual(pickedUpgraded ? upgradedBefore - 1 : upgradedBefore, upgradedAfter);
        }

        [Test]
        public void Compost_SkippedPurchase_StillRaisesItsPriceWithinTheVisit()
        {
            var run = ShopRun();
            int first = run.GetUpgradeSlotPrice(2);
            Assert.IsTrue(run.BuyUpgradeSlot(2));
            Assert.IsTrue(run.AbandonPending());
            Assert.Greater(run.GetUpgradeSlotPrice(2), first, "skipping counts as using it: the next Compost is dearer in the same visit");
        }

        [Test]
        public void Compost_PriceGrowsWithUseWithinAVisit_ButResetsEachRound()
        {
            var run = ShopRun();
            int first = run.GetUpgradeSlotPrice(2);
            Assert.IsTrue(run.BuyUpgradeSlot(2));
            run.ResolveCompostChoice(run.PendingUpgradeTileCandidates[0]);
            Assert.AreEqual(EconomyConstants.CompostBasePrice, first);
            Assert.Greater(run.GetUpgradeSlotPrice(2), first, "dearer within the same visit");
            run.DebugForceRoundComplete();
            Assert.IsTrue(run.LeaveShop());
            run.DebugForceRoundComplete();
            Assert.AreEqual(EconomyConstants.CompostBasePrice, run.GetUpgradeSlotPrice(2), "a new visit starts again at the base price");
        }

        [Test]
        public void PrismSprout_IsNeverOfferedWithOnlyTwoSeedColors()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var run = new RunManager(new SystemRandomProvider(seed), ChallengeCatalog.Orchard);
                run.DebugDisableWeather();
                run.DebugForceRoundComplete();
                foreach (var slot in run.ShopBlisterSlots) { AssertNotPrism(slot); }
                foreach (var slot in run.ShopUpgradeSlots) { AssertNotPrism(slot); }
                run.DebugGrantLueur(500);
                if (run.BuyUpgradeSlot(0) && run.PendingPackUpgrades.Count > 0)
                {
                    foreach (var up in run.PendingPackUpgrades) { Assert.AreNotEqual(UpgradeId.PrismTile, up.Id); }
                }
            }
        }

        private static void AssertNotPrism(ShopSlot slot)
        {
            if (slot == null || slot.Kind != ShopSlotKind.Upgrade) { return; }
            Assert.AreNotEqual(UpgradeId.PrismTile, slot.HiddenUpgrade.Id);
        }

        [Test]
        public void Mimic_IsNeverHandedOutAsAHeldFertilizer()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                var run = new RunManager(new SystemRandomProvider(seed));
                run.DebugDisableWeather();
                run.DebugForceRoundComplete();
                run.DebugTriggerRandomModifierGrant();
                foreach (var id in run.ActiveModifiers) { Assert.AreNotEqual(ModifierId.Copieur, id); }
            }
        }

        [Test]
        public void EveryRoundStartsWithAFreshFullHand()
        {
            var run = new RunManager(new SystemRandomProvider(4));
            run.DebugDisableWeather();
            for (int i = 0; i < run.Deck.Hand.Count; i++)
            {
                if (run.Deck.Hand[i].HasValue)
                {
                    var anchor = FirstFreeAnchor(run, i);
                    run.PlacePiece(i, anchor.x, anchor.y);
                    break;
                }
            }
            int leftOver = 0;
            for (int i = 0; i < run.Deck.Hand.Count; i++) { if (run.Deck.Hand[i].HasValue) { leftOver++; } }
            Assert.Greater(leftOver, 0, "The test needs seeds left over from the first round");
            run.DebugForceRoundComplete();
            Assert.IsTrue(run.LeaveShop());
            for (int i = 0; i < run.Deck.Hand.Count; i++)
            {
                Assert.IsTrue(run.Deck.Hand[i].HasValue, "Slot " + i + " should be dealt at the start of round 2");
            }
        }

        private static UnityEngine.Vector2Int FirstFreeAnchor(RunManager run, int slot)
        {
            var shape = PieceShapeCatalog.GetRotated(run.Deck.Hand[slot].Value.Shape, run.Deck.HandRotations[slot]);
            foreach (var pos in GridManager.AllPositions())
            {
                if (run.Grid.CanPlace(shape, pos.x, pos.y)) { return pos; }
            }
            return new UnityEngine.Vector2Int(0, 0);
        }

        [Test]
        public void Forge_OffersThreeUpgrades_ThenAnyOfManySeeds()
        {
            var run = ShopRun();
            run.DebugSetWorkshopSlot(3, UpgradeCatalog.Forge);
            Assert.IsTrue(run.BuyUpgradeSlot(3));
            Assert.AreEqual(UpgradeId.Forge, run.PendingUpgrade.Id);
            Assert.AreEqual(EconomyConstants.ForgeChoiceCount, run.PendingPackUpgrades.Count);
            Assert.AreEqual(run.PendingPackUpgrades.Count, new HashSet<UpgradeDefinition>(run.PendingPackUpgrades).Count, "no upgrade twice");
            foreach (var offer in run.PendingPackUpgrades) { Assert.IsTrue(UpgradeSystem.TraitKindFor(offer.Id).HasValue, "the Forge only offers real tile upgrades"); }

            var chosen = run.PendingPackUpgrades[1];
            Assert.IsTrue(run.ResolvePackUpgradeChoice(1));
            Assert.AreSame(chosen, run.PendingUpgrade);
            Assert.GreaterOrEqual(run.PendingUpgradeTileCandidates.Count, EconomyConstants.ShopTileCandidateCount, "a much wider choice than a normal Sprout Upgrade");
            int target = run.PendingUpgradeTileCandidates[0];
            Assert.IsTrue(run.ResolveUpgradeTileChoice(new List<int> { target }));
            Assert.IsTrue(run.Deck.Deck[target].Trait.HasValue);
        }

        private static void SetToken(RunManager run, int index, PieceToken token)
        {
            var list = new List<PieceToken>(run.Deck.Deck);
            list[index] = token;
            run.Deck.RestoreDeck(list);
        }

        [Test]
        public void Transplant_MovesAnUpgradeFromOneSeedToAnother()
        {
            var run = ShopRun(8);
            int source = -1;
            for (int i = 0; i < run.Deck.Deck.Count && source < 0; i++) { if (!run.Deck.Deck[i].Trait.HasValue && run.Deck.Deck[i].Color != PieceColor.Joker) { source = i; } }
            var shape = run.Deck.Deck[source].Shape;
            SetToken(run, source, run.Deck.Deck[source].WithTrait(new PieceTrait(PieceTraitKind.Corner, 0)));
            int traitsBefore = 0;
            foreach (var token in run.Deck.Deck) { traitsBefore += token.TraitCount; }

            run.DebugSetWorkshopSlot(0, UpgradeCatalog.Transplant);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(UpgradeId.Transplant, run.PendingUpgrade.Id);
            int entry = -1;
            for (int i = 0; i < run.PendingTransplantSources.Count; i++) { if (run.PendingTransplantSources[i].DeckIndex == source) { entry = i; } }
            Assert.GreaterOrEqual(entry, 0, "the seed carrying the upgrade is offered");

            Assert.IsTrue(run.ResolveTransplantSource(entry));
            Assert.IsTrue(run.PendingTransplantChosen.HasValue);
            Assert.Greater(run.PendingUpgradeTileCandidates.Count, 0);
            int target = run.PendingUpgradeTileCandidates[0];
            Assert.AreNotEqual(source, target);
            Assert.IsFalse(run.ResolveTransplantTarget(source), "only an offered receiver is accepted");
            Assert.IsTrue(run.ResolveTransplantTarget(target));

            Assert.IsNull(run.PendingUpgrade);
            Assert.IsFalse(run.Deck.Deck[source].Trait.HasValue, "the upgrade left its seed");
            bool arrived = false;
            foreach (var trait in run.Deck.Deck[target].Traits) { arrived |= trait.Kind == PieceTraitKind.Corner; }
            Assert.IsTrue(arrived, "the Corner upgrade is now on the receiving seed");
            int traitsAfter = 0;
            foreach (var token in run.Deck.Deck) { traitsAfter += token.TraitCount; }
            Assert.AreEqual(traitsBefore, traitsAfter, "moved, not duplicated or lost");
        }

        [Test]
        public void Transplant_IsNotOffered_WhenNoSeedCarriesAMovableUpgrade()
        {
            var run = ShopRun(9);
            for (int i = 0; i < run.Deck.Deck.Count; i++) { SetToken(run, i, new PieceToken(run.Deck.Deck[i].Shape, run.Deck.Deck[i].Color)); }
            Assert.IsFalse(run.HasTransplantableUpgrade());
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.Transplant);
            Assert.IsFalse(run.BuyUpgradeSlot(0), "nothing to move: the purchase is refused");
        }

        [Test]
        public void Transplant_NeverPutsARecoloringUpgradeOnAJoker()
        {
            var run = ShopRun(10);
            run.Deck.AddPreparedToken(new PieceToken(ShapeId.Single, PieceColor.Joker));
            run.Deck.AddPreparedToken(new PieceToken(ShapeId.Single, PieceColor.Coral, new PieceTrait(PieceTraitKind.Dominant, 0)));
            int joker = run.Deck.Deck.Count - 2;
            int dominant = run.Deck.Deck.Count - 1;
            Assert.IsFalse(run.Deck.TransplantTrait(dominant, 0, joker), "a Joker cannot recolor itself for good");
            run.Deck.AddPreparedToken(new PieceToken(ShapeId.Single, PieceColor.Coral, new PieceTrait(PieceTraitKind.Pip, 0)));
            int pip = run.Deck.Deck.Count - 1;
            Assert.IsTrue(run.Deck.TransplantTrait(pip, 0, joker), "any other upgrade can move onto a Joker");
        }

        [Test]
        public void Transplant_Skipped_LeavesTheBagAsItWas()
        {
            var run = ShopRun(11);
            SetToken(run, 0, run.Deck.Deck[0].WithTrait(new PieceTrait(PieceTraitKind.Corner, 0)));
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.Transplant);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.IsTrue(run.AbandonPending());
            Assert.IsNull(run.PendingUpgrade);
            Assert.AreEqual(0, run.PendingTransplantSources.Count);
            Assert.IsFalse(run.PendingTransplantChosen.HasValue);
        }
    }
}
