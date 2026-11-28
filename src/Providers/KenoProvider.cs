using System;
using System.Collections.Generic;

namespace GwyfOdds
{
    /// <summary>
    /// Keno (基诺). Reverse-engineered from Keno.GetBalancedMultipliers / GetMultiplier / Hypergeometric:
    ///   m = diamondCount diamonds drawn from N buttons (uniform m-subset),
    ///   k = player picks, hits i ~ Hypergeometric(N, m, k),
    ///   w_i = i^riskRewardRatio (w_0 = 0), S = Σ p(i)·w_i,
    ///   MULT_i = w_i / S · EV      → Σ p(i)·MULT_i = EV, so RTP = EV for any k, m, r.
    /// </summary>
    public class KenoProvider : IOddsProvider
    {
        public string DisplayName => "基诺";
        public bool Matches(string typeName) => typeName == "Keno";

        public OddsReport Build(object machine)
        {
            var buttons = (R.Get(machine, "_buttons") ?? R.Get(machine, "Buttons")) as Array;
            int n = buttons != null ? buttons.Length : 0;
            if (n == 0) return OddsReport.Fail(DisplayName, "读取棋盘失败");

            int m = R.GetInt(machine, "diamondCount", 5);
            int k = R.Count(R.Get(machine, "_selectedButtons"));
            double r = R.GetFloat(machine, "riskRewardRatio", 1f);
            double ev = GameUtil.EV(machine);

            var report = new OddsReport { Title = DisplayName };
            if (k == 0)
            {
                report.Ok = false;
                report.Headline = "—";
                report.Error = "请先在棋盘上选择号码";
                report.Rows.Add(new OddsRow("棋盘 / 开奖数", n + " 格 / " + m + " 个"));
                return report;
            }

            int maxHits = Math.Min(k, m);
            var p = new double[maxHits + 1];
            double sum = 0;
            for (int i = 0; i <= maxHits; i++)
            {
                p[i] = MathUtil.Hypergeometric(n, m, k, i);
                sum += p[i];
            }
            if (sum > 0) for (int i = 0; i <= maxHits; i++) p[i] /= sum;

            var w = new double[maxHits + 1];
            double s = 0;
            for (int i = 1; i <= maxHits; i++) { w[i] = Math.Pow(i, r); s += p[i] * w[i]; }
            if (s <= 0) return OddsReport.Fail(DisplayName, "赔率表计算失败");

            double winProb = 0;
            double rtp = 0;
            int bestHit = -1;
            for (int i = 1; i <= maxHits; i++)
            {
                double mult = w[i] / s * ev;
                rtp += p[i] * mult;
                if (mult * ev > 1.0) winProb += p[i];  // mult already includes ev
                if (mult > 1.0 && (bestHit < 0 || p[i] > p[bestHit])) bestHit = i;
            }

            // mult already has ev folded in; profit test must use the raw payout multiplier
            winProb = 0;
            for (int i = 1; i <= maxHits; i++)
            {
                double mult = w[i] / s * ev;
                if (mult > 1.0) winProb += p[i];
            }

            report.Headline = Fmt.Pct(winProb);
            report.SubLabel = "期望回报率 (RTP)";
            report.Sub = Fmt.Pct(rtp);
            report.Rows.Add(new OddsRow("选号 k / 开奖 m", k + " / " + m + "  (棋盘 " + n + ")"));
            report.Rows.Add(new OddsRow("风险系数 r", r.ToString("0.##")));
            report.Rows.Add(new OddsRow("期望命中数", (k * (double)m / n).ToString("0.00") + " 个"));

            for (int i = maxHits; i >= 1 && report.Rows.Count < 9; i--)
            {
                double mult = w[i] / s * ev;
                if (p[i] < 0.00005) continue;
                report.Rows.Add(new OddsRow("中 " + i + " 个", Fmt.Pct(p[i]) + "  ·  " + Fmt.Mult(mult)));
            }

            report.Note = "赔率表由代码动态平衡：无论选几个号，RTP 恒等于本机 EV。";
            return report;
        }
    }
}

