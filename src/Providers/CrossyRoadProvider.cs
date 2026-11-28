using System;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// CrossyRoad (过马路). GetCrashChanceForStep is derived, not stored:
    ///   P(survive step s) = M_s / M_{s+1}   →   P(cash at r) = M_0 / M_r, RTP = M_0.
    /// The stepMultipliers table is therefore literally the probability model.
    /// </summary>
    public class CrossyRoadProvider : IOddsProvider
    {
        public string DisplayName => "过马路";
        public bool Matches(string typeName) => typeName == "CrossyRoad";

        public OddsReport Build(object machine)
        {
            var table = R.Get(machine, "stepMultipliers") as double[];
            if (table == null || table.Length < 2) return OddsReport.Fail(DisplayName, "读取倍率表失败");

            int maxSteps = R.GetInt(machine, "maxSteps", table.Length - 1);
            int maxPlayable = Math.Max(0, Math.Min(maxSteps, table.Length - 1));
            int step = R.GetInt(machine, "_currentStep", 0);

            double M(int s) => table[Mathf.Clamp(s, 0, table.Length - 1)];

            double current = M(step);
            double pCash = step > 0 ? M(0) / current : 1.0;
            double nextFail = 1.0 - M(step) / M(step + 1);
            double pFinish = M(0) / M(maxPlayable);

            var report = new OddsReport
            {
                Title = DisplayName,
                HeadlineLabel = "当前提现成功率",
                Headline = Fmt.Pct(pCash),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(M(0)),
            };
            report.Rows.Add(new OddsRow("已走步数", step + " / " + maxPlayable));
            report.Rows.Add(new OddsRow("当前倍率", Fmt.Mult(current)));
            report.Rows.Add(new OddsRow("下一步失败率", Fmt.Pct(nextFail)));
            report.Rows.Add(new OddsRow("终点倍率", Fmt.Mult(M(maxPlayable))));
            report.Rows.Add(new OddsRow("到达终点概率", Fmt.Pct(pFinish)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - M(0)))));
            report.Note = "RTP 恒等于第一格倍率 " + Fmt.Mult(M(0)) + "，与你在第几步收手无关。";
            return report;
        }
    }
}
