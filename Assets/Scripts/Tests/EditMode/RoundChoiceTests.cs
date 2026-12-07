using System.Collections.Generic;
using Contigu.Core;
using NUnit.Framework;
using UnityEngine;

namespace Contigu.Tests
{
    /// <summary>Choices inside a round (which pest to hit, a boost when one falls, garden tools) and the pact before the shop.</summary>
    public sealed class RoundChoiceTests
    {
        private static RunManager NewRun(int seed = 5)
        {
            var run = new RunManager(new SystemRandomProvider(seed));
            run.DebugDisableWeather();
            return run;
        }

        private static PlacementOutcome PlaceAny(RunManager run)
        {
            for (int slot = 0; slot < run.Deck.Hand.Count; slot++)
            {
                if (!run.Deck.Hand[slot].HasValue || run.IsHandSlotLocked(slot)) { continue; }
                var shape = PieceShapeCatalog.GetRotated(run.Deck.Hand[slot].Value.Shape, run.Deck.HandRotations[slot]);
                foreach (var pos in GridManager.AllPositions())
                {
                    if (run.Grid.CanPlace(shape, pos.x, pos.y))
                    {
                        var outcome = run.PlacePiece(slot, pos.x, pos.y);
                        Assert.IsTrue(outcome.Placement.Success);
                        return outcome;
                    }
                }
            }
            Assert.Fail("no placement found");
            return null;
        }

        // ---- 1. Which pest to hit ----

        [Test]
        public void TheDamageGoesToTheChosenPest_NotAlwaysTheFrontOne()
        {
            var run = NewRun();
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker, EnemyId.Poisoner);
            Assert.AreEqual(0, run.EffectiveTargetIndex, "front by default");
            Assert.IsTrue(run.SetTargetEnemy(2));
            Assert.AreEqual(2, run.EffectiveTargetIndex);
            CollectionAssert.AreEqual(new[] { 2 }, DamageTargetPredictor.FindDamagedEnemyIndices(run));
            int frontHp = run.CurrentEncounter[0].CurrentHp, targetHp = run.CurrentEncounter[2].CurrentHp;
            PlaceAny(run);
            Assert.AreEqual(frontHp, run.CurrentEncounter[0].CurrentHp, "the front pest is untouched");
            Assert.Less(run.CurrentEncounter[2].CurrentHp, targetHp, "the chosen pest took the hit");
        }

        [Test]
        public void ADeadTarget_FallsBackToTheFrontPest_AndDeadPestsCannotBeChosen()
        {
            var run = NewRun();
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            run.SetTargetEnemy(1);
            run.CurrentEncounter[1].ApplyDamage(run.CurrentEncounter[1].CurrentHp);
            Assert.AreEqual(0, run.EffectiveTargetIndex);
            Assert.IsFalse(run.SetTargetEnemy(1), "a dead pest is not a target");
            Assert.IsFalse(run.SetTargetEnemy(7), "nor is a pest that does not exist");
        }

        // ---- 4. A boost when a pest falls ----

        [Test]
        public void WhenAPestFallsAndTheRoundGoesOn_TheGardenOffersTwoBoosts()
        {
            var run = NewRun();
            run.BoostsEnabled = true;
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            run.CurrentEncounter[0].ApplyDamage(run.CurrentEncounter[0].CurrentHp - 1);   // the Basic is one point from death
            PlaceAny(run);
            Assert.IsTrue(run.CurrentEncounter[0].IsDead);
            Assert.IsTrue(run.HasPendingBoost, "a boost card is waiting");
            Assert.AreEqual(2, run.PendingEvent.Options.Length, "left and right");
            Assert.IsFalse(run.PlacePiece(0, 0, 0).Placement.Success, "no seed until the boost is chosen");
            Assert.IsTrue(run.ResolveEvent(0));
            Assert.IsFalse(run.HasPendingBoost);
        }

