using System;
using System.Collections.Generic;

namespace DeadMansHand.Full
{
    public enum Kind
    {
        King,
        Citizen,
        Slave
    }

    [Serializable]
    public sealed class PlayingCard
    {
        public int id;
        public Kind kind;
        public PlayingCard()
        {
        }

        public PlayingCard(int id, Kind kind)
        {
            this.id = id;
            this.kind = kind;
        }
    }

    [Serializable]
    public sealed class TurnRecord
    {
        public int turn;
        public Kind a, b;
        public string text;
        public int coinA, coinB;
        public int winner = -1, kingSeatBefore, kingSeatAfter, reserveAfter, handA, handB;
    }

    public static class MatchRules
    {
        public static int Compare(Kind a, Kind b)
        {
            if (!Enum.IsDefined(typeof(Kind), a) || !Enum.IsDefined(typeof(Kind), b))
                throw new ArgumentOutOfRangeException("Card kind");
            if (a == Kind.King && b == Kind.King)
                throw new InvalidOperationException("Exactly one King must exist.");
            if (a == b)
                return 0;
            return (a == Kind.King && b == Kind.Citizen) || (a == Kind.Citizen && b == Kind.Slave) || (a == Kind.Slave && b == Kind.King) ? 1 : -1;
        }

        public static string Name(Kind kind)
        {
            return kind == Kind.King ? "King" : kind == Kind.Citizen ? "Citizen" : "Slave";
        }
    }

    // Pure authoritative simulation: presentation and physics cannot change match results.
    public sealed class Match
    {
        public string id;
        public int turn = 1, reserve = 12;
        public int[] coins = new int[2], selected = {-1, -1}, lastSequence = new int[2];
        public List<PlayingCard>[] hands = {new List<PlayingCard>(), new List<PlayingCard>()};
        public List<TurnRecord> history = new List<TurnRecord>();
        public bool[] locked = new bool[2];
        public bool Finished
        {
            get;
            private set;
        }

        public int Loser
        {
            get;
            private set;
        }

        = -1;
        public string Reason
        {
            get;
            private set;
        }

        = "";
        public bool AwaitingNextTurn
        {
            get;
            private set;
        }

        readonly Random random;
        int nextCardId = 6;
        public Match(bool playerIsKing, int seed)
        {
            id = Guid.NewGuid().ToString("N");
            random = new Random(seed);
            hands[0].Add(new PlayingCard(0, playerIsKing ? Kind.King : Kind.Slave));
            hands[0].Add(new PlayingCard(1, Kind.Citizen));
            hands[0].Add(new PlayingCard(2, Kind.Citizen));
            hands[1].Add(new PlayingCard(3, playerIsKing ? Kind.Slave : Kind.King));
            hands[1].Add(new PlayingCard(4, Kind.Citizen));
            hands[1].Add(new PlayingCard(5, Kind.Citizen));
        }

        public int KingSeat
        {
            get
            {
                for (int s = 0; s < 2; s++)
                    foreach (var c in hands[s])
                        if (c.kind == Kind.King)
                            return s;
                return -1;
            }
        }

        public int CitizenCount
        {
            get
            {
                int n = reserve;
                for (int s = 0; s < 2; s++)
                    foreach (var c in hands[s])
                        if (c.kind == Kind.Citizen)
                            n++;
                return n;
            }
        }

        public static int Compare(Kind a, Kind b)
        {
            return MatchRules.Compare(a, b);
        }

        PlayingCard Find(int seat, int cardId)
        {
            return seat < 0 || seat > 1 ? null : hands[seat].Find(c => c.id == cardId);
        }

        bool CanCommand(int seat, int cardId, int sequence)
        {
            return seat >= 0 && seat <= 1 && !Finished && !AwaitingNextTurn && !locked[seat] && sequence > lastSequence[seat] && Find(seat, cardId) != null;
        }

        // Monotonic ordinal is per-seat across turns. Transport also validates match ID and turn.
        public bool Select(int seat, int cardId, int sequence)
        {
            if (!CanCommand(seat, cardId, sequence))
                return false;
            selected[seat] = cardId;
            lastSequence[seat] = sequence;
            return true;
        }

        public bool Lock(int seat, int cardId, int sequence)
        {
            if (!CanCommand(seat, cardId, sequence))
                return false;
            selected[seat] = cardId;
            locked[seat] = true;
            lastSequence[seat] = sequence;
            return true;
        }

