using System;

namespace GwyfOdds
{
    /// <summary>
    /// Craps (双骰, pass line). Come-out 7/11 pays 2×EV, 2/3/12 loses, otherwise a point is set;
    /// repeating the point pays 4×EV, a 7 loses, and after maxPointPhaseThrows unresolved throws
    /// the stake is refunded. Probabilities are the exact 2d6 algebra.
    /// </summary>
    public class CrapsProvider : IOddsProvider
    {
        private static readonly int[] Points = { 4, 5, 6, 8, 9, 10 };
        private static readonly int[] Ways = { 3, 4, 5, 5, 4, 3 };

        public string DisplayName => "双骰";
        public bool Matches(string typeName) => typeName == "Craps";

        public OddsReport Build(object machine)
        {
            int n = R.GetInt(machine, "maxPointPhaseThrows", 10);
            if (n < 1) n = 1;
            double ev = GameUtil.EV(machine);

            double pNatural = 8.0 / 36.0;
            double pCraps = 4.0 / 36.0;
            double b = 6.0 / 36.0;

            double pWin = pNatural;
            double pLose = pCraps;
            double pRefund = 0;
            double pointWin = 0;

            for (int i = 0; i < Points.Length; i++)
            {
                double a = Ways[i] / 36.0;
                double c = 1.0 - a - b;
                double s = Math.Abs(1.0 - c) < 1e-12 ? n : (1.0 - Math.Pow(c, n)) / (1.0 - c);
                double pPoint = a * a * s;
                pWin += pPoint;
                pointWin += pPoint;
                pLose += a * b * s;
                pRefund += a * Math.Pow(c, n);
            }

            double rtp = ev * (2.0 * pNatural + 4.0 * pointWin + 1.0 * pRefund);
            double pProfit = 2.0 * ev > 1.0 ? pWin : 0;

            bool pointPhase = R.GetBool(machine, "_isPointPhase");
            int pointValue = R.GetInt(machine, "_pointValue", 0);
            int throws = R.GetInt(machine, "_pointPhaseThrows", 0);

            var report = new OddsReport
            {
                Title = DisplayName,
                HeadlineLabel = "本局胜率",
                Headline = Fmt.Pct(pWin),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("阶段", pointPhase ? "点数阶段 · 目标 " + pointValue : "首掷 (come-out)"));
            report.Rows.Add(new OddsRow("已投掷(点数阶段)", throws + " / " + n + " 次"));
            report.Rows.Add(new OddsRow("返还 > 本金概率", Fmt.Pct(pProfit)));
            report.Rows.Add(new OddsRow("7/11 首掷通吃", Fmt.Pct(pNatural) + "  ·  2" + Fmt.Mult(2 * ev)));
            report.Rows.Add(new OddsRow("2/3/12 首掷输", Fmt.Pct(pCraps)));
            report.Rows.Add(new OddsRow("点数命中", Fmt.Pct(pointWin) + "  ·  4" + Fmt.Mult(4 * ev)));
            report.Rows.Add(new OddsRow("超时退款", Fmt.Pct(pRefund)));
            report.Note = "EV=" + ev.ToString("0.####") + " 时 " + (rtp > 1 ? "玩家占优" : "庄家占优") +
                          "；赔付按 2×/4× 而非传统 1:1。";
            return report;
        }
    }
}
