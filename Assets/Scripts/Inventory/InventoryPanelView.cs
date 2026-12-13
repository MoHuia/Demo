using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 只负责把数据画到现有 UGUI 上，不修改角色属性
public sealed class InventoryPanelView : MonoBehaviour
{
    [SerializeField] private RectTransform content;
    [SerializeField] private Button itemTemplate;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private TMP_Text detailTitle;
    [SerializeField] private Image detailIcon;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button equipButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text baseAttackText;
    [SerializeField] private TMP_Text defenseText;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text critChanceText;
    [SerializeField] private TMP_Text critDamageText;
    [SerializeField] private Image detailPosition;
    [SerializeField] private Image detailRarity;
    [SerializeField] private Sprite rarityB, rarityS;
    [SerializeField] private ScrollRect detailScroll;
    [SerializeField] private GameObject previewPanel;
    [SerializeField] private TMP_Text previewTitle;
    [SerializeField] private Image previewIcon;
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private Button previewEquipButton;
    [SerializeField] private Button previewCloseButton;
    [SerializeField] private Button recycleButton;
    [SerializeField] private TMP_Text inventoryMessageText;
    [SerializeField] private Button engineTab;
    [SerializeField] private Button driveDiscTab;
    [SerializeField] private RectTransform categoryHighlight;
    [SerializeField] private Sprite driveDiscFrame;
    [SerializeField] private Sprite[] drivePositionIcons;

    private readonly List<Button> m_cards = new List<Button>();
    private readonly List<string> m_ids = new List<string>();
    public event Action<string> Selected;
    public event Action UpgradeRequested;
    public event Action CloseRequested;
    public event Action RecycleRequested;
    public event Action<bool> CategoryRequested;

    private void Awake()
    {
        itemTemplate.gameObject.SetActive(false);
        equipButton.onClick.AddListener(OpenPreview);
        closeButton.onClick.AddListener(RequestClose);
        previewEquipButton.onClick.AddListener(RequestUpgrade);
        previewCloseButton.onClick.AddListener(ClosePreview);
        recycleButton.onClick.AddListener(RequestRecycle);
        engineTab.onClick.AddListener(RequestEngines);
        driveDiscTab.onClick.AddListener(RequestDiscs);
        ClosePreview();
    }

