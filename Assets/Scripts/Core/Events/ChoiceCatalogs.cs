using System.Collections.Generic;

namespace Contigu.Core
{
    /// <summary>
    /// Pacts: at the end of a round (before the shop) the garden offers two bargains for the NEXT round, one to swipe left and one to swipe right (no way
    /// out: a card always takes a side). Each pact is a fixed list of effects with at least one plus and one minus (no luck): what you read is what you get.
    /// A pact card is an <see cref="EventDefinition"/> whose id encodes its two pacts (so it is saved and restored like any pending event).
    /// </summary>
    public static class PactCatalog
    {
        public const int EventIdBase = 100000;

        private sealed class Pact
        {
            public readonly string Name;
            public readonly int RequiredPollen;
            public readonly EventEffect[] Effects;
            public Pact(string name, int requiredPollen, params EventEffect[] effects) { Name = name; RequiredPollen = requiredPollen; Effects = effects; }
        }

        private static EventEffect E(EventEffectKind kind, int amount) { return new EventEffect(kind, amount); }

        // Ids are the position + 1 (never reorder, only append: they are saved inside a pending pact's event id; at most 31).
        private static readonly Pact[] Pacts =
        {
            new Pact("Deep Roots", 0, E(EventEffectKind.NextRoundSeeds, 4), E(EventEffectKind.NextRoundEnemyHp, 25)),
            new Pact("Lean Season", 0, E(EventEffectKind.NextRoundSeeds, -3), E(EventEffectKind.NextRoundEnemyHp, -25)),
            new Pact("Quick Sale", 0, E(EventEffectKind.Pollen, 12), E(EventEffectKind.NextRoundEnemyHp, 20)),
            new Pact("Fertile Bargain", 2, E(EventEffectKind.PollenHalf, 0), E(EventEffectKind.NextRoundMult, 3)),
            new Pact("Thin Soil", 0, E(EventEffectKind.NextRoundSeeds, -5), E(EventEffectKind.NextRoundMult, 4)),
            new Pact("Extra Hands", 0, E(EventEffectKind.ExtraShuffles, 2), E(EventEffectKind.NextRoundEnemyHp, 15)),
            new Pact("Hard Bargain", 0, E(EventEffectKind.Pollen, 20), E(EventEffectKind.NextRoundEnemyHp, 40)),
            new Pact("Tool Trade", 0, E(EventEffectKind.GrantTool, 0), E(EventEffectKind.NextRoundEnemyHp, 15)),
            new Pact("Wild Gamble", 0, E(EventEffectKind.AddJoker, 0), E(EventEffectKind.NextRoundSeeds, -2)),
            new Pact("Compost Deal", 0, E(EventEffectKind.RemoveSeeds, 2), E(EventEffectKind.Pollen, 8)),
            new Pact("Grafting", 8, E(EventEffectKind.Pollen, -8), E(EventEffectKind.LevelUpFertilizer, 0)),
            new Pact("Lucky Find", 0, E(EventEffectKind.GrantFertilizer, 0), E(EventEffectKind.NextRoundEnemyHp, 30)),
            new Pact("Rented Land", 10, E(EventEffectKind.Pollen, -10), E(EventEffectKind.NextRoundSeeds, 6)),
            new Pact("Frugal Harvest", 0, E(EventEffectKind.Pollen, 10), E(EventEffectKind.NextRoundSeeds, -2)),
            new Pact("Heavy Rain", 0, E(EventEffectKind.NextRoundMult, 2), E(EventEffectKind.NextRoundEnemyHp, 10)),
            new Pact("Early Frost", 0, E(EventEffectKind.NextRoundEnemyHp, -15), E(EventEffectKind.ExtraShuffles, -1)),
            new Pact("Long Day", 0, E(EventEffectKind.NextRoundSeeds, 2), E(EventEffectKind.NextRoundEnemyHp, 20)),
            new Pact("Slow Burn", 0, E(EventEffectKind.NextRoundEnemyHp, -35), E(EventEffectKind.NextRoundSeeds, -4)),
            new Pact("Nectar Run", 0, E(EventEffectKind.Pollen, 15), E(EventEffectKind.ExtraShuffles, -1)),
            new Pact("Sharpened Tools", 0, E(EventEffectKind.NextRoundMult, 5), E(EventEffectKind.NextRoundEnemyHp, 35)),
            new Pact("Seed Swap", 0, E(EventEffectKind.RemoveSeeds, 2), E(EventEffectKind.AddJoker, 0)),
            new Pact("Twin Bargain", 10, E(EventEffectKind.Pollen, -10), E(EventEffectKind.ExtraShuffles, 2), E(EventEffectKind.NextRoundSeeds, 2)),
        };

        public static int Count { get { return Pacts.Length; } }

        /// <summary>The event id of the pact card holding pacts <paramref name="a"/> (left) and <paramref name="b"/> (right) (1-based pact ids, each at most 31).
        /// <paramref name="c"/> is the third pact of the old three-way cards: kept in saved ids, ignored when a card is built.</summary>
        public static int IdFor(int a, int b, int c = 0)
        {
            return EventIdBase + a * 1024 + b * 32 + c;
        }

        private static readonly string[] Situations =
        {
            "The field is quiet. Two voices from the soil offer you a deal for the next round.",
            "A crow and a mole, on either side of the path, each hold out a bargain.",
            "The wind carries two offers over the fence. You can only listen to one.",
            "Two lanterns light up in the dusk, each over a different deal.",
            "Your own seed bag whispers two ways to spend the next round.",
        };