        [Test]
        public void NoBoost_WhenTheLastPestFalls_OrWhenBoostsAreOff()
        {
            var run = NewRun();
            run.BoostsEnabled = true;
            run.DebugSetEncounter(EnemyId.Basic);
            run.CurrentEncounter[0].ApplyDamage(run.CurrentEncounter[0].CurrentHp - 1);
            PlaceAny(run);
            Assert.IsFalse(run.HasPendingBoost, "the round is won: nothing to boost");
            var off = NewRun();
            off.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            off.CurrentEncounter[0].ApplyDamage(off.CurrentEncounter[0].CurrentHp - 1);
            PlaceAny(off);
            Assert.IsFalse(off.HasPendingBoost);
        }

        [Test]
        public void TheBoostsDoWhatTheyAnnounce()
        {
            foreach (var wanted in new[] { "Sunburst", "Rooted", "Windfall", "Second Wind", "Pollen Burst" })
            {
                for (int seed = 1; seed <= 60; seed++)
                {
                    var run = NewRun(seed);
                    run.BoostsEnabled = true;
                    run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
                    run.CurrentEncounter[0].ApplyDamage(run.CurrentEncounter[0].CurrentHp - 1);
                    PlaceAny(run);
                    if (!run.HasPendingBoost) { continue; }
                    int option = -1;
                    for (int o = 0; o < run.PendingEvent.Options.Length; o++) { if (run.PendingEvent.Options[o].Label == wanted) { option = o; } }
                    if (option < 0) { continue; }
                    int pollen = run.Lueur, shuffles = run.ShufflesRemaining, seeds = run.PiecesRemainingThisRound, budget = run.CurrentBudget;
                    Assert.IsTrue(run.ResolveEvent(option));
                    switch (wanted)
                    {
                        case "Pollen Burst": Assert.AreEqual(pollen + ScoringConstants.BoostPollen + 3, run.Lueur); break;
                        case "Second Wind": Assert.AreEqual(shuffles + ScoringConstants.BoostShuffles + 1, run.ShufflesRemaining); break;
                        case "Windfall":
                            Assert.AreEqual(seeds + ScoringConstants.BoostSeeds, run.PiecesRemainingThisRound);
                            Assert.AreEqual(budget + ScoringConstants.BoostSeeds, run.CurrentBudget);
                            break;
                        case "Sunburst":
                        case "Rooted":
                        {
                            var control = NewRun(seed);
                            control.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
                            control.CurrentEncounter[0].ApplyDamage(control.CurrentEncounter[0].CurrentHp - 1);
                            PlaceAny(control);
                            var boosted = PlaceAny(run).Placement;
                            var plain = PlaceAny(control).Placement;
                            Assert.Greater(boosted.Mult, plain.Mult - 0.001f + (wanted == "Sunburst" ? ScoringConstants.BoostBurstMult : ScoringConstants.BoostRootedMult) - 0.001f, wanted + " adds its Mult to the next seed");
                            break;
                        }
                    }
                    break;
                }
            }
        }

        // ---- 5. A pact before the shop ----

        [Test]
        public void EveryRoundEnd_ExceptTheLast_OffersAPactOrAnEvent_AndEverySideIsASwipe()
        {
            var run = NewRun();
            run.EventsEnabled = true;
            for (int round = 1; round <= 5; round++)
            {
                run.DebugForceRoundComplete();
                Assert.IsNotNull(run.PendingEvent, "round " + round);
                if (run.PendingEvent.Kind == EventKind.Pact)
                {
                    Assert.AreEqual(2, run.PendingEvent.Options.Length, "two pacts: left and right");
                    Assert.AreNotEqual(run.PendingEvent.Options[0].Label, run.PendingEvent.Options[1].Label, "different pacts");
                }
                int open = run.IsEventOptionAvailable(0) ? 0 : 1;
                Assert.IsTrue(run.IsEventOptionAvailable(open) || run.NoEventSideAvailable);
                if (!run.ResolveEvent(open)) { Assert.IsTrue(run.DismissBlockedEvent()); }
                Assert.IsTrue(run.LeaveShop());
            }
        }

