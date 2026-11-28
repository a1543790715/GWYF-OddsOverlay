using System;
using System.IO;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>Persisted user settings. Serialized by Unity's JsonUtility.</summary>
    [Serializable]
    public class ModConfig
    {
        // visibility / behaviour
        public bool enabled = true;
        public bool showOnlyNearest = true;
        public float maxDistance = 7f;

        // appearance
        public float opacity = 0.88f;      // 0.15 .. 1.0  (window translucency)
        public int fontSize = 15;          // px
        public float panelWidth = 300f;
        public bool showDetails = true;
        public bool showPrediction = true;
        public bool showAnchorLine = true;

        // placement
        public bool anchorToMachine = true; // follow the machine on screen
        public float offsetX = 150f;        // px offset from the machine when anchored
        public float offsetY = -30f;
        public float screenX = 0.70f;       // 0..1, used when not anchored
        public float screenY = 0.30f;

        // keys
        public string toggleKey = "F8";
        public string settingsKey = "F9";

        // learned roulette rotation model (1 = wheel ΔW − ball ΔB); -1 = not calibrated yet
        public int rouletteModel = -1;

        // dev aid: draw a sample panel when no machine is in range (for UI layout checks)
        public bool debugPanel = false;
        public bool startWithSettings = false;

        public static string FilePath =>
            Path.Combine(Path.GetDirectoryName(typeof(ModConfig).Assembly.Location) ?? ".", "GwyfOddsOverlay.cfg.json");

        public static ModConfig Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var cfg = JsonUtility.FromJson<ModConfig>(File.ReadAllText(FilePath));
                    if (cfg != null) return cfg.Sanitized();
                }
            }
            catch (Exception e) { Bootstrap.Log("[cfg] load failed: " + e.Message); }
            return new ModConfig();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Bootstrap.Log("[cfg] save failed: " + e.Message); }
        }

        public ModConfig Sanitized()
        {
            opacity = Mathf.Clamp(opacity, 0.15f, 1f);
            fontSize = Mathf.Clamp(fontSize, 10, 40);
            panelWidth = Mathf.Clamp(panelWidth, 180f, 640f);
            maxDistance = Mathf.Clamp(maxDistance, 1f, 50f);
            offsetX = Mathf.Clamp(offsetX, -2000f, 2000f);
            offsetY = Mathf.Clamp(offsetY, -2000f, 2000f);
            screenX = Mathf.Clamp01(screenX);
            screenY = Mathf.Clamp01(screenY);
            return this;
        }
    }
}



