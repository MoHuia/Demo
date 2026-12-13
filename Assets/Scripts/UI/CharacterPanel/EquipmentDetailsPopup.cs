using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 角色装备页的选装覆盖页。持有记录由 InventoryModel 管，角色记录实际装备
public sealed class EquipmentDetailsPopup : MonoBehaviour
{
    [SerializeField] private RectTransform content;
    [SerializeField] private Button itemTemplate;
    [SerializeField] private TMP_Text itemName, itemLevel, attackValue, defenseValue, healthValue, critValue, description, statusText, slotTitle;
    [SerializeField] private Button backButton, equipButton, upgradeButton;
    [SerializeField] private TMP_Text equipLabel;
    [SerializeField] private Button[] slotButtons;
    [SerializeField] private Image[] slotSelections, discIcons;
    [SerializeField] private TMP_Text[] discLevels;
    [SerializeField] private GameObject[] emptyDiscSlots, filledDiscSlots;
    [SerializeField] private EnginePreviewDisplay engineDisplay;
    [SerializeField] private GameObject upgradePanel;
    [SerializeField] private TMP_Text upgradeInfo;
    [SerializeField] private Button upgradeConfirm, upgradeBack;
    [SerializeField] private Sprite driveDiscFrame;
    [SerializeField] private Sprite[] drivePositionIcons;
    [SerializeField] private Image rarityIcon;
    [SerializeField] private Sprite rarityB, rarityS;

    private readonly List<Button> m_cards = new List<Button>();
    private readonly List<EngineItem> m_items = new List<EngineItem>();
    private CharacterRuntimeData m_character;
    private InventoryModel m_inventory;
    private EngineItem m_selected;
    private int m_position;
    private IDisposable m_menuLease;
    private Action m_closed;
    private CanvasGroup m_underlay;
    private bool m_previousInteractable, m_previousBlocksRaycasts;
    public bool IsOpen => m_menuLease != null;

