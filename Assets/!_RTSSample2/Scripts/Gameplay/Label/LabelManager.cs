using LgTyLib.Core;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(LabelMatController))]
public class LabelManager : BaseSingleton<LabelManager>
{
    [Header("Label Settings")]
    [SerializeField] private TMP_FontAsset fontAsset;
    [SerializeField] private float fontSizeMultiplier = 2f;
    [SerializeField] private float minFontSize = 0.5f;
    [SerializeField] private float maxFontSize = 5f;
    [SerializeField] private Color labelColor = Color.white;
    [SerializeField] private bool enableOutline = true;
    [SerializeField] private Color outlineColor = Color.black;
    [SerializeField] private float outlineWidth = 0.2f;

    // canvas[0] = primary, canvas[1] = looping duplicate
    [SerializeField] private Canvas[] canvases = new Canvas[2];

    // labels[countryIndex][canvasIndex]
    public TextMeshProUGUI[][] labels;

    private const float CanvasWidth = 360f;
    private const float CanvasHeight = 180f;
    private const float CharWidthRatio = 0.55f;

    private Material _sharedLabelMat;

    // ── Lifecycle ──────────────────────────────────────────────────────────────

    public void Init()
    {
        if (!ValidateCanvases()) return;

        _sharedLabelMat = GetComponent<LabelMatController>().labelMat;

        labels = new TextMeshProUGUI[GlobalDefine._countryCapacity][];
        for (int i = 0; i < GlobalDefine._countryCapacity; i++)
        {
            labels[i] = new TextMeshProUGUI[canvases.Length];
            for (int c = 0; c < canvases.Length; c++)
            {
                labels[i][c] = CreateLabelObject(i, c);
                labels[i][c].gameObject.SetActive(false);
            }
        }
    }

    private void Start()
    {
        if (!ValidateCanvases()) return;
        UpdateLabels();
        ProvinceDataManager.Instance.OnCountryLabelDataChanged += UpdateLabels;
    }

    private void OnDestroy()
    {
        if (ProvinceDataManager.TryGetInstance(out var provinces))
            provinces.OnCountryLabelDataChanged -= UpdateLabels;
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    public TextMeshProUGUI GetLabelByCountryIndex(int countryIndex) => labels[countryIndex][0];

    /// <summary>Updates position, rotation, size and text for all occupied countries.</summary>
    public void UpdateLabels()
    {
        if (labels == null) return;

        CountryDataCollection cdc = CountryDataManager.Instance.countryDataCollection;

        for (int i = 0; i < cdc.occupiedIndices.Length; i++)
        {
            bool occupied = cdc.occupiedIndices[i] != 0;
            for (int c = 0; c < canvases.Length; c++)
            {
                if (!occupied)
                {
                    labels[i][c].gameObject.SetActive(false);
                    continue;
                }
                ApplyLabelData(i, c, cdc.labels[i], cdc.stringID[i].ToString());
            }
        }
    }

    /// <summary>Updates only the text content of all labels (cheaper than full UpdateLabels).</summary>
    public void UpdateAllLabelTexts()
    {
        if (labels == null) return;

        CountryDataCollection cdc = CountryDataManager.Instance.countryDataCollection;

        for (int i = 0; i < cdc.occupiedIndices.Length; i++)
        {
            bool occupied = cdc.occupiedIndices[i] != 0;
            for (int c = 0; c < canvases.Length; c++)
            {
                labels[i][c].text = occupied ? cdc.stringID[i].ToString() : string.Empty;
                labels[i][c].gameObject.SetActive(occupied);
            }
        }
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private void ApplyLabelData(int countryIndex, int canvasIndex,
                                LabelData data, string countryName)
    {
        TextMeshProUGUI tmp = labels[countryIndex][canvasIndex];
        RectTransform rt = tmp.rectTransform;

        tmp.text = countryName;

        MapContainer map = MapContainer.Instance;
        Vector3 pivot = map.mapTexturePivotPointInWorld;

        // 1. Position (world → canvas)
        rt.anchoredPosition = new Vector2(
            (data.worldCenter.x - pivot.x) / map.mapWidth * CanvasWidth - CanvasWidth * 0.5f,
            (data.worldCenter.z - pivot.z) / map.mapLength * CanvasHeight - CanvasHeight * 0.5f
        );

        // 2. Rotation
        float angle = Mathf.Atan2(data.worldDirection.z, data.worldDirection.x) * Mathf.Rad2Deg;
        if (angle > 90f || angle < -90f) angle += 180f;
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);

        // 3. Rect size (world units → canvas units)
        float scaleX = CanvasWidth / map.mapWidth;
        float scaleY = CanvasHeight / map.mapLength;
        float rectWidth = data.worldLength * scaleX;
        float rectHeight = data.worldHeight * scaleY;
        rt.sizeDelta = new Vector2(rectWidth, rectHeight);

        // 4. Font size — fit inside rect on both axes
        float charCount = Mathf.Max(1f, countryName.Length);
        float byHeight = rectHeight * fontSizeMultiplier;
        float byLength = rectWidth / (charCount * CharWidthRatio);
        tmp.fontSize = Mathf.Clamp(Mathf.Min(byHeight, byLength), minFontSize, maxFontSize);

        tmp.gameObject.SetActive(true);
    }

    private TextMeshProUGUI CreateLabelObject(int index, int canvasIndex)
    {
        var go = new GameObject($"Label_{index}_C{canvasIndex}");
        go.transform.SetParent(canvases[canvasIndex].transform, false);

        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = labelColor;
        tmp.fontSize = minFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;

        if (fontAsset != null)
            tmp.font = fontAsset;
        return tmp;
    }

    private bool ValidateCanvases()
    {
        bool valid = true;
        for (int c = 0; c < canvases.Length; c++)
        {
            if (canvases[c] != null) continue;
            Debug.LogError($"[LabelManager] canvases[{c}] is null.");
            valid = false;
        }
        return valid;
    }
}