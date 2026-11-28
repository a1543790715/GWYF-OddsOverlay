using System;

namespace GwyfOdds
{
    /// <summary>
    /// Poker (5-card draw). Keep any subset, one draw, then pay per hand rank:
    /// pair 1E (a push), two pair 2E, trips 3E, straight 4E, flush 6E, full house 9E,
    /// quads 25E, straight flush 50E. Exact enumeration of all deals × 32 hold sets gives
    /// 128.41 % RTP with optimal holds (62.83 % if you never hold anything).
    /// </summary>
    public class PokerProvider : IOddsProvider
    {
        public string DisplayName => "扑克";
        public bool Matches(string typeName) => typeName == "Poker";

        public OddsReport Build(object machine)
        {
            double ev = GameUtil.EV(machine);

            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = Fmt.Pct(0.2436),
                SubLabel = "期望回报率 (RTP · 最优留牌)",
                Sub = Fmt.Pct(1.2841 * ev),
            };
            report.Rows.Add(new OddsRow("一对 (退本金)", Fmt.Pct(0.494338)));
            report.Rows.Add(new OddsRow("高牌 (输)", Fmt.Pct(0.262062)));
            report.Rows.Add(new OddsRow("两对 / 三条", Fmt.Pct(0.128412) + " / " + Fmt.Pct(0.074356)));
            report.Rows.Add(new OddsRow("同花 / 葫芦", Fmt.Pct(0.016264) + " / " + Fmt.Pct(0.011462)));
            report.Rows.Add(new OddsRow("四条 / 同花顺", Fmt.Pct(0.002371) + " / " + Fmt.Pct(0.000149)));
            report.Rows.Add(new OddsRow("乱换牌 RTP", Fmt.Pct(0.628261 * ev)));
            report.Note = "「一对」只退回本金不算赢；留牌选得越准，回报差距越大（62.8% ↔ 128.4%）。";
            return report;
        }
    }
}
