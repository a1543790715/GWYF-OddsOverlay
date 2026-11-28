using System;

namespace GwyfOdds
{
    /// <summary>
    /// Minesweeper (扫雷). From Minesweeper.SetMines / CalculateCurrentMultiplier:
    ///   M mines placed uniformly among N tiles (partial Fisher–Yates),
    ///   P(survive r reveals) = C(N-M,r)/C(N,r),
    ///   MULT_r = C(N,r)/C(N-M,r) · EV      → RTP = EV at every stopping point.
    /// </summary>
    public class MinesProvider : IOddsProvider
    {
        public string DisplayName => "扫雷";
        public bool Matches(string typeName) => typeName == "Minesweeper";

        public OddsReport Build(object machine)
        {
            int n = R.Count(R.Get(machine, "tiles"));
            if (n == 0) return OddsReport.Fail(DisplayName, "读取格子失败");

            int m = R.GetInt(machine, "_currentMineCount", 0);
            if (m <= 0) m = Math.Max(1, R.GetInt(machine, "minMines", 1));
            m = Math.Min(m, n - 1);

            int revealed = R.Count(R.Get(machine, "_revealedTiles"));
            double ev = GameUtil.EV(machine);

            double survive = MathUtil.Choose(n - m, revealed) / MathUtil.Choose(n, revealed);
            double mult = MathUtil.Choose(n, revealed) / MathUtil.Choose(n - m, revealed) * ev;
            double nextSafe = (double)(n - m - revealed) / (n - revealed);

            var report = new OddsReport { Title = DisplayName };
            report.HeadlineLabel = "存活至今概率";
            report.Headline = Fmt.Pct(survive);
            report.SubLabel = "期望回报率 (RTP)";
            report.Sub = Fmt.Pct(ev);
            report.Rows.Add(new OddsRow("已翻开 / 雷数", revealed + " 格 / " + m + " 雷"));
            report.Rows.Add(new OddsRow("当前倍率", Fmt.Mult(mult)));
            report.Rows.Add(new OddsRow("下一步安全率", Fmt.Pct(nextSafe)));
            report.Rows.Add(new OddsRow("中奖概率 (返还>本金)", Fmt.Pct(mult > 1.0 ? survive : 0)));
            report.Rows.Add(new OddsRow("再来一格雷概率", Fmt.Pct(1 - nextSafe)));
            report.Rows.Add(new OddsRow("清空奖金倍率", Fmt.Mult(MathUtil.Choose(n, n - m) * ev)));
            report.Note = "任意停手点 RTP 都等于本机 EV；多翻一格是纯粹的倍率/风险交换。";
            return report;
        }
    }
}