        public bool Resolve(bool timeout = false)
        {
            if (Finished || AwaitingNextTurn || (!timeout && (!locked[0] || !locked[1])))
                return false;
            var p = new PlayingCard[2];
            for (int s = 0; s < 2; s++)
            {
                p[s] = Find(s, selected[s]);
                if (p[s] == null)
                {
                    if (!timeout || hands[s].Count == 0)
                        return false;
                    p[s] = hands[s][random.Next(hands[s].Count)];
                }
            }

            Kind a = p[0].kind, b = p[1].kind;
            int result = MatchRules.Compare(a, b), kingBefore = KingSeat;
            for (int s = 0; s < 2; s++)
            {
                selected[s] = p[s].id;
                locked[s] = true;
                hands[s].Remove(p[s]);
            }

            string detail;
            if (a == Kind.Citizen && b == Kind.Citizen)
            {
                coins[kingBefore]++;
                detail = "Hai Citizen rời bàn. Người giữ King nhận 1 coin.";
            }
            else if (result == 0)
            {
                hands[0].Add(p[0]);
                hands[1].Add(p[1]);
                detail = "Hai Slave hòa; cả hai trở về tay.";
            }
            else
            {
                int w = result > 0 ? 0 : 1, l = 1 - w;
                coins[l]++;
                Kind winner = p[w].kind, loser = p[l].kind;
                if (winner == Kind.Slave)
                    p[w].kind = Kind.King;
                hands[w].Add(p[w]);
                if (loser == Kind.Citizen)
                {
                    p[l].kind = Kind.Slave;
                    hands[l].Add(p[l]);
                }

                detail = "Ghế " + (l + 1) + " nhận 1 coin. " + (loser == Kind.Citizen ? "Citizen hóa Slave." : winner == Kind.Slave ? "Slave hóa King; King cũ rời bàn." : "Slave thua rời bàn.");
            }

            history.Add(new TurnRecord{turn = turn, a = a, b = b, text = detail, coinA = coins[0], coinB = coins[1], winner = result == 0 ? -1 : result > 0 ? 0 : 1, kingSeatBefore = kingBefore, kingSeatAfter = KingSeat, reserveAfter = reserve, handA = hands[0].Count, handB = hands[1].Count});
            AwaitingNextTurn = true;
            CheckEndConditions();
            return true;
        }

        // Round-robin, one Citizen per visit. After odd turns seat 0 draws first; after even, seat 1.
        // Skip full hands and stop at 3 cards each or an empty reserve.
        public void NextTurn()
        {
            if (Finished || !AwaitingNextTurn)
                return;
            int first = (turn - 1) % 2;
            while (reserve > 0 && (hands[0].Count < 3 || hands[1].Count < 3))
                for (int step = 0; step < 2 && reserve > 0; step++)
                {
                    int s = (first + step) % 2;
                    if (hands[s].Count >= 3)
                        continue;
                    hands[s].Add(new PlayingCard(nextCardId++, Kind.Citizen));
                    reserve--;
                }

            CheckEndConditions();
            if (Finished)
                return;
            turn++;
            AwaitingNextTurn = false;
            for (int s = 0; s < 2; s++)
            {
                locked[s] = false;
                selected[s] = -1;
            }
        }

        void CheckEndConditions()
        {
            // Every transformation completes first; end conditions then use this priority.
            if (FinishIf(coins[0] >= 5, coins[1] >= 5, "Đạt 5 coin."))
                return;
            if (CitizenCount == 0)
            {
                int k = KingSeat;
                if (FinishIf(k == 0, k == 1, "Không còn Citizen; người giữ King bị phế truất."))
                    return;
            }

            if (reserve == 0)
                FinishIf(hands[0].Count == 0, hands[1].Count == 0, "Hết bài và xấp chung đã cạn.");
        }

        bool FinishIf(bool a, bool b, string reason)
        {
            if (!a && !b)
                return false;
            Finished = true;
            Loser = a == b ? -1 : a ? 0 : 1;
            Reason = a && b ? "Hòa: hai bên cùng thua. " + reason : reason;
            return true;
        }

        public bool Validate(out string issue)
        {
            if (reserve < 0 || reserve > 12)
            {
                issue = "Invalid reserve";
                return false;
            }

            var seen = new HashSet<int>();
            int kings = 0;
            for (int s = 0; s < 2; s++)
            {
                if (hands[s].Count > 3 || coins[s] < 0)
                {
                    issue = "Invalid hand/coin count";
                    return false;
                }

                foreach (var c in hands[s])
                {
                    if (c == null || !seen.Add(c.id) || !Enum.IsDefined(typeof(Kind), c.kind))
                    {
                        issue = "Invalid/duplicate card";
                        return false;
                    }

                    if (c.kind == Kind.King)
                        kings++;
                }
            }

            if (kings != 1)
            {
                issue = "Exactly one King must exist";
                return false;
            }

            issue = "";
            return true;
        }
    }