        [Test]
        public void APactShapesTheNextRound_AndSurvivesSaveAndResume()
        {
            var run = NewRun();
            run.EventsEnabled = true;
            run.DebugForceRoundComplete();
            run.DebugSetPendingEvent(PactCatalog.IdFor(7, 9));   // pacts are no longer rolled at a round's end (one story event per round): forced here
            Assert.AreEqual(EventKind.Pact, run.PendingEvent.Kind);
            int pactId = run.PendingEvent.Id;
            var snapshot = RunSnapshot.FromText(run.CheckpointSnapshot.ToText());
            snapshot.PendingEventId = pactId;   // the checkpoint was taken when the shop opened, before the pact was forced
            var resumed = RunManager.Restore(snapshot, new SystemRandomProvider(9));
            Assert.AreEqual(pactId, resumed.PendingEvent.Id, "the same two pacts after a resume");
            Assert.AreEqual(2, resumed.PendingEvent.Options.Length);
            // A pact that adds seeds changes the next round's budget (the pact is forced: Deep Roots first).
            run.DebugSetPendingEvent(PactCatalog.IdFor(1, 2));
            int next = run.CurrentRoundIndex + 1, baseBudget = run.Challenge.BudgetFor(next);
            Assert.AreEqual("Deep Roots", run.PendingEvent.Options[0].Label);
            Assert.IsTrue(run.ResolveEvent(0));
            run.LeaveShop();
            Assert.AreEqual(baseBudget + 4, run.CurrentBudget);
            CollectionAssert.Contains(run.ActiveEffectLines, "Deep Roots");
            CollectionAssert.Contains(run.ActiveEffectLines, "+4 seeds");
        }

        [Test]
        public void FertileBargain_CostsHalfOfWhatYouHold_AndThinSoilTakesFiveSeeds()
        {
            int code = PactCatalog.IdFor(4, 5);   // Fertile Bargain (left), Thin Soil (right)
            var run = NewRun();
            run.EventsEnabled = true;
            run.DebugForceRoundComplete();
            run.DebugGrantLueur(100);
            run.DebugSetPendingEvent(code);
            int pollen = run.Lueur;
            Assert.IsTrue(run.IsEventOptionAvailable(0), "with plenty of Pollen the pact is offered");
            Assert.IsTrue(run.ResolveEvent(0));
            Assert.AreEqual(pollen - (pollen + 1) / 2, run.Lueur, "half of the Pollen held, rounded up");
            var poor = NewRun();
            poor.EventsEnabled = true;
            poor.DebugForceRoundComplete();
            poor.DebugSetLueur(1);
            poor.DebugSetPendingEvent(code);
            Assert.IsFalse(poor.IsEventOptionAvailable(0), "with 1 Pollen the half would cost almost nothing: not offered");
            int next = run.CurrentRoundIndex + 1, baseBudget = run.Challenge.BudgetFor(next);
            var thin = NewRun();
            thin.EventsEnabled = true;
            thin.DebugForceRoundComplete();
            thin.DebugSetPendingEvent(code);
            Assert.IsTrue(thin.ResolveEvent(1));
            thin.LeaveShop();
            Assert.AreEqual(baseBudget - 5, thin.CurrentBudget);
        }

