using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Drum
{
    /// <summary>
    /// 竖屏任务 HUD：中文用 Legacy <see cref="Text"/>，数字用 TMP，避免中文乱码。
    /// </summary>
    [DefaultExecutionOrder(-30)]
    [DisallowMultipleComponent]
    public class DrumMissionHud : MonoBehaviour
    {
        const string UiRootName = "DrumMissionHUD_Root";

        [SerializeField] DrumMissionController mission;
        [SerializeField] bool createUiIfMissing = true;

        TMP_Text _timeText;
        Text _scorePrefixText;
        TMP_Text _scoreValueText;
        Text _promptPrefixText;
        TMP_Text _promptCountTmp;

        void Awake()
        {
            if (mission == null)
                mission = GetComponent<DrumMissionController>();
            if (mission == null)
                mission = FindObjectOfType<DrumMissionController>();
            if (createUiIfMissing && mission != null)
                EnsureUi();
        }

        void OnEnable()
        {
            if (mission != null)
                mission.OnStateChanged += RefreshStaticTexts;
        }

        void OnDisable()
        {
            if (mission != null)
                mission.OnStateChanged -= RefreshStaticTexts;
        }

        void Start()
        {
            RefreshStaticTexts();
        }

        void Update()
        {
            if (mission == null)
                return;
            if (_timeText != null)
                _timeText.text = FormatTime(mission.TimeRemaining);
            if (_promptCountTmp != null)
            {
                var digits = mission.CurrentPromptCountDigitsOrNull;
                _promptCountTmp.text = digits ?? string.Empty;
            }
        }

        void RefreshStaticTexts()
        {
            if (mission == null)
                return;
            if (_scorePrefixText != null)
                _scorePrefixText.text = "分数：";
            if (_scoreValueText != null)
                _scoreValueText.text = mission.Score.ToString();
            if (_promptPrefixText != null)
                _promptPrefixText.text = mission.CurrentPromptPrefixForHud;
            if (_promptCountTmp != null)
            {
                var digits = mission.CurrentPromptCountDigitsOrNull;
                _promptCountTmp.text = digits ?? string.Empty;
            }
            if (_timeText != null)
                _timeText.text = FormatTime(mission.TimeRemaining);
        }

        static string FormatTime(float seconds)
        {
            if (seconds < 0f)
                seconds = 0f;
            var m = Mathf.FloorToInt(seconds / 60f);
            var s = Mathf.FloorToInt(seconds % 60f);
            return $"{m:00}:{s:00}";
        }

        static Font LoadLegacyFont()
        {
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
                return f;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        void EnsureUi()
        {
            if (transform.Find(UiRootName) != null)
                return;

            var legacyFont = LoadLegacyFont();
            if (legacyFont == null)
            {
                Debug.LogError("[DrumMissionHud] 无法加载内置 Legacy 字体，HUD 未创建。");
                return;
            }

            var tmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (tmpFont == null)
            {
                Debug.LogError("[DrumMissionHud] 未找到 TMP 数字字体 (LiberationSans SDF)，HUD 未创建。");
                return;
            }

            var root = new GameObject(UiRootName);
            root.transform.SetParent(transform, false);

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var rt = root.GetComponent<RectTransform>();
            if (rt == null)
            {
                Debug.LogError("[DrumMissionHud] 根节点缺少 RectTransform，已中止 HUD 创建。");
                Destroy(root);
                return;
            }

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _timeText = CreateTmpText(root.transform, "TimeText", tmpFont, 44, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(360f, 72f));
            _timeText.color = Color.white;

            const float scoreNumW = 120f;
            const float scoreGap = 6f;
            _scoreValueText = CreateTmpText(root.transform, "ScoreValue", tmpFont, 40, TextAlignmentOptions.TopRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f),
                new Vector2(scoreNumW, 72f));
            _scoreValueText.color = Color.white;

            _scorePrefixText = CreateLegacyText(root.transform, "ScorePrefix", legacyFont, 36, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f - scoreNumW - scoreGap, -20f), new Vector2(220f, 72f));
            _scorePrefixText.color = Color.white;

            var row = new GameObject("PromptRow", typeof(RectTransform));
            row.transform.SetParent(root.transform, false);
            var rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0.5f, 0f);
            rowRt.anchorMax = new Vector2(0.5f, 0f);
            rowRt.pivot = new Vector2(0.5f, 0f);
            rowRt.anchoredPosition = new Vector2(0f, 120f);
            rowRt.sizeDelta = new Vector2(1000f, 220f);

            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(24, 24, 0, 0);
            hlg.spacing = 0f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var prefixGo = new GameObject("PromptPrefix");
            prefixGo.transform.SetParent(row.transform, false);
            var prefixRt = prefixGo.AddComponent<RectTransform>();
            prefixRt.anchorMin = Vector2.zero;
            prefixRt.anchorMax = Vector2.one;
            prefixRt.sizeDelta = Vector2.zero;
            _promptPrefixText = prefixGo.AddComponent<Text>();
            _promptPrefixText.font = legacyFont;
            _promptPrefixText.fontSize = 38;
            _promptPrefixText.alignment = TextAnchor.MiddleLeft;
            _promptPrefixText.color = new Color(0.85f, 0.95f, 1f, 1f);
            _promptPrefixText.raycastTarget = false;
            _promptPrefixText.supportRichText = false;
            _promptPrefixText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _promptPrefixText.verticalOverflow = VerticalWrapMode.Truncate;
            _promptPrefixText.text = "";
            var leP = prefixGo.AddComponent<LayoutElement>();
            leP.flexibleWidth = 1f;
            leP.minWidth = 200f;

            var countGo = new GameObject("PromptCount");
            countGo.transform.SetParent(row.transform, false);
            var countRt = countGo.AddComponent<RectTransform>();
            countRt.anchorMin = Vector2.zero;
            countRt.anchorMax = Vector2.one;
            countRt.sizeDelta = Vector2.zero;
            _promptCountTmp = countGo.AddComponent<TextMeshProUGUI>();
            _promptCountTmp.font = tmpFont;
            _promptCountTmp.fontSize = 40;
            _promptCountTmp.alignment = TextAlignmentOptions.MidlineRight;
            _promptCountTmp.raycastTarget = false;
            _promptCountTmp.color = new Color(0.85f, 0.95f, 1f, 1f);
            _promptCountTmp.text = "";
            var leC = countGo.AddComponent<LayoutElement>();
            leC.preferredWidth = 80f;
            leC.minWidth = 48f;
        }

        static TMP_Text CreateTmpText(Transform parent, string name, TMP_FontAsset font, int fontSize,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.text = "";

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return tmp;
        }

        static Text CreateLegacyText(Transform parent, string name, Font font, int fontSize, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.text = "";

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return t;
        }
    }
}
