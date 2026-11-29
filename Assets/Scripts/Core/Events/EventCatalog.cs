using System.Collections.Generic;

namespace Contigu.Core
{
    /// <summary>Every event the garden can throw at the player (ids are saved: never renumber or reuse one).</summary>
    public static class EventCatalog
    {
        private static EventEffect Pollen(int n) { return new EventEffect(EventEffectKind.Pollen, n); }
        private static EventEffect Seeds(int n) { return new EventEffect(EventEffectKind.NextRoundSeeds, n); }
        private static EventEffect EnemyHp(int percent) { return new EventEffect(EventEffectKind.NextRoundEnemyHp, percent); }
        private static EventEffect Grant { get { return new EventEffect(EventEffectKind.GrantFertilizer); } }
        private static EventEffect Lose { get { return new EventEffect(EventEffectKind.LoseFertilizer); } }
        private static EventEffect LevelUp { get { return new EventEffect(EventEffectKind.LevelUpFertilizer); } }
        private static EventEffect Joker { get { return new EventEffect(EventEffectKind.AddJoker); } }
        private static EventEffect Remove(int n) { return new EventEffect(EventEffectKind.RemoveSeeds, n); }
        private static EventEffect NextMult(int n) { return new EventEffect(EventEffectKind.NextRoundMult, n); }
        private static EventEffect Shuffles(int n) { return new EventEffect(EventEffectKind.ExtraShuffles, n); }
        private static EventEffect Tool { get { return new EventEffect(EventEffectKind.GrantTool); } }
        private static EventOutcome Do(int weight, params EventEffect[] effects) { return new EventOutcome(weight, effects); }

        public static readonly EventDefinition[] All =
        {
            new EventDefinition(1, "The Wandering Gardener",
                "A gardener with a barrow full of cuttings stops at your fence. \"Trade?\"",
                new EventOption("Buy a cutting", 8, Do(1, Pollen(-8), Grant)),
                new EventOption("Sell one of yours", 0, Do(1, Lose, Pollen(14))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]), Do(1, EnemyHp(10)))),

            new EventDefinition(2, "A Strange Bloom",
                "Something glowing has pushed up between the rows. It smells of honey and thunder.",
                new EventOption("Taste the petals", 0, Do(1, LevelUp), Do(1, Pollen(-6))),
                new EventOption("Plant it in your bag", 0, Do(1, Joker, Seeds(-2))),
                new EventOption("Walk on", 0, Do(7, new EventEffect[0]), Do(3, Pollen(-3)))),

            new EventDefinition(3, "The Scarecrow Speaks",
                "The old scarecrow turns its head. \"I have seen what is coming. Do you want to know?\"",
                new EventOption("Listen", 0, Do(1, Seeds(3), EnemyHp(15))),
                new EventOption("Mock it", 0, Do(1, Pollen(10)), Do(1, Seeds(-2))),
                new EventOption("Walk on", 0, Do(17, new EventEffect[0]), Do(3, Pollen(-4)))),

            new EventDefinition(4, "Sudden Rain",
                "Fat drops, all at once. The whole garden sits up.",
                new EventOption("Collect the rainwater", 0, Do(1, Pollen(8), Seeds(-1))),
                new EventOption("Let the roots drink", 0, Do(3, LevelUp), Do(2, new EventEffect[0])),
                new EventOption("Walk on", 0, Do(9, new EventEffect[0]), Do(1, Pollen(-2)))),

