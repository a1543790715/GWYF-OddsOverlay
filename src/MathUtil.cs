using System;
using System.Collections.Generic;

namespace GwyfOdds
{
    /// <summary>Probability helpers shared by the providers.</summary>
    public static class MathUtil
    {
        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// <summary>P(all cells of a pattern show the same symbol) when each cell is uniform over its own N.</summary>
        public static double EqualProbability(int[] cells, int[] cellN)
        {
            int minN = int.MaxValue;
            double prodInv = 1.0;
            foreach (int c in cells)
            {
                int n = Math.Max(1, cellN[c]);
                if (n < minN) minN = n;
                prodInv *= 1.0 / n;
            }
            if (minN == int.MaxValue) minN = 1;
            return prodInv * minN;
        }

        /// <summary>Σ_s P(all cells = s) * factor(s) for an arbitrary per-symbol factor.</summary>
        public static double ExpectedValue(int[] cells, int[] cellN, Func<int, double> factor)
        {
            int minN = int.MaxValue;
            double prodInv = 1.0;
            foreach (int c in cells)
            {
                int n = Math.Max(1, cellN[c]);
                if (n < minN) minN = n;
                prodInv *= 1.0 / n;
            }
            if (minN == int.MaxValue) minN = 1;
            double sum = 0;
            for (int s = 0; s < minN; s++) sum += factor(s);
            return prodInv * sum;
        }

        /// <summary>
        /// Exact P(union of "all cells equal" events) by inclusion–exclusion over the pattern masks.
        /// Returns NaN when there are too many patterns for the exact computation.
        /// </summary>
        public static double UnionProbability(List<int[]> masks, int[] cellN, int cellTotal, int maxPatterns = 18)
        {
            int p = masks.Count;
            if (p == 0) return 0;
            if (p > maxPatterns) return double.NaN;

            double total = 0;
            var parent = new int[cellTotal];
            var gmin = new int[cellTotal];
            int subsets = 1 << p;

            for (int sub = 1; sub < subsets; sub++)
            {
                for (int i = 0; i < cellTotal; i++) parent[i] = -1;

                for (int b = 0; b < p; b++)
                {
                    if ((sub & (1 << b)) == 0) continue;
                    var m = masks[b];
                    if (parent[m[0]] < 0) parent[m[0]] = m[0];
                    for (int k = 1; k < m.Length; k++)
                    {
                        int c = m[k];
                        if (parent[c] < 0) parent[c] = c;
                        int ra = Find(parent, m[0]);
                        int rb = Find(parent, c);
                        if (ra != rb) parent[rb] = ra;
                    }
                }

                for (int i = 0; i < cellTotal; i++) gmin[i] = int.MaxValue;
                double prob = 1.0;
                for (int i = 0; i < cellTotal; i++)
                {
                    if (parent[i] < 0) continue;
                    int root = Find(parent, i);
                    if (cellN[i] < gmin[root]) gmin[root] = cellN[i];
                    prob *= 1.0 / Math.Max(1, cellN[i]);
                }
                for (int i = 0; i < cellTotal; i++)
                    if (parent[i] >= 0 && gmin[i] != int.MaxValue) prob *= gmin[i];

                total += (PopCount(sub) % 2 == 1) ? prob : -prob;
            }
            return Clamp01(total);
        }

        /// <summary>Monte-Carlo estimate of P(any mask matches) and P(total multiplier > 1).</summary>
        public static void Simulate(List<int[]> masks, List<float> mults, int[] cellN, int cellTotal, int samples,
            Func<int, double> symbolFactor, out double winAny, out double winProfit)
        {
            var rng = new System.Random(0x5EED);
            var symbols = new int[cellTotal];
            int wins = 0, profits = 0;
            for (int it = 0; it < samples; it++)
            {
                for (int c = 0; c < cellTotal; c++) symbols[c] = rng.Next(Math.Max(1, cellN[c]));
                double totalMult = 0;
                bool any = false;
                for (int p = 0; p < masks.Count; p++)
                {
                    var m = masks[p];
                    int s0 = symbols[m[0]];
                    bool all = true;
                    for (int k = 1; k < m.Length; k++) if (symbols[m[k]] != s0) { all = false; break; }
                    if (!all) continue;
                    any = true;
                    totalMult += mults[p] * symbolFactor(s0);
                }
                if (any) wins++;
                if (any && totalMult > 1.0) profits++;
            }
            winAny = wins / (double)samples;
            winProfit = profits / (double)samples;
        }

        public static double Binomial(int n, int k, double p)
        {
            if (k < 0 || k > n) return 0;
            double logP = LogChoose(n, k) + k * Math.Log(Math.Max(p, 1e-300)) + (n - k) * Math.Log(Math.Max(1 - p, 1e-300));
            return Math.Exp(logP);
        }

        public static double LogChoose(int n, int k)
        {
            if (k < 0 || k > n) return double.NegativeInfinity;
            k = Math.Min(k, n - k);
            double sum = 0;
            for (int i = 1; i <= k; i++) sum += Math.Log(n - k + i) - Math.Log(i);
            return sum;
        }

        public static double Choose(int n, int k)
        {
            if (k < 0 || k > n) return 0;
            k = Math.Min(k, n - k);
            double r = 1;
            for (int i = 1; i <= k; i++) { r *= n - k + i; r /= i; }
            return r;
        }

        /// <summary>Hypergeometric: P(exactly k hits) when drawing `draws` of `total` with `good` successes.</summary>
        public static double Hypergeometric(int total, int good, int draws, int k)
        {
            if (k < 0 || k > good || draws - k > total - good) return 0;
            return Choose(good, k) * Choose(total - good, draws - k) / Choose(total, draws);
        }

        private static int Find(int[] parent, int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

        private static int PopCount(int v)
        {
            int c = 0;
            while (v != 0) { v &= v - 1; c++; }
            return c;
        }
    }
}