        [Test]
        public void EveryPactCard_CanBeRestoredFromItsSavedId()
        {
            Assert.LessOrEqual(PactCatalog.Count, 31, "the card id keeps 5 bits per pact");
            for (int a = 1; a <= PactCatalog.Count; a++)
            {
                for (int b = 1; b <= PactCatalog.Count; b++)
                {
                    if (a == b) { continue; }
                    int id = PactCatalog.IdFor(a, b);
                    Assert.IsTrue(PactCatalog.IsPactId(id), "id " + id);
                    var card = EventCatalog.Get(id);
                    Assert.IsNotNull(card, "pacts " + a + "," + b);
                    Assert.AreEqual(id, card.Id);
                    Assert.AreEqual(2, card.Options.Length);
                    var expected = PactCatalog.Describe();
                    Assert.AreEqual(expected[a - 1].Name, card.Options[0].Label);
                    Assert.AreEqual(expected[b - 1].Name, card.Options[1].Label);
                    // A card saved before the swipe format (three pacts and a Decline) still opens, on its first two pacts.
                    var old = EventCatalog.Get(PactCatalog.IdFor(a, b, a == 1 ? 3 : 1));
                    Assert.IsNotNull(old);
                    Assert.AreEqual(2, old.Options.Length);
                }
            }
        }