    public static class MatchAI
    {
        // Only own hand and public reveals enter this function. No opponent hand/selection is accepted.
        public static int Choose(IReadOnlyList<PlayingCard> ownCards, IReadOnlyList<TurnRecord> publicHistory, int ownCoins, int enemyCoins, int kingSeat, int ownSeat, Random rng)
        {
            if (ownCards == null || ownCards.Count == 0)
                return -1;
            if (rng == null)
                throw new ArgumentNullException("rng");
            if (ownSeat < 0 || ownSeat > 1)
                throw new ArgumentOutOfRangeException("ownSeat");
            int citizens = 16, slaves = 1, reserve = 12;
            int[] counts = {3, 3};
            double[] observed = {1, 1, 1};
            if (publicHistory != null)
                foreach (var r in publicHistory)
                {
                    observed[(int)(ownSeat == 0 ? r.b : r.a)]++;
                    int outcome = MatchRules.Compare(r.a, r.b);
                    if (r.a == Kind.Citizen && r.b == Kind.Citizen)
                    {
                        citizens -= 2;
                        counts[0]--;
                        counts[1]--;
                    }
                    else if (outcome != 0)
                    {
                        int loser = outcome > 0 ? 1 : 0;
                        Kind kind = loser == 0 ? r.a : r.b;
                        if (kind == Kind.Citizen)
                        {
                            citizens--;
                            slaves++;
                        }
                        else
                        {
                            slaves--;
                            counts[loser]--;
                        }
                    }

                    int first = (r.turn - 1) & 1;
                    while (reserve > 0 && (counts[0] < 3 || counts[1] < 3))
                        for (int step = 0; step < 2 && reserve > 0; step++)
                        {
                            int seat = (first + step) & 1;
                            if (counts[seat] >= 3)
                                continue;
                            counts[seat]++;
                            reserve--;
                        }
                }

            int mySlaves = 0;
            foreach (var c in ownCards)
                if (c.kind == Kind.Slave)
                    mySlaves++;
            int enemyKing = kingSeat == 1 - ownSeat ? 1 : 0;
            int enemySlave = Math.Max(0, Math.Min(counts[1 - ownSeat] - enemyKing, slaves - mySlaves));
            int enemyCitizen = Math.Max(0, counts[1 - ownSeat] - enemyKing - enemySlave);
            double[] weights = {enemyKing, enemyCitizen, enemySlave};
            double sum = 0;
            for (int k = 0; k < 3; k++)
            {
                weights[k] *= 0.85 + 0.15 * observed[k] / (observed[0] + observed[1] + observed[2]);
                sum += weights[k];
            }

            if (sum <= 0)
                return ownCards[rng.Next(ownCards.Count)].id;
            double best = double.NegativeInfinity;
            int chosen = ownCards[0].id;
            foreach (var c in ownCards)
            {
                double score = 0;
                for (int k = 0; k < 3; k++)
                    if (weights[k] > 0)
                        score += weights[k] / sum * Score(c.kind, (Kind)k, ownCoins, enemyCoins, kingSeat == ownSeat, citizens, ownCards.Count, counts[1 - ownSeat], reserve);
                score += rng.NextDouble() * 0.015;
                if (score > best)
                {
                    best = score;
                    chosen = c.id;
                }
            }

            return chosen;
        }

        static double Score(Kind own, Kind enemy, int mine, int theirs, bool ownKing, int citizens, int ownCount, int enemyCount, int reserve)
        {
            int result = MatchRules.Compare(own, enemy), myAdd = result < 0 ? 1 : 0, theirAdd = result > 0 ? 1 : 0;
            int citizenLoss = 0, myRemoved = 0, theirRemoved = 0;
            bool nextKing = ownKing;
            if (own == Kind.Citizen && enemy == Kind.Citizen)
            {
                myAdd = ownKing ? 1 : 0;
                theirAdd = ownKing ? 0 : 1;
                citizenLoss = 2;
                myRemoved = 1;
                theirRemoved = 1;
            }
            else if (result != 0)
            {
                Kind loser = result > 0 ? enemy : own, winner = result > 0 ? own : enemy;
                if (loser == Kind.Citizen)
                    citizenLoss = 1;
                else if (result > 0)
                    theirRemoved = 1;
                else
                    myRemoved = 1;
                if (winner == Kind.Slave)
                    nextKing = result > 0;
            }

            bool meDead = mine + myAdd >= 5, themDead = theirs + theirAdd >= 5;
            if (meDead || themDead)
                return meDead == themDead ? 0 : meDead ? -1000 : 1000;
            if (citizens - citizenLoss <= 0)
                return nextKing ? -900 : 900;
            if (reserve == 0)
            {
                meDead = ownCount - myRemoved == 0;
                themDead = enemyCount - theirRemoved == 0;
                if (meDead || themDead)
                    return meDead == themDead ? 0 : meDead ? -800 : 800;
            }

            double score = theirAdd * (3 + theirs * 0.65) - myAdd * (3 + mine * 0.8);
            score += (theirRemoved - myRemoved) * (reserve == 0 ? 1.6 : 0.3);
            if (citizens - citizenLoss < 5)
                score += nextKing ? -1.2 : 1.2;
            return score;
        }
    }
}
