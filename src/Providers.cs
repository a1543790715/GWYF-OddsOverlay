using System;

namespace GwyfOdds
{
    /// <summary>A per-machine odds calculator. Implementations must be stateless/cheap or cache internally.</summary>
    public interface IOddsProvider
    {
        /// <summary>Short display name (Chinese) for the machine family.</summary>
        string DisplayName { get; }

        /// <summary>True when this provider understands the concrete machine type name (e.g. "SlotMachine").</summary>
        bool Matches(string typeName);

        /// <summary>Computes the odds report. Must not throw; return OddsReport.Fail instead.</summary>
        OddsReport Build(object machine);
    }

    public static class Providers
    {
        private static readonly IOddsProvider[] All =
        {
            new SlotsProvider(),
            new WheelProvider(),
            new RouletteProvider(),
            new CoinFlipProvider(),
            new PlinkoProvider(),
            new KenoProvider(),
            new MinesProvider(),
            new DragonTowerProvider(),
            new DiceProvider(),
            new CrashProvider(),
            new CrossyRoadProvider(),
            new DuckRaceProvider(),
            new BaccaratProvider(),
            new BlackjackProvider(),
            new PokerProvider(),
            new CrapsProvider(),
        };

        public static IOddsProvider For(string typeName)
        {
            foreach (var p in All) { try { if (p.Matches(typeName)) return p; } catch { } }
            return null;
        }

        public static string[] KnownTypes()
        {
            var names = new string[All.Length];
            for (int i = 0; i < All.Length; i++) names[i] = All[i].GetType().Name;
            return names;
        }
    }
}
