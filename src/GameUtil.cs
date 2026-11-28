using System;

namespace GwyfOdds
{
    /// <summary>Shared accessors for the GameBase family.</summary>
    public static class GameUtil
    {
        /// <summary>GameBase.EstimatedValue (protected) — the global payout dial applied by every game except Crash.</summary>
        public static double EV(object machine)
        {
            try
            {
                object v = R.Get(machine, "EstimatedValue");
                if (v != null) return Convert.ToDouble(v);
            }
            catch { }
            return 1.0;
        }

        public static double ToDouble(object value)
        {
            if (value == null) return 0;
            try
            {
                var t = value.GetType();
                if (t.IsPrimitive) return Convert.ToDouble(value);
                var mant = t.GetField("Mantissa");
                var exp = t.GetField("Exponent");
                if (mant != null && exp != null)
                    return Convert.ToDouble(mant.GetValue(value)) * Math.Pow(10, Convert.ToDouble(exp.GetValue(value)));
                return Convert.ToDouble(value);
            }
            catch { return 0; }
        }

        public static double CurrentBet(object machine)
        {
            try { return ToDouble(R.Get(machine, "currentBet")); }
            catch { return 0; }
        }

        public static bool IsPlaying(object machine)
        {
            try { return R.GetBool(machine, "isPlaying"); } catch { return false; }
        }

        /// <summary>Payout multiplier needed to break even: 1 / EV.</summary>
        public static double BreakEvenMultiplier(double ev) => ev <= 0 ? double.PositiveInfinity : 1.0 / ev;

        /// <summary>Chance that a win with this multiplier actually returns more than the stake.</summary>
        public static bool IsProfitable(double multiplier, double ev) => multiplier * ev > 1.0;

        public static string EvNote(double ev)
        {
            if (ev <= 0) return "EV 无效";
            return "本机 EV = " + ev.ToString("0.####") + "（赔付系数）";
        }
    }
}
