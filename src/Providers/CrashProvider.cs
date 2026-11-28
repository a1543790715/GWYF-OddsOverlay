using System;
using System.Collections.Generic;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// Crash (崩溃). SetCrashPoint: point = 1.01 with probability instantCrashChance,
    /// otherwise clamp(1/(u·(1-c)), 1.001, maxPoint) with u ~ U(0,1) → a 1/x Pareto tail.
    /// Cashing out at m pays m·bet (no EstimatedValue), so RTP = m·P(point > m).
    /// </summary>
    public class CrashProvider : IOddsProvider
    {
        public string DisplayName => "崩溃";
        public bool Matches(string typeName) => typeName == "Crash";

        public OddsReport Build(object machine)
        {
            double c = Mathf.Clamp01(R.GetFloat(machine, "instantCrashChance", 0.01f));
            double maxPoint = R.GetFloat(machine, "maxPoint", 100f);
            if (maxPoint <= 1) maxPoint = 100;

            double h = 1.0 / Math.Max(1.0 - c, 1e-4);
            double cap = Math.Min(maxPoint, 1000.0 * h);

            var report = new OddsReport
            {
                Title = DisplayName,
                HeadlineLabel = "命中概率 @ 2.00x",
                Headline = Fmt.Pct(Survival(2.0, c, h, cap)),
                SubLabel = "期望回报率 @ 2.00x",
                Sub = Fmt.Pct(2.0 * Survival(2.0, c, h, cap)),
            };
            report.Rows.Add(new OddsRow("瞬间崩盘概率", Fmt.Pct(c)));
            report.Rows.Add(new OddsRow("公平区起点", Fmt.Mult(Math.Max(1.01, h))));
            report.Rows.Add(new OddsRow("崩盘上限", Fmt.Mult(cap)));

            foreach (double target in new[] { 1.5, 2.0, 3.0, 5.0, 10.0 })
            {
                double p = Survival(target, c, h, cap);
                report.Rows.Add(new OddsRow("@" + Fmt.Mult(target), Fmt.Pct(p) + "  ·  RTP " + Fmt.Pct(target * p)));
            }

            report.Note = "高于 " + Fmt.Mult(h) + " 后赔率完全公平；庄家优势集中在 1.01x–" + Fmt.Mult(h) + " 区间。";
            return report;
        }

        private static double Survival(double x, double c, double h, double cap)
        {
            if (x <= 1.001) return 1.0;
            if (x <= 1.01) return c + (1 - c) * Math.Min(1.0, h / x);
            if (x > cap) return 0;
            return (1 - c) * Math.Min(1.0, h / x);
        }
    }
}
