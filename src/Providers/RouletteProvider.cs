using System;
using System.Collections;
using System.Collections.Generic;

namespace GwyfOdds
{
    /// <summary>
    /// Roulette (轮盘).
    ///
    /// RouletteWheel.SpinTheWheel draws rng.Next(0,37) → 37 discrete, equiprobable orientations,
    /// so each number has P = 1/37 (derived from the live marker geometry).
    ///
    /// CheckBetWin multipliers: straight 36×, Red/Black/Odd/Even/Low/High 2×, Dozen/Column 3×.
    /// The slip is settled as  gross = Σ b_i·m_i·1[win]  via Payout(Σb_i·m_i / Σb_i, bet = Σb_i),
    /// so every bet type has RTP = 36/37 ≈ 97.30 %.
    /// </summary>
    public class RouletteProvider : IOddsProvider
    {
        public string DisplayName => "轮盘";
        public bool Matches(string typeName) => typeName == "Roulette";

        public OddsReport Build(object machine)
        {
            object wheel = R.Get(machine, "wheel");
            if (!WheelMath.TryRead(wheel, out var slices, out double selectorAngle, out string error))
                return OddsReport.Fail(DisplayName, error);

            WheelMath.AssignDiscreteProbabilities(slices, selectorAngle, 37);

            // P(number) pooled over duplicate markers
            var pNumber = new double[37];
            for (int n = 0; n < 37; n++) pNumber[n] = WheelMath.LabelProbability(slices, n.ToString());

            var red = R.GetStatic(typeof(Roulette), "RedNumbers") as int[];
            var black = R.GetStatic(typeof(Roulette), "BlackNumbers") as int[];
            var col1 = R.GetStatic(typeof(Roulette), "Column1") as int[];
            var col2 = R.GetStatic(typeof(Roulette), "Column2") as int[];
            var col3 = R.GetStatic(typeof(Roulette), "Column3") as int[];

            var bets = ReadBets(machine);
            double ev = GameUtil.EV(machine);

            if (bets.Count == 0) return IdleReport(slices, ev);

            double totalBet = 0;
            var rows = new List<OddsRow>();
            foreach (var kv in bets)
            {
                totalBet += kv.Value;
                double p = BetProbability(kv.Key, pNumber, red, black, col1, col2, col3);
                double m = BetMultiplier(kv.Key, pNumber, red, black, col1, col2, col3, out double pOut);
                rows.Add(new OddsRow(kv.Key + "  " + Fmt.Mult(m), Fmt.Pct(pOut > 0 ? p : 0) + "  ·  " + Fmt.Num(kv.Value, 2)));
            }

            if (totalBet <= 0) return IdleReport(slices, ev);

            // exact slip distribution over the 37 outcomes
            double expGross = 0, pProfit = 0, pAny = 0;
            for (int n = 0; n < 37; n++)
            {
                double gross = 0;
                foreach (var kv in bets) gross += kv.Value * MultiplierFor(kv.Key, n, red, black, col1, col2, col3);
                expGross += pNumber[n] * gross;
                if (gross > totalBet) pProfit += pNumber[n];
                if (gross > 0) pAny += pNumber[n];
            }
            double rtp = expGross / totalBet;

            var report = new OddsReport
            {
                Title = "轮盘",
                Headline = Fmt.Pct(pProfit),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("至少中一注", Fmt.Pct(pAny)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - rtp))));
            report.Rows.Add(new OddsRow("本局下注", Fmt.Num(totalBet, 2)));
            report.Rows.AddRange(rows);
            if (rows.Count > 6) rows.RemoveRange(6, rows.Count - 6);
            report.Note = GameUtil.EvNote(ev) + "；37 个号码等概率，单注 RTP 恒为 36/37。";
            return report;
        }

        private OddsReport IdleReport(List<WheelMath.Slice> slices, double ev)
        {
            var report = new OddsReport
            {
                Title = "轮盘",
                HeadlineLabel = "单注中奖概率",
                Headline = "1/37 = " + Fmt.Pct(1.0 / 37.0),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(36.0 / 37.0 * ev),
            };
            report.Rows.Add(new OddsRow("单号 (36×)", Fmt.Pct(1.0 / 37.0)));
            report.Rows.Add(new OddsRow("红/黑 (2×)", Fmt.Pct(18.0 / 37.0)));
            report.Rows.Add(new OddsRow("单/双 (2×)", Fmt.Pct(18.0 / 37.0)));
            report.Rows.Add(new OddsRow("大/小 (2×)", Fmt.Pct(18.0 / 37.0)));
            report.Rows.Add(new OddsRow("打/列 (3×)", Fmt.Pct(12.0 / 37.0)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(1.0 / 37.0)));
            report.Note = "尚未下注：以上为标准赔率；下注后会按你的注单实时计算整体胜率。";
            return report;
        }

        private static Dictionary<string, double> ReadBets(object machine)
        {
            var result = new Dictionary<string, double>(StringComparer.Ordinal);
            if (!(R.Get(machine, "_bets") is IDictionary dict)) return result;
            foreach (DictionaryEntry entry in dict)
            {
                string key = entry.Key as string;
                if (key == null) continue;
                double v = GameUtil.ToDouble(entry.Value);
                if (v > 0) result[key] = v;
            }
            return result;
        }

        private static readonly Dictionary<string, double> OptionMultiplierCache = new Dictionary<string, double>
        {
            { "Red", 2 }, { "Black", 2 }, { "Odd", 2 }, { "Even", 2 },
            { "Low", 2 }, { "High", 2 },
            { "Dozen1", 3 }, { "Dozen2", 3 }, { "Dozen3", 3 },
            { "Column1", 3 }, { "Column2", 3 }, { "Column3", 3 },
        };

        private static double MultiplierFor(string option, int n, int[] red, int[] black, int[] c1, int[] c2, int[] c3)
        {
            if (int.TryParse(option, out int num)) return num == n ? 36.0 : 0.0;

            switch (option)
            {
                case "Red": return Contains(red, n) ? 2 : 0;
                case "Black": return Contains(black, n) ? 2 : 0;
                case "Odd": return n != 0 && n % 2 == 1 ? 2 : 0;
                case "Even": return n != 0 && n % 2 == 0 ? 2 : 0;
                case "Low": return n >= 1 && n <= 18 ? 2 : 0;
                case "High": return n >= 19 && n <= 36 ? 2 : 0;
                case "Dozen1": return n >= 1 && n <= 12 ? 3 : 0;
                case "Dozen2": return n >= 13 && n <= 24 ? 3 : 0;
                case "Dozen3": return n >= 25 && n <= 36 ? 3 : 0;
                case "Column1": return Contains(c1, n) ? 3 : 0;
                case "Column2": return Contains(c2, n) ? 3 : 0;
                case "Column3": return Contains(c3, n) ? 3 : 0;
                default: return 0;
            }
        }

        private static double BetProbability(string option, double[] pNumber, int[] red, int[] black, int[] c1, int[] c2, int[] c3)
        {
            double p = 0;
            for (int n = 0; n < 37; n++) if (MultiplierFor(option, n, red, black, c1, c2, c3) > 0) p += pNumber[n];
            return p;
        }

        private static double BetMultiplier(string option, double[] pNumber, int[] red, int[] black, int[] c1, int[] c2, int[] c3, out double p)
        {
            p = BetProbability(option, pNumber, red, black, c1, c2, c3);
            if (OptionMultiplierCache.TryGetValue(option, out double m)) return m;
            if (int.TryParse(option, out _)) return 36;
            return 0;
        }

        private static bool Contains(int[] arr, int v)
        {
            if (arr == null) return false;
            for (int i = 0; i < arr.Length; i++) if (arr[i] == v) return true;
            return false;
        }
    }
}