    public void ShowItems(InventoryModel model, bool driveDiscs = false)
    {
        foreach (Button card in m_cards)
        {
            card.gameObject.SetActive(false);
            Destroy(card.gameObject);
        }
        m_cards.Clear();
        m_ids.Clear();
        countText.text = $"{(driveDiscs ? "驱动盘" : "音擎")}仓库 [ {model.CountOf(driveDiscs)} / {(driveDiscs ? 3000 : 2000)} ]";
        if (categoryHighlight != null) categoryHighlight.anchoredPosition = new Vector2(driveDiscs ? 155 : 27, 10);
        engineTab.targetGraphic.color = driveDiscs ? Color.white : Color.black;
        driveDiscTab.targetGraphic.color = driveDiscs ? Color.black : Color.white;
        foreach (EngineItem item in model.Items)
        {
            if (item.Data.IsDriveDisc != driveDiscs) continue;
            Button card = Instantiate(itemTemplate, content);
            card.name = item.InstanceId;
            card.transform.Find("Frame/Icon").GetComponent<Image>().sprite = item.Data.Icon;
            card.transform.Find("LevelText").GetComponent<TMP_Text>().text = "等级" + item.Level;
            Transform badge = card.transform.Find("Frame/Position");
            if (badge != null) { badge.gameObject.SetActive(driveDiscs); if (driveDiscs) badge.GetComponent<Image>().sprite = drivePositionIcons[item.Position - 1]; }
            if (driveDiscs)
            {
                var rarity = card.transform.Find("Frame/Rarity").GetComponent<Image>();
                rarity.sprite = driveDiscFrame; rarity.color = new Color(1f, .73f, 0f);
                var icon = card.transform.Find("Frame/Icon").GetComponent<RectTransform>();
                icon.sizeDelta = new Vector2(108, 108); icon.anchoredPosition = new Vector2(0, 5);
            }
            Transform stars = card.transform.Find("Frame/Stars");
            if (stars != null) stars.gameObject.SetActive(!driveDiscs);
            string id = item.InstanceId;
            card.onClick.AddListener(() => Selected?.Invoke(id));
            card.gameObject.SetActive(true);
            m_cards.Add(card);
            m_ids.Add(id);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        detailScroll.verticalNormalizedPosition = 1f;
    }

    public void ShowSelection(EngineItem item, CharacterRuntimeData character)
    {
        for (int i = 0; i < m_cards.Count; i++)
            m_cards[i].transform.Find("Frame/Outline").GetComponent<Image>().color =
                item != null && m_ids[i] == item.InstanceId ? new Color(0.85f, 0.95f, 0f) : new Color(0.25f, 0.25f, 0.25f);

        bool driveDisc = item != null && item.Data.IsDriveDisc;
        detailTitle.text = item != null ? item.Data.DisplayName + (driveDisc ? $" [ {item.Position} ]" : "") : "没有物品";
        detailIcon.sprite = item != null ? item.Data.Icon : null;
        detailIcon.enabled = detailIcon.sprite != null;
        detailPosition.enabled = driveDisc;
        if (driveDisc) detailPosition.sprite = drivePositionIcons[item.Position - 1];
        detailRarity.enabled = item != null;
        detailRarity.sprite = driveDisc || (item != null && item.Data.Id == "engine_default_001") ? rarityS : rarityB;
        levelText.text = item != null ? $"等级{item.Level}/{item.LevelLimit}" : "等级0/60";
        baseAttackText.text = item != null ? item.AttackBonus.ToString() : "--";
        defenseText.text = item != null ? item.DefenseBonus.ToString() : "--";
        healthText.text = item != null ? item.HealthBonus.ToString() : "--";
        critChanceText.text = item != null ? $"{item.CritChanceBonus * 100:0.#}%" : "--";
        critDamageText.text = item != null ? $"{item.CritDamageBonus * 100:0.#}%" : "--";
        equipButton.interactable = item != null;
        recycleButton.interactable = item != null;
        inventoryMessageText.text = "";
        previewTitle.text = detailTitle.text;
        previewIcon.sprite = detailIcon.sprite;
        previewIcon.enabled = previewIcon.sprite != null;
        previewText.text = item != null
            ? $"生命值 +{item.HealthBonus}\n攻击力 +{item.AttackBonus}     防御力 +{item.DefenseBonus}\n暴击率 +{item.CritChanceBonus * 100:0.#}%\n暴击伤害 +{item.CritDamageBonus * 100:0.#}%" +
                (driveDisc ? $"\n装备位置：{item.Position}号位" : "\n装备位置：音擎")
            : "没有可查看的物品";
        if (item != null)
            previewText.text += item.Level >= item.LevelLimit ? "\n已达到等级上限" :
                $"\n强化消耗：{item.GetUpgradeCost()}个材料\n拥有：{character.UpgradeItemCount}个";
        previewEquipButton.interactable = item != null;
        statusText.text = "";
    }

    public void ShowMessage(string message) => statusText.text = message;
    public void ShowInventoryMessage(string message) => inventoryMessageText.text = message;
    private void OpenPreview() => previewPanel.SetActive(true);
    public void ClosePreview() { if (previewPanel != null) previewPanel.SetActive(false); }
    public bool TryClosePreview()
    {
        if (previewPanel == null || !previewPanel.activeSelf) return false;
        ClosePreview();
        return true;
    }
    private void RequestUpgrade() => UpgradeRequested?.Invoke();
    private void RequestClose() => CloseRequested?.Invoke();
    private void RequestRecycle() => RecycleRequested?.Invoke();
    private void RequestEngines() => CategoryRequested?.Invoke(false);
    private void RequestDiscs() => CategoryRequested?.Invoke(true);

    private void OnDestroy()
    {
        if (equipButton != null) equipButton.onClick.RemoveListener(OpenPreview);
        if (closeButton != null) closeButton.onClick.RemoveListener(RequestClose);
        if (previewEquipButton != null) previewEquipButton.onClick.RemoveListener(RequestUpgrade);
        if (previewCloseButton != null) previewCloseButton.onClick.RemoveListener(ClosePreview);
        if (recycleButton != null) recycleButton.onClick.RemoveListener(RequestRecycle);
        if (engineTab != null) engineTab.onClick.RemoveListener(RequestEngines);
        if (driveDiscTab != null) driveDiscTab.onClick.RemoveListener(RequestDiscs);
    }
}
