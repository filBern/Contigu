using System.Collections.Generic;

namespace Contigu.Core
{
    /// <summary>
    /// Pacts: at the end of a round (before the shop) the garden offers three bargains for the NEXT round, plus the free way out. Each pact is a fixed
    /// list of effects (no luck): what you read is what you get. A pact card is an <see cref="EventDefinition"/> whose id encodes its three pacts
    /// (so it is saved and restored like any pending event).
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

        /// <summary>The event id of the pact card holding pacts <paramref name="a"/>, <paramref name="b"/> and <paramref name="c"/> (1-based pact ids, each at most 31).</summary>
        public static int IdFor(int a, int b, int c)
        {
            return EventIdBase + a * 1024 + b * 32 + c;
        }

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

        /// <summary>Three different pacts drawn at random, plus "Decline".</summary>
        public static EventDefinition BuildOffer(IRandomProvider rng)
        {
            var pool = new List<int>();
            for (int i = 0; i < Pacts.Length; i++) { pool.Add(i + 1); }
            var picked = new int[3];
            for (int n = 0; n < 3; n++)
            {
                int k = rng.Next(pool.Count);
                picked[n] = pool[k];
                pool.RemoveAt(k);
            }
            return Build(IdFor(picked[0], picked[1], picked[2]));
        }

        /// <summary>The pact card for an id made by <see cref="BuildOffer"/>; null when the id does not decode to three known pacts.</summary>
        public static EventDefinition Build(int eventId)
        {
            int code = eventId - EventIdBase;
            int a = code / 1024, b = (code / 32) % 32, c = code % 32;
            int[] ids = { a, b, c };
            var options = new List<EventOption>();
            foreach (int id in ids)
            {
                if (id < 1 || id > Pacts.Length) { return null; }
                var pact = Pacts[id - 1];
                options.Add(new EventOption(pact.Name, pact.RequiredPollen, new EventOutcome(1, pact.Effects)));
            }
            options.Add(new EventOption("Decline", 0, new EventOutcome(1, new EventEffect[0])));
            var card = new EventDefinition(eventId, "A bargain with the garden", "Before the shop: the garden offers a deal for the next round. Take one, or decline.", options.ToArray());
            card.Kind = EventKind.Pact;
            return card;
        }
    }

    /// <summary>
    /// Boosts: when a pest falls and the round goes on, the garden gives back: pick 1 of 3. Every option is a pure advantage for the rest of the round
    /// (no luck, no cost), so the choice is which one the round needs most. Not saved (it lives inside a round).
    /// </summary>
    public static class BoostCatalog
    {
        public const int EventIdBase = 300000;

        private sealed class Boost
        {
            public readonly string Name;
            public readonly EventEffect Effect;
            public Boost(string name, EventEffect effect) { Name = name; Effect = effect; }
        }

        private static readonly Boost[] Boosts =
        {
            new Boost("Sunburst", new EventEffect(EventEffectKind.RoundMultBurst, ScoringConstants.BoostBurstMult)),
            new Boost("Rooted", new EventEffect(EventEffectKind.RoundMultRooted, ScoringConstants.BoostRootedMult)),
            new Boost("Windfall", new EventEffect(EventEffectKind.RoundSeeds, ScoringConstants.BoostSeeds)),
            new Boost("Second Wind", new EventEffect(EventEffectKind.ExtraShuffles, ScoringConstants.BoostShuffles)),
            new Boost("Pollen Burst", new EventEffect(EventEffectKind.Pollen, ScoringConstants.BoostPollen)),
            new Boost("Toolbox", new EventEffect(EventEffectKind.GrantTool, 0)),
        };

        /// <summary>Every boost as it reads on the card (name, what it does): for the wiki and the docs.</summary>
        public static IReadOnlyList<(string Name, string Text)> Describe()
        {
            var list = new List<(string, string)>();
            foreach (var boost in Boosts)
            {
                list.Add((boost.Name, new EventOption(boost.Name, 0, new EventOutcome(1, boost.Effect)).Describe()));
            }
            return list;
        }

        /// <summary>Three different boosts at random (Toolbox only when a tool slot is free).</summary>
        public static EventDefinition BuildOffer(IRandomProvider rng, bool toolSlotFree)
        {
            var pool = new List<int>();
            for (int i = 0; i < Boosts.Length; i++)
            {
                if (Boosts[i].Effect.Kind == EventEffectKind.GrantTool && !toolSlotFree) { continue; }
                pool.Add(i);
            }
            var options = new List<EventOption>();
            for (int n = 0; n < 3 && pool.Count > 0; n++)
            {
                int k = rng.Next(pool.Count);
                var boost = Boosts[pool[k]];
                pool.RemoveAt(k);
                options.Add(new EventOption(boost.Name, 0, new EventOutcome(1, boost.Effect)));
            }
            var card = new EventDefinition(EventIdBase, "The garden gives back", "A pest has fallen. Take one boost for the rest of the round.", options.ToArray());
            card.Kind = EventKind.Boost;
            return card;
        }
    }
}