    private void Awake()
    {
        itemTemplate.gameObject.SetActive(false);
        backButton.onClick.AddListener(Close);
        equipButton.onClick.AddListener(EquipSelected);
        upgradeButton.onClick.AddListener(OpenUpgrade);
        upgradeConfirm.onClick.AddListener(UpgradeSelected);
        upgradeBack.onClick.AddListener(CloseUpgrade);
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int slot = i;
            slotButtons[i].onClick.AddListener(() => SelectSlot(slot));
        }
        upgradePanel.SetActive(false);
    }

    public void Open(Player player, int position, GameSession session, Action closed, CanvasGroup underlay)
    {
        if (IsOpen || player == null || player.Character == null || session == null) return;
        m_menuLease = session.AcquireMenu();
        m_character = player.Character; m_inventory = player.Inventory;
        m_position = Mathf.Clamp(position, 0, 6); m_selected = null;
        m_closed = closed; m_underlay = underlay;
        if (underlay != null)
        {
            m_previousInteractable = underlay.interactable; m_previousBlocksRaycasts = underlay.blocksRaycasts;
            underlay.interactable = false; underlay.blocksRaycasts = false;
        }
        m_character.Changed += OnCharacterChanged;
        m_inventory.Changed += RebuildList;
        gameObject.SetActive(true);
        engineDisplay.Bind(m_character);
        SelectSlot(m_position);
    }

    public void SelectSlot(int position)
    {
        if (!IsOpen) return;
        m_position = Mathf.Clamp(position, 0, 6);
        m_selected = null; CloseUpgrade(); RebuildList();
    }

    private EngineItem WornItem => m_position == 0 ? m_character.EquippedEngineItem : m_character.GetDriveDisc(m_position);
    private bool Matches(EngineItem item) => m_position == 0 ? !item.Data.IsDriveDisc : item.Data.IsDriveDisc && item.Position == m_position;

    private void RebuildList()
    {
        if (!IsOpen) return;
        foreach (Button card in m_cards) { card.gameObject.SetActive(false); Destroy(card.gameObject); }
        m_cards.Clear(); m_items.Clear();
        foreach (EngineItem item in m_inventory.Items)
        {
            if (!Matches(item)) continue;
            Button card = Instantiate(itemTemplate, content);
            card.name = item.InstanceId;
            card.transform.Find("Frame/Icon").GetComponent<Image>().sprite = item.Data.Icon;
            Transform stars = card.transform.Find("Frame/Stars");
            if (stars != null) stars.gameObject.SetActive(!item.Data.IsDriveDisc);
            Transform badge = card.transform.Find("Frame/Position");
            if (badge != null) { badge.gameObject.SetActive(item.Data.IsDriveDisc); if (item.Data.IsDriveDisc) badge.GetComponent<Image>().sprite = drivePositionIcons[item.Position - 1]; }
            if (item.Data.IsDriveDisc)
            {
                var rarity = card.transform.Find("Frame/Rarity").GetComponent<Image>();
                rarity.sprite = driveDiscFrame; rarity.color = new Color(1f, .73f, 0f);
                var icon = card.transform.Find("Frame/Icon").GetComponent<RectTransform>();
                icon.sizeDelta = new Vector2(108, 108); icon.anchoredPosition = new Vector2(0, 5);
            }
            string id = item.InstanceId;
            card.onClick.AddListener(() => SelectItem(id));
            card.gameObject.SetActive(true); m_cards.Add(card); m_items.Add(item);
        }
        if (m_selected == null || !m_items.Contains(m_selected)) m_selected = WornItem;
        if (m_selected == null || !m_items.Contains(m_selected)) m_selected = m_items.Count > 0 ? m_items[0] : null;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Refresh();
    }

    private void SelectItem(string id)
    {
        if (m_inventory.TryGet(id, out EngineItem item) && Matches(item)) { m_selected = item; Refresh(); }
    }

    private void OnCharacterChanged(CharacterStatsSnapshot stats) => Refresh();

    private void Refresh()
    {
        if (!IsOpen) return;
        slotTitle.text = m_position == 0 ? "音擎" : $"驱动盘 / {m_position}号位";
        itemName.text = m_selected != null ? m_selected.Data.DisplayName + (m_position > 0 ? $" [ {m_position} ]" : "") : "暂无可装备物品";
        itemLevel.text = m_selected != null ? $"等级{m_selected.Level} / {m_selected.LevelLimit}" : "--";
        rarityIcon.sprite = m_selected != null && !m_selected.Data.IsDriveDisc && m_selected.Data.Id != "engine_default_001" ? rarityB : rarityS;
        attackValue.text = m_selected != null ? m_selected.AttackBonus.ToString() : "--";
        defenseValue.text = m_selected != null ? m_selected.DefenseBonus.ToString() : "--";
        healthValue.text = m_selected != null ? m_selected.HealthBonus.ToString() : "--";
        critValue.text = m_selected != null ? $"暴击率 +{m_selected.CritChanceBonus * 100:0.#}%    暴击伤害 +{m_selected.CritDamageBonus * 100:0.#}%" : "";
        description.text = m_selected == null ? "获得装备后会显示在这里。" :
            $"{(m_selected.Data.IsDriveDisc ? "驱动盘属性" : "音擎属性")}\n\n装备后计入角色最终属性。\n强化会提升这件装备的加成，同款其他装备等级保持独立。\n\n当前角色\n攻击力 {m_character.Stats.Attack}    防御力 {m_character.Stats.Defense}\n生命值 {m_character.Stats.MaxHealth}";
        equipButton.interactable = m_selected != null;
        equipLabel.text = m_selected != null && WornItem == m_selected ? "卸下" : "装备";
        upgradeButton.interactable = m_selected != null;
        for (int i = 0; i < m_cards.Count; i++)
        {
            EngineItem item = m_items[i];
            m_cards[i].transform.Find("LevelText").GetComponent<TMP_Text>().text = "等级" + item.Level;
            m_cards[i].transform.Find("Frame/Outline").GetComponent<Image>().color = item == m_selected ? new Color(.85f, .95f, 0) : new Color(.25f, .25f, .25f);
            Transform worn = m_cards[i].transform.Find("Frame/Equipped");
            if (worn != null) worn.gameObject.SetActive(m_character.IsEquipped(item));
        }
        for (int i = 0; i < slotSelections.Length; i++) slotSelections[i].enabled = i > 0 && i == m_position;
        for (int i = 0; i < discIcons.Length; i++)
        {
            EngineItem disc = m_character.GetDriveDisc(i + 1);
            discIcons[i].sprite = disc?.Data is DriveDiscData data ? data.SlotIcon : disc?.Data.Icon;
            discIcons[i].enabled = disc != null;
            discLevels[i].text = disc != null ? $"等级{disc.Level} / {disc.LevelLimit}" : "";
            emptyDiscSlots[i].SetActive(disc == null);
            filledDiscSlots[i].SetActive(disc != null);
        }
        statusText.text = "";
        if (upgradePanel.activeSelf) RefreshUpgrade();
    }

    public void EquipSelected()
    {
        if (!IsOpen || m_selected == null) return;
        bool unequip = WornItem == m_selected;
        if (unequip) m_character.UnequipSlot(m_position);
        else if (m_inventory.TryGet(m_selected.InstanceId, out EngineItem item)) m_character.EquipItem(item);
        else { RebuildList(); statusText.text = "物品已不在背包中"; return; }
        statusText.text = unequip ? "已卸下" : "已装备，角色属性已更新";
    }

    public void Unequip() { if (IsOpen) m_character.UnequipSlot(m_position); }
    public void SelectNext()
    {
        if (m_items.Count == 0) return;
        m_selected = m_items[(m_items.IndexOf(m_selected) + 1) % m_items.Count]; Refresh();
    }

    private void OpenUpgrade()
    {
        if (m_selected == null) return;
        upgradePanel.SetActive(true); RefreshUpgrade();
    }

    private void RefreshUpgrade()
    {
        if (m_selected == null) { CloseUpgrade(); return; }
        bool max = m_selected.Level >= m_selected.LevelLimit;
        int cost = m_selected.GetUpgradeCost();
        upgradeInfo.text = $"{m_selected.Data.DisplayName}\n\n等级 {m_selected.Level} / {m_selected.LevelLimit}\n攻击力加成 {m_selected.AttackBonus}    防御力加成 {m_selected.DefenseBonus}\n\n" +
            (max ? "已达到最高等级" : $"升至 {m_selected.Level + 1} 级\n消耗蓝色升级材料 {cost} 个\n持有 {m_character.UpgradeItemCount} 个");
        upgradeConfirm.interactable = !max && m_character.UpgradeItemCount >= cost;
    }

    private void UpgradeSelected()
    {
        if (!IsOpen || m_selected == null) return;
        bool success = m_inventory.TryUpgrade(m_selected.InstanceId, m_character);
        statusText.text = success ? "强化成功，装备等级与属性已更新" : "材料不足或已达到最高等级";
        RefreshUpgrade();
    }

    private void CloseUpgrade() { if (upgradePanel != null) upgradePanel.SetActive(false); }
    public bool TryCloseUpgrade()
    {
        if (upgradePanel == null || !upgradePanel.activeSelf) return false;
        CloseUpgrade(); return true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IDisposable lease = m_menuLease; Action closed = m_closed;
        m_menuLease = null; m_closed = null;
        m_character.Changed -= OnCharacterChanged; m_inventory.Changed -= RebuildList;
        engineDisplay.Unbind(); CloseUpgrade();
        m_character = null; m_inventory = null; m_selected = null;
        gameObject.SetActive(false);
        if (m_underlay != null) { m_underlay.interactable = m_previousInteractable; m_underlay.blocksRaycasts = m_previousBlocksRaycasts; m_underlay = null; }
        lease.Dispose(); closed?.Invoke();
    }

    private void OnDisable() => Close();
}
