using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadMansHand.Full
{
    public static class MatchChecks
    {
        static int assertions;
        static void Check(bool ok, string why)
        {
            assertions++;
            if (!ok)
                throw new Exception("Match check: " + why);
        }

        static PlayingCard Card(int id, Kind k)
        {
            return new PlayingCard(id, k);
        }

        static Match Pair(Kind a, Kind b)
        {
            var m = new Match(true, 17);
            m.hands[0].Clear();
            m.hands[1].Clear();
            m.hands[0].Add(Card(0, a));
            m.hands[1].Add(Card(3, b));
            if (a != Kind.King && b != Kind.King)
                m.hands[0].Add(Card(1, Kind.King));
            return m;
        }

        static void Play(Match m, int a = 0, int b = 3)
        {
            Check(m.Lock(0, a, m.lastSequence[0] + 1), "lock seat0");
            Check(m.Lock(1, b, m.lastSequence[1] + 1), "lock seat1");
            Check(m.Resolve(), "resolve locked pair");
        }

        static bool Has(Match m, int seat, int id, Kind kind)
        {
            return m.hands[seat].Exists(c => c.id == id && c.kind == kind);
        }

        static void Valid(Match m)
        {
            string why;
            Check(m.Validate(out why), "invariant " + why);
        }

        [MenuItem("Dead Man's Hand/Full Game/Run Match Checks")]
        public static void Run()
        {
            assertions = 0;
            Pairs();
            Commands();
            Endings();
            Refills();
            Privacy();
            Fuzz();
            Debug.Log("MATCH CHECKS PASSED: " + assertions + " assertions; all 8 legal pairs, end-condition priority, commands, timeouts, refill, AI privacy and 5000 complete seeded matches.");
        }

        static void Pairs()
        {
            int[, ] result = {{0, 1, -1}, {-1, 0, 1}, {1, -1, 0}};
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    if (a == 0 && b == 0)
                    {
                        bool rejected = false;
                        try
                        {
                            MatchRules.Compare(Kind.King, Kind.King);
                        }
                        catch (InvalidOperationException)
                        {
                            rejected = true;
                        }

                        Check(rejected, "reject two Kings");
                        continue;
                    }

                    Check(MatchRules.Compare((Kind)a, (Kind)b) == result[a, b], "cyclic compare " + a + "/" + b);
                    var m = Pair((Kind)a, (Kind)b);
                    int kingBefore = m.KingSeat;
                    Play(m);
                    Valid(m);
                    var r = m.history[0];
                    Check(r.a == (Kind)a && r.b == (Kind)b, "record original kinds before transformation");
                    Check(r.turn == 1 && r.text.Length < 105, "readable complete result");
                    if (a == b)
                    {
                        if (a == 1)
                        {
                            Check(!m.hands[0].Exists(c => c.id == 0) && !m.hands[1].Exists(c => c.id == 3), "both Citizens removed");
                            Check(m.coins[kingBefore] == 1 && m.coins[1 - kingBefore] == 0, "tax follows King");
                        }
                        else
                        {
                            Check(Has(m, 0, 0, Kind.Slave) && Has(m, 1, 3, Kind.Slave), "Slaves return");
                            Check(m.coins[0] + m.coins[1] == 0, "Slave draw no coin");
                        }
                    }
                    else
                    {
                        int w = result[a, b] > 0 ? 0 : 1, l = 1 - w;
                        Kind wk = (Kind)(w == 0 ? a : b), lk = (Kind)(l == 0 ? a : b);
                        int wi = w == 0 ? 0 : 3, li = l == 0 ? 0 : 3;
                        Check(m.coins[l] == 1 && m.coins[w] == 0, "only loser receives coin");
                        Check(Has(m, w, wi, wk == Kind.Slave ? Kind.King : wk), "winner returns/promotes with stable ID");
                        Check(lk == Kind.Citizen ? Has(m, l, li, Kind.Slave) : !m.hands[l].Exists(c => c.id == li), "loser transforms or leaves");
                    }
                }

            var reverseTax = Pair(Kind.Citizen, Kind.Citizen);
            reverseTax.hands[0].RemoveAll(c => c.kind == Kind.King);
            reverseTax.hands[1].Add(Card(4, Kind.King));
            Play(reverseTax);
            Check(reverseTax.coins[1] == 1, "tax seat1 King");
        }

        static void Commands()
        {
            var m = new Match(true, 4);
            Check(!m.Select(-1, 0, 1) && !m.Lock(2, 3, 1), "invalid seats");
            Check(!m.Select(0, 3, 100) && m.lastSequence[0] == 0, "cannot select other hand; invalid command does not consume ordinal");
            Check(m.Select(0, 0, 1), "select first");
            Check(!m.Select(0, 1, 1) && m.selected[0] == 0, "duplicate sequence rejected");
            Check(m.Select(0, 1, 2), "selection can change");
            Check(!m.Lock(0, 1, 2), "lock duplicate rejected");
            Check(m.Lock(0, 1, 3), "new ordinal locks");
            Check(!m.Select(0, 0, 4) && m.selected[0] == 1, "locked selection immutable");
            Check(!m.Resolve() && m.history.Count == 0, "no premature resolution");
            Check(m.Lock(1, 4, 1), "other seat independent ordinal");
            Check(m.Resolve() && m.history.Count == 1, "one resolution");
            int debt = m.coins[0] + m.coins[1];
            Check(!m.Resolve(true) && m.history.Count == 1 && m.coins[0] + m.coins[1] == debt, "idempotent resolution no duplicate coin");
            Check(!m.Select(0, 0, 10), "cannot select during presentation");
            m.NextTurn();
            int reserve = m.reserve;
            m.NextTurn();
            Check(m.turn == 2 && m.reserve == reserve, "NextTurn idempotent");
            Check(!m.Select(0, 0, 2) && m.Select(0, 0, 4), "ordinals survive turns");
            var t = new Match(true, 8);
            Check(t.Select(0, 1, 1), "timeout preselection");
            Check(t.Resolve(true) && t.history[0].a == Kind.Citizen, "timeout uses preselected card");
            var t1 = new Match(false, 91);
            var t2 = new Match(false, 91);
            Check(t1.Resolve(true) && t2.Resolve(true), "timeout chooses without selection");
            Check(t1.selected[0] == t2.selected[0] && t1.selected[1] == t2.selected[1], "timeout seeded deterministic");
            Valid(t1);
            Valid(t2);
            var n = new Match(true, 9);
            n.NextTurn();
            Check(n.turn == 1 && n.reserve == 12, "no early refill");
        }

        static void Endings()
        {
            var fifth = Pair(Kind.Citizen, Kind.King);
            fifth.reserve = 0;
            fifth.coins[0] = 4;
            Play(fifth);
            Check(fifth.Finished && fifth.Loser == 0 && fifth.Reason.Contains("5 coin"), "coin priority over simultaneous Citizen extinction");
            Check(Has(fifth, 0, 0, Kind.Slave) && fifth.CitizenCount == 0, "transform finishes on fifth coin");
            Valid(fifth);
            Check(!fifth.Resolve(true) && !fifth.Select(0, 0, 100), "finished rejects gameplay");
            int endedTurn = fifth.turn;
            fifth.NextTurn();
            Check(fifth.turn == endedTurn, "finished does not advance");
            var throne = Pair(Kind.Slave, Kind.King);
            throne.coins[1] = 4;
            Play(throne);
            Check(throne.Finished && throne.Loser == 1 && throne.KingSeat == 0, "promotion completed on fifth coin");
            Valid(throne);
            var extinct = Pair(Kind.Citizen, Kind.Citizen);
            extinct.reserve = 0;
            Play(extinct);
            Check(extinct.Finished && extinct.Loser == 0 && extinct.Reason.Contains("Citizen"), "last Citizens depose King");
            Valid(extinct);
            var empty = Pair(Kind.Slave, Kind.Citizen);
            empty.reserve = 0;
            empty.hands[0].RemoveAll(c => c.kind == Kind.King);
            empty.hands[1].Add(Card(4, Kind.King));
            Play(empty);
            Check(empty.Finished && empty.Loser == 0 && empty.Reason.Contains("Hết bài"), "empty hand loses when reserve empty");
            Valid(empty);
            var draw = Pair(Kind.Citizen, Kind.Citizen);
            draw.coins[0] = 4;
            draw.coins[1] = 5;
            Play(draw);
            Check(draw.Finished && draw.Loser == -1 && draw.Reason.StartsWith("Hòa"), "defensive same-tier simultaneous threshold is draw");
            var rescue = Pair(Kind.Slave, Kind.Citizen);
            rescue.hands[0].RemoveAll(c => c.kind == Kind.King);
            rescue.hands[1].Add(Card(4, Kind.King));
            rescue.reserve = 1;
            Play(rescue);
            Check(!rescue.Finished && rescue.hands[0].Count == 0, "reserve permits empty hand to refill");
            rescue.NextTurn();
            Check(!rescue.Finished && rescue.reserve == 0 && rescue.hands[0].Count == 1, "refill rescues empty hand");
            Valid(rescue);
        }

        static void Refills()
        {
            var m = new Match(true, 1);
            Play(m, 1, 4);
            Check(m.reserve == 12 && m.hands[0].Count == 2, "draw waits for next turn");
            m.NextTurn();
            Check(m.reserve == 10 && m.hands[0].Count == 3 && m.hands[1].Count == 3, "refill to maximum three");
            Valid(m);
            for (int turn = 1; turn <= 2; turn++)
            {
                var scarce = Pair(Kind.Citizen, Kind.Citizen);
                scarce.hands[0].Add(Card(2, Kind.Slave));
                scarce.hands[1].Add(Card(4, Kind.Slave));
                scarce.hands[1].Add(Card(5, Kind.Citizen));
                scarce.turn = turn;
                scarce.reserve = 1;
                Play(scarce);
                scarce.NextTurn();
                Check(scarce.hands[(turn - 1) % 2].Count == 3 && scarce.hands[turn % 2].Count == 2, "scarce draw alternates priority " + turn);
                Valid(scarce);
            }
        }

        static void Privacy()
        {
            var m = new Match(true, 3);
            var own = new List<PlayingCard>();
            foreach (var c in m.hands[0])
                own.Add(Card(c.id, c.kind));
            int first = MatchAI.Choose(own, m.history, 0, 0, 0, 0, new System.Random(77));
            m.hands[1].Clear();
            m.hands[1].Add(Card(999, Kind.Slave));
            m.selected[1] = 999;
            m.locked[1] = true;
            int second = MatchAI.Choose(own, m.history, 0, 0, 0, 0, new System.Random(77));
            Check(first == second, "hidden hand and lock changes cannot influence AI with identical public inputs");
            Check(own[0].id == 0 && own[0].kind == Kind.King && m.history.Count == 0, "AI does not mutate inputs");
            foreach (var parameter in typeof(MatchAI).GetMethod("Choose").GetParameters())
                Check(parameter.ParameterType != typeof(Match), "AI API cannot inspect Match");
            Check(MatchAI.Choose(new List<PlayingCard>(), m.history, 0, 0, 0, 0, new System.Random(1)) == -1, "AI safely handles empty hand");
            var only = new List<PlayingCard>{Card(23, Kind.Slave)};
            Check(MatchAI.Choose(only, new List<TurnRecord>(), 0, 0, 1, 0, new System.Random(1)) == 23, "single legal AI choice");
        }

        static void Fuzz()
        {
            int maxTurns = 0;
            int[] losers = new int[3];
            for (int seed = 0; seed < 5000; seed++)
            {
                var m = new Match(seed % 2 == 0, seed);
                var rng = new System.Random(seed ^ 58123);
                int moves = 0;
                while (!m.Finished && moves < 250)
                {
                    Valid(m);
                    int oldCitizen = m.CitizenCount, oldReserve = m.reserve;
                    if (seed % 7 == 0)
                    {
                        Check(m.Resolve(true), "fuzz timeout");
                    }
                    else
                    {
                        for (int seat = 0; seat < 2; seat++)
                        {
                            int card = seed % 3 == 0 ? MatchAI.Choose(m.hands[seat], m.history, m.coins[seat], m.coins[1 - seat], m.KingSeat, seat, rng) : m.hands[seat][rng.Next(m.hands[seat].Count)].id;
                            Check(m.hands[seat].Exists(c => c.id == card), "AI/random choice belongs to own hand");
                            Check(m.Lock(seat, card, m.lastSequence[seat] + 1), "fuzz lock");
                        }

                        Check(m.Resolve(), "fuzz resolve");
                    }

                    moves++;
                    Valid(m);
                    Check(m.CitizenCount <= oldCitizen, "Citizens never increase globally");
                    Check(m.history.Count == moves, "exactly one history per turn");
                    Check(m.coins[0] + m.coins[1] <= moves, "at most one coin per turn");
                    m.NextTurn();
                    Valid(m);
                    Check(m.reserve <= oldReserve, "reserve only decreases");
                    if (!m.Finished)
                        Check(m.hands[0].Count > 0 && m.hands[1].Count > 0, "no live empty hand after refill");
                }

                Check(m.Finished, "seed " + seed + " finishes within 250 turns");
                maxTurns = Math.Max(maxTurns, moves);
                losers[m.Loser + 1]++;
            }

            Debug.Log("Match fuzz: 5000 games, max turns=" + maxTurns + ", draws=" + losers[0] + ", seat0 losses=" + losers[1] + ", seat1 losses=" + losers[2]);
        }
    }
}