            new EventDefinition(5, "The Compost Heap",
                "The heap behind the shed has been steaming all week. Something is moving in it.",
                new EventOption("Dig deep", 0, Do(2, Joker), Do(2, Pollen(6)), Do(1, Remove(3))),
                new EventOption("Burn it", 0, Do(1, Remove(3), Pollen(12))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]), Do(1, Seeds(-1)))),

            new EventDefinition(6, "A Crow's Bargain",
                "A crow lands on the gatepost, a shiny seed in its beak. It tilts its head.",
                new EventOption("Feed the crow", 5, Do(1, Pollen(-5), EnemyHp(-15))),
                new EventOption("Swap a fertilizer", 0, Do(1, Lose, Grant)),
                new EventOption("Walk on", 0, Do(3, new EventEffect[0]), Do(1, EnemyHp(10)))),

            new EventDefinition(7, "Moonlit Greenhouse",
                "A seed on the greenhouse bench is glowing in the dark.",
                new EventOption("Water it", 10, Do(1, Pollen(-10), LevelUp)),
                new EventOption("Pick it", 0, Do(1, Grant), Do(1, Pollen(-5))),
                new EventOption("Walk on", 0, Do(1, new EventEffect[0]))),

            new EventDefinition(8, "The Old Well",
                "A coin glints at the bottom of the well. The water looks very still.",
                new EventOption("Make a wish", 6, Do(1, Pollen(-6), Grant), Do(1, Pollen(9)), Do(1, Pollen(-6))),
                new EventOption("Drink", 0, Do(3, Seeds(2)), Do(1, Seeds(-2))),
                new EventOption("Walk on", 0, Do(9, new EventEffect[0]), Do(1, Pollen(-2)))),

            new EventDefinition(9, "The Beekeeper",
                "A beekeeper in a veil sets a jar of honey on your fence. \"Fresh this morning.\"",
                new EventOption("Buy the honey", 6, Do(1, Pollen(-6), Shuffles(2))),
                new EventOption("Trade seeds for it", 0, Do(1, Remove(2), Pollen(9))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]), Do(1, Pollen(-2)))),

            new EventDefinition(10, "The Ginger Cat",
                "A ginger cat is asleep in your seed bag. It opens one eye.",
                new EventOption("Let it nap", 0, Do(2, Seeds(2)), Do(1, Seeds(-2))),
                new EventOption("Shoo it out", 0, Do(1, Pollen(5))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]), Do(1, EnemyHp(10)))),

            new EventDefinition(11, "The Toolshed",
                "The shed door is ajar. Something rattles inside.",
                new EventOption("Look inside", 0, Do(1, Tool), Do(1, new EventEffect[0])),
                new EventOption("Sell what is in there", 0, Do(1, Pollen(10)), Do(1, EnemyHp(10))),
                new EventOption("Walk on", 0, Do(6, new EventEffect[0]))),

            new EventDefinition(12, "The Mushroom Ring",
                "A ring of mushrooms has come up overnight. It hums, very softly.",
                new EventOption("Step inside", 0, Do(1, LevelUp), Do(1, Remove(2))),
                new EventOption("Pick one", 0, Do(1, Pollen(8)), Do(1, Pollen(-4))),
                new EventOption("Walk on", 0, Do(7, new EventEffect[0]), Do(1, Seeds(-1)))),

            new EventDefinition(13, "The Bumblebee Choir",
                "The bees are humming in perfect fifths. The whole row leans closer.",
                new EventOption("Hum along", 0, Do(2, NextMult(2)), Do(1, Seeds(-1))),
                new EventOption("Take their pollen", 0, Do(1, Pollen(7))),
                new EventOption("Walk on", 0, Do(3, new EventEffect[0]))),

            new EventDefinition(14, "The Garden Gnome",
                "A gnome you never bought stands by the fence with a tiny ledger.",
                new EventOption("Pay its fee", 4, Do(1, Pollen(-4), EnemyHp(-20))),
                new EventOption("Argue", 0, Do(1, Pollen(6)), Do(1, EnemyHp(15))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]))),

            new EventDefinition(15, "The Frost Warning",
                "The radio says frost tonight. Your seedlings shiver in their rows.",
                new EventOption("Cover the beds", 5, Do(1, Pollen(-5), Seeds(3))),
                new EventOption("Gamble on the weather", 0, Do(1, Seeds(4)), Do(1, Seeds(-3))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]), Do(1, EnemyHp(10)))),

            new EventDefinition(16, "The Seed Peddler",
                "A cart of mismatched seeds rolls up. \"Cheap, cheap, cheap!\"",
                new EventOption("Buy a wild seed", 5, Do(1, Pollen(-5), Joker)),
                new EventOption("Sell a handful", 0, Do(1, Remove(3), Pollen(10))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]))),

            new EventDefinition(17, "The Scarecrow's Hat",
                "Someone left a hat on the scarecrow. It looks like it would fit you.",
                new EventOption("Wear it", 0, Do(1, NextMult(3)), Do(1, Pollen(-4))),
                new EventOption("Sell it", 0, Do(1, Pollen(8))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]))),

            new EventDefinition(18, "The Wind Chime",
                "A wind chime you do not own rings by itself, though there is no wind.",
                new EventOption("Listen closely", 0, Do(1, Shuffles(1)), Do(1, new EventEffect[0])),
                new EventOption("Cut the cord", 0, Do(1, EnemyHp(-10)), Do(1, Pollen(-3))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]))),

            new EventDefinition(19, "The Molehill",
                "A mole has tunneled under three rows. Something shines in its mouth.",
                new EventOption("Follow the tunnel", 0, Do(1, Pollen(10)), Do(1, Seeds(-2))),
                new EventOption("Fill it in", 0, Do(1, Seeds(1))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]))),

            new EventDefinition(20, "The Rain Barrel",
                "The barrel by the shed is full to the brim, and the water is warm.",
                new EventOption("Water the fertilizers", 0, Do(1, LevelUp), Do(1, Pollen(-4))),
                new EventOption("Sell the water", 0, Do(1, Pollen(6))),
                new EventOption("Walk on", 0, Do(6, new EventEffect[0]))),

            new EventDefinition(21, "The Magpie",
                "A magpie snatches a seed from your hand and drops something shiny in its place.",
                new EventOption("Chase it", 0, Do(1, Remove(1), Pollen(10)), Do(1, new EventEffect[0])),
                new EventOption("Let it go", 0, Do(1, Pollen(4))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]))),

            new EventDefinition(22, "The Hedgehog Hotel",
                "Hedgehogs have moved into the brush pile. One of them is wearing a leaf.",
                new EventOption("Feed them", 3, Do(1, Pollen(-3), EnemyHp(-12))),
                new EventOption("Evict them", 0, Do(1, Pollen(5)), Do(1, EnemyHp(10))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0]))),

            new EventDefinition(23, "The Heirloom Chest",
                "Under the porch, a small chest. The lock has rusted through.",
                new EventOption("Open it", 0, Do(1, Grant), Do(2, Pollen(6)), Do(1, Remove(2))),
                new EventOption("Sell it unopened", 0, Do(1, Pollen(9))),
                new EventOption("Walk on", 0, Do(4, new EventEffect[0]))),

            new EventDefinition(24, "The Midnight Market",
                "Lanterns hang over a market that was not there this morning. A stall waves.",
                new EventOption("Buy a tool", 7, Do(1, Pollen(-7), Tool)),
                new EventOption("Buy a charm", 5, Do(1, Pollen(-5), NextMult(2))),
                new EventOption("Walk on", 0, Do(5, new EventEffect[0])))
        };

        public static EventDefinition Get(int id)
        {
            if (PactCatalog.IsPactId(id)) { return PactCatalog.Build(id); }
            foreach (var e in All)
            {
                if (e.Id == id) { return e; }
            }
            return null;
        }

        /// <summary>A random event the run has not seen yet; once every event has been seen, they all become possible again.</summary>
        public static EventDefinition Pick(IRandomProvider rng, ICollection<int> seen)
        {
            var pool = new List<EventDefinition>();
            foreach (var e in All)
            {
                if (!seen.Contains(e.Id)) { pool.Add(e); }
            }
            if (pool.Count == 0)
            {
                seen.Clear();
                pool.AddRange(All);
            }
            return pool[rng.Next(pool.Count)];
        }
    }
}
