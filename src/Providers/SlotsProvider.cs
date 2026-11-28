using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// Slots ("老虎机").
    ///
    /// Reverse-engineered from Assembly-CSharp (Slots / SlotReel / SlotPattern / BoolGrid3x5):
    ///  - SlotReel.UpdateReel fills every visible cell with
    ///        hash(_currentSeed, floor(offset / step), cellIndex) % atlas.Length
    ///    so each cell is an independent uniform draw over that reel's symbol atlas.
    ///  - Slots.GetWinningPatterns() takes the 15 visible symbols (3 reels × 5 rows) and, for each
    ///    SlotPattern whose bool[15] mask has all cells equal, creates a SlotsWinData with
    ///        Multiplier = 1 - 0.5 * (symbolIndex - 1.5)      → 1.75 / 1.25 / 0.75 / 0.25
    ///  - EndGameRoutine accumulates  pattern.multiplier * winData.Multiplier  into _finalMultiplier
    ///    and pays  bet * _finalMultiplier.
    ///
    /// Hence:  P(pattern) = Π(1/N_cell) · min(N_cell)
    ///         E[payout]   = pattern.multiplier · Π(1/N_cell) · Σ_s factor(s)
    /// and the union over patterns is computed exactly by inclusion–exclusion.
    /// </summary>
    public class SlotsProvider : IOddsProvider
    {
        private sealed class Cached
        {
            public double WinAny, WinProfit, Rtp;
            public int PatternCount, TotalPatterns;
            public int[] ReelAtlas;
            public float BestMult; public double BestProb; public int BestCount;
        }

        private static readonly Dictionary<string, Cached> Cache = new Dictionary<string, Cached>();

        public string DisplayName => "老虎机";
        public bool Matches(string typeName) => typeName == "Slots" || typeName == "SlotMachine";

        public OddsReport Build(object machine)
        {
            var patternsObj = R.Get(machine, "patterns");
            var reelsObj = R.Get(machine, "reels");
            int reelCount = R.Count(reelsObj);
            if (patternsObj == null || reelCount == 0) return OddsReport.Fail(DisplayName, "读取滚轮/图案数据失败");

            var reelCells = new List<int>();
            var reelAtlas = new List<int>();
            for (int i = 0; i < reelCount; i++)
            {
                object reel = R.At(reelsObj, i);
                reelAtlas.Add(AtlasLength(reel));
                int symbols = R.Count(R.Get(reel, "symbols"));
                reelCells.Add(symbols > 1 ? symbols - 1 : 5); // GetResult() drops the last (off-screen) symbol
            }

            int cellTotal = 0;
            foreach (int c in reelCells) cellTotal += c;
            if (cellTotal <= 0) return OddsReport.Fail(DisplayName, "滚轮格子数为 0");

            var masks = new List<int[]>();
            var mults = new List<float>();
            int totalPatterns = 0;
            foreach (var p in R.Items(patternsObj))
            {
                totalPatterns++;
                var values = R.Get(R.Get(p, "grid"), "values") as bool[];
                if (values == null) continue;
                int usable = Math.Min(values.Length, cellTotal);
                var idx = new List<int>();
                for (int i = 0; i < usable; i++) if (values[i]) idx.Add(i);
                if (idx.Count < 2) continue;
                masks.Add(idx.ToArray());
                mults.Add(R.GetFloat(p, "multiplier", 1f));
            }
            if (masks.Count == 0) return OddsReport.Fail(DisplayName, "没有有效的中奖图案");

            var cellN = new int[cellTotal];
            {
                int cell = 0;
                for (int r = 0; r < reelCount && cell < cellTotal; r++)
                    for (int k = 0; k < reelCells[r] && cell < cellTotal; k++, cell++) cellN[cell] = reelAtlas[r];
                for (; cell < cellTotal; cell++) cellN[cell] = reelAtlas[reelCount - 1];
            }

            string key = Signature(masks, mults, cellN, cellTotal);
            if (!Cache.TryGetValue(key, out var cached))
            {
                cached = Compute(masks, mults, cellN, cellTotal);
                cached.PatternCount = masks.Count;
                cached.TotalPatterns = totalPatterns;
                cached.ReelAtlas = reelAtlas.ToArray();
                Cache[key] = cached;
            }

            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = Fmt.Pct(cached.WinAny),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(cached.Rtp),
            };
            report.Rows.Add(new OddsRow("净盈利率 (返奖 > 本金)", Fmt.Pct(cached.WinProfit)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - cached.Rtp))));
            report.Rows.Add(new OddsRow("有效中奖图案", cached.PatternCount + " / " + cached.TotalPatterns));
            report.Rows.Add(new OddsRow("符号数 / 每个滚轮", string.Join(" / ", Array.ConvertAll(cached.ReelAtlas, x => x.ToString()))));
            report.Rows.Add(new OddsRow("最易中奖图案", Fmt.Pct(cached.BestProb) + "  (" + Fmt.Mult(cached.BestMult) + " × " + cached.BestCount + "格)"));
            report.Note = "每格符号等概率独立；多条中奖线同时命中时倍率相加。";
            return report;
        }

        private static Cached Compute(List<int[]> masks, List<float> mults, int[] cellN, int cellTotal)
        {
            Func<int, double> factor = s => 1.0 - 0.5 * (s - 1.5);

            double rtp = 0;
            int bestIdx = 0; double bestProb = -1;
            var probs = new double[masks.Count];
            for (int i = 0; i < masks.Count; i++)
            {
                rtp += mults[i] * MathUtil.ExpectedValue(masks[i], cellN, factor);
                probs[i] = MathUtil.EqualProbability(masks[i], cellN);
                if (probs[i] > bestProb) { bestProb = probs[i]; bestIdx = i; }
            }

            double winAny = MathUtil.UnionProbability(masks, cellN, cellTotal, 18);
            double winProfit;
            if (double.IsNaN(winAny))
            {
                MathUtil.Simulate(masks, mults, cellN, cellTotal, 200000, factor, out winAny, out winProfit);
            }
            else
            {
                // Overlaps are rare in practice; Monte-Carlo gives the "profit" variant cheaply once.
                MathUtil.Simulate(masks, mults, cellN, cellTotal, 60000, factor, out _, out winProfit);
            }

            return new Cached
            {
                WinAny = winAny,
                WinProfit = winProfit,
                Rtp = rtp,
                BestMult = mults[bestIdx],
                BestProb = bestProb,
                BestCount = masks[bestIdx].Length,
            };
        }

        private static int AtlasLength(object reel)
        {
            if (R.Get(reel, "atlas") is Array atlas && atlas.Length > 0) return atlas.Length;
            int n = R.Count(R.Get(reel, "symbols"));
            return n > 1 ? n - 1 : 4;
        }

        private static string Signature(List<int[]> masks, List<float> mults, int[] cellN, int cellTotal)
        {
            var sb = new StringBuilder(96);
            sb.Append(cellTotal).Append('|');
            foreach (int n in cellN) sb.Append(n).Append(',');
            for (int i = 0; i < masks.Count; i++)
            {
                sb.Append('|').Append(mults[i].ToString("R")).Append(':');
                foreach (int c in masks[i]) sb.Append(c).Append('.');
            }
            return sb.ToString();
        }
    }
}
