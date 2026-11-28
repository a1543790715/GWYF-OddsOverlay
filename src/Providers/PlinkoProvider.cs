using System;

namespace GwyfOdds
{
    /// <summary>
    /// Plinko (弹珠). Pockets are reached by a symmetric peg lattice, so the design model is
    /// binomial: P(pocket i) = C(R,i)/2^R with R = slotMultipliers.Length − 1 rows.
    /// Payout = slotMultipliers[i] · EV.
    /// </summary>
    public class PlinkoProvider : IOddsProvider
    {
        public string DisplayName => "弹珠";
        public bool Matches(string typeName) => typeName == "Plinko";

        public OddsReport Build(object machine)
        {
            var mults = R.Get(machine, "slotMultipliers") as double[];
            if (mults == null || mults.Length < 2) return OddsReport.Fail(DisplayName, "读取奖池倍率失败");

            int rows = mults.Length - 1;
            int pockets = mults.Length;
            double ev = GameUtil.EV(machine);

            double rtp = 0, winProb = 0, expectedMult = 0;
            int center = pockets / 2;
            double centerP = 0, centerM = 0, edgeP = 0, edgeM = 0;

            for (int i = 0; i < pockets; i++)
            {
                double p = MathUtil.Binomial(rows, i, 0.5);
                double payout = mults[i] * ev;
                rtp += p * payout;
                expectedMult += p * mults[i];
                if (payout > 1.0) winProb += p;
                if (i == center) { centerP = p; centerM = payout; }
                if (i == 0) { edgeP = p; edgeM = payout; }
            }

            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = Fmt.Pct(winProb),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("落袋数 (" + rows + " 排钉子)", pockets + " 格"));
            report.Rows.Add(new OddsRow("中央兜 (" + Fmt.Mult(centerM) + ")", Fmt.Pct(centerP)));
            report.Rows.Add(new OddsRow("边缘兜 (" + Fmt.Mult(edgeM) + ")", Fmt.Pct(edgeP)));
            report.Rows.Add(new OddsRow("期望倍率", Fmt.Mult(expectedMult)));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - rtp))));
            report.Note = GameUtil.EvNote(ev) + "；按二项分布估算，实际受物理碰撞影响会有偏差。";
            return report;
        }
    }
}
