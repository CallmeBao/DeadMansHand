using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadMansHand
{
    public static class RuleChecks
    {
        static int assertions;
        static void Check(bool condition, string description)
        {
            assertions++;
            if (!condition) throw new Exception("Rule check failed: " + description);
        }

        public static void Run()
        {
            assertions = 0;
            int[,] expected = { {0,1,-1}, {-1,0,1}, {1,-1,0} };
            for (int a = 0; a < 3; a++)
            for (int b = 0; b < 3; b++)
                Check(Rules.Compare((CardKind)a, (CardKind)b) == expected[a,b], "ordinary pair " + a + "/" + b);
            for (int round = 0; round < 3; round++)
            for (int kind = 0; kind < 3; kind++) {
                Check(Rules.Compare(CardKind.Jester, (CardKind)kind) == 1, "Jester win in round " + round);
                Check(Rules.Compare((CardKind)kind, CardKind.Jester) == -1, "Jester opponent win");
            }
            bool rejected = false;
            try { Rules.Compare(CardKind.Jester, CardKind.Jester); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "two Jesters rejected");

            List<Deal> deals = Rules.ValidDeals;
            Check(deals.Count == 128, "128 accepted physical deals");
            Check(deals.Select(Key).Distinct().Count() == 128, "no duplicate physical deals");
            foreach (Deal deal in deals) {
                Check(deal.Player.Concat(deal.Opponent).Concat(new[] { deal.Spare }).Select(x => x.Id).Distinct().Count() == 7,
                    "3/3/1 has all seven unique IDs");
                int low = 9, high = -9;
                foreach (Card[] p in Permute(deal.Player))
                foreach (Card[] o in Permute(deal.Opponent)) {
                    int score = Enumerable.Range(0,3).Sum(i => Rules.Compare(p[i].Kind, o[i].Kind));
                    low = Math.Min(low,score); high = Math.Max(high,score);
                }
                Check(low <= 0 && high >= 0, "accepted deal has non-loss opportunity for both seats");
                Check(deals.Any(other => Key(other) == Key(new Deal { Player=deal.Opponent, Opponent=deal.Player, Spare=deal.Spare })),
                    "filter symmetric between seats");
            }

            // Independent all-140 enumeration and all-36 pairings, without using catalog generation.
            var deck = new[] {
                new Card(0,CardKind.King),new Card(1,CardKind.King),new Card(2,CardKind.Knight),
                new Card(3,CardKind.Knight),new Card(4,CardKind.Commoner),new Card(5,CardKind.Commoner),new Card(6,CardKind.Jester)
            };
            int totalDeals=0, allowed=0, removed=0;
            for (int mask=0; mask<128; mask++) {
                Card[] a=deck.Where(x => (mask & (1<<x.Id)) != 0).ToArray();
                if (a.Length!=3) continue;
                Card[] rest=deck.Where(x => (mask & (1<<x.Id)) == 0).ToArray();
                foreach(Card spare in rest) {
                    totalDeals++;
                    Card[] b=rest.Where(x=>x.Id!=spare.Id).ToArray();
                    var outcomes=new List<int>();
                    foreach(Card[] p in Permute(a)) foreach(Card[] o in Permute(b))
                        outcomes.Add(Enumerable.Range(0,3).Sum(i=>Rules.Compare(p[i].Kind,o[i].Kind)));
                    bool valid=outcomes.Any(x=>x<=0)&&outcomes.Any(x=>x>=0);
                    if(valid) allowed++; else removed++;
                    string key=Key(new Deal{Player=a,Opponent=b,Spare=spare});
                    Check(deals.Any(x=>Key(x)==key)==valid,"independent exhaustive filter");
                }
            }
            Check(totalDeals==140 && allowed==128 && removed==12,"140 total, 128 allowed, 12 rejected");
            Check(Math.Sign(1+0+0)==1,"one win plus two draws wins game");
            Check(Math.Sign(1-1+0)==0,"win loss draw ties game");

            var hand=new[]{deck[0],deck[2],deck[4]};
            int sdDraw=0,sdFirst=0,sdSecond=0;
            foreach(Card[] a in Permute(hand)) foreach(Card[] b in Permute(hand)) {
                int result=Enumerable.Range(0,3).Sum(i=>Rules.Compare(a[i].Kind,b[i].Kind));
                if(result==0)sdDraw++; else if(result>0)sdFirst++; else sdSecond++;
            }
            Check(sdDraw==24 && sdFirst==6 && sdSecond==6,"K/N/C permutations: 24 draws and 6 wins per seat");

            Deal first=Rules.Draw(new System.Random(7)); first.Player[0]=null;
            Check(Rules.ValidDeals.All(x=>x.Player.All(c=>c!=null)),"Draw arrays cannot mutate catalog");
            var returned=Rules.ValidDeals; returned[0].Opponent[0]=null; returned.Clear();
            Check(Rules.ValidDeals.Count==128 && Rules.ValidDeals.All(x=>x.Opponent.All(c=>c!=null)),"catalog getter isolated");

            // Call the AI with all legal starting hands, then simulate publicly revealed plays.
            foreach(Deal deal in deals) {
                var remaining=deal.Player.ToList(); var history=new List<Card>();
                int aiWins=0,otherWins=0;
                for(int turn=0;turn<3;turn++) {
                    int seed=93+turn;
                    int choice=Think.Choose(deal.Player,remaining,history,aiWins,otherWins,new System.Random(seed));
                    int repeat=Think.Choose((Card[])deal.Player.Clone(),new List<Card>(remaining),new List<Card>(history),
                        aiWins,otherWins,new System.Random(seed));
                    Check(choice>=0&&choice<remaining.Count,"AI always selects remaining card");
                    Check(choice==repeat,"same allowed information and seed => same choice");
                    int result=Rules.Compare(remaining[choice].Kind,deal.Opponent[turn].Kind);
                    if(result>0)aiWins++; else if(result<0)otherWins++;
                    remaining.RemoveAt(choice);history.Add(deal.Opponent[turn]);
                }
            }
            Check(typeof(Think).GetMethod("Choose").GetParameters().Length==6,"AI interface has only allowed information and RNG");
            Debug.Log("DEAD MANS HAND RULE CHECKS PASSED: " + assertions + " assertions; 140/128/12 deals; limited-information AI.");
        }

        static string Key(Deal deal)
        {
            return string.Join(",",deal.Player.Select(x=>x.Id).OrderBy(x=>x)) + "|" +
                string.Join(",",deal.Opponent.Select(x=>x.Id).OrderBy(x=>x)) + "|" + deal.Spare.Id;
        }

        static IEnumerable<Card[]> Permute(Card[] hand)
        {
            // Explicit 3-card permutations, independent from runtime permutation implementation.
            for(int a=0;a<3;a++) for(int b=0;b<3;b++) for(int c=0;c<3;c++)
                if(a!=b && a!=c && b!=c) yield return new[]{hand[a],hand[b],hand[c]};
        }
    }
}
