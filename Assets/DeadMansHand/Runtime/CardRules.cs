using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadMansHand
{
    public enum CardKind { King, Knight, Commoner, Jester }

    // IDs identify physical cards; equal kinds can still have different IDs.
    public sealed class Card
    {
        public readonly int Id;
        public readonly CardKind Kind;
        public Card(int id, CardKind kind) { Id = id; Kind = kind; }
    }

    public sealed class Deal
    {
        public Card[] Player;
        public Card[] Opponent;
        public Card Spare;
    }

    public static class Rules
    {
        static readonly Card[] Deck = {
            new Card(0, CardKind.King), new Card(1, CardKind.King),
            new Card(2, CardKind.Knight), new Card(3, CardKind.Knight),
            new Card(4, CardKind.Commoner), new Card(5, CardKind.Commoner),
            new Card(6, CardKind.Jester)
        };
        static readonly List<Deal> Catalog = BuildCatalog();

        // Return copies: a caller cannot damage the catalog by consuming a hand.
        public static List<Deal> ValidDeals { get { return Catalog.Select(Copy).ToList(); } }

        public static int Compare(CardKind a, CardKind b)
        {
            if (!Enum.IsDefined(typeof(CardKind), a) || !Enum.IsDefined(typeof(CardKind), b))
                throw new ArgumentOutOfRangeException("Card kind");
            if (a == CardKind.Jester && b == CardKind.Jester)
                throw new InvalidOperationException("A legal deck contains only one Jester.");
            if (a == b) return 0;
            if (a == CardKind.Jester) return 1;
            if (b == CardKind.Jester) return -1;
            return (a == CardKind.King && b == CardKind.Knight) ||
                   (a == CardKind.Knight && b == CardKind.Commoner) ||
                   (a == CardKind.Commoner && b == CardKind.King) ? 1 : -1;
        }

        public static Deal Draw(Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            // Uniform over physical ID deals, not over kinds or outcome classes.
            Deal result = Copy(Catalog[rng.Next(Catalog.Count)]);
            Shuffle(result.Player, rng);
            Shuffle(result.Opponent, rng);
            return result;
        }

        static Deal Copy(Deal source)
        {
            return new Deal {
                Player = (Card[])source.Player.Clone(),
                Opponent = (Card[])source.Opponent.Clone(), Spare = source.Spare
            };
        }

        static void Shuffle(Card[] cards, Random rng)
        {
            for (int i = cards.Length - 1; i > 0; i--) {
                int j = rng.Next(i + 1);
                Card temporary = cards[i]; cards[i] = cards[j]; cards[j] = temporary;
            }
        }

        static List<Deal> BuildCatalog()
        {
            var result = new List<Deal>();
            for (int a = 0; a < 5; a++)
            for (int b = a + 1; b < 6; b++)
            for (int c = b + 1; c < 7; c++) {
                Card[] first = { Deck[a], Deck[b], Deck[c] };
                Card[] outside = Deck.Where(x => x.Id != a && x.Id != b && x.Id != c).ToArray();
                for (int spare = 0; spare < 4; spare++) {
                    Card[] second = outside.Where((x, index) => index != spare).ToArray();
                    int min = int.MaxValue, max = int.MinValue;
                    // Fixing first order and permuting second covers every possible pairing.
                    foreach (Card[] order in Permutations(second)) {
                        int difference = 0;
                        for (int i = 0; i < 3; i++) difference += Compare(first[i].Kind, order[i].Kind);
                        min = Math.Min(min, difference); max = Math.Max(max, difference);
                    }
                    if (min <= 0 && max >= 0)
                        result.Add(new Deal { Player = first, Opponent = second, Spare = outside[spare] });
                }
            }
            if (result.Count != 128) throw new InvalidOperationException("Expected 128 valid physical deals.");
            return result;
        }

        internal static IEnumerable<Card[]> Permutations(IList<Card> input)
        {
            if (input.Count == 0) { yield return new Card[0]; yield break; }
            for (int i = 0; i < input.Count; i++) {
                var rest = new List<Card>(input); rest.RemoveAt(i);
                foreach (Card[] tail in Permutations(rest)) {
                    var order = new Card[input.Count]; order[0] = input[i];
                    Array.Copy(tail, 0, order, 1, tail.Length);
                    yield return order;
                }
            }
        }
    }

    public static class Think
    {
        // No player hand, spare, selected card or pending lock is accepted by this API.
        // Belief weights are approximate: opponent policy can bias observed plays.
        public static int Choose(Card[] originalOwnHand, List<Card> ownRemaining,
            List<Card> publicOpponentHistory, int ownWins, int opponentWins, Random rng)
        {
            if (originalOwnHand == null || ownRemaining == null || publicOpponentHistory == null || rng == null)
                throw new ArgumentNullException("AI inputs must not be null.");
            if (originalOwnHand.Length != 3 || ownRemaining.Count < 1 || ownRemaining.Count > 3 ||
                publicOpponentHistory.Count != 3 - ownRemaining.Count ||
                ownWins < 0 || opponentWins < 0 || ownWins + opponentWins > publicOpponentHistory.Count)
                throw new ArgumentException("AI input does not describe a valid selection phase.");
            if (originalOwnHand.Select(x => x.Id).Distinct().Count() != 3 ||
                ownRemaining.Select(x => x.Id).Distinct().Count() != ownRemaining.Count ||
                publicOpponentHistory.Select(x => x.Id).Distinct().Count() != publicOpponentHistory.Count ||
                ownRemaining.Any(x => !originalOwnHand.Any(y => y.Id == x.Id && y.Kind == x.Kind)))
                throw new ArgumentException("AI hands contain invalid or repeated cards.");

            var worlds = Rules.ValidDeals.Where(deal =>
                originalOwnHand.All(card => deal.Player.Any(x => x.Id == card.Id && x.Kind == card.Kind)) &&
                publicOpponentHistory.All(card => deal.Opponent.Any(x => x.Id == card.Id && x.Kind == card.Kind)))
                .Select(deal => deal.Opponent.Where(x => !publicOpponentHistory.Any(y => y.Id == x.Id)).ToArray())
                .ToList();
            if (worlds.Count == 0) throw new ArgumentException("No legal deal matches the public evidence.");

            // Independent RNG is supplied by the controller; exploration remains reproducible.
            if (rng.NextDouble() < 0.2) return rng.Next(ownRemaining.Count);

            double best = double.NegativeInfinity;
            var bestIndices = new List<int>();
            for (int candidate = 0; candidate < ownRemaining.Count; candidate++) {
                Card chosen = ownRemaining[candidate];
                var following = new List<Card>(ownRemaining); following.RemoveAt(candidate);
                double candidateScore = double.NegativeInfinity;
                // A future order is evaluated across ALL possible worlds before taking its max.
                // Optimizing separately inside a world would pretend the AI knew the hidden hand.
                foreach (Card[] tail in Rules.Permutations(following)) {
                    Card[] ownOrder = new[] { chosen }.Concat(tail).ToArray();
                    double total = 0; int count = 0;
                    foreach (Card[] world in worlds)
                    foreach (Card[] opponentOrder in Rules.Permutations(world)) {
                        int difference = ownWins - opponentWins;
                        for (int i = 0; i < ownOrder.Length; i++)
                            difference += Rules.Compare(ownOrder[i].Kind, opponentOrder[i].Kind);
                        total += Math.Sign(difference); count++;
                    }
                    candidateScore = Math.Max(candidateScore, total / count);
                }
                if (candidateScore > best + 0.000001) {
                    best = candidateScore; bestIndices.Clear(); bestIndices.Add(candidate);
                } else if (Math.Abs(candidateScore - best) <= 0.000001) bestIndices.Add(candidate);
            }
            return bestIndices[rng.Next(bestIndices.Count)];
        }
    }
}
