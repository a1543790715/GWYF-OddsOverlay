using System;
using System.Collections.Generic;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// Reads a Wheel component's live geometry and derives exact per-slice probabilities.
    ///
    /// Wheel.FindResult() picks the WheelResult whose world position is nearest to
    /// resultSelector — i.e. nearest in the wheel's local XY plane for markers on one circle.
    /// The continuous wheels spin to a uniform random angle, so P(slice) is the angular
    /// Voronoi cell width; the roulette wheel instead lands on one of 37 discrete orientations.
    /// </summary>
    public static class WheelMath
    {
        public sealed class Slice
        {
            public string Label;
            public double AngleDeg;
            public double Prob;
        }

        public static bool TryRead(object wheel, out List<Slice> slices, out double selectorAngle, out string error)
        {
            slices = new List<Slice>();
            selectorAngle = 0;
            error = null;

            if (wheel == null) { error = "找不到转盘组件"; return false; }

            var results = R.Get(wheel, "Results") as Array;
            if (results == null || results.Length == 0) { error = "转盘上没有扇区"; return false; }

            var wheelTransform = R.Get(wheel, "wheelTransform") as Transform;
            var selector = R.Get(wheel, "resultSelector") as Transform;
            if (wheelTransform == null || selector == null) { error = "缺少转盘/指针引用"; return false; }

            Vector3 selLocal = wheelTransform.InverseTransformPoint(selector.position);
            selectorAngle = Math.Atan2(selLocal.y, selLocal.x) * Mathf.Rad2Deg;

            for (int i = 0; i < results.Length; i++)
            {
                if (!(results.GetValue(i) is Component c) || c == null) continue;
                Vector3 local = wheelTransform.InverseTransformPoint(c.transform.position);
                slices.Add(new Slice
                {
                    Label = R.GetString(c, "result", ""),
                    AngleDeg = Math.Atan2(local.y, local.x) * Mathf.Rad2Deg,
                });
            }
            if (slices.Count == 0) { error = "扇区列表为空"; return false; }
            slices.Sort((a, b) => a.AngleDeg.CompareTo(b.AngleDeg));
            return true;
        }

        /// <summary>Continuous wheel: uniform landing angle → angular Voronoi cell width / 360.</summary>
        public static void AssignContinuousProbabilities(List<Slice> slices)
        {
            int n = slices.Count;
            for (int i = 0; i < n; i++)
            {
                double prev = slices[(i - 1 + n) % n].AngleDeg;
                double next = slices[(i + 1) % n].AngleDeg;
                double gapPrev = Wrap(prev - slices[i].AngleDeg);
                double gapNext = Wrap(next - slices[i].AngleDeg);
                double width = (Math.Abs(gapPrev) + Math.Abs(gapNext)) / 2.0;
                slices[i].Prob = Mathf.Clamp01((float)(width / 360.0));
            }
        }

        /// <summary>
        /// Roulette wheel: rng.Next(0,37) picks one of 37 orientations k·(360/37).
        /// Exact per-orientation winner = nearest marker to the selector, so count the wins.
        /// </summary>
        public static void AssignDiscreteProbabilities(List<Slice> slices, double selectorAngle, int orientations = 37)
        {
            if (slices.Count == 0) return;
            double delta = 360.0 / orientations;
            var hits = new int[slices.Count];

            for (int k = 0; k < orientations; k++)
            {
                double rotation = -k * delta;
                int best = 0;
                double bestDist = double.MaxValue;
                for (int i = 0; i < slices.Count; i++)
                {
                    double d = Math.Abs(Wrap(slices[i].AngleDeg + rotation - selectorAngle));
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                hits[best]++;
            }
            for (int i = 0; i < slices.Count; i++) slices[i].Prob = hits[i] / (double)orientations;
        }

        /// <summary>
        /// Current local Z rotation of the wheel (degrees, -180..180). The game uses DOLocalRotate,
        /// which sets an ABSOLUTE local rotation — the wheel keeps the previous round's angle until
        /// the next tween, so predictions must be expressed relative to this value.
        /// </summary>
        public static double CurrentLocalZ(object wheel)
        {
            var t = R.Get(wheel, "wheelTransform") as Transform;
            return t == null ? 0 : LocalZ(t);
        }

        public static double LocalZ(Transform t)
        {
            if (t == null) return 0;
            double z = t.localEulerAngles.z;
            if (z > 180.0) z -= 360.0;
            return z;
        }

        /// <summary>Which marker ends up nearest the selector after rotating the wheel by rotationDeg.</summary>
        public static string WinnerForRotation(List<Slice> slices, double selectorAngle, double rotationDeg)
        {
            int best = -1;
            double bestDist = double.MaxValue;
            for (int i = 0; i < slices.Count; i++)
            {
                double d = Math.Abs(Wrap(slices[i].AngleDeg + rotationDeg - selectorAngle));
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best >= 0 ? slices[best].Label : null;
        }

        public static double Wrap(double deg)
        {
            deg %= 360.0;
            if (deg > 180.0) deg -= 360.0;
            if (deg < -180.0) deg += 360.0;
            return deg;
        }

        /// <summary>Sum probabilities of every slice carrying this label.</summary>
        public static double LabelProbability(List<Slice> slices, string label)
        {
            double p = 0;
            foreach (var s in slices) if (string.Equals(s.Label, label, StringComparison.Ordinal)) p += s.Prob;
            return p;
        }

        public static double UniqueLabelCount(List<Slice> slices)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in slices) set.Add(s.Label ?? "");
            return set.Count;
        }
    }
}