        /// <summary>Every pact as it reads on the card (name, Pollen it needs, what it does): for the wiki and the docs.</summary>
        public static IReadOnlyList<(string Name, int RequiredPollen, string Text)> Describe()
        {
            var list = new List<(string, int, string)>();
            foreach (var pact in Pacts)
            {
                list.Add((pact.Name, pact.RequiredPollen, new EventOption(pact.Name, pact.RequiredPollen, new EventOutcome(1, pact.Effects)).Describe()));
            }
            return list;
        }

        public static bool IsPactId(int eventId)
        {
            return eventId >= EventIdBase && eventId < 200000;
        }

        /// <summary>Two different pacts drawn at random (one for each swipe); when the first one asks for Pollen, the second never does, so a side is always open.</summary>
        public static EventDefinition BuildOffer(IRandomProvider rng)
        {
            int a = rng.Next(Pacts.Length);
            var pool = new List<int>();
            for (int i = 0; i < Pacts.Length; i++)
            {
                if (i == a) { continue; }
                if (Pacts[a].RequiredPollen > 0 && Pacts[i].RequiredPollen > 0) { continue; }
                pool.Add(i);
            }
            int b = pool[rng.Next(pool.Count)];
            return Build(IdFor(a + 1, b + 1));
        }

        /// <summary>The pact card for an id made by <see cref="BuildOffer"/>; null when the id does not decode to two known pacts.</summary>
        public static EventDefinition Build(int eventId)
        {
            int code = eventId - EventIdBase;
            int a = code / 1024, b = (code / 32) % 32;
            int[] ids = { a, b };
            var options = new List<EventOption>();
            foreach (int id in ids)
            {
                if (id < 1 || id > Pacts.Length) { return null; }
                var pact = Pacts[id - 1];
                options.Add(new EventOption(pact.Name, pact.RequiredPollen, new EventOutcome(1, pact.Effects)));
            }
            var card = new EventDefinition(eventId, "A bargain with the garden", Situations[(a + b) % Situations.Length], options.ToArray());
            card.Kind = EventKind.Pact;
            card.Art = "Pact" + "ABCDE"[(a + b) % Situations.Length];
            return card;
        }
    }

    /// <summary>
    /// Boosts: when a pest falls and the round goes on, the garden gives back: swipe for one of two, each a plus with a price (no luck). The plus is
    /// for the rest of the round; the price is paid right away or in the next round. Not saved (it lives inside a round).
    /// </summary>
    public static class BoostCatalog
    {
        public const int EventIdBase = 300000;

        private sealed class Boost
        {
            public readonly string Name;
            public readonly EventEffect[] Effects;
            public Boost(string name, params EventEffect[] effects) { Name = name; Effects = effects; }
            public bool NeedsToolSlot { get { foreach (var e in Effects) { if (e.Kind == EventEffectKind.GrantTool) { return true; } } return false; } }
        }

        private static EventEffect E(EventEffectKind kind, int amount) { return new EventEffect(kind, amount); }

        private static readonly Boost[] Boosts =
        {
            new Boost("Sunburst", E(EventEffectKind.RoundMultBurst, ScoringConstants.BoostBurstMult), E(EventEffectKind.NextRoundEnemyHp, 10)),
            new Boost("Rooted", E(EventEffectKind.RoundMultRooted, ScoringConstants.BoostRootedMult), E(EventEffectKind.NextRoundSeeds, -1)),
            new Boost("Windfall", E(EventEffectKind.RoundSeeds, ScoringConstants.BoostSeeds), E(EventEffectKind.NextRoundEnemyHp, 15)),
            new Boost("Second Wind", E(EventEffectKind.ExtraShuffles, ScoringConstants.BoostShuffles + 1), E(EventEffectKind.NextRoundSeeds, -2)),
            new Boost("Pollen Burst", E(EventEffectKind.Pollen, ScoringConstants.BoostPollen + 3), E(EventEffectKind.NextRoundEnemyHp, 10)),
            new Boost("Toolbox", E(EventEffectKind.GrantTool, 0), E(EventEffectKind.NextRoundSeeds, -2)),
        };

        /// <summary>Every boost as it reads on the card (name, what it does): for the wiki and the docs.</summary>
        public static IReadOnlyList<(string Name, string Text)> Describe()
        {
            var list = new List<(string, string)>();
            foreach (var boost in Boosts)
            {
                list.Add((boost.Name, new EventOption(boost.Name, 0, new EventOutcome(1, boost.Effects)).Describe()));
            }
            return list;
        }

        /// <summary>Two different boosts at random, one for each swipe (Toolbox only when a tool slot is free).</summary>
        public static EventDefinition BuildOffer(IRandomProvider rng, bool toolSlotFree)
        {
            var pool = new List<int>();
            for (int i = 0; i < Boosts.Length; i++)
            {
                if (Boosts[i].NeedsToolSlot && !toolSlotFree) { continue; }
                pool.Add(i);
            }
            var options = new List<EventOption>();
            for (int n = 0; n < 2 && pool.Count > 0; n++)
            {
                int k = rng.Next(pool.Count);
                var boost = Boosts[pool[k]];
                pool.RemoveAt(k);
                options.Add(new EventOption(boost.Name, 0, new EventOutcome(1, boost.Effects)));
            }
            var card = new EventDefinition(EventIdBase, "The garden gives back", "A pest has fallen. The garden offers two gifts, each with a price. Take one for the rest of the round.", options.ToArray());
            card.Kind = EventKind.Boost;
            card.Art = options.Count > 0 && options[0].Label == "Pollen Burst" ? "BoostC" : (options.Count > 0 && options[0].Label.Length % 2 == 0 ? "BoostA" : "BoostB");
            return card;
        }
    }
}
