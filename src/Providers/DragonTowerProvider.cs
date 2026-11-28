using System;

namespace GwyfOdds
{
    /// <summary>
    /// DragonTower (龙塔). Each floor hides the dragon in one of 4 eggs (rng.Next(0,4)),
    /// so P(reach r) = (3/4)^r and MULT_r = (4/3)^r · EV → RTP = EV at every stage.
    /// </summary>
    public class DragonTowerProvider : IOddsProvider
    {
        public string DisplayName => "龙塔";
        public bool Matches(string typeName) => typeName == "DragonTower";

        public OddsReport Build(object machine)
        {
            int floors = R.Count(R.Get(machine, "floors"));
            if (floors <= 0) return OddsReport.Fail(DisplayName, "读取楼层失败");

            int r = R.GetInt(machine, "_currentFloor", 0);
            double ev = GameUtil.EV(machine);

            double reach = Math.Pow(0.75, r);
            double mult = Math.Pow(4.0 / 3.0, r) * ev;
            double nextMult = Math.Pow(4.0 / 3.0, r + 1) * ev;
            double finalMult = Math.Pow(4.0 / 3.0, floors) * ev;

            var report = new OddsReport
            {
                Title = DisplayName,
                HeadlineLabel = "已到达层数概率",
                Headline = Fmt.Pct(reach),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(ev),
            };
            report.Rows.Add(new OddsRow("楼层进度", r + " / " + floors));
            report.Rows.Add(new OddsRow("当前倍率", Fmt.Mult(mult)));
            report.Rows.Add(new OddsRow("下一层存活率", "75.00%"));
            report.Rows.Add(new OddsRow("下一层倍率", Fmt.Mult(nextMult)));
            report.Rows.Add(new OddsRow("通关倍率", Fmt.Mult(finalMult)));
            report.Rows.Add(new OddsRow("中奖概率 (返还>本金)", Fmt.Pct(mult > 1.0 ? reach : 0)));
            report.Note = GameUtil.EvNote(ev) + "；每层独立 1/4 概率踩雷，任意层停手 RTP 都是 EV。";
            return report;
        }
    }
}
