using System;
using System.Collections.Generic;

namespace GwyfOdds
{
    /// <summary>
    /// MoneyWheel (颜色转盘) and WheelOfFortune (幸运转盘).
    ///
    /// Wheel.SpinTheWheel lands on a uniform random angle, and Wheel.FindResult picks the
    /// WheelResult nearest the selector, so each slice wins with probability = its angular share
    /// (WheelMath.AssignContinuousProbabilities).
    ///
    /// MoneyWheel.HandleWheelStopped hard-codes Green 2x, Blue 3x, Red 5x, Orange 10x and pays
    /// m · EstimatedValue. WheelOfFortune parses the slice label as a decimal multiplier;
    /// "Spin" respins for free (gameTurn++), so P(L) = p_L / (1 − p_Spin).
    /// </summary>
    public class WheelProvider : IOddsProvider
    {
        private static readonly Dictionary<string, double> MoneyMultipliers = new Dictionary<string, double>
        {
            { "Green", 2 }, { "Blue", 3 }, { "Red", 5 }, { "Orange", 10 },
        };

        public string DisplayName => "转盘";
        public bool Matches(string typeName) => typeName == "MoneyWheel" || typeName == "WheelOfFortune";

        public OddsReport Build(object machine)
        {
            string kind = machine.GetType().Name;
            object wheel = R.Get(machine, "wheel");
            if (!WheelMath.TryRead(wheel, out var slices, out double selectorAngle, out string error))
                return OddsReport.Fail(DisplayName, error);

            WheelMath.AssignContinuousProbabilities(slices);
            double ev = GameUtil.EV(machine);

            return kind == "MoneyWheel" ? BuildMoneyWheel(machine, slices, ev) : BuildWheelOfFortune(machine, slices, ev);
        }

        private OddsReport BuildMoneyWheel(object machine, List<WheelMath.Slice> slices, double ev)
        {
            string chosen = R.GetString(machine, "_currentBettingOption", "Green") ?? "Green";
            if (!MoneyMultipliers.ContainsKey(chosen)) chosen = "Green";

            double rtp = 0;
            var byLabel = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var s in slices)
            {
                double m = MoneyMultipliers.TryGetValue(s.Label ?? "", out double mm) ? mm : 0;
                byLabel.TryGetValue(s.Label ?? "", out double acc);
                byLabel[s.Label ?? ""] = acc + s.Prob;
                rtp += s.Prob * m * ev;
            }

            double pChosen = WheelMath.LabelProbability(slices, chosen);
            double chosenMult = MoneyMultipliers[chosen] * ev;
            double winProfit = chosenMult > 1.0 ? pChosen : 0;

            var report = new OddsReport
            {
                Title = "颜色转盘 · " + chosen,
                Headline = Fmt.Pct(winProfit),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("押注颜色胜率", Fmt.Pct(pChosen)));
            report.Rows.Add(new OddsRow("押中赔付", Fmt.Mult(chosenMult)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - rtp))));

            foreach (var kv in MoneyMultipliers)
            {
                if (!byLabel.TryGetValue(kv.Key, out double p) || p <= 0.0001) continue;
                report.Rows.Add(new OddsRow(kv.Key + "  " + Fmt.Mult(kv.Value * ev),
                    Fmt.Pct(p) + "  →  " + Fmt.Pct(p * kv.Value * ev) + " RTP"));
            }

            report.Note = GameUtil.EvNote(ev) + "；概率来自轮盘扇区实际张角。";
            return report;
        }

        private OddsReport BuildWheelOfFortune(object machine, List<WheelMath.Slice> slices, double ev)
        {
            double pSpin = WheelMath.LabelProbability(slices, "Spin");
            double denom = Math.Max(1e-6, 1.0 - pSpin);

            double rtp = 0, winProb = 0;
            var rows = new List<OddsRow>();

            var labels = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var s in slices)
            {
                string label = s.Label ?? "";
                labels.TryGetValue(label, out double acc);
                labels[label] = acc + s.Prob;
            }

            foreach (var kv in labels)
            {
                if (kv.Key == "Spin") continue;
                double m = LabelParse.TryMultiplier(kv.Key, out double parsed) ? parsed : 0;
                double p = kv.Value / denom;
                double payout = m * ev;
                rtp += p * payout;
                if (payout > 1.0) winProb += p;
                if (p > 0.0005) rows.Add(new OddsRow(kv.Key + "  " + Fmt.Mult(payout), Fmt.Pct(p)));
            }

            rows.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));

            var report = new OddsReport
            {
                Title = "幸运转盘",
                Headline = Fmt.Pct(winProb),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("再转一次 (Spin)", Fmt.Pct(pSpin)));
            report.Rows.Add(new OddsRow("平均转动次数", (1.0 / denom).ToString("0.00") + " 次"));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - rtp))));
            report.Rows.AddRange(rows);
            report.Note = GameUtil.EvNote(ev) + "；Spin 扇区免费重转，概率已按重转归一化。";
            return report;
        }
    }
}
