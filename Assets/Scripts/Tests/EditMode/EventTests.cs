using System.Collections.Generic;
using Contigu.Core;
using NUnit.Framework;

namespace Contigu.Tests
{
    /// <summary>"Something happens": when events come, what they show, and what every effect really does.</summary>
    public sealed class EventTests
    {
        private static RunManager NewRun(int seed = 5)
        {
            var run = new RunManager(new SystemRandomProvider(seed));
            run.DebugDisableWeather();
            run.EventsEnabled = true;
            return run;
        }

        /// <summary>Answers the pending card the way a player would: any side that is open, or lets a card nobody can answer pass.</summary>
        private static void Answer(RunManager run)
        {
            for (int o = 0; o < run.PendingEvent.Options.Length; o++)
            {
                if (run.IsEventOptionAvailable(o)) { Assert.IsTrue(run.ResolveEvent(o)); return; }
            }
            Assert.IsTrue(run.DismissBlockedEvent());
        }

        private static void ClearRoundAndLeaveShop(RunManager run, bool resolveEvent = true)
        {
            run.DebugForceRoundComplete();
            Assert.AreEqual(RunState.AwaitingShop, run.State);
            if (resolveEvent && run.PendingEvent != null)
            {
                Answer(run);
            }
            Assert.IsTrue(run.LeaveShop());
        }

        [Test]
        public void EventsComeAfterEveryThirdRound_AndTheShopWaitsForThem()
        {
            var run = NewRun();
            for (int round = 1; round <= 5; round++)
            {
                run.DebugForceRoundComplete();
                // Every shop opens on a card: a story event every third round, a pact on the others.
                Assert.IsNotNull(run.PendingEvent, "round " + round);
                Assert.AreEqual(round % RunConfig.EventRoundInterval == 0 ? EventKind.Event : EventKind.Pact, run.PendingEvent.Kind, "round " + round);
                if (run.PendingEvent != null)
                {
                    Assert.IsFalse(run.LeaveShop(), "the shop is locked until the event is resolved");
                    Assert.IsFalse(run.RerollShop());
                    Answer(run);
                    Assert.IsNull(run.PendingEvent);
                }
                Assert.IsTrue(run.LeaveShop());
            }
        }

        [Test]
        public void EveryCard_IsAReignStyleChoice_TwoSidesEachWithAPlusAndAMinus_AndNoLuck()
        {
            var ids = new HashSet<int>();
            var cards = new List<EventDefinition>(EventCatalog.All);
            for (int a = 1; a <= PactCatalog.Count; a++)
            {
                for (int b = 1; b <= PactCatalog.Count; b++) { if (a != b) { cards.Add(EventCatalog.Get(PactCatalog.IdFor(a, b))); } }
            }
            var boostRng = new SystemRandomProvider(5);
            for (int n = 0; n < 60; n++) { cards.Add(BoostCatalog.BuildOffer(boostRng, n % 2 == 0)); }
            foreach (var e in cards)
            {
                if (e.Kind == EventKind.Event) { Assert.IsTrue(ids.Add(e.Id), "unique id " + e.Id); }
                Assert.IsFalse(string.IsNullOrEmpty(e.Title + e.Story));
                Assert.AreEqual(2, e.Options.Length, e.Title + ": a left and a right");
                foreach (var o in e.Options)
                {
                    Assert.AreEqual(1, o.Outcomes.Length, e.Title + "/" + o.Label + ": no luck, what you read is what you get");
                    bool plus = false, minus = false;
                    foreach (var effect in o.Outcomes[0].Effects)
                    {
                        if (effect.IsGain) { plus = true; } else { minus = true; }
                    }
                    Assert.IsTrue(plus && minus, e.Title + "/" + o.Label + ": one plus and one minus at least");
                }
            }
            Assert.AreEqual(24, EventCatalog.All.Length);
        }

