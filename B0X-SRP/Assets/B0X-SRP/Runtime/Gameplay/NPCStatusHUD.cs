using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>화면의 처치 수와 NPC 위 체력바를 표시한다.</summary>
public class NPCStatusHUD : MonoBehaviour
{
    private sealed class HealthBarWidgets
    {
        public RectTransform root;
        public Image fill;
        public Text text;
    }

    public static NPCStatusHUD Instance { get; private set; }

    private readonly Dictionary<YBotNPCHealth, HealthBarWidgets> healthBars = new();
    private HealthBarWidgets playerHealthBar;
    private RectTransform canvasRect;
    private Text killText;
    private Camera targetCamera;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CreateCanvas();
        YBotPlayerHealth playerHealth = FindAnyObjectByType<YBotPlayerHealth>();
        if (playerHealth != null) RegisterPlayerHealth(playerHealth);
        NPCGameStats.Changed += RefreshKillText;
        RefreshKillText();
    }

    private void OnDestroy()
    {
        NPCGameStats.Changed -= RefreshKillText;
        if (Instance == this)
            Instance = null;
    }

    public void RegisterHealthBar(YBotNPCHealth health)
    {
        if (health == null || healthBars.ContainsKey(health))
            return;

        RectTransform barRoot = CreateImage("NPC Health Bar", canvasRect, new Vector2(112f, 14f), new Color(0.04f, 0.04f, 0.04f, 0.85f));
        barRoot.pivot = new Vector2(0.5f, 0.5f);

        RectTransform fillRect = CreateImage("Fill", barRoot, Vector2.zero, Color.green);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        Image fill = fillRect.GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.raycastTarget = false;

        healthBars.Add(health, new HealthBarWidgets { root = barRoot, fill = fill });
        UpdateHealthBar(health);
    }

    public void RegisterPlayerHealth(YBotPlayerHealth health)
    {
        if (health == null || playerHealthBar != null) return;
        RectTransform root = CreateImage("YBot Health Bar", canvasRect, new Vector2(420f, 32f), new Color(0.04f, 0.04f, 0.04f, 0.85f));
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = new Vector2(24f, -24f);
        RectTransform fillRect = CreateImage("Player Health Fill", root, Vector2.zero, new Color(0.18f, 0.85f, 0.25f));
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);
        Image fill = fillRect.GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;

        GameObject textObject = new GameObject("Player Health Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
        textObject.transform.SetParent(root, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        Text text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null)
            text.font = Font.CreateDynamicFontFromOSFont("Arial", 20);
        text.fontSize = 20;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        Outline outline = textObject.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1f, -1f);

        playerHealthBar = new HealthBarWidgets { root = root, fill = fill, text = text };
        UpdatePlayerHealth(health);
    }

    public void UpdatePlayerHealth(YBotPlayerHealth health)
    {
        if (health == null) return;
        if (playerHealthBar == null) RegisterPlayerHealth(health);
        if (playerHealthBar == null) return;
        float ratio = health.HealthRatio;
        playerHealthBar.fill.fillAmount = ratio;
        playerHealthBar.fill.color = ratio > 0.55f ? new Color(0.18f, 0.85f, 0.25f) : ratio > 0.25f ? new Color(1f, 0.72f, 0.12f) : new Color(0.9f, 0.12f, 0.1f);
        if (playerHealthBar.text != null)
            playerHealthBar.text.text = $"YBot HP: {Mathf.CeilToInt(health.CurrentHealth)} / {Mathf.CeilToInt(health.MaximumHealth)}";
    }

    public void UnregisterHealthBar(YBotNPCHealth health)
    {
        if (health == null || !healthBars.TryGetValue(health, out HealthBarWidgets widgets))
            return;

        healthBars.Remove(health);
        if (widgets.root != null)
            Destroy(widgets.root.gameObject);
    }

    public void UpdateHealthBar(YBotNPCHealth health)
    {
        if (health == null || !healthBars.TryGetValue(health, out HealthBarWidgets widgets))
            return;

        float ratio = health.HealthRatio;
        widgets.fill.fillAmount = ratio;
        widgets.fill.color = ratio > 0.55f
            ? new Color(0.18f, 0.85f, 0.25f)
            : ratio > 0.25f
                ? new Color(1f, 0.72f, 0.12f)
                : new Color(0.9f, 0.12f, 0.1f);
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return;

        List<YBotNPCHealth> removed = null;
        foreach (KeyValuePair<YBotNPCHealth, HealthBarWidgets> pair in healthBars)
        {
            YBotNPCHealth health = pair.Key;
            HealthBarWidgets widgets = pair.Value;
            if (health == null || widgets.root == null)
            {
                removed ??= new List<YBotNPCHealth>();
                removed.Add(health);
                continue;
            }

            Vector3 worldPosition = health.transform.position + Vector3.up * health.HealthBarHeight;
            Vector3 screenPosition = targetCamera.WorldToScreenPoint(worldPosition);
            bool visible = screenPosition.z > 0f && !IsOccluded(health.transform, worldPosition);
            widgets.root.gameObject.SetActive(visible);
            if (!visible)
                continue;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, screenPosition, null, out Vector2 localPosition))
            {
                widgets.root.anchoredPosition = localPosition;
            }
        }

        if (removed != null)
        {
            foreach (YBotNPCHealth health in removed)
                healthBars.Remove(health);
        }
    }

    private bool IsOccluded(Transform target, Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - targetCamera.transform.position;
        float distance = toTarget.magnitude;
        if (distance <= 0.01f || !Physics.Raycast(targetCamera.transform.position, toTarget / distance, out RaycastHit hit, distance))
            return false;

        Transform hitTransform = hit.collider.transform;
        return hitTransform != target && !hitTransform.IsChildOf(target);
    }

    private void CreateCanvas()
    {
        GameObject canvasObject = new GameObject(
            "NPC Status Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvasRect = canvasObject.GetComponent<RectTransform>();

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panel = CreateImage("Kill Counter Background", canvasRect, new Vector2(300f, 68f), new Color(0.025f, 0.035f, 0.05f, 0.78f));
        panel.anchorMin = new Vector2(0f, 1f);
        panel.anchorMax = new Vector2(0f, 1f);
        panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(24f, -64f);

        GameObject textObject = new GameObject("Kill Counter", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(panel, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16f, 4f);
        textRect.offsetMax = new Vector2(-12f, -4f);

        killText = textObject.GetComponent<Text>();
        killText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (killText.font == null)
            killText.font = Font.CreateDynamicFontFromOSFont("Arial", 28);
        killText.fontSize = 28;
        killText.fontStyle = FontStyle.Bold;
        killText.color = Color.white;
        killText.alignment = TextAnchor.MiddleLeft;
        killText.raycastTarget = false;
    }

    private void RefreshKillText()
    {
        if (killText != null)
            killText.text = $"NPC Kills: {NPCGameStats.Kills} / {NPCGameStats.TotalNPCs}";
    }

    private static RectTransform CreateImage(string name, Transform parent, Vector2 size, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.sizeDelta = size;

        Image image = imageObject.GetComponent<Image>();
        image.sprite = NPCUIUtility.WhiteSprite;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}

internal static class NPCUIUtility
{
    private static Sprite whiteSprite;

    public static Sprite WhiteSprite
    {
        get
        {
            if (whiteSprite == null)
            {
                Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                texture.SetPixel(0, 0, Color.white);
                texture.Apply();
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
            }

            return whiteSprite;
        }
    }
}
