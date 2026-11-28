using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GwyfOdds
{
    public struct ForecastResult
    {
        public bool Ok;
        public string Text;
        public string Note;
        public static ForecastResult None => new ForecastResult { Ok = false, Text = null };
        public static ForecastResult Make(string text, string note = null) => new ForecastResult { Ok = true, Text = text, Note = note };
    }

    /// <summary>
    /// Predicts the next outcome.
    ///
    /// The game's RNG is fully deterministic: GameBase.GetSeededRandom(context) returns
    /// new System.Random(mix(CurrentSeed, daysPassed, machinePos, gameTurn, context)). Instead of
    /// re-implementing that hash, we invoke the game's own method by reflection and replay the
    /// exact draw sequence each game uses. This only works on the server/host — the seed is not
    /// a SyncVar, so a remote client cannot know it.
    /// </summary>
    public static class Predictor
    {
        private static MethodInfo _getSeededRandom;
        private static bool? _rngStable;

        private static object GetSingleton(Type t)
        {
            for (var cur = t; cur != null; cur = cur.BaseType)
            {
                var p = cur.GetProperty("Instance",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (p != null) { try { return p.GetValue(null); } catch { return null; } }
            }
            return null;
        }

        /// <summary>GetSeededRandom falls back to UnityEngine.Random (unpredictable, and it perturbs
        /// the global RNG) when either singleton is missing. Never predict in that case.</summary>
        public static bool SeedAvailable()
        {
            return GetSingleton(typeof(SeededRandomManager)) != null && GetSingleton(typeof(GameManager)) != null;
        }

        public static string SeedInfo(object machine)
        {
            try
            {
                object srm = GetSingleton(typeof(SeededRandomManager));
                object gm = GetSingleton(typeof(GameManager));
                if (srm == null || gm == null) return "seed=unavailable";
                return "seed=" + R.GetInt(srm, "CurrentSeed") + " days=" + R.GetInt(gm, "daysPassed") +
                       " turn=" + R.GetInt(machine, "gameTurn") +
                       " pos=" + machine.GetType().GetProperty("transform")?.GetValue(machine)?.ToString();
            }
            catch { return "seed=?"; }
        }

        private static bool CheckRngStable(object machine)
        {
            if (_rngStable.HasValue) return _rngStable.Value;
            try
            {
                var a = Rng(machine, 0);
                var b = Rng(machine, 0);
                _rngStable = a != null && b != null && a.Next(0, 1000000) == b.Next(0, 1000000);
            }
            catch { _rngStable = false; }
            Bootstrap.Log("[predict] rngStable=" + _rngStable.Value + "  " + SeedInfo(machine));
            return _rngStable.Value;
        }

        public static ForecastResult For(object machine, string typeName)
        {
            try
            {
                if (!R.GetBool(machine, "isServer", false))
                    return new ForecastResult { Ok = false, Text = "需房主", Note = "随机种子未同步，只有主机能预测" };

                if (!SeedAvailable())
                    return new ForecastResult { Ok = false, Text = "种子不可用", Note = "SeededRandomManager/GameManager 尚未就绪" };

                if (!CheckRngStable(machine))
                    return new ForecastResult { Ok = false, Text = "种子不稳定", Note = "GetSeededRandom 走了 UnityEngine.Random 回退" };

                switch (typeName)
                {
                    case "Roulette": return Roulette(machine);
                    case "MoneyWheel": return ContinuousWheel(machine, false);
                    case "WheelOfFortune": return ContinuousWheel(machine, true);
                    case "Crash": return Crash(machine);
                    case "Minesweeper": return Mines(machine);
                    case "DragonTower": return DragonTower(machine);
                    case "CrossyRoad": return CrossyRoad(machine);
                    case "HiLoGame": return HiLo(machine);
                    case "Baccarat": return BaccaratCards(machine);
                    case "Blackjack": return BlackjackCards(machine);
                    case "Poker": return PokerCards(machine);
                    case "Slots": return new ForecastResult { Ok = false, Text = "动画决定", Note = "老虎机结果由停轮动画的偏移决定，无法提前确定" };
                    case "Keno": return new ForecastResult { Ok = false, Text = "共享随机流", Note = "基诺使用共享随机流，预测需要改动游戏状态" };
                    case "Plinko": return new ForecastResult { Ok = false, Text = "物理决定", Note = "弹珠落点由物理引擎决定" };
                    case "Craps": return new ForecastResult { Ok = false, Text = "物理骰子", Note = "骰子由物理引擎决定" };
                    case "DuckRace": return new ForecastResult { Ok = false, Text = "未复现", Note = "赛鸭是逐步物理推进，未做完整复现" };
                    case "CoinFlip": return new ForecastResult { Ok = false, Text = "物理决定", Note = "硬币由物理引擎决定" };
                    default: return ForecastResult.None;
                }
            }
            catch (Exception e)
            {
                return new ForecastResult { Ok = false, Text = "—", Note = e.GetType().Name + ": " + e.Message };
            }
        }

        // ---------------------------------------------------------------- RNG bridge

        private static System.Random Rng(object machine, int context)
        {
            if (_getSeededRandom == null)
            {
                for (var t = machine.GetType(); t != null && _getSeededRandom == null; t = t.BaseType)
                    _getSeededRandom = t.GetMethod("GetSeededRandom",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (_getSeededRandom == null) return null;
            }
            return _getSeededRandom.Invoke(machine, new object[] { context }) as System.Random;
        }

        /// <summary>The two draws a roulette spin consumes: wheel orientation, then ball orientation.</summary>
        public static bool TryRouletteDraws(object machine, out int k1, out int k2)
        {
            k1 = k2 = -1;
            var rng = Rng(machine, 0);
            if (rng == null) return false;
            k1 = rng.Next(0, 37);
            k2 = rng.Next(0, 37);
            return true;
        }

        /// <summary>Rest angle (local Z) the ball wheel will end at, in degrees.</summary>
        public static double BallRestZ(object wheel, int k)
        {
            double delta = 9.72973;
            double minTurn = R.GetFloat(wheel, "minTurnAmount", 3);
            return -(minTurn * 360.0 + k * delta);
        }

        /// <summary>Rest angle (local Z) the wheel will end at, in degrees.</summary>
        public static double WheelRestZ(object wheel, int k)
        {
            double delta = 9.72973;
            double minTurn = R.GetFloat(wheel, "minTurnAmount", 3);
            double final = minTurn * 360.0 + k * delta;
            if (R.GetBool(wheel, "spinDirection", true)) final = -final;
            return -final;
        }

        public static double BallWheelZ(object wheel)
        {
            var t = R.Get(wheel, "ballWheel") as Transform;
            return t == null ? 0 : WheelMath.LocalZ(t);
        }

        // ---------------------------------------------------------------- wheels

        /// <summary>Which rotation model matched the observed rest state (learned at runtime). -1 = unknown.</summary>
        public static int RouletteModel = -1;

        private static ForecastResult Roulette(object machine)
        {
            object wheel = R.Get(machine, "wheel");
            if (!WheelMath.TryRead(wheel, out var slices, out double selectorAngle, out string err))
                return new ForecastResult { Ok = false, Text = "—", Note = err };

            if (!TryRouletteDraws(machine, out int k1, out int k2))
                return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            if (RouletteModel < 0)
                return new ForecastResult { Ok = false, Text = "校准中", Note = "自转一次后会自动识别落点模型" };

            string label = PredictLabel(wheel, slices, selectorAngle,
                WheelMath.CurrentLocalZ(wheel), BallWheelZ(wheel), k1, k2, RouletteModel);

            return ForecastResult.Make(DescribeRoulette(label), "已按服务器种子与校准模型算出落点");
        }

        /// <summary>Applies one of the four candidate rotation models to get the landing label.</summary>
        private static string PredictLabel(object wheel, System.Collections.Generic.List<WheelMath.Slice> slices,
            double selAngle, double wheelZ, double ballZ, int k1, int k2, int model)
        {
            double dW = WheelRestZ(wheel, k1) - wheelZ;
            double dB = BallRestZ(wheel, k2) - ballZ;
            double r;
            switch (model)
            {
                case 0: r = dW; break;
                case 1: r = dW - dB; break;
                case 2: r = -dB; break;
                case 3: r = dW + dB; break;
                default: r = dW - dB; break;
            }
            return WheelMath.WinnerForRotation(slices, selAngle, r);
        }

        /// <summary>After a spin, work out which model reproduces the actual resting position.</summary>
        public static void LearnRoulette(object machine, double preSelAngle, double preWheelZ, double preBallZ, string actual)
        {
            object wheel = R.Get(machine, "wheel");
            if (wheel == null) return;
            if (!WheelMath.TryRead(wheel, out var slices, out _, out _)) return;
            if (!TryRouletteDraws(machine, out int k1, out int k2)) return;

            double dW = WheelRestZ(wheel, k1) - preWheelZ;
            double dB = BallRestZ(wheel, k2) - preBallZ;
            string c0 = WheelMath.WinnerForRotation(slices, preSelAngle, dW);
            string c1 = WheelMath.WinnerForRotation(slices, preSelAngle, dW - dB);
            string c2 = WheelMath.WinnerForRotation(slices, preSelAngle, -dB);
            string c3 = WheelMath.WinnerForRotation(slices, preSelAngle, dW + dB);

            int match = -1;
            if (c0 == actual) match = 0;
            else if (c1 == actual) match = 1;
            else if (c2 == actual) match = 2;
            else if (c3 == actual) match = 3;

            Bootstrap.Log("[verify] Roulette k1=" + k1 + " k2=" + k2 +
                          " actual=" + actual + " c0=" + c0 + " c1=" + c1 + " c2=" + c2 + " c3=" + c3 +
                          " match=" + match);
            if (match >= 0) RouletteModel = match;
        }

        private static string DescribeRoulette(string label)
        {
            if (!int.TryParse(label, out int n)) return label ?? "—";
            string color = "绿色";
            var red = R.GetStatic(typeof(Roulette), "RedNumbers") as int[];
            if (red != null)
            {
                bool isRed = false;
                foreach (int r in red) if (r == n) { isRed = true; break; }
                color = n == 0 ? "绿色" : isRed ? "红色" : "黑色";
            }
            return n + "  ·  " + color;
        }

        private static ForecastResult ContinuousWheel(object machine, bool wheelOfFortune)
        {
            object wheel = R.Get(machine, "wheel");
            if (!WheelMath.TryRead(wheel, out var slices, out double selectorAngle, out string err))
                return new ForecastResult { Ok = false, Text = "—", Note = err };

            var rng = Rng(machine, 0);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            string label = SpinContinuous(wheel, slices, selectorAngle, rng);
            if (wheelOfFortune && label == "Spin")
                return ForecastResult.Make("Spin（免费重转）", "落在 Spin 扇区，不会结算");
            return ForecastResult.Make(label ?? "—", wheelOfFortune ? "倍率取自扇区标签" : "颜色赔率见明细");
        }

        private static string SpinContinuous(object wheel, List<WheelMath.Slice> slices, double selectorAngle, System.Random rng)
        {
            double a = (float)(rng.NextDouble() * 360.0);
            double final = R.GetFloat(wheel, "minTurnAmount", 3) * 360.0 + a;
            if (R.GetBool(wheel, "spinDirection", true)) final = -final;
            double rotation = (-final) - WheelMath.CurrentLocalZ(wheel);
            return WheelMath.WinnerForRotation(slices, selectorAngle, rotation);
        }

        // ---------------------------------------------------------------- simple seeded games

        private static ForecastResult Crash(object machine)
        {
            var rng = Rng(machine, 0);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            double c = Mathf.Clamp01(R.GetFloat(machine, "instantCrashChance", 0.01f));
            float maxPoint = R.GetFloat(machine, "maxPoint", 100f);

            double u = (float)rng.NextDouble();
            double point;
            if (u > c)
            {
                double r = Math.Max((float)rng.NextDouble(), 0.001f);
                double q = Math.Max(1.0 - c, 0.0001);
                point = 1.0 / r / q;
                if (point < 1.001) point = 1.001;
                if (point > maxPoint) point = maxPoint;
            }
            else
            {
                point = 1.01;
            }
            return ForecastResult.Make(point.ToString("0.00") + "x", point <= 1.01 ? "瞬间崩盘" : "回本点以上再提现");
        }

        private static ForecastResult Mines(object machine)
        {
            int n = R.Count(R.Get(machine, "tiles"));
            if (n <= 0) return ForecastResult.None;

            int m = R.GetInt(machine, "_currentMineCount", 0);
            if (m <= 0) m = Math.Max(1, R.GetInt(machine, "minMines", 1));
            m = Math.Min(m, n - 1);

            var rng = Rng(machine, 0);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            var idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = i;
            var mines = new List<int>(m);
            for (int i = 0; i < m; i++)
            {
                int j = rng.Next(i, n);
                int tmp = idx[i]; idx[i] = idx[j]; idx[j] = tmp;
                mines.Add(idx[i]);
            }
            mines.Sort();
            var shown = mines.Count <= 8 ? mines : mines.GetRange(0, 8);
            string text = string.Join(",", shown.ConvertAll(x => (x + 1).ToString()).ToArray());
            if (mines.Count > shown.Count) text += "…";

            string note = "地雷所在格（从 1 开始）";
            if (R.GetBool(machine, "isPlaying", false) && !R.GetBool(machine, "_hasEnded", false))
            {
                var actual = R.Get(machine, "_mineIndexes") as System.Collections.IEnumerable;
                if (actual != null)
                {
                    var set = new HashSet<int>();
                    foreach (var o in actual) set.Add(Convert.ToInt32(o));
                    if (set.Count > 0)
                    {
                        bool same = set.Count == mines.Count;
                        if (same) foreach (int mm in mines) if (!set.Contains(mm)) { same = false; break; }
                        Bootstrap.Log("[verify] mines " + (same ? "OK" : "MISMATCH") +
                                      " predicted=" + string.Join(",", mines.ConvertAll(x => x.ToString()).ToArray()) +
                                      " actual=" + string.Join(",", new List<int>(set).ConvertAll(x => x.ToString()).ToArray()));
                        note = same ? "已与本局实际布雷核对 ✓" : "预测与实际不符 ✗（请把日志发我）";
                    }
                }
            }
            return ForecastResult.Make(text, note);
        }

        private static ForecastResult DragonTower(object machine)
        {
            var floorsObj = R.Get(machine, "floors");
            int floors = R.Count(floorsObj);
            if (floors <= 0) return ForecastResult.None;

            var rng = Rng(machine, 0);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            int current = R.GetInt(machine, "_currentFloor", 0);
            var eggs = new int[floors];
            for (int i = 0; i < floors; i++) eggs[i] = rng.Next(0, 4);

            if (current < floors)
            {
                string note = "选另外 3 个蛋就安全";
                if (R.GetBool(machine, "isPlaying", false))
                {
                    object floor = R.At(floorsObj, current);
                    int actual = R.GetInt(floor, "eggIndex", -1);
                    if (actual >= 0)
                    {
                        bool same = actual == eggs[current];
                        Bootstrap.Log("[verify] dragon floor " + current + " " + (same ? "OK" : "MISMATCH") +
                                      " predicted=" + eggs[current] + " actual=" + actual);
                        note = same ? "已与本层实际龙位核对 ✓" : "预测与实际不符 ✗（请把日志发我）";
                    }
                }
                return ForecastResult.Make("第 " + (current + 1) + " 层 → " + (eggs[current] + 1) + " 号蛋（龙）", note);
            }
            return ForecastResult.Make("已通关", null);
        }

        private static ForecastResult CrossyRoad(object machine)
        {
            var table = R.Get(machine, "stepMultipliers") as double[];
            if (table == null || table.Length < 2) return ForecastResult.None;

            int step = R.GetInt(machine, "_currentStep", 0);
            var rng = Rng(machine, step * 9999);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            double M(int s) => table[Mathf.Clamp(s, 0, table.Length - 1)];
            double crashChance = Mathf.Clamp01((float)(1.0 - M(step) / M(step + 1)));
            double u = (float)rng.NextDouble();

            bool crash = u < crashChance;
            return ForecastResult.Make(crash ? "下一步会踩空 (失败)" : "下一步安全",
                "失败率 " + Fmt.Pct(crashChance) + " · 随机值 " + u.ToString("0.000"));
        }

        private static ForecastResult HiLo(object machine)
        {
            var rng = Rng(machine, 0);
            if (rng == null) return new ForecastResult { Ok = false, Text = "—", Note = "无法取得随机数" };

            object slider = R.Get(machine, "hiLoSlider");
            double t = slider != null ? R.GetFloat(slider, "currentValue", 0.5f) : 0.5;
            bool isOver = R.GetBool(machine, "_isOver");
            double roll = (float)rng.NextDouble();

            bool win = isOver ? roll >= t : roll <= t;
            return ForecastResult.Make(roll.ToString("0.0000") + "  →  " + (win ? "押中" : "押错"),
                (isOver ? "大" : "小") + " · 阈值 " + (t * 100).ToString("0.0") + "%");
        }

        // ---------------------------------------------------------------- card games (deck peek)

        private static ForecastResult BaccaratCards(object machine)
        {
            var deck = R.Get(machine, "deck") as System.Collections.IList;
            if (deck == null || deck.Count < 4) return new ForecastResult { Ok = false, Text = "牌靴未就绪", Note = "牌靴在第一次开局时才洗牌" };

            int p = (CardValue(deck[0]) + CardValue(deck[2])) % 10;
            int d = (CardValue(deck[1]) + CardValue(deck[3])) % 10;
            string text = "闲 " + p + " : 庄 " + d + "  →  " + (p > d ? "闲赢" : d > p ? "庄赢" : "和");
            return ForecastResult.Make(text, "无补牌规则，四张牌即可定局");
        }

        private static ForecastResult BlackjackCards(object machine)
        {
            var deck = R.Get(machine, "deck") as System.Collections.IList;
            if (deck == null || deck.Count < 3) return new ForecastResult { Ok = false, Text = "牌靴未就绪", Note = "牌靴在第一次开局时才洗牌" };

            int c0 = BlackjackValue(deck[0]);
            int c1 = BlackjackValue(deck[2]);
            int up = BlackjackValue(deck[1]);
            int total = c0 + c1;
            if (c0 == 11 && c1 == 11) total = 12;
            else if (total > 21) total -= 10;

            return ForecastResult.Make("你 " + total + " 点 · 庄家明牌 " + up, "仅预测首两张，后续取决于要牌");
        }

        private static ForecastResult PokerCards(object machine)
        {
            var deck = R.Get(machine, "deck") as System.Collections.IList;
            if (deck == null || deck.Count < 5) return new ForecastResult { Ok = false, Text = "牌靴未就绪", Note = "牌靴在第一次开局时才洗牌" };

            var parts = new List<string>(5);
            for (int i = 0; i < 5; i++) parts.Add(CardName(deck[i]));
            return ForecastResult.Make(string.Join(" ", parts.ToArray()), "初始 5 张（换牌前）");
        }

        private static int CardValue(object card)
        {
            int rank = R.GetInt(card, "Rank", 0);
            return rank >= 11 ? 0 : rank;
        }

        private static int BlackjackValue(object card)
        {
            int rank = R.GetInt(card, "Rank", 0);
            if (rank == 1) return 11;
            return rank >= 11 ? 10 : rank;
        }

        private static string CardName(object card)
        {
            int rank = R.GetInt(card, "Rank", 0);
            int suit = R.GetInt(card, "Suit", 0);
            string r = rank == 1 ? "A" : rank <= 10 ? rank.ToString() : rank == 11 ? "J" : rank == 12 ? "Q" : "K";
            string s = suit == 0 ? "♥" : suit == 1 ? "♦" : suit == 2 ? "♣" : "♠";
            return s + r;
        }
    }
}







