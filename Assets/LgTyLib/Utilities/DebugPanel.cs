using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LgTyLib.Core;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace LgTyLib
{
    /// <summary>
    /// LgTyLib Debug Panel — FPS/CPU/render stats + color-coded Unity log console.
    /// Inherits BaseSingleton. Works in Editor, debug builds, and production builds.
    /// </summary>
    public class DebugPanel : BaseSingleton<DebugPanel>
    {
        // ─────────────────────────────────────────────
        //  Inspector Settings
        // ─────────────────────────────────────────────

        [Header("Stats Display")]
        public int fontSize = 22;
        public Color textColor = new Color(0.9f, 1f, 0.7f, 1f);
        public Color backgroundColor = new Color(0f, 0f, 0f, 0.60f);

        [Range(0f, 30f)]
        public float fpsUpdateThreshold = 0.5f;

        [Header("Pivot & Position")]
        public PanelPivot pivot = PanelPivot.TopLeft;
        public Vector2 offset = new Vector2(10f, 10f);

        [Header("Log Console")]
        public bool showLogConsole = true;
        public int maxChars = 3000;   // chars kept in the log string (like the reference impl)
        public float consoleHeight = 200f;
        public float consoleWidth = 500f;
        public Color consoleBgColor = new Color(0f, 0f, 0f, 0.72f);
        public Color logColor = new Color(0.80f, 0.93f, 1f, 1f);
        public Color warningColor = new Color(1f, 0.87f, 0.15f, 1f);
        public Color errorColor = new Color(1f, 0.28f, 0.28f, 1f);

        // ─────────────────────────────────────────────
        //  Types
        // ─────────────────────────────────────────────

        public enum PanelPivot { TopLeft, TopRight, BottomLeft, BottomRight }

        // ─────────────────────────────────────────────
        //  Private state
        // ─────────────────────────────────────────────

        // Stats panel
        private Canvas _canvas;
        private RectTransform _panelRect;
        private TextMeshProUGUI _statsLabel;
        private Image _statsBg;

        // Console panel
        private RectTransform _consoleRect;
        private Image _consoleBg;
        private TextMeshProUGUI _consoleLabel;

        private float _deltaTime;
        private float _lastDisplayedFps = -999f;

        // The full log string — prepend newest on top, just like the reference implementation
        private string _logText = "";

        private const float PadX = 10f;
        private const float PadY = 7f;
        private const float ConsoleGap = 6f;

        // ─────────────────────────────────────────────
        //  Lifecycle
        // ─────────────────────────────────────────────

        protected override void Awake()
        {
            base.Awake();
            if (this == null || !gameObject) return;
            BuildUI();
            ApplyStyle();
        }

        // OnEnable/OnDisable is the proven pattern — simple and reliable
        private void OnEnable()
        {
            Application.logMessageReceived += HandleLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleLog;
        }

        protected override void OnDestroy()
        {
            Application.logMessageReceived -= HandleLog;
            base.OnDestroy();
        }

        private void Update()
        {
            // Stats
            _deltaTime += (Time.unscaledDeltaTime - _deltaTime) * 0.1f;
            float fps = _deltaTime > 0f ? 1f / _deltaTime : 0f;

            if (Mathf.Abs(fps - _lastDisplayedFps) >= fpsUpdateThreshold || _lastDisplayedFps < 0f)
            {
                _lastDisplayedFps = fps;
                RefreshStatsText(fps);
            }

            // Console visibility
            if (_consoleRect != null)
                _consoleRect.gameObject.SetActive(showLogConsole);

            UpdatePosition();
        }

        // ─────────────────────────────────────────────
        //  Log handler — same proven approach as reference
        // ─────────────────────────────────────────────

        private void HandleLog(string logString, string stackTrace, LogType type)
        {
            string colorHex;
            string prefix;

            switch (type)
            {
                case LogType.Warning:
                    colorHex = ColorUtility.ToHtmlStringRGB(warningColor);
                    prefix = "⚠ ";
                    break;
                case LogType.Error:
                case LogType.Exception:
                case LogType.Assert:
                    colorHex = ColorUtility.ToHtmlStringRGB(errorColor);
                    prefix = "✖ ";
                    break;
                default:
                    colorHex = ColorUtility.ToHtmlStringRGB(logColor);
                    prefix = "● ";
                    break;
            }

            // Prepend newest entry (newest at top, like Unity console)
            _logText = $"<color=#{colorHex}>{prefix}{logString}</color>\n" + _logText;

            // Trim to maxChars to prevent unbounded growth
            if (_logText.Length > maxChars)
                _logText = _logText.Substring(0, maxChars);

            if (_consoleLabel != null)
                _consoleLabel.text = _logText;
        }

        // ─────────────────────────────────────────────
        //  Build runtime UI
        // ─────────────────────────────────────────────

        private void BuildUI()
        {
            GameObject canvasGO = new GameObject("LgTy_DebugCanvas");
            canvasGO.transform.SetParent(transform);
            _canvas = canvasGO.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9999;
            
            canvasGO.AddComponent<CanvasScaler>();

            BuildStatsPanel(_canvas.transform);
            BuildConsolePanel(_canvas.transform);
        }

        private void BuildStatsPanel(Transform parent)
        {
            GameObject go = new GameObject("LgTy_StatsPanel");
            go.transform.SetParent(parent, false);
            _statsBg = go.AddComponent<Image>();
            _panelRect = go.GetComponent<RectTransform>();

            GameObject textGO = new GameObject("LgTy_StatsText");
            textGO.transform.SetParent(go.transform, false);
            _statsLabel = textGO.AddComponent<TextMeshProUGUI>();
            _statsLabel.raycastTarget = false;
            _statsLabel.textWrappingMode = TextWrappingModes.Normal;

            RectTransform rt = _statsLabel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(PadX, PadY);
            rt.offsetMax = new Vector2(-PadX, -PadY);
        }

        private void BuildConsolePanel(Transform parent)
        {
            // Simple panel — background image, text label inside, no ScrollRect complexity
            GameObject go = new GameObject("LgTy_ConsolePanel");
            go.transform.SetParent(parent, false);
            _consoleBg = go.AddComponent<Image>();
            _consoleRect = go.GetComponent<RectTransform>();
            _consoleRect.sizeDelta = new Vector2(consoleWidth, consoleHeight);

            GameObject textGO = new GameObject("LgTy_ConsoleText");
            textGO.transform.SetParent(go.transform, false);
            _consoleLabel = textGO.AddComponent<TextMeshProUGUI>();
            _consoleLabel.raycastTarget = false;
            _consoleLabel.richText = true;
            _consoleLabel.textWrappingMode = TextWrappingModes.Normal;
            _consoleLabel.overflowMode = TextOverflowModes.Truncate;

            RectTransform rt = _consoleLabel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(PadX, PadY);
            rt.offsetMax = new Vector2(-PadX, -PadY);
        }

        // ─────────────────────────────────────────────
        //  Apply visual style
        // ─────────────────────────────────────────────

        private void ApplyStyle()
        {
            if (_statsLabel != null)
            {
                _statsLabel.fontSize = fontSize;
                _statsLabel.color = textColor;
                _statsLabel.alignment = TextAlignmentOptions.TopLeft;
                _statsLabel.richText = true;
                _statsLabel.textWrappingMode = TextWrappingModes.Normal;
            }
            if (_statsBg != null) _statsBg.color = backgroundColor;
            if (_consoleBg != null) _consoleBg.color = consoleBgColor;
            if (_consoleLabel != null)
            {
                _consoleLabel.fontSize = Mathf.Max(10, fontSize - 4);
                _consoleLabel.alignment = TextAlignmentOptions.TopLeft;
                _consoleLabel.color = Color.white; // per-entry color via rich text
            }
        }

        // ─────────────────────────────────────────────
        //  Stats text
        // ─────────────────────────────────────────────

        private void RefreshStatsText(float fps)
        {
            float ms = _deltaTime * 1000f;

            FrameTimingManager.CaptureFrameTimings();
            FrameTiming[] timings = new FrameTiming[1];
            uint count = FrameTimingManager.GetLatestTimings(1, timings);

            float cpuMain = 0f, renderThread = 0f;
            if (count > 0)
            {
                cpuMain = (float)timings[0].cpuFrameTime;
                renderThread = (float)timings[0].cpuRenderThreadFrameTime;
            }

            string cpuStr = cpuMain > 0 ? cpuMain.ToString("0.0") + "ms" : "—";
            string rtStr = renderThread > 0 ? renderThread.ToString("0.0") + "ms" : "—";

            string batches = GetUnityStatString("batches");
            string saved = GetUnityStatString("savedByBatching");
            string tris = GetUnityStatString("triangles");
            string verts = GetUnityStatString("vertices");

            _statsLabel.text =
                $"<b>FPS</b> {fps:0.}  <size=75%>({ms:0.0}ms)</size>\n" +
                $"<b>CPU</b> {cpuStr}  <b>RT</b> {rtStr}\n" +
                $"<b>Batch</b> {batches}  <b>Saved</b> {saved}\n" +
                $"<b>Tris</b> {tris}  <b>Verts</b> {verts}";

            _statsLabel.ForceMeshUpdate();
            Vector2 sz = _statsLabel.GetRenderedValues(false);
            _panelRect.sizeDelta = new Vector2(sz.x + PadX * 2f, sz.y + PadY * 2f);
        }

        // ─────────────────────────────────────────────
        //  Panel positioning
        // ─────────────────────────────────────────────

        private void UpdatePosition()
        {
            if (_panelRect == null) return;

            Vector2 statsSize = _panelRect.sizeDelta;
            Vector2 aMin, aMax, statsPos, conPos;

            switch (pivot)
            {
                case PanelPivot.TopRight:
                    aMin = aMax = new Vector2(1f, 1f);
                    statsPos = new Vector2(-offset.x - statsSize.x * 0.5f, -offset.y - statsSize.y * 0.5f);
                    conPos = new Vector2(-offset.x - consoleWidth * 0.5f, -offset.y - statsSize.y - ConsoleGap - consoleHeight * 0.5f);
                    break;
                case PanelPivot.BottomLeft:
                    aMin = aMax = new Vector2(0f, 0f);
                    statsPos = new Vector2(offset.x + statsSize.x * 0.5f, offset.y + statsSize.y * 0.5f);
                    conPos = new Vector2(offset.x + consoleWidth * 0.5f, offset.y + statsSize.y + ConsoleGap + consoleHeight * 0.5f);
                    break;
                case PanelPivot.BottomRight:
                    aMin = aMax = new Vector2(1f, 0f);
                    statsPos = new Vector2(-offset.x - statsSize.x * 0.5f, offset.y + statsSize.y * 0.5f);
                    conPos = new Vector2(-offset.x - consoleWidth * 0.5f, offset.y + statsSize.y + ConsoleGap + consoleHeight * 0.5f);
                    break;
                default: // TopLeft
                    aMin = aMax = new Vector2(0f, 1f);
                    statsPos = new Vector2(offset.x + statsSize.x * 0.5f, -offset.y - statsSize.y * 0.5f);
                    conPos = new Vector2(offset.x + consoleWidth * 0.5f, -offset.y - statsSize.y - ConsoleGap - consoleHeight * 0.5f);
                    break;
            }

            _panelRect.anchorMin = aMin;
            _panelRect.anchorMax = aMax;
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.anchoredPosition = statsPos;

            if (_consoleRect != null)
            {
                _consoleRect.anchorMin = aMin;
                _consoleRect.anchorMax = aMax;
                _consoleRect.pivot = new Vector2(0.5f, 0.5f);
                _consoleRect.sizeDelta = new Vector2(consoleWidth, consoleHeight);
                _consoleRect.anchoredPosition = conPos;
            }
        }

        // ─────────────────────────────────────────────
        //  UnityStats reflection helper
        // ─────────────────────────────────────────────

        private static System.Type _unityStatsType;
        private static bool _unityStatsChecked;

        private static string GetUnityStatString(string property)
        {
#if UNITY_EDITOR
            if (!_unityStatsChecked)
            {
                _unityStatsChecked = true;
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    _unityStatsType = asm.GetType("UnityEditor.UnityStats");
                    if (_unityStatsType != null) break;
                }
            }
            if (_unityStatsType != null)
            {
                var prop = _unityStatsType.GetProperty(property,
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                if (prop != null) return prop.GetValue(null)?.ToString() ?? "?";
            }
#endif
            return "?";
        }

        // ─────────────────────────────────────────────
        //  Inspector live-update
        // ─────────────────────────────────────────────

        public void OnValidate()
        {
            if (_statsLabel != null) ApplyStyle();
            if (_panelRect != null) UpdatePosition();
        }
    }

    // ─────────────────────────────────────────────────
    //  Custom Inspector
    // ─────────────────────────────────────────────────

#if UNITY_EDITOR
    [CustomEditor(typeof(DebugPanel))]
    public class DebugPanelEditor : Editor
    {
        private static readonly string[] PivotLabels = { "↖ TL", "↗ TR", "↙ BL", "↘ BR" };

        public override void OnInspectorGUI()
        {
            var panel = (DebugPanel)target;
            serializedObject.Update();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("LgTyLib — Debug Panel", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            EditorGUILayout.LabelField("Stats Display", EditorStyles.miniBoldLabel);
            panel.fontSize = EditorGUILayout.IntSlider("Font Size", panel.fontSize, 10, 60);
            panel.textColor = EditorGUILayout.ColorField("Text Color", panel.textColor);
            panel.backgroundColor = EditorGUILayout.ColorField("Background Color", panel.backgroundColor);
            panel.fpsUpdateThreshold = EditorGUILayout.Slider("FPS Update Threshold", panel.fpsUpdateThreshold, 0f, 30f);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Pivot (corner)", EditorStyles.miniBoldLabel);
            DrawPivotSelector(panel);
            EditorGUILayout.Space(4);
            panel.offset = EditorGUILayout.Vector2Field("Offset (X / Y)", panel.offset);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Log Console", EditorStyles.miniBoldLabel);
            panel.showLogConsole = EditorGUILayout.Toggle("Show Console", panel.showLogConsole);
            panel.maxChars = EditorGUILayout.IntSlider("Max Chars", panel.maxChars, 500, 10000);
            panel.consoleHeight = EditorGUILayout.FloatField("Height (px)", panel.consoleHeight);
            panel.consoleWidth = EditorGUILayout.FloatField("Width (px)", panel.consoleWidth);
            panel.consoleBgColor = EditorGUILayout.ColorField("BG Color", panel.consoleBgColor);

            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Entry Colors", EditorStyles.miniLabel);
            panel.logColor = EditorGUILayout.ColorField("  ● Log", panel.logColor);
            panel.warningColor = EditorGUILayout.ColorField("  ⚠ Warning", panel.warningColor);
            panel.errorColor = EditorGUILayout.ColorField("  ✖ Error", panel.errorColor);
            EditorGUILayout.Space(6);

            if (serializedObject.ApplyModifiedProperties() || GUI.changed)
            {
                EditorUtility.SetDirty(panel);
                panel.OnValidate();
            }
        }

        private void DrawPivotSelector(DebugPanel panel)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUIUtility.labelWidth);
            for (int i = 0; i < 4; i++)
            {
                bool cur = (int)panel.pivot == i;
                bool next = GUILayout.Toggle(cur, PivotLabels[i], "Button", GUILayout.Width(60));
                if (next && !cur)
                {
                    Undo.RecordObject(panel, "Change Pivot");
                    panel.pivot = (DebugPanel.PanelPivot)i;
                }
                if (i == 1)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                }
            }
            EditorGUILayout.EndHorizontal();
        }
    }
#endif

} // namespace LgTyLib