using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GwyfOdds
{
    /// <summary>
    /// Draws a translucent odds panel for the casino machine the player is standing at.
    ///
    /// Targeting: every GameBase in the scene is tracked; the panel follows the machine that is
    /// in play, otherwise the nearest one in front of the camera within MaxDistance. When
    /// showOnlyNearest is off, every machine in range gets its own panel.
    /// </summary>
    public class OverlayBehaviour : MonoBehaviour
    {
        private sealed class View
        {
            public UnityEngine.Object Machine;
            public string TypeName;
            public string DisplayName;
            public OddsReport Report;
            public Vector3 WorldPos;
            public float Distance;
            public bool Playing;
            public float NextCompute;
            public Vector2 AnchorGui;
            public int ForecastTurn = int.MinValue;
            public string CachedForecast;
            public string CachedForecastNote;
            public bool CachedForecastOk;
            public string CachedForecastLabel;
            public double LastWheelZ;
            public double PreSelAngle, PreWheelZ, PreBallZ;
            public int PreTurn = int.MinValue;
            public bool PreValid;
            public float WheelStableSince;
            public int VerifiedTurn = int.MinValue;
        }

        private ModConfig _cfg;
        private Font _font;
        private Texture2D _white;
        private readonly List<View> _views = new List<View>();
        private float _nextScan;
        private bool _settings;
        private bool _dirty;
        private float _lastChange;
        private View _dragging;
        private Vector2 _dragStartMouse;
        private float _dragStartOffsetX, _dragStartOffsetY, _dragStartScreenX, _dragStartScreenY;
        private string _scanSignature;
        private bool _loggedInitialDump;
        private bool _loggedInputState;

        private GUIStyle _sTitle, _sBig, _sLabel, _sValue, _sSmall, _sButton, _sForecast;
        private int _styleFont = -1;
        private OddsReport _debugReport;

        private static readonly Color Accent = new Color(0.35f, 1f, 0.72f, 1f);
        private static readonly Color AccentDim = new Color(0.35f, 1f, 0.72f, 0.65f);
        private static readonly Color TextColor = new Color(0.95f, 0.97f, 1f, 1f);
        private static readonly Color SubColor = new Color(0.72f, 0.78f, 0.86f, 1f);
        private static readonly Color WarnColor = new Color(1f, 0.72f, 0.35f, 1f);
        private static readonly Color ForecastColor = new Color(1f, 0.82f, 0.38f, 1f);

        private void Awake()
        {
            _cfg = ModConfig.Load();
            _settings = _cfg.startWithSettings;
            Predictor.RouletteModel = _cfg.rouletteModel;
            _white = Texture2D.whiteTexture;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 16);
            }
            catch (Exception e) { Bootstrap.Log("[ui] font fallback failed: " + e.Message); }
            Bootstrap.Log("[ui] ready; rouletteModel=" + _cfg.rouletteModel + " cfg=" + JsonUtility.ToJson(_cfg));
        }

        private void Update()
        {
            // NOTE: this game uses the new Input System exclusively — UnityEngine.Input throws
            // InvalidOperationException here, which would abort everything below. All hotkeys are
            // handled from IMGUI events in OnGUI() instead.
            try
            {
                if (!_loggedInputState && Time.unscaledTime > 3f)
                {
                    _loggedInputState = true;
                    Bootstrap.Log("[input] newInputAvailable=" + NInput.Available +
                                  " keyboardType=" + (NInput.Available ? "found" : "missing"));
                }

                if (NInput.Available) HandleHotkeysNewInput();

                if (_dirty && Time.unscaledTime - _lastChange > 0.6f) { _dirty = false; _cfg.Save(); }

                if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 0.75f; ScanMachines(); }

                if (!_loggedInitialDump && Time.unscaledTime > 6f && _views.Count > 0)
                {
                    _loggedInitialDump = true;
                    DumpDiagnostics();
                }

                ComputeDueReports();
            }
            catch (Exception e)
            {
                Bootstrap.Log("[update] " + e);
            }
        }

        /// <summary>Hotkeys through the Input System package (preferred when available).</summary>
        private void HandleHotkeysNewInput()
        {
            if (NInput.Down(_cfg.toggleKey)) { Bootstrap.Log("[key] toggle"); _cfg.enabled = !_cfg.enabled; return; }
            if (NInput.Down(_cfg.settingsKey)) { Bootstrap.Log("[key] settings"); _settings = !_settings; return; }
            if (NInput.Down("F10")) { Bootstrap.Log("[key] F10"); DumpDiagnostics(); return; }

            bool ctrl = NInput.Held("LeftControl") || NInput.Held("RightControl");
            if (!ctrl) return;
            float step = (NInput.Held("LeftShift") || NInput.Held("RightShift")) ? 40f : 8f;
            bool moved = false;
            if (NInput.Down("LeftArrow")) { _cfg.offsetX -= step; moved = true; }
            if (NInput.Down("RightArrow")) { _cfg.offsetX += step; moved = true; }
            if (NInput.Down("UpArrow")) { _cfg.offsetY -= step; moved = true; }
            if (NInput.Down("DownArrow")) { _cfg.offsetY += step; moved = true; }
            if (NInput.Down("PageUp")) { _cfg.fontSize = Mathf.Clamp(_cfg.fontSize + 1, 10, 40); moved = true; }
            if (NInput.Down("PageDown")) { _cfg.fontSize = Mathf.Clamp(_cfg.fontSize - 1, 10, 40); moved = true; }
            if (NInput.Down("Insert")) { _cfg.opacity = Mathf.Clamp(_cfg.opacity + 0.05f, 0.15f, 1f); moved = true; }
            if (NInput.Down("Delete")) { _cfg.opacity = Mathf.Clamp(_cfg.opacity - 0.05f, 0.15f, 1f); moved = true; }
            if (moved) { _styleFont = -1; MarkDirty(); }
        }

        /// <summary>Hotkeys via IMGUI events (fallback when the Input System is unavailable).</summary>
        private void HandleHotkeys()
        {
            var e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;

            if (e.keyCode == ParseKey(_cfg.toggleKey, KeyCode.F8)) { Bootstrap.Log("[key] toggle(imgui)"); _cfg.enabled = !_cfg.enabled; e.Use(); return; }
            if (e.keyCode == ParseKey(_cfg.settingsKey, KeyCode.F9)) { Bootstrap.Log("[key] settings(imgui)"); _settings = !_settings; e.Use(); return; }
            if (e.keyCode == KeyCode.F10) { Bootstrap.Log("[key] F10(imgui)"); DumpDiagnostics(); e.Use(); return; }

            if (!e.control) return;

            float step = e.shift ? 40f : 8f;
            bool moved = false;
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow: _cfg.offsetX -= step; moved = true; break;
                case KeyCode.RightArrow: _cfg.offsetX += step; moved = true; break;
                case KeyCode.UpArrow: _cfg.offsetY -= step; moved = true; break;
                case KeyCode.DownArrow: _cfg.offsetY += step; moved = true; break;
                case KeyCode.PageUp: _cfg.fontSize = Mathf.Clamp(_cfg.fontSize + 1, 10, 40); moved = true; break;
                case KeyCode.PageDown: _cfg.fontSize = Mathf.Clamp(_cfg.fontSize - 1, 10, 40); moved = true; break;
                case KeyCode.Insert: _cfg.opacity = Mathf.Clamp(_cfg.opacity + 0.05f, 0.15f, 1f); moved = true; break;
                case KeyCode.Delete: _cfg.opacity = Mathf.Clamp(_cfg.opacity - 0.05f, 0.15f, 1f); moved = true; break;
            }
            if (moved) { _styleFont = -1; MarkDirty(); e.Use(); }
        }

        /// <summary>Camera.main can be null in UI-only scenes; fall back to any active camera.</summary>
        private static Camera ActiveCamera()
        {
            var cam = Camera.main;
            if (cam != null) return cam;
            var all = Camera.allCameras;
            if (all != null && all.Length > 0) return all[0];
            return null;
        }

        private static KeyCode ParseKey(string name, KeyCode fallback)
        {
            try { return string.IsNullOrEmpty(name) ? fallback : (KeyCode)Enum.Parse(typeof(KeyCode), name, true); }
            catch { return fallback; }
        }

        // ---------------------------------------------------------------- discovery / targeting

        private void ScanMachines()
        {
            Camera cam = ActiveCamera();
            if (cam == null) { _views.Clear(); Bootstrap.Log("[scan] no camera in scene"); return; }

            UnityEngine.Object[] found;
            try { found = UnityEngine.Object.FindObjectsOfType(typeof(GameBase)); }
            catch (Exception e) { Bootstrap.Log("[scan] " + e.Message); return; }

            var next = new List<View>(found.Length);
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            foreach (var obj in found)
            {
                if (!(obj is Component behaviour)) continue;
                Vector3 worldPos = behaviour.transform.position;
                Vector3 delta = worldPos - camPos;

                View v = null;
                foreach (var e in _views) if (ReferenceEquals(e.Machine, obj)) { v = e; break; }
                if (v == null)
                {
                    v = new View
                    {
                        Machine = obj,
                        TypeName = obj.GetType().Name,
                        DisplayName = SafeGameName(obj, obj.GetType().Name),
                        Report = null,
                        NextCompute = 0f,
                    };
                }
                v.WorldPos = worldPos + Vector3.up * 0.35f;
                v.Distance = delta.magnitude;
                v.Playing = R.GetBool(obj, "isPlaying");
                next.Add(v);
                _ = camFwd;
            }
            _views.Clear();
            _views.AddRange(next);

            string signature = BuildScanSignature();
            if (signature != _scanSignature)
            {
                _scanSignature = signature;
                Bootstrap.Log("[scan] " + signature);
            }
        }

        private string BuildScanSignature()
        {
            var names = new List<string>(_views.Count);
            foreach (var v in _views) names.Add(v.TypeName);
            names.Sort(StringComparer.Ordinal);
            return names.Count + ":" + string.Join(",", names.ToArray());
        }

        private static string SafeGameName(UnityEngine.Object machine, string fallback)
        {
            try
            {
                var prop = machine.GetType().GetProperty("GameName");
                var val = prop != null ? prop.GetValue(machine) as string : null;
                if (!string.IsNullOrEmpty(val)) return val;
            }
            catch { }
            return fallback;
        }

        /// <summary>Machines to render this frame, ordered best-first.</summary>
        private List<View> SelectVisible(out Camera cam)
        {
            var list = new List<View>();
            cam = ActiveCamera();
            if (cam == null) return list;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            var candidates = new List<View>();
            foreach (var v in _views)
            {
                if (v.Distance > _cfg.maxDistance) continue;
                Vector3 dir = (v.WorldPos - camPos);
                if (dir.sqrMagnitude > 0.0001f)
                {
                    dir.Normalize();
                    if (Vector3.Dot(camFwd, dir) < 0.05f) continue; // behind / sharply to the side
                }
                candidates.Add(v);
            }

            candidates.Sort((a, b) =>
            {
                float sa = a.Playing ? a.Distance - 1000f : a.Distance;
                float sb = b.Playing ? b.Distance - 1000f : b.Distance;
                return sa.CompareTo(sb);
            });

            if (_cfg.showOnlyNearest)
            {
                if (candidates.Count > 0) list.Add(candidates[0]);
            }
            else
            {
                list.AddRange(candidates);
            }
            return list;
        }

        private void AttachForecast(View v)
        {
            try
            {
                int turn = R.GetInt(v.Machine, "gameTurn", int.MinValue);
                bool playing = R.GetBool(v.Machine, "isPlaying");

                // Must run before the cache shortcut below, otherwise it never executes mid-round.
                VerifyWheel(v, turn, playing);

                if (!playing && v.TypeName == "Roulette") CacheRouletteState(v, turn);

                // While a round runs the RNG has already been consumed; keep the value that was
                // predicted while the machine was idle so the text does not jump around.
                if (playing && v.ForecastTurn == turn && v.CachedForecast != null)
                {
                    v.Report.Forecast = v.CachedForecast;
                    v.Report.ForecastNote = v.CachedForecastNote;
                    v.Report.ForecastOk = v.CachedForecastOk;
                    v.Report.ForecastLabel = v.CachedForecastLabel;
                    return;
                }

                var f = Predictor.For(v.Machine, v.TypeName);
                if (string.IsNullOrEmpty(f.Text)) return;

                v.Report.Forecast = f.Text;
                v.Report.ForecastNote = f.Note;
                v.Report.ForecastOk = f.Ok;
                v.Report.ForecastLabel = playing ? "本局结果" : "下一局预测";

                v.ForecastTurn = turn;
                v.CachedForecast = f.Text;
                v.CachedForecastNote = f.Note;
                v.CachedForecastOk = f.Ok;
                v.CachedForecastLabel = v.Report.ForecastLabel;
            }
            catch (Exception e) { Bootstrap.Log("[predict] " + e.Message); }
        }

        /// <summary>
        /// Once a wheel has come to rest, the true slice can be read straight from the scene geometry.
        /// Compare it with the value predicted while idle and log the verdict.
        /// </summary>
        private void VerifyWheel(View v, int turn, bool playing)
        {
            if (!playing) return;
            if (v.TypeName != "Roulette" && v.TypeName != "MoneyWheel" && v.TypeName != "WheelOfFortune") return;
            if (v.CachedForecast == null || v.ForecastTurn != turn) return;
            if (v.VerifiedTurn == turn) return;

            object wheel = R.Get(v.Machine, "wheel");
            if (wheel == null) return;

            double z = WheelMath.CurrentLocalZ(wheel);
            if (Math.Abs(z - v.LastWheelZ) > 0.05)
            {
                v.LastWheelZ = z;
                v.WheelStableSince = Time.unscaledTime;
                return;
            }
            if (v.WheelStableSince <= 0f) { v.WheelStableSince = Time.unscaledTime; return; }
            if (Time.unscaledTime - v.WheelStableSince < 0.35f) return;

            if (!WheelMath.TryRead(wheel, out var slices, out double selectorAngle, out _)) return;
            string actual = WheelMath.WinnerForRotation(slices, selectorAngle, 0);

            string predicted = v.CachedForecast;
            int cut = predicted.IndexOf("  ·", StringComparison.Ordinal);
            if (cut > 0) predicted = predicted.Substring(0, cut);

            bool ok = string.Equals(predicted.Trim(), actual, StringComparison.Ordinal);
            v.VerifiedTurn = turn;
            Bootstrap.Log("[verify] " + v.TypeName + " turn=" + turn + " " + (ok ? "OK" : "MISMATCH") +
                          " predicted=" + predicted + " actual=" + actual);

            if (v.TypeName == "Roulette" && v.PreValid && v.PreTurn == turn)
            {
                Predictor.LearnRoulette(v.Machine, v.PreSelAngle, v.PreWheelZ, v.PreBallZ, actual);
                if (Predictor.RouletteModel >= 0 && _cfg.rouletteModel != Predictor.RouletteModel)
                {
                    _cfg.rouletteModel = Predictor.RouletteModel;
                    _cfg.Save();
                    Bootstrap.Log("[predict] roulette model saved = " + _cfg.rouletteModel);
                }
            }
        }

        /// <summary>Snapshot the roulette geometry while idle; needed to reconstruct the resting state.</summary>
        private void CacheRouletteState(View v, int turn)
        {
            try
            {
                object wheel = R.Get(v.Machine, "wheel");
                if (wheel == null) return;
                if (!WheelMath.TryRead(wheel, out _, out double sel, out _)) return;
                v.PreSelAngle = sel;
                v.PreWheelZ = WheelMath.CurrentLocalZ(wheel);
                v.PreBallZ = Predictor.BallWheelZ(wheel);
                v.PreTurn = turn;
                v.PreValid = true;
            }
            catch { }
        }

        private void ComputeDueReports()
        {
            float now = Time.unscaledTime;
            float nearLimit = Mathf.Max(12f, _cfg.maxDistance * 2f);
            foreach (var v in _views)
            {
                if (v.Distance > nearLimit) continue;
                if (now < v.NextCompute && v.Report != null) continue;
                v.NextCompute = now + 0.5f;
                try
                {
                    var provider = Providers.For(v.TypeName);
                    v.Report = provider != null
                        ? provider.Build(v.Machine)
                        : new OddsReport { Title = v.DisplayName, Ok = false, Headline = "n/a", Error = "该游戏机暂未支持" };
                    if (_cfg.showPrediction && v.Report != null && v.Report.Ok) AttachForecast(v);
                }
                catch (Exception e)
                {
                    v.Report = new OddsReport
                    {
                        Title = v.DisplayName,
                        Ok = false,
                        Headline = "n/a",
                        Error = e.GetType().Name + ": " + e.Message
                    };
                    Bootstrap.Log("[odds] " + v.TypeName + " failed: " + e);
                }
            }
        }

        /// <summary>F10: dump every machine in the scene and its computed odds to the log.</summary>
        private void DumpDiagnostics()
        {
            var sb = new StringBuilder();
            sb.Append("[diag] ").Append(_views.Count).Append(" machine(s) in scene, camera=");
            var cam = Camera.main;
            sb.Append(cam != null ? cam.transform.position.ToString("F1") : "null").Append('\n');

            foreach (var v in _views)
            {
                sb.Append("  - ").Append(v.TypeName)
                  .Append("  dist=").Append(v.Distance.ToString("F1"))
                  .Append("  playing=").Append(v.Playing)
                  .Append("  provider=").Append(Providers.For(v.TypeName) != null ? "yes" : "NO")
                  .Append("  report=").Append(DescribeReport(v))
                  .Append('\n');
            }
            Bootstrap.Log(sb.ToString());
        }

        private string DescribeReport(View v)
        {
            try
            {
                var provider = Providers.For(v.TypeName);
                if (provider == null) return "no-provider";
                var rep = provider.Build(v.Machine);
                if (rep == null) return "null";
                var f = Predictor.For(v.Machine, v.TypeName);
                return (rep.Ok ? "OK " : "FAIL ") + rep.Headline + " | RTP " + rep.Sub +
                       " | fc " + (string.IsNullOrEmpty(f.Text) ? "-" : f.Text) +
                       (string.IsNullOrEmpty(rep.Error) ? "" : " | " + rep.Error);
            }
            catch (Exception e) { return "EX " + e.GetType().Name + ": " + e.Message; }
        }

        // ---------------------------------------------------------------- rendering

        private void EnsureStyles()
        {
            if (_sTitle != null && _styleFont == _cfg.fontSize) return;
            _styleFont = _cfg.fontSize;

            _sTitle = new GUIStyle(GUI.skin.label) { fontSize = _cfg.fontSize + 3, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _sBig = new GUIStyle(GUI.skin.label) { fontSize = _cfg.fontSize * 2 + 2, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _sLabel = new GUIStyle(GUI.skin.label) { fontSize = _cfg.fontSize, alignment = TextAnchor.MiddleLeft };
            _sValue = new GUIStyle(GUI.skin.label) { fontSize = _cfg.fontSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _sSmall = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(10, _cfg.fontSize - 3), alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _sButton = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Max(10, _cfg.fontSize - 2) };
            _sForecast = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(10, _cfg.fontSize - 1), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };

            if (_font != null)
            {
                _sTitle.font = _font; _sBig.font = _font; _sLabel.font = _font;
                _sValue.font = _font; _sSmall.font = _font; _sButton.font = _font; _sForecast.font = _font;
            }
        }

        private void OnGUI()
        {
            if (!NInput.Available) HandleHotkeys();
            if (!_cfg.enabled) return;
            GUI.depth = -100;
            EnsureStyles();

            float textAlpha = 0.35f + 0.65f * _cfg.opacity;
            bool interactive = Cursor.lockState != CursorLockMode.Locked;

            var visible = SelectVisible(out Camera cam);
            if (cam == null) { DrawStatus(); return; }
            foreach (var v in visible)
            {
                Vector3 sp = cam.WorldToScreenPoint(v.WorldPos);
                if (sp.z <= 0.05f) continue;
                float gx = sp.x;
                float gy = Screen.height - sp.y;
                if (gx < -300 || gx > Screen.width + 500 || gy < -300 || gy > Screen.height + 500) continue;

                v.AnchorGui = new Vector2(gx, gy);
                Rect rect = LayoutPanel(v, gx, gy);
                DrawPanel(v, rect, textAlpha);
                if (_cfg.showAnchorLine) DrawAnchorLine(v.AnchorGui, rect, textAlpha);
                if (interactive) HandleMouse(v, rect);
            }

            if (interactive && _dragging != null && Event.current != null && Event.current.type == EventType.MouseUp)
            {
                _dragging = null;
                _cfg.Save();
            }

            if (visible.Count == 0 && _cfg.debugPanel) DrawDebugPanel(textAlpha);

            DrawStatus();
        }

        private Rect LayoutPanel(View v, float gx, float gy)
        {
            float pad = 10f;
            float w = _cfg.panelWidth;
            float rowH = _cfg.fontSize + 7f;
            float h = pad * 2 + rowH + 6 + (_cfg.fontSize * 2 + 10);

            var rep = v.Report;
            if (rep != null)
            {
                if (!string.IsNullOrEmpty(rep.Sub)) h += rowH + 2;
                if (!string.IsNullOrEmpty(rep.Forecast)) h += rowH;
                if (_cfg.showDetails) h += rep.Rows.Count * rowH;
                if (!string.IsNullOrEmpty(rep.Note)) h += (_cfg.fontSize - 1) * 2f + 6;
                if (!rep.Ok && !string.IsNullOrEmpty(rep.Error)) h += (_cfg.fontSize - 2) * 2f + 4;
            }
            if (_settings) h += SettingsHeight();

            float x, y;
            if (_cfg.anchorToMachine) { x = gx + _cfg.offsetX; y = gy + _cfg.offsetY; }
            else { x = _cfg.screenX * Screen.width; y = _cfg.screenY * Screen.height; }

            x = Mathf.Clamp(x, 4f, Mathf.Max(4f, Screen.width - w - 4f));
            y = Mathf.Clamp(y, 4f, Mathf.Max(4f, Screen.height - h - 4f));
            return new Rect(x, y, w, h);
        }

        private float SettingsHeight() => 8f + (_cfg.fontSize + 10f) * 10f + 6f;

        private void DrawPanel(View v, Rect rect, float textAlpha)
        {
            DrawFrame(rect);

            float pad = 10f;
            float x = rect.x + pad + 4f;
            float w = rect.width - pad * 2 - 4f;
            float y = rect.y + pad;
            float rowH = _cfg.fontSize + 7f;

            var rep = v.Report;
            string title = (rep != null && !string.IsNullOrEmpty(rep.Title) ? rep.Title : v.DisplayName)
                           + "  ·  " + v.Distance.ToString("F1") + "m";
            Label(new Rect(x, y, w - 28f, rowH + 3f), title, _sTitle, WithAlpha(TextColor, textAlpha));
            y += rowH + 4f;

            if (rep != null && rep.Ok)
            {
                Label(new Rect(x, y, w, _cfg.fontSize * 2f + 8f), rep.Headline, _sBig, WithAlpha(Accent, textAlpha));
                y += _cfg.fontSize * 2f + 8f;

                if (!string.IsNullOrEmpty(rep.Sub))
                {
                    Label(new Rect(x, y, w * 0.6f, rowH), rep.SubLabel, _sLabel, WithAlpha(SubColor, textAlpha));
                    Label(new Rect(x + w * 0.58f, y, w * 0.42f, rowH), rep.Sub, _sValue, WithAlpha(TextColor, textAlpha));
                    y += rowH + 2f;
                }

                if (!string.IsNullOrEmpty(rep.Forecast))
                {
                    var fc = rep.ForecastOk ? ForecastColor : SubColor;
                    Label(new Rect(x, y, w * 0.40f, rowH), rep.ForecastLabel, _sLabel, WithAlpha(SubColor, textAlpha));
                    Label(new Rect(x + w * 0.36f, y, w * 0.64f, rowH), rep.Forecast, _sForecast, WithAlpha(fc, textAlpha));
                    y += rowH;
                }

                if (_cfg.showDetails)
                {
                    foreach (var row in rep.Rows)
                    {
                        Label(new Rect(x, y, w * 0.6f, rowH), row.Label, _sLabel, WithAlpha(SubColor, textAlpha));
                        Label(new Rect(x + w * 0.58f, y, w * 0.42f, rowH), row.Value, _sValue, WithAlpha(TextColor, textAlpha));
                        y += rowH;
                    }
                }

                if (!string.IsNullOrEmpty(rep.Note))
                {
                    Label(new Rect(x, y + 2f, w, (_cfg.fontSize - 1) * 2f + 4f), rep.Note, _sSmall, WithAlpha(SubColor, 0.9f * textAlpha));
                    y += (_cfg.fontSize - 1) * 2f + 6f;
                }
            }
            else
            {
                Label(new Rect(x, y, w, _cfg.fontSize * 2f + 8f), rep != null ? rep.Headline : "—", _sBig, WithAlpha(WarnColor, textAlpha));
                y += _cfg.fontSize * 2f + 8f;
                string err = rep != null && !string.IsNullOrEmpty(rep.Error) ? rep.Error : "无可用的概率数据";
                Label(new Rect(x, y, w, (_cfg.fontSize - 2) * 2f + 2f), err, _sSmall, WithAlpha(SubColor, 0.9f * textAlpha));
                y += (_cfg.fontSize - 2) * 2f + 4f;
            }

            if (GUI.Button(new Rect(rect.x + rect.width - 30f, rect.y + 6f, 24f, 20f), "设", _sButton))
                _settings = !_settings;

            if (_settings) DrawSettings(new Rect(x, y, w, SettingsHeight()), textAlpha);
        }

        private void DrawFrame(Rect rect)
        {
            float a = _cfg.opacity;
            Fill(rect, new Color(0.045f, 0.06f, 0.08f, 0.92f * a));
            var line = new Color(1, 1, 1, 0.10f * a);
            Fill(new Rect(rect.x, rect.y, 1f, rect.height), line);
            Fill(new Rect(rect.x, rect.y, rect.width, 1f), line);
            Fill(new Rect(rect.x + rect.width - 1f, rect.y, 1f, rect.height), line);
            Fill(new Rect(rect.x, rect.y + rect.height - 1f, rect.width, 1f), line);
            Fill(new Rect(rect.x, rect.y, 3f, rect.height), new Color(Accent.r, Accent.g, Accent.b, 0.85f * a));
        }

        private void DrawSettings(Rect area, float textAlpha)
        {
            float y = area.y + 8f;
            float rowH = _cfg.fontSize + 10f;
            float labelW = 96f;
            float valueW = 46f;

            Label(new Rect(area.x, y, area.width, rowH), "— 悬浮窗设置 —", _sLabel, WithAlpha(AccentDim, textAlpha));
            y += rowH;

            float newOpacity = GUI.HorizontalSlider(new Rect(area.x + labelW, y + rowH * 0.35f, area.width - labelW - valueW, 16f), _cfg.opacity, 0.15f, 1f);
            if (Math.Abs(newOpacity - _cfg.opacity) > 0.001f) { _cfg.opacity = newOpacity; MarkDirty(); }
            Label(new Rect(area.x, y, labelW, rowH), "透明度", _sLabel, WithAlpha(SubColor, textAlpha));
            Label(new Rect(area.x + area.width - valueW, y, valueW, rowH), Mathf.RoundToInt(_cfg.opacity * 100) + "%", _sValue, WithAlpha(TextColor, textAlpha));
            y += rowH;

            float newFont = GUI.HorizontalSlider(new Rect(area.x + labelW, y + rowH * 0.35f, area.width - labelW - valueW, 16f), _cfg.fontSize, 10f, 40f);
            int nf = Mathf.RoundToInt(newFont);
            if (nf != _cfg.fontSize) { _cfg.fontSize = nf; _styleFont = -1; MarkDirty(); }
            Label(new Rect(area.x, y, labelW, rowH), "字体大小", _sLabel, WithAlpha(SubColor, textAlpha));
            Label(new Rect(area.x + area.width - valueW, y, valueW, rowH), _cfg.fontSize.ToString(), _sValue, WithAlpha(TextColor, textAlpha));
            y += rowH;

            float newWidth = GUI.HorizontalSlider(new Rect(area.x + labelW, y + rowH * 0.35f, area.width - labelW - valueW, 16f), _cfg.panelWidth, 200f, 520f);
            if (Math.Abs(newWidth - _cfg.panelWidth) > 0.5f) { _cfg.panelWidth = newWidth; MarkDirty(); }
            Label(new Rect(area.x, y, labelW, rowH), "面板宽度", _sLabel, WithAlpha(SubColor, textAlpha));
            Label(new Rect(area.x + area.width - valueW, y, valueW, rowH), Mathf.RoundToInt(_cfg.panelWidth) + "px", _sValue, WithAlpha(TextColor, textAlpha));
            y += rowH;

            float newDist = GUI.HorizontalSlider(new Rect(area.x + labelW, y + rowH * 0.35f, area.width - labelW - valueW, 16f), _cfg.maxDistance, 2f, 15f);
            if (Math.Abs(newDist - _cfg.maxDistance) > 0.05f) { _cfg.maxDistance = newDist; MarkDirty(); }
            Label(new Rect(area.x, y, labelW, rowH), "识别距离", _sLabel, WithAlpha(SubColor, textAlpha));
            Label(new Rect(area.x + area.width - valueW, y, valueW, rowH), _cfg.maxDistance.ToString("0.0") + "m", _sValue, WithAlpha(TextColor, textAlpha));
            y += rowH;

            bool details = GUI.Toggle(new Rect(area.x + labelW, y + 2f, area.width - labelW, rowH - 4f), _cfg.showDetails, " 显示概率明细");
            if (details != _cfg.showDetails) { _cfg.showDetails = details; MarkDirty(); }
            y += rowH;

            bool anchor = GUI.Toggle(new Rect(area.x + labelW, y + 2f, area.width - labelW, rowH - 4f), _cfg.anchorToMachine, " 吸附在游戏机旁边");
            if (anchor != _cfg.anchorToMachine) { _cfg.anchorToMachine = anchor; MarkDirty(); }
            y += rowH;

            bool nearest = GUI.Toggle(new Rect(area.x + labelW, y + 2f, area.width - labelW, rowH - 4f), _cfg.showOnlyNearest, " 只显示当前游戏机");
            if (nearest != _cfg.showOnlyNearest) { _cfg.showOnlyNearest = nearest; MarkDirty(); }
            y += rowH;

            bool prediction = GUI.Toggle(new Rect(area.x + labelW, y + 2f, area.width - labelW, rowH - 4f), _cfg.showPrediction, " 显示下一局预测");
            if (prediction != _cfg.showPrediction) { _cfg.showPrediction = prediction; MarkDirty(); }
            y += rowH;

            if (GUI.Button(new Rect(area.x + labelW, y + 2f, 96f, rowH - 6f), "重置位置", _sButton))
            {
                _cfg.offsetX = 150f; _cfg.offsetY = -30f; _cfg.screenX = 0.70f; _cfg.screenY = 0.30f;
                MarkDirty();
            }
            if (GUI.Button(new Rect(area.x + labelW + 104f, y + 2f, 96f, rowH - 6f), "重置样式", _sButton))
            {
                _cfg.opacity = 0.88f; _cfg.fontSize = 15; _cfg.panelWidth = 300f;
                _styleFont = -1; MarkDirty();
            }
        }

        private void DrawStatus()
        {
            if (!_settings && !_cfg.enabled) return;
            string hint = Cursor.lockState == CursorLockMode.Locked
                ? "[" + _cfg.toggleKey + "] 显示/隐藏   [" + _cfg.settingsKey + "] 设置   [F10] 诊断"
                : "[" + _cfg.toggleKey + "] 显示/隐藏   [" + _cfg.settingsKey + "] 设置   Ctrl+方向键 移动   [F10] 诊断";
            var size = _sSmall.CalcSize(new GUIContent(hint));
            var r = new Rect(Screen.width - size.x - 24f, Screen.height - size.y - 14f, size.x + 16f, size.y + 6f);
            Fill(r, new Color(0, 0, 0, 0.35f * _cfg.opacity));
            Label(new Rect(r.x + 8f, r.y + 2f, size.x, size.y), hint, _sSmall, new Color(1, 1, 1, 0.55f));
        }

        private void DrawDebugPanel(float textAlpha)
        {
            if (_debugReport == null)
            {
                _debugReport = new OddsReport
                {
                    Title = "调试占位面板（未识别到游戏机）",
                    Headline = "0.00%",
                    SubLabel = "期望回报率 (RTP)",
                    Sub = "0.00%",
                    Note = "这是调试占位（cfg.debugPanel = true）。若在游戏机前仍显示本面板，请按 F10 并查看日志。",
                };
                _debugReport.Rows.Add(new OddsRow("场景内游戏机", "0 台"));
            }
            var v = new View { Report = _debugReport, DisplayName = "调试", Distance = 0f };
            var rect = new Rect(_cfg.screenX * Screen.width, _cfg.screenY * Screen.height, _cfg.panelWidth, 0);
            if (_settings) rect.height += SettingsHeight();
            DrawPanel(v, rect, textAlpha);
        }

        private void DrawAnchorLine(Vector2 anchor, Rect panel, float textAlpha)
        {
            Vector2 target = new Vector2(panel.x, anchor.y);
            if (anchor.x < panel.x) target.x = panel.x;
            else if (anchor.x > panel.x + panel.width) target.x = panel.x + panel.width;
            target.y = Mathf.Clamp(anchor.y, panel.y, panel.y + panel.height);

            const int steps = 14;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)(steps + 1);
                float px = Mathf.Lerp(target.x, anchor.x, t);
                float py = Mathf.Lerp(target.y, anchor.y, t);
                float s = Mathf.Lerp(1.5f, 3.5f, t);
                Fill(new Rect(px - s * 0.5f, py - s * 0.5f, s, s), new Color(Accent.r, Accent.g, Accent.b, 0.35f * textAlpha));
            }
            Fill(new Rect(anchor.x - 3f, anchor.y - 3f, 6f, 6f), WithAlpha(Accent, 0.8f * textAlpha));
        }

        private void HandleMouse(View v, Rect rect)
        {
            var e = Event.current;
            if (e == null) return;

            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition)
                && e.mousePosition.y < rect.y + _cfg.fontSize + 24f)
            {
                _dragging = v;
                _dragStartMouse = e.mousePosition;
                _dragStartOffsetX = _cfg.offsetX;
                _dragStartOffsetY = _cfg.offsetY;
                _dragStartScreenX = _cfg.screenX;
                _dragStartScreenY = _cfg.screenY;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && ReferenceEquals(_dragging, v) && e.button == 0)
            {
                Vector2 delta = e.mousePosition - _dragStartMouse;
                if (_cfg.anchorToMachine)
                {
                    _cfg.offsetX = _dragStartOffsetX + delta.x;
                    _cfg.offsetY = _dragStartOffsetY + delta.y;
                }
                else
                {
                    _cfg.screenX = Mathf.Clamp01((_dragStartScreenX * Screen.width + delta.x) / Screen.width);
                    _cfg.screenY = Mathf.Clamp01((_dragStartScreenY * Screen.height + delta.y) / Screen.height);
                }
                MarkDirty();
                e.Use();
            }
        }

        private void MarkDirty() { _dirty = true; _lastChange = Time.unscaledTime; }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        private void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        private void Label(Rect r, string text, GUIStyle style, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = old;
        }
    }
}












