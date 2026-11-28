using System;

namespace GwyfOdds
{
    /// <summary>
    /// CoinFlip (剧情硬币) — the end-of-run story flip. It has no stake and no Payout at all
    /// (GameBase.TryStartGame skips the bet for CasinoGameType.CoinFlip), so only the 50/50
    /// physics probability is meaningful.
    /// </summary>
    public class CoinFlipProvider : IOddsProvider
    {
        public string DisplayName => "硬币";
        public bool Matches(string typeName) => typeName == "CoinFlip";

        public OddsReport Build(object machine)
        {
            var report = new OddsReport
            {
                Title = DisplayName,
                Headline = "50.00%",
                SubLabel = "下注金额",
                Sub = "无（剧情硬币）",
            };
            report.Rows.Add(new OddsRow("正面", "50.00%"));
            report.Rows.Add(new OddsRow("反面", "50.00%"));
            report.Rows.Add(new OddsRow("赔付", "—"));
            report.Note = "抛硬币由刚体物理决定，不下注、不参与赌场收益。";
            return report;
        }
    }
}
