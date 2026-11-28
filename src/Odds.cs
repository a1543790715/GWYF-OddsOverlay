using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GwyfOdds
{
    public struct OddsRow
    {
        public string Label;
        public string Value;
        public string Hint;
        public OddsRow(string label, string value, string hint = null) { Label = label; Value = value; Hint = hint; }
    }

    /// <summary>What a provider renders for one machine.</summary>
    public sealed class OddsReport
    {
        public string Title = "";                 // machine display name
        public string HeadlineLabel = "中奖概率";
        public string Headline = "—";
        public string SubLabel = "期望回报率 (RTP)";
        public string Sub = "";
        public string Note = "";
        public string Forecast;
        public string ForecastNote;
        public string ForecastLabel = "下一局预测";
        public bool ForecastOk = true;
        public readonly List<OddsRow> Rows = new List<OddsRow>();
        public bool Ok = true;
        public string Error;

        public static OddsReport Fail(string title, string error)
        {
            return new OddsReport { Title = title, Ok = false, Error = error, Headline = "n/a" };
        }
    }

    public static class Fmt
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Pct(double p, int digits = 2)
        {
            if (double.IsNaN(p)) return "—";
            double pct = p * 100.0;
            if (pct > 0 && pct < 0.01) return "<0.01%";
            return pct.ToString("F" + digits, Inv) + "%";
        }

        public static string Mult(double m)
        {
            if (double.IsNaN(m)) return "—";
            return m.ToString("0.###", Inv) + "x";
        }

        public static string Num(double v, int digits = 3) => v.ToString("F" + digits, Inv);

        /// <summary>Fraction of return lost per unit staked (house edge).</summary>
        public static string Edge(double rtp) => Pct(Math.Max(0, 1.0 - rtp));
    }

    /// <summary>Parses an identifier like "2.5x" / "0.5" out of a wheel label if present.</summary>
    public static class LabelParse
    {
        public static bool TryMultiplier(string label, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(label)) return false;
            var sb = new StringBuilder();
            foreach (char c in label)
            {
                if (char.IsDigit(c) || c == '.' || c == ',') sb.Append(c == ',' ? '.' : c);
                else if (sb.Length > 0) break;
            }
            if (sb.Length == 0) return false;
            return double.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}

