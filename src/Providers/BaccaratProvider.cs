using System;

namespace GwyfOdds
{
    /// <summary>
    /// Baccarat (百家乐). The game deals exactly 4 cards (P,D,P,D), no third card, no commission,
    /// and a tie LOSES for Player/Banker bets. Because the deal is symmetric,
    /// P(Player) = P(Banker) = (1 − p_tie)/2 for any shoe; Tie pays 10E.
    /// </summary>
    public class BaccaratProvider : IOddsProvider
    {
        // exact full-shoe p_tie by deck count (28 561-term sum), plus the infinite-shoe limit
        private static readonly double[] TieByDecks =
        {
            0.1025524, // index 0 = infinite shoe
            0.0989922, 0.1006655, 0.1012717, 0.1015834,
            0.1017732, 0.1019009, 0.1019926, 0.1020617,
        };

        public string DisplayName => "百家乐";
        public bool Matches(string typeName) => typeName == "Baccarat";

        public OddsReport Build(object machine)
        {
            int decks = R.GetInt(machine, "numberOfDecks", 8);
            double pTie = decks >= 1 && decks <= 8 ? TieByDecks[decks] : TieByDecks[0];
            double pSide = (1.0 - pTie) / 2.0;
            double ev = GameUtil.EV(machine);

            int betType = ReadBetType(machine);
            string betName = betType == 0 ? "闲 (Player)" : betType == 1 ? "庄 (Banker)" : "和 (Tie)";

            double winProb = betType == 2 ? pTie : pSide;
            double rtp = betType == 2 ? 10.0 * pTie * ev : (1.0 - pTie) * ev;

            var report = new OddsReport
            {
                Title = "百家乐 · " + betName,
                Headline = Fmt.Pct(winProb),
                SubLabel = "期望回报率 (RTP)",
                Sub = Fmt.Pct(rtp),
            };
            report.Rows.Add(new OddsRow("闲 (2×) 胜率", Fmt.Pct(pSide)));
            report.Rows.Add(new OddsRow("庄 (2×) 胜率", Fmt.Pct(pSide)));
            report.Rows.Add(new OddsRow("和 (10×) 胜率", Fmt.Pct(pTie)));
            report.Rows.Add(new OddsRow("闲/庄 RTP", Fmt.Pct((1.0 - pTie) * ev)));
            report.Rows.Add(new OddsRow("和局 RTP", Fmt.Pct(10.0 * pTie * ev)));
            report.Rows.Add(new OddsRow("牌靴", decks + " 副牌"));
            report.Note = "本作无补牌、无佣金，且和局通吃闲/庄；" +
                          (10.0 * pTie * ev > 1 ? "押「和」当前是正期望。" : "押「和」是负期望。");
            return report;
        }

        private static int ReadBetType(object machine)
        {
            try
            {
                object v = R.Get(machine, "NetworkcurrentBetType") ?? R.Get(machine, "currentBetType");
                return v == null ? 0 : Convert.ToInt32(v);
            }
            catch { return 0; }
        }
    }
}
