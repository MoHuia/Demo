using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CharacterEquipmentPage : MonoBehaviour
{
    [SerializeField] private Image engineIcon;
    [SerializeField] private TMP_Text engineName;
    [SerializeField] private TMP_Text attackBonus;
    [SerializeField] private Button engineButton;
    [SerializeField] private EngineData[] availableEngines;
    [SerializeField] private Player player;
    [SerializeField] private EquipmentDetailsPopup popup;
    [SerializeField] private GameSession session;
    [SerializeField] private EnginePreviewDisplay engineDisplay;
    [SerializeField] private Button[] driveDiscButtons;
    [SerializeField] private Image[] driveDiscIcons;
    [SerializeField] private TMP_Text[] driveDiscLevels;
    [SerializeField] private GameObject[] emptyDiscSlots, filledDiscSlots;

    private CharacterRuntimeData m_character;
    private EquipmentDetailsPopup m_popup;
    private GameSession m_session;
    private readonly List<GameObject> m_hiddenLayers = new List<GameObject>(3);
    private readonly RenderTexture[] m_blurLevels = new RenderTexture[4];
    private RawImage m_preview;
    private RenderTexture m_previewSource;
    private Color m_previewColor;

    private void Awake()
    {
        m_popup = popup; m_session = session;
        if (engineButton != null) engineButton.onClick.AddListener(ShowDetails);
        for (int i = 0; i < driveDiscButtons.Length; i++)
        {
            int position = i + 1;
            driveDiscButtons[i].onClick.AddListener(() => ShowSlot(position));
        }
    }

    public void Configure(EquipmentDetailsPopup popup, GameSession session)
    {
        m_popup = popup;
        m_session = session;
    }

    public void Bind(CharacterRuntimeData character)
    {
        if (m_character != null) m_character.Changed -= Refresh;
        m_character = character;
        Subscribe();
    }

    public void ShowDetails()
    {
        ShowSlot(0);
    }

    public void ShowSlot(int position)
    {
        if (m_character == null || m_popup == null || m_popup.IsOpen || m_session == null || player == null) return;
        m_popup.Open(player, position, m_session, RestoreFocus, GetComponentInParent<CanvasGroup>());

        if (!m_popup.IsOpen) return;

        // 弹窗自带 GearBoard 和斜纹。底层只留下黑底和角色，避免两套装备盘重叠。
        if (engineDisplay != null) HideLayer(engineDisplay.gameObject);
        Transform panel = transform.parent;
        if (panel == null) return;
        Transform background = panel.Find("PageBackground");
        if (background != null)
            foreach (Transform decoration in background) HideLayer(decoration.gameObject);

        Transform preview = panel.Find("CharacterPreview");
        if (preview == null || !preview.TryGetComponent(out RawImage image) ||
            !(image.texture is RenderTexture source)) return;

        m_preview = image;
        m_previewSource = source;
        m_previewColor = image.color;
        image.color = m_previewColor * new Color(0.53f, 0.53f, 0.53f, 1f);
        for (int i = 0; i < m_blurLevels.Length; i++)
        {
            int divisor = 1 << (i + 1);
            var level = RenderTexture.GetTemporary(Mathf.Max(1, source.width / divisor),
                Mathf.Max(1, source.height / divisor), 0, RenderTextureFormat.ARGB32);
            level.filterMode = FilterMode.Bilinear;
            level.wrapMode = TextureWrapMode.Clamp;
            m_blurLevels[i] = level;
        }
    }

    private void HideLayer(GameObject layer)
    {
        if (!layer.activeSelf) return;
        m_hiddenLayers.Add(layer);
        layer.SetActive(false);
    }

    private void LateUpdate()
    {
        if (m_preview == null || m_previewSource == null || !m_previewSource.IsCreated()) return;

        // 仅缩放角色相机的画面，斜纹、文字和装备仍按原分辨率绘制。
        RenderTexture previous = RenderTexture.active;
        try
        {
            RenderTexture source = m_previewSource;
            foreach (var level in m_blurLevels)
            {
                Graphics.Blit(source, level);
                source = level;
            }
            // 从 1/16 回采到 1/8，柔化放大后的块状边缘。
            Graphics.Blit(source, m_blurLevels[2]);
            m_preview.texture = m_blurLevels[2];
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    public void Unbind()
    {
        if (m_character != null) m_character.Changed -= Refresh;
        m_character = null; engineDisplay?.Unbind();
        if (m_popup != null) m_popup.Close();
    }

    private void OnEnable() => Subscribe();

    private void Subscribe()
    {
        if (m_character == null || !isActiveAndEnabled) return;
        m_character.Changed -= Refresh;
        m_character.Changed += Refresh;
        engineDisplay?.Bind(m_character);
        Refresh(m_character.Stats);
    }

    private void Refresh(CharacterStatsSnapshot stats)
    {
        EngineData engine = m_character.EquippedEngine;
        if (engineIcon != null)
        {
            engineIcon.sprite = engine != null ? engine.Icon : null;
            engineIcon.enabled = engineIcon.sprite != null;
        }
        if (engineName != null) engineName.text = engine != null ? engine.DisplayName : "未装备音擎";
        if (attackBonus != null) attackBonus.text = $"攻击力 +{(engine != null ? engine.AttackBonus : 0)}";
        for (int i = 0; i < driveDiscIcons.Length; i++)
        {
            EngineItem disc = m_character.GetDriveDisc(i + 1);
            driveDiscIcons[i].sprite = disc?.Data is DriveDiscData data ? data.SlotIcon : disc?.Data.Icon;
            driveDiscIcons[i].enabled = disc != null;
            driveDiscLevels[i].text = disc != null ? $"等级{disc.Level}/{disc.LevelLimit}" : "";
            emptyDiscSlots[i].SetActive(disc == null);
            filledDiscSlots[i].SetActive(disc != null);
        }
    }

    private void RestoreFocus()
    {
        // 整个面板关闭时也要还原，不释放角色相机自己的贴图。
        if (m_preview != null)
        {
            if (m_preview.texture == m_blurLevels[2]) m_preview.texture = m_previewSource;
            m_preview.color = m_previewColor;
        }
        m_preview = null;
        m_previewSource = null;
        for (int i = 0; i < m_blurLevels.Length; i++)
        {
            if (m_blurLevels[i] != null) RenderTexture.ReleaseTemporary(m_blurLevels[i]);
            m_blurLevels[i] = null;
        }
        foreach (var layer in m_hiddenLayers)
            if (layer != null) layer.SetActive(true);
        m_hiddenLayers.Clear();
        if (!isActiveAndEnabled || m_character == null) return;
        Refresh(m_character.Stats);
        if (engineButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(engineButton.gameObject);
    }

    private void OnDisable()
    {
        if (m_character != null) m_character.Changed -= Refresh;
        if (m_popup != null) m_popup.Close();
    }
}
