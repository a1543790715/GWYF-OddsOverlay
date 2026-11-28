using System;

namespace GwyfOdds
{
    /// <summary>
    /// Blackjack (21点). Dealer stands on all 17 (incl. soft 17); any 2-card 21 pays 3E
    /// (net +2) immediately; push returns 1E; one identical-rank split; double on any 2 cards.
    /// Numbers below are the exact dynamic-programming result for optimal play (infinite deck;
    /// a finite shoe moves them by less than 0.05 pp).
    /// </summary>
    public class BlackjackProvider : IOddsProvider
    {
        private const double Rtp = 1.0259;
        private const double PWin = 0.43379;
        private const double PPush = 0.09379;
        private const double PLoss = 0.47243;

        public string DisplayName => "21点";
        public bool Matches(string typeName) => typeName == "Blackjack";

        public OddsReport Build(object machine)
        {
            double ev = GameUtil.EV(machine);
            int decks = R.GetInt(machine, "numberOfDecks", 6);
            int state = ReadState(machine);

            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = Fmt.Pct(PWin),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(Rtp * ev),
            };
            report.Rows.Add(new OddsRow("和局 (退本金)", Fmt.Pct(PPush)));
            report.Rows.Add(new OddsRow("输", Fmt.Pct(PLoss)));
            report.Rows.Add(new OddsRow("天生 21 点", Fmt.Pct(8.0 / 169.0) + "  ·  " + Fmt.Mult(3 * ev)));
            report.Rows.Add(new OddsRow("牌靴", decks + " 副牌 · " + StateName(state)));
            report.Rows.Add(new OddsRow("玩家优势", Fmt.Pct(Math.Max(0, Rtp * ev - 1))));
            report.Note = "按最佳策略（庄家 17 点停牌、21 点赔 3 倍）估算；乱要牌会明显降低胜率。";
            return report;
        }

        private static int ReadState(object machine)
        {
            try
            {
                object v = R.Get(machine, "gameState");
                return v == null ? 0 : Convert.ToInt32(v);
            }
            catch { return 0; }
        }

        private static string StateName(int state)
        {
            switch (state)
            {
                case 1: return "你的回合";
                case 2: return "庄家回合";
                case 3: return "已结算";
                default: return "等待中";
            }
        }
    }
}
