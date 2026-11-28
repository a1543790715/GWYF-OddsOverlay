using System;

namespace GwyfOdds
{
    /// <summary>
    /// DuckRace (赛鸭). N ducks race with identical movement parameters, so each wins with
    /// probability 1/N; the winning bet pays a flat 4·EV.
    /// </summary>
    public class DuckRaceProvider : IOddsProvider
    {
        public string DisplayName => "赛鸭";
        public bool Matches(string typeName) => typeName == "DuckRace";

        public OddsReport Build(object machine)
        {
            int n = R.Count(R.Get(machine, "ducks"));
            if (n <= 0) return OddsReport.Fail(DisplayName, "读取鸭子失败");

            double ev = GameUtil.EV(machine);
            double p = 1.0 / n;
            double mult = 4.0 * ev;
            double rtp = mult / n;
            int placed = R.GetInt(machine, "_placedBetIndex", -1);

            var report = new OddsReport
            {
                Title = DisplayName,
                HeadlineLabel = "押中冠军概率",
                Headline = Fmt.Pct(p),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("参赛鸭子", n + " 只"));
            report.Rows.Add(new OddsRow("押中赔付", Fmt.Mult(mult)));
            report.Rows.Add(new OddsRow("押注编号", placed >= 0 ? "#" + placed : "未押注"));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - rtp))));
            report.Rows.Add(new OddsRow("中奖概率 (返还>本金)", Fmt.Pct(mult > 1.0 ? p : 0)));
            report.Note = n == 4
                ? "4 只鸭子 × 4 倍赔付 = 公平盘（扣除 EV）。"
                : "赔付固定 4 倍但只有 " + n + " 只鸭子，EV=" + ev.ToString("0.###") + " 时 RTP = " + Fmt.Pct(rtp) + "。";
            return report;
        }
    }
}
