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
        private static EventOption Side(string label, params EventEffect[] effects) { return new EventOption(label, 0, new EventOutcome(1, effects)); }

        public static readonly EventDefinition[] All =
        {
            new EventDefinition(1, "The Wandering Gardener",
                "A gardener with a barrow full of cuttings stops at your fence. \"Trade?\"",
                Side("Buy a cutting", Pollen(-8), Grant),
                Side("Sell a spare seed", Remove(2), Pollen(10))),

            new EventDefinition(2, "A Strange Bloom",
                "Something glowing has pushed up between the rows. It smells of honey and thunder.",
                Side("Taste the petals", LevelUp, Pollen(-6)),
                Side("Plant it in your bag", Joker, Seeds(-2))),

            new EventDefinition(3, "The Scarecrow Speaks",
                "The old scarecrow turns its head. \"I have seen what is coming. Do you want to know?\"",
                Side("Listen", Seeds(3), EnemyHp(15)),
                Side("Mock it", Pollen(10), Seeds(-2))),

            new EventDefinition(4, "Sudden Rain",
                "Fat drops, all at once. The whole garden sits up.",
                Side("Collect the rainwater", Pollen(8), Seeds(-1)),
                Side("Let the roots drink", LevelUp, EnemyHp(10))),

            new EventDefinition(5, "The Compost Heap",
                "The heap behind the shed has been steaming all week. Something is moving in it.",
                Side("Dig deep", Joker, Remove(3)),
                Side("Burn it", Pollen(12), Seeds(-2))),

            new EventDefinition(6, "A Crow's Bargain",
                "A crow lands on the gatepost, a shiny seed in its beak. It tilts its head.",
                Side("Feed the crow", Pollen(-5), EnemyHp(-15)),
                Side("Swap a fertilizer", Lose, Grant)),

            new EventDefinition(7, "Moonlit Greenhouse",
                "A seed on the greenhouse bench is glowing in the dark.",
                Side("Water it", Pollen(-10), LevelUp),
                Side("Pick it", Grant, EnemyHp(10))),

            new EventDefinition(8, "The Old Well",
                "A coin glints at the bottom of the well. The water looks very still.",
                Side("Make a wish", Pollen(-6), Grant),
                Side("Drink", Seeds(3), EnemyHp(10))),

            new EventDefinition(9, "The Beekeeper",
                "A beekeeper in a veil sets a jar of honey on your fence. \"Fresh this morning.\"",
                Side("Buy the honey", Pollen(-6), Shuffles(2)),
                Side("Trade seeds for it", Remove(2), Pollen(9))),

            new EventDefinition(10, "The Ginger Cat",
                "A ginger cat is asleep in your seed bag. It opens one eye.",
                Side("Let it nap", Seeds(2), Pollen(-3)),
                Side("Shoo it out", Pollen(5), Seeds(-1))),

            new EventDefinition(11, "The Toolshed",
                "The shed door is ajar. Something rattles inside.",
                Side("Look inside", Tool, EnemyHp(10)),
                Side("Sell what is in there", Pollen(10), Seeds(-1))),

            new EventDefinition(12, "The Mushroom Ring",
                "A ring of mushrooms has come up overnight. It hums, very softly.",
                Side("Step inside", LevelUp, Remove(2)),
                Side("Pick one", Pollen(8), Seeds(-1))),

            new EventDefinition(13, "The Bumblebee Choir",
                "The bees are humming in perfect fifths. The whole row leans closer.",
                Side("Hum along", NextMult(2), Seeds(-1)),
                Side("Take their pollen", Pollen(7), EnemyHp(10))),

            new EventDefinition(14, "The Garden Gnome",
                "A gnome you never bought stands by the fence with a tiny ledger.",
                Side("Pay its fee", Pollen(-4), EnemyHp(-20)),
                Side("Argue", Pollen(6), EnemyHp(15))),

            new EventDefinition(15, "The Frost Warning",
                "The radio says frost tonight. Your seedlings shiver in their rows.",
                Side("Cover the beds", Pollen(-5), Seeds(3)),
                Side("Gamble on the weather", Seeds(4), EnemyHp(20))),

            new EventDefinition(16, "The Seed Peddler",
                "A cart of mismatched seeds rolls up. \"Cheap, cheap, cheap!\"",
                Side("Buy a wild seed", Pollen(-5), Joker),
                Side("Sell a handful", Remove(3), Pollen(10))),

            new EventDefinition(17, "The Scarecrow's Hat",
                "Someone left a hat on the scarecrow. It looks like it would fit you.",
                Side("Wear it", NextMult(3), Pollen(-4)),
                Side("Sell it", Pollen(8), EnemyHp(10))),

            new EventDefinition(18, "The Wind Chime",
                "A wind chime you do not own rings by itself, though there is no wind.",
                Side("Listen closely", Shuffles(1), Seeds(-1)),
                Side("Cut the cord", EnemyHp(-10), Pollen(-3))),

            new EventDefinition(19, "The Molehill",
                "A mole has tunneled under three rows. Something shines in its mouth.",
                Side("Follow the tunnel", Pollen(10), Seeds(-2)),
                Side("Fill it in", Seeds(1), Pollen(-3))),

            new EventDefinition(20, "The Rain Barrel",
                "The barrel by the shed is full to the brim, and the water is warm.",
                Side("Water the fertilizers", LevelUp, Pollen(-4)),
                Side("Sell the water", Pollen(6), Seeds(-1))),

            new EventDefinition(21, "The Magpie",
                "A magpie snatches a seed from your hand and drops something shiny in its place.",
                Side("Chase it", Pollen(10), Remove(2)),
                Side("Let it go", Pollen(4), Seeds(-1))),

            new EventDefinition(22, "The Hedgehog Hotel",
                "Hedgehogs have moved into the brush pile. One of them is wearing a leaf.",
                Side("Feed them", Pollen(-3), EnemyHp(-12)),
                Side("Evict them", Pollen(5), EnemyHp(10))),

            new EventDefinition(23, "The Heirloom Chest",
                "Under the porch, a small chest. The lock has rusted through.",
                Side("Open it", Grant, Remove(2)),
                Side("Sell it unopened", Pollen(9), Seeds(-1))),

            new EventDefinition(24, "The Midnight Market",
                "Lanterns hang over a market that was not there this morning. A stall waves.",
                Side("Buy a tool", Pollen(-7), Tool),
                Side("Buy a charm", NextMult(3), EnemyHp(10)))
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
