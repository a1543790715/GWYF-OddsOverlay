using System;
using System.IO;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// Entry point. Unity calls this once at startup through RuntimeInitializeOnLoads.json
    /// (the manifest the player itself uses for [RuntimeInitializeOnLoadMethod] hooks).
    /// </summary>
    public static class Bootstrap
    {
        public static string LogPath;
        private static bool _initialized;

        public static void Init()
        {
            try
            {
                LogPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "GwyfOddsOverlay.log"));
                Log("[mod] init v" + typeof(Bootstrap).Assembly.GetName().Version + " at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                if (_initialized) { Log("[mod] already initialised"); return; }
                _initialized = true;

                var go = new GameObject("GwyfOddsOverlay");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.AddComponent<OverlayBehaviour>();
                Log("[mod] overlay behaviour attached");
            }
            catch (Exception e)
            {
                Log("[mod] INIT FAILED: " + e);
            }
        }

        public static void Log(string message)
        {
            try
            {
                if (LogPath == null) LogPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "GwyfOddsOverlay.log"));
                File.AppendAllText(LogPath, "[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + message + "\n");
            }
            catch { }
        }
    }
}