        [Test]
        public void ThePactOffer_NeverPutsTwoPollenPricedPactsOnOneCard()
        {
            var rng = new SystemRandomProvider(3);
            for (int n = 0; n < 400; n++)
            {
                var card = PactCatalog.BuildOffer(rng);
                Assert.AreNotEqual(card.Options[0].Label, card.Options[1].Label);
                Assert.IsFalse(card.Options[0].RequiredPollen > 0 && card.Options[1].RequiredPollen > 0, card.Options[0].Label + " / " + card.Options[1].Label);
            }
        }

        [Test]
        public void ACardNobodyCanAnswer_CanBeDismissed_AndAnOpenOneCannot()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetPendingEvent(PactCatalog.IdFor(11, 13));   // Grafting (8 Pollen) and Rented Land (10 Pollen): both closed without Pollen
            run.DebugSetLueur(0);
            Assert.IsTrue(run.NoEventSideAvailable);
            Assert.IsTrue(run.DismissBlockedEvent());
            Assert.IsNull(run.PendingEvent);
            run.DebugSetPendingEvent(PactCatalog.IdFor(1, 2));
            Assert.IsFalse(run.NoEventSideAvailable);
            Assert.IsFalse(run.DismissBlockedEvent(), "a side is open: pick one");
        }

        [Test]
        public void EachSideListsItsEffects_PlusFirstOrMinus_WithTheRealPriceOfHalfYourPollen()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetLueur(9);
            run.DebugSetPendingEvent(PactCatalog.IdFor(4, 5));   // Fertile Bargain, Thin Soil
            var lines = run.EventOptionLines(0);
            Assert.AreEqual(2, lines.Count);
            StringAssert.Contains("5 Pollen (half of your 9)", lines[0].Text);
            Assert.IsFalse(lines[0].IsGain);
            Assert.IsTrue(lines[1].IsGain);
        }

        [Test]
        public void TheDescriptionStatesEveryChanceAndEffect()
        {
            var option = new EventOption("Test", 0,
                new EventOutcome(1, new EventEffect(EventEffectKind.LevelUpFertilizer)),
                new EventOutcome(3, new EventEffect(EventEffectKind.Pollen, -6)));
            Assert.AreEqual("25%: a random fertilizer gains a level   |   75%: lose 6 Pollen", option.Describe());
            Assert.AreEqual("Gain 14 Pollen, lose a random fertilizer", new EventOption("T", 0, new EventOutcome(1, new EventEffect(EventEffectKind.Pollen, 14), new EventEffect(EventEffectKind.LoseFertilizer))).Describe());
        }

        [Test]
        public void SwappingAFertilizer_LosesOneAndGainsOne()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugGrantModifier(ModifierId.Macon);
            run.DebugSetLueur(10);
            run.DebugSetPendingEvent(6);           // A Crow's Bargain: swap a fertilizer
            int before = run.ActiveModifiers.Count;
            Assert.IsTrue(run.ResolveEvent(1));
            Assert.AreEqual(before, run.ActiveModifiers.Count, "one lost, one gained");
        }

        [Test]
        public void AnOptionYouCannotPayForIsUnavailable_ButTheOtherSideStaysOpen()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetLueur(3);
            run.DebugSetPendingEvent(1);
            Assert.IsFalse(run.IsEventOptionAvailable(0), "8 Pollen needed");
            Assert.IsFalse(run.ResolveEvent(0));
            Assert.IsNotNull(run.PendingEvent, "an unavailable choice resolves nothing");
            Assert.IsTrue(run.IsEventOptionAvailable(1), "selling a spare seed asks for no Pollen");
        }

        [Test]
        public void NextRoundEffects_ApplyToThatRoundOnly()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetPendingEvent(8);           // The Old Well, "Drink": +3 seeds, enemies 10% tougher
            int nextIndex = run.CurrentRoundIndex + 1;
            int baseBudget = run.Challenge.BudgetFor(nextIndex);
            Assert.IsTrue(run.ResolveEvent(1));
            run.LeaveShop();
            Assert.AreNotEqual(baseBudget, run.CurrentBudget, "the next round's seeds changed");
            Assert.AreEqual(run.CurrentBudget, run.PiecesRemainingThisRound);
            run.DebugForceRoundComplete();
            run.DebugSetPendingEvent(PactCatalog.IdFor(3, 19));   // Quick Sale / Nectar Run: nothing that touches the seeds
            Assert.IsTrue(run.ResolveEvent(0));
            run.LeaveShop();
            Assert.AreEqual(run.Challenge.BudgetFor(run.CurrentRoundIndex), run.CurrentBudget, "the round after is back to normal");
        }

        [Test]
        public void ThePendingEventAndItsEffectsSurviveSaveAndResume()
        {
            var run = NewRun();
            for (int i = 0; i < RunConfig.EventRoundInterval - 1; i++) { ClearRoundAndLeaveShop(run); }
            run.DebugForceRoundComplete();
            Assert.IsNotNull(run.PendingEvent, "the third cleared round opens on an event");
            var snapshot = RunSnapshot.FromText(run.CheckpointSnapshot.ToText());
            Assert.IsNotNull(snapshot);
            var resumed = RunManager.Restore(snapshot, new SystemRandomProvider(9));
            Assert.AreEqual(run.PendingEvent.Id, resumed.PendingEvent.Id, "back on the same event");
        }

        [Test]
        public void ARunNeverSeesTheSameEventTwiceBeforeSeeingThemAll()
        {
            var seen = new List<int>();
            var rng = new SystemRandomProvider(3);
            var picked = new HashSet<int>();
            for (int i = 0; i < EventCatalog.All.Length; i++)
            {
                var e = EventCatalog.Pick(rng, seen);
                Assert.IsTrue(picked.Add(e.Id), "no repeat before all are seen");
                seen.Add(e.Id);
            }
            Assert.AreEqual(EventCatalog.All.Length, picked.Count);
        }

        [Test]
        public void ThePercentagesAlwaysAddUpTo100()
        {
            var option = new EventOption("T", 0,
                new EventOutcome(1, new EventEffect(EventEffectKind.Pollen, 1)),
                new EventOutcome(1, new EventEffect(EventEffectKind.Pollen, 2)),
                new EventOutcome(1, new EventEffect(EventEffectKind.Pollen, 3)));
            Assert.AreEqual("34%: gain 1 Pollen   |   33%: gain 2 Pollen   |   33%: gain 3 Pollen", option.Describe());
        }

        [Test]
        public void AnOutcomeThatCannotHappen_IsNeitherShownNorDrawn()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetLueur(50);
            for (int i = 0; run.ActiveModifiers.Count < EconomyConstants.MaxActiveModifiers; i++) { run.DebugGrantModifier(ModifierCatalog.All[i].Id); }
            foreach (var e in EventCatalog.All)
            {
                run.DebugSetPendingEvent(e.Id);
                for (int o = 0; o < e.Options.Length; o++)
                {
                    if (e.Options[o].Outcomes.Length < 2) { continue; }
                    foreach (var outcome in run.EventOptionOutcomes(o))
                    {
                        bool grants = false, loses = false;
                        foreach (var fx in outcome.Effects) { grants |= fx.Kind == EventEffectKind.GrantFertilizer; loses |= fx.Kind == EventEffectKind.LoseFertilizer; }
                        Assert.IsFalse(grants && !loses, e.Title + "/" + e.Options[o].Label + ": cannot gain a fertilizer with every slot full");
                    }
                }
            }
        }

        [Test]
        public void WithoutAnyFertilizer_NoOutcomeLevelsOneUpOrTakesOneAway()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            foreach (var e in EventCatalog.All)
            {
                run.DebugSetPendingEvent(e.Id);
                for (int o = 0; o < e.Options.Length; o++)
                {
                    foreach (var outcome in run.EventOptionOutcomes(o))
                    {
                        foreach (var fx in outcome.Effects)
                        {
                            Assert.AreNotEqual(EventEffectKind.LevelUpFertilizer, fx.Kind, e.Title + "/" + e.Options[o].Label);
                            Assert.AreNotEqual(EventEffectKind.LoseFertilizer, fx.Kind, e.Title + "/" + e.Options[o].Label);
                        }
                    }
                }
            }
        }

        [Test]
        public void ASwapNeverHandsBackTheFertilizerJustLost()
        {
            int swapEvent = -1, swapOption = -1;
            foreach (var e in EventCatalog.All)
            {
                for (int o = 0; o < e.Options.Length; o++)
                {
                    foreach (var outcome in e.Options[o].Outcomes)
                    {
                        bool grants = false, loses = false;
                        foreach (var fx in outcome.Effects) { grants |= fx.Kind == EventEffectKind.GrantFertilizer; loses |= fx.Kind == EventEffectKind.LoseFertilizer; }
                        if (grants && loses) { swapEvent = e.Id; swapOption = o; }
                    }
                }
            }
            Assert.GreaterOrEqual(swapEvent, 0, "a swap event exists");
            for (int seed = 1; seed <= 300; seed++)
            {
                var run = NewRun(seed);
                run.DebugForceRoundComplete();
                for (int i = 0; run.ActiveModifiers.Count < EconomyConstants.MaxActiveModifiers; i++) { run.DebugGrantModifier(ModifierCatalog.All[i].Id); }
                run.DebugSetPendingEvent(swapEvent);
                Assert.IsTrue(run.ResolveEvent(swapOption));
                string lost = null, gained = null;
                foreach (var line in run.LastEventResult)
                {
                    if (line.StartsWith("You lose ") && !line.Contains("Pollen") && !line.Contains("seed")) { lost = line.Substring(9).TrimEnd('.'); }
                    if (line.StartsWith("You gain ") && !line.Contains("Pollen")) { gained = line.Substring(9).TrimEnd('.'); }
                }
                if (lost != null && gained != null) { Assert.AreNotEqual(lost, gained, "seed " + seed); }
            }
        }

        [Test]
        public void LosingNothing_IsNotReportedAsLosingZero()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            run.DebugSetLueur(0);
            run.DebugSetPendingEvent(2);               // A Strange Bloom
            for (int o = 0; o < 3; o++)
            {
                var fresh = NewRun();
                fresh.DebugForceRoundComplete();
                fresh.DebugSetLueur(0);
                fresh.DebugSetPendingEvent(2);
                if (!fresh.IsEventOptionAvailable(o)) { continue; }
                fresh.ResolveEvent(o);
                foreach (var line in fresh.LastEventResult) { Assert.AreNotEqual("You lose 0 Pollen.", line); }
            }
        }

        [Test]
        public void ATilesPlusMult_CountsBeforeEveryFertilizer_WhateverTheirSlot()
        {
            foreach (bool tileFirst in new[] { true, false })
            {
                var placement = new PlacementResult();
                var tile = new ScoreEvent(ScoreEventType.MultBonus, new UnityEngine.Vector2Int(0, 0), 5);
                tile.TriggeringModifierIndex = -1;
                var fert = new ScoreEvent(ScoreEventType.ModifierMultiplier, new UnityEngine.Vector2Int(0, 0), 2);
                fert.TriggeringModifierIndex = 0;
                placement.ScoreEvents = tileFirst ? new List<ScoreEvent> { tile, fert } : new List<ScoreEvent> { fert, tile };
                Assert.AreEqual(12f, placement.Mult, 0.001f, "(1 + 5) x 2, emitted " + (tileFirst ? "tile first" : "fertilizer first"));
            }
        }

        [Test]
        public void LevelFour_AlsoTakesOneSeedOffTheShortFirstRound()
        {
            var normal = ChallengeCatalog.Classic;
            Assert.AreEqual(RunConfig.FirstRoundBudget, normal.BudgetFor(0));
            Assert.AreEqual(RunConfig.FirstRoundBudget - 1, normal.AtLevel(4).BudgetFor(0));
            Assert.AreEqual(normal.BudgetFor(1) - 1, normal.AtLevel(4).BudgetFor(1));
        }

        [Test]
        public void ASavedShopOfferingARemovedUpgrade_StillLoads()
        {
            var run = NewRun();
            run.DebugForceRoundComplete();
            string text = run.CheckpointSnapshot.ToText();
            var snapshot = RunSnapshot.FromText(text);
            Assert.IsNotNull(snapshot);
            snapshot.ShopWorkshop.Clear();
            snapshot.ShopWorkshop.Add(new RunSnapshot.ShopSlotData { IsModifier = false, Id = (int)UpgradeId.TintedCells });
            RunManager resumed = null;
            Assert.DoesNotThrow(() => resumed = RunManager.Restore(RunSnapshot.FromText(snapshot.ToText()), new SystemRandomProvider(2)));
            Assert.IsNotNull(resumed);
        }

        [Test]
        public void TheCatalogsAreWideEnoughToStayFresh_AndEveryEventOptionResolvesWithoutError()
        {
            Assert.GreaterOrEqual(EventCatalog.All.Length, 24, "story events");
            Assert.GreaterOrEqual(PactCatalog.Count, 21, "pacts");
            for (int seed = 1; seed <= 25; seed++)
            {
                foreach (var e in EventCatalog.All)
                {
                    for (int o = 0; o < e.Options.Length; o++)
                    {
                        var run = NewRun(seed);
                        run.DebugForceRoundComplete();
                        run.DebugGrantLueur(seed % 3 == 0 ? 0 : 30);
                        if (seed % 2 == 0) { run.DebugGrantModifier(ModifierId.Macon); }
                        run.DebugSetPendingEvent(e.Id);
                        if (run.IsEventOptionAvailable(o))
                        {
                            Assert.IsTrue(run.ResolveEvent(o), e.Title + "/" + e.Options[o].Label);
                            Assert.GreaterOrEqual(run.Lueur, 0);
                            Assert.GreaterOrEqual(run.Deck.DeckCount, DeckManager.MinDeckSize);
                        }
                    }
                }
            }
        }

        [Test]
        public void EveryPactOptionResolvesWithoutError_WhateverTheRunHolds()
        {
            for (int p = 1; p <= PactCatalog.Count; p++)
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    var run = NewRun(seed);
                    run.DebugForceRoundComplete();
                    run.DebugGrantLueur(seed % 2 == 0 ? 0 : 40);
                    if (seed > 3) { run.DebugGrantModifier(ModifierId.Macon); }
                    run.DebugSetPendingEvent(PactCatalog.IdFor(p, p % PactCatalog.Count + 1));
                    if (run.PendingEvent == null) { continue; }
                    if (run.IsEventOptionAvailable(0))
                    {
                        Assert.IsTrue(run.ResolveEvent(0), "pact " + p);
                        Assert.GreaterOrEqual(run.Lueur, 0);
                        Assert.GreaterOrEqual(run.ShufflesRemaining, 0);
                        Assert.GreaterOrEqual(run.Deck.DeckCount, DeckManager.MinDeckSize);
                    }
                }
            }
        }

        [Test]
        public void EveryCardNamesAScene_AndTheStoryEventsAllHaveTheirOwn()
        {
            var seen = new HashSet<string>();
            foreach (var e in EventCatalog.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(e.Art), e.Title);
                Assert.IsTrue(seen.Add(e.Art), e.Title + ": its own scene");
            }
            for (int a = 1; a <= PactCatalog.Count; a++)
            {
                var card = PactCatalog.Build(PactCatalog.IdFor(a, a % PactCatalog.Count + 1));
                StringAssert.StartsWith("Pact", card.Art);
            }
            var rng = new SystemRandomProvider(2);
            for (int n = 0; n < 30; n++) { StringAssert.StartsWith("Boost", BoostCatalog.BuildOffer(rng, true).Art); }
        }
    }
}