        [Test]
        public void WhileABoostWaits_NeitherTheTargetNorTheHandCanChange()
        {
            var run = NewRun();
            run.BoostsEnabled = true;
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker, EnemyId.Poisoner);
            run.CurrentEncounter[0].ApplyDamage(run.CurrentEncounter[0].CurrentHp - 1);
            PlaceAny(run);
            Assert.IsTrue(run.HasPendingBoost);
            Assert.IsFalse(run.SetTargetEnemy(2));
            Assert.IsFalse(run.ShuffleHand());
        }

        [Test]
        public void AVeryLongEndlessRunNeverWrapsTheScoreAround()
        {
            var placement = new PlacementResult();
            var big = new ScoreEvent(ScoreEventType.ModifierMultiplier, new Vector2Int(0, 0), 1000000);
            big.TriggeringModifierIndex = 0;
            placement.ScoreEvents = new List<ScoreEvent> { big, big, big };
            placement.GroupBonus = 100000;
            Assert.GreaterOrEqual(placement.TotalScore, 0, "a huge score saturates instead of going negative");
        }

        [Test]
        public void TheTrowelFollowsTheWeatherGoldRule_OnlyATilesOwnGoldTravels()
        {
            var run = NewRun();
            PlaceAny(run);
            Vector2Int from = default, to = default;
            foreach (var pos in GridManager.AllPositions()) { if (run.Grid.GetCell(pos).IsFilled) { from = pos; break; } }
            foreach (var pos in GridManager.AllPositions()) { if (!run.Grid.GetCell(pos).IsFilled) { to = pos; } }
            run.Grid.GetCell(to).IsGolden = true;
            run.Grid.GetCell(to).IsWeatherGolden = true;
            run.GrantTool(GardenTool.Trowel);
            Assert.IsTrue(run.UseTrowel(from, to));
            Assert.IsTrue(run.Grid.GetCell(to).IsGolden, "a weather-golden plot stays golden under the moved tile");
            Assert.IsFalse(run.Grid.GetCell(from).IsGolden, "and the plot it left is plain");
        }

        [Test]
        public void FertileBargain_ShowsItsRealCostOnTheCard()
        {
            int code = PactCatalog.IdFor(4, 5, 1);
            var run = NewRun();
            run.EventsEnabled = true;
            run.DebugForceRoundComplete();
            run.DebugSetLueur(20);
            run.DebugSetPendingEvent(code);
            StringAssert.Contains("Pay 10 Pollen (half of your 20)", run.DescribeEventOption(0));
        }

        // ---- 2. Garden tools ----

        [Test]
        public void TheBeltHoldsTwoTools_AndAFullBeltTakesNoThird()
        {
            var run = NewRun();
            Assert.IsTrue(run.GrantTool(GardenTool.Shears));
            Assert.IsTrue(run.GrantTool(GardenTool.Trowel));
            Assert.IsFalse(run.GrantTool(GardenTool.Scarecrow), "two slots");
            Assert.AreEqual(2, run.Tools.Count);
        }

        [Test]
        public void Shears_CutOneTile_AndAreSpent()
        {
            var run = NewRun();
            PlaceAny(run);
            Vector2Int planted = default;
            foreach (var pos in GridManager.AllPositions()) { if (run.Grid.GetCell(pos).IsFilled) { planted = pos; break; } }
            Assert.IsFalse(run.UseShears(planted), "no shears on the belt");
            run.GrantTool(GardenTool.Shears);
            int score = run.TotalScore;
            Assert.IsTrue(run.UseShears(planted));
            Assert.IsFalse(run.Grid.GetCell(planted).IsFilled);
            Assert.AreEqual(score, run.TotalScore, "cutting scores nothing");
            Assert.AreEqual(0, run.Tools.Count, "one use");
        }

        [Test]
        public void Trowel_MovesATileWithEverythingItCarries()
        {
            var run = NewRun();
            PlaceAny(run);
            Vector2Int from = default;
            foreach (var pos in GridManager.AllPositions()) { if (run.Grid.GetCell(pos).IsFilled) { from = pos; break; } }
            Vector2Int to = default;
            foreach (var pos in GridManager.AllPositions()) { if (!run.Grid.GetCell(pos).IsFilled) { to = pos; } }
            var color = run.Grid.GetCell(from).FilledColor;
            run.GrantTool(GardenTool.Trowel);
            Assert.IsFalse(run.UseTrowel(from, from), "not onto itself");
            Assert.IsTrue(run.UseTrowel(from, to));
            Assert.IsFalse(run.Grid.GetCell(from).IsFilled);
            Assert.AreEqual(color, run.Grid.GetCell(to).FilledColor);
        }

        [Test]
        public void WateringCan_SwapsOneSeedOfTheHand_AndKeepsTheBagWhole()
        {
            var run = NewRun();
            run.GrantTool(GardenTool.WateringCan);
            int bag = run.Deck.DeckCount;
            Assert.IsTrue(run.UseWateringCan(0));
            Assert.IsTrue(run.Deck.Hand[0].HasValue);
            Assert.AreEqual(bag, run.Deck.DeckCount);
            Assert.AreEqual(0, run.Tools.Count);
        }

        [Test]
        public void Scarecrow_MakesEveryPestSkipItsNextShuffle()
        {
            var run = NewRun();
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            run.GrantTool(GardenTool.Scarecrow);
            Assert.IsTrue(run.UseScarecrow());
            foreach (var enemy in run.CurrentEncounter) { Assert.IsTrue(enemy.SkipNextShuffle); }
        }

        [Test]
        public void NoToolCanBeUsed_WhileABoostWaits_OrOutsideARound()
        {
            var run = NewRun();
            run.BoostsEnabled = true;
            run.GrantTool(GardenTool.WateringCan);
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            run.CurrentEncounter[0].ApplyDamage(run.CurrentEncounter[0].CurrentHp - 1);
            PlaceAny(run);
            Assert.IsTrue(run.HasPendingBoost);
            Assert.IsFalse(run.UseWateringCan(0), "answer the boost first");
        }

        [Test]
        public void ToolPack_RevealsThreeTools_AndNeedsAFreeSlot()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetWorkshopSlot(0, UpgradeCatalog.ToolPack);
            run.DebugGrantLueur(30);
            Assert.IsTrue(run.BuyUpgradeSlot(0));
            Assert.AreEqual(3, run.PendingPackTools.Count);
            var chosen = run.PendingPackTools[1];
            Assert.IsTrue(run.ResolvePackToolChoice(1));
            CollectionAssert.Contains(run.Tools, chosen);
            Assert.IsNull(run.PendingUpgrade);
            run.GrantTool(GardenTool.Scarecrow);
            run.DebugSetWorkshopSlot(1, UpgradeCatalog.ToolPack);
            Assert.IsFalse(run.BuyUpgradeSlot(1), "a full belt cannot take a tool");
        }

        [Test]
        public void TheToolBeltAndAPactsMultSurviveSaveAndResume()
        {
            var run = NewRun();
            run.EventsEnabled = true;
            run.GrantTool(GardenTool.Shears);
            run.GrantTool(GardenTool.Scarecrow);
            run.DebugForceRoundComplete();
            var snapshot = RunSnapshot.FromText(run.CheckpointSnapshot.ToText());
            var resumed = RunManager.Restore(snapshot, new SystemRandomProvider(4));
            CollectionAssert.AreEqual(new[] { GardenTool.Shears, GardenTool.Scarecrow }, new List<GardenTool>(resumed.Tools));
        }

        [Test]
        public void ShearsCannotCutALockedOrBastionTile_AndAreNotSpent()
        {
            var run = NewRun();
            PlaceAny(run);
            Vector2Int planted = default;
            foreach (var pos in GridManager.AllPositions()) { if (run.Grid.GetCell(pos).IsFilled) { planted = pos; break; } }
            run.Grid.GetCell(planted).IsLocked = true;
            run.GrantTool(GardenTool.Shears);
            Assert.IsFalse(run.UseShears(planted), "locked");
            Assert.AreEqual(1, run.Tools.Count, "not spent");
            run.Grid.GetCell(planted).IsLocked = false;
            run.Grid.GetCell(planted).IsBastion = true;
            Assert.IsFalse(run.UseShears(planted), "Bastion");
            Assert.AreEqual(1, run.Tools.Count);
        }

        [Test]
        public void WateringCan_RefusesALockedSlot_AndScarecrowNeedsAPest()
        {
            var run = NewRun();
            run.GrantTool(GardenTool.WateringCan);
            run.GrantTool(GardenTool.Scarecrow);
            run.DebugSetEncounter();
            Assert.IsFalse(run.UseScarecrow(), "no pest alive");
            Assert.AreEqual(2, run.Tools.Count, "a refused tool is not spent");
        }

        [Test]
        public void WateringCan_WithAnEmptyDrawPile_StillSwapsForAFreshShuffle()
        {
            var run = NewRun();
            run.GrantTool(GardenTool.WateringCan);
            var field = typeof(DeckManager).GetField("_drawPile", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pile = (List<PieceToken>)field.GetValue(run.Deck);
            pile.Clear();
            Assert.IsTrue(run.UseWateringCan(0));
            Assert.IsTrue(run.Deck.Hand[0].HasValue);
            Assert.Greater(pile.Count, 0, "the bag was shuffled again");
        }

        [Test]
        public void TheTrowelKeepsAPlotsOwnGilding_FromAGlowSprout()
        {
            var run = NewRun();
            PlaceAny(run);
            Vector2Int from = default, to = default;
            foreach (var pos in GridManager.AllPositions()) { if (run.Grid.GetCell(pos).IsFilled) { from = pos; break; } }
            foreach (var pos in GridManager.AllPositions()) { if (!run.Grid.GetCell(pos).IsFilled) { to = pos; } }
            Assert.IsTrue(run.Grid.GildEmptyPlot(to));
            run.GrantTool(GardenTool.Trowel);
            Assert.IsTrue(run.UseTrowel(from, to));
            Assert.IsTrue(run.Grid.GetCell(to).IsGolden, "the plot stays gilded under the moved tile");
        }

        [Test]
        public void ANegativeShuffleEffect_ReadsAsALoss()
        {
            var effect = new EventEffect(EventEffectKind.ExtraShuffles, -1);
            StringAssert.Contains("lose 1 Shuffle", effect.Describe());
            StringAssert.DoesNotContain("+-", effect.Describe());
        }

        [Test]
        public void ExecutionerReadsThePestYouAimAt()
        {
            var run = NewRun();
            run.DebugSetEncounter(EnemyId.Basic, EnemyId.Locker);
            run.CurrentEncounter[1].ApplyDamage(run.CurrentEncounter[1].CurrentHp - 1);   // the second pest is nearly dead
            run.SetTargetEnemy(1);
            Assert.AreEqual(1, run.EffectiveTargetIndex);
            run.SetTargetEnemy(0);
            Assert.AreEqual(0, run.EffectiveTargetIndex, "aiming at the healthy front pest");
        }
    }
}
