using System;

namespace GwyfOdds
{
    /// <summary>
    /// HiLoGame (大小骰). roll = (float)NextDouble(); "under" wins when roll &lt;= t,
    /// "over" when roll &gt;= t, and the win multiplier is EV / P(win)  →  RTP = EV for every t.
    /// </summary>
    public class DiceProvider : IOddsProvider
    {
        public string DisplayName => "大小骰";
        public bool Matches(string typeName) => typeName == "HiLoGame";

        public OddsReport Build(object machine)
        {
            object slider = R.Get(machine, "hiLoSlider");
            double t = slider != null ? R.GetFloat(slider, "currentValue", 0.5f) : 0.5;
            bool isOver = R.GetBool(machine, "_isOver");
            double ev = GameUtil.EV(machine);

            t = Math.Max(0.0005, Math.Min(0.9995, t));
            double p = isOver ? 1.0 - t : t;
            double mult = ev / p;

            double minT = slider != null ? R.GetFloat(slider, "minTargetValue", 5f) / 100.0 : 0.05;
            double maxT = slider != null ? R.GetFloat(slider, "maxTargetValue", 95f) / 100.0 : 0.95;

            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = Fmt.Pct(p),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(ev),
            };
            report.Rows.Add(new OddsRow("方向", isOver ? "大 (OVER)" : "小 (UNDER)"));
            report.Rows.Add(new OddsRow("阈值", (t * 100).ToString("0.0") + "%"));
            report.Rows.Add(new OddsRow("押中赔付", Fmt.Mult(mult)));
            report.Rows.Add(new OddsRow("阈值可调范围", (minT * 100).ToString("0") + "% – " + (maxT * 100).ToString("0") + "%"));
            report.Rows.Add(new OddsRow("盈亏平衡胜率", Fmt.Pct(Math.Min(1, 1.0 / Math.Max(mult, 1e-9)))));
            report.Rows.Add(new OddsRow("庄家优势", Fmt.Pct(Math.Max(0, 1 - ev))));
            report.Note = "赔率随时跟着阈值走：胜率越低赔付越高，任何位置 RTP 都等于本机 EV。";
            return report;
        }
    }
}
