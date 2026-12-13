using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 接收操作，调用数据规则，再让 View 显示结果
public sealed class InventoryPanelController : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private GameSession session;
    [SerializeField] private InventoryPanelView view;

    private IDisposable m_menuLease;
    private EngineItem m_selected;
    private bool m_showDriveDiscs;
    public bool IsOpen { get; private set; }

    private void Awake() => view.gameObject.SetActive(false);

    private void Start()
    {
        player.Inventory.Changed += RefreshItems;
        player.Character.Changed += RefreshDetails;
        view.Selected += Select;
        view.UpgradeRequested += UpgradeSelected;
        view.CloseRequested += Close;
        view.RecycleRequested += RecycleSelected;
        view.CategoryRequested += ShowCategory;
        session.Ending += Close;
    }

    private void Update()
    {
        if (IsOpen && !view.gameObject.activeSelf) Close();
        if (Keyboard.current == null) return;
        if (Keyboard.current.bKey.wasPressedThisFrame)
        {
            if (IsOpen) { if (!view.TryClosePreview()) Close(); }
            else if (!GameSession.IsPaused) Open();
        }
        else if (IsOpen && Keyboard.current.escapeKey.wasPressedThisFrame && !view.TryClosePreview()) Close();
    }

    public void Open()
    {
        if (IsOpen || !isActiveAndEnabled || GameSession.IsPaused) return;
        m_menuLease = session.AcquireMenu();
        try
        {
            IsOpen = true;
            view.gameObject.SetActive(true);
            RefreshItems();
        }
        catch
        {
            Close();
            throw;
        }
    }

    public void Close()
    {
        IsOpen = false;
        if (view != null) { view.ClosePreview(); view.gameObject.SetActive(false); }
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        m_menuLease?.Dispose();
        m_menuLease = null;
    }

    private void RefreshItems()
    {
        if (!IsOpen) return;
        // 模型删除物品后，重新确认选择仍属于背包，避免详情继续显示旧对象
        EngineItem selected = null, first = null;
        foreach (EngineItem item in player.Inventory.Items)
        {
            if (item.Data.IsDriveDisc != m_showDriveDiscs) continue;
            if (first == null) first = item;
            if (m_selected != null && item.InstanceId == m_selected.InstanceId) selected = item;
        }
        m_selected = selected ?? first;
        view.ShowItems(player.Inventory, m_showDriveDiscs);
        RefreshDetails(player.Character.Stats);
    }

    private void ShowCategory(bool driveDiscs) { m_showDriveDiscs = driveDiscs; m_selected = null; RefreshItems(); }

    private void Select(string id)
    {
        // 选中时只刷新详情，实际操作前再检查物品是否仍在背包中
        foreach (EngineItem item in player.Inventory.Items)
            if (item.InstanceId == id) { m_selected = item; break; }
        RefreshDetails(player.Character.Stats);
    }

    public void EquipSelected()
    {
        if (!IsOpen || m_selected == null) return;
        if (!player.Inventory.TryGet(m_selected.InstanceId, out EngineItem ownedItem))
        {
            view.ShowMessage("所选物品已不在背包中，请重新选择");
            return;
        }
        EquipmentChangeResult result = player.Character.EquipItem(ownedItem);
        view.ShowMessage(result == EquipmentChangeResult.Changed ? "已装备，角色属性已更新" :
            result == EquipmentChangeResult.Unchanged ? "这件装备已经装备" : "物品无法装备到这个槽位");
    }

    public void UpgradeSelected()
    {
        if (!IsOpen || m_selected == null) return;
        if (!player.Inventory.TryGet(m_selected.InstanceId, out EngineItem ownedItem))
        {
            view.ShowMessage("所选物品已不在背包中，请重新选择");
            return;
        }
        if (ownedItem.Level >= ownedItem.LevelLimit)
        {
            view.ShowMessage("这件装备已达到等级上限");
            return;
        }
        bool upgraded = player.Inventory.TryUpgrade(ownedItem.InstanceId, player.Character);
        view.ShowMessage(upgraded ? $"强化成功，当前等级{ownedItem.Level}" : "强化材料不足");
    }

    public void RecycleSelected()
    {
        if (!IsOpen || m_selected == null) return;
        if (player.Character.IsEquipped(m_selected) ||
            (player.Character.EquippedEngineItem == null && player.Character.EquippedEngine == m_selected.Data))
        {
            view.ShowInventoryMessage("这件物品正在装备，请先卸下或更换");
            return;
        }

        string name = m_selected.Data.DisplayName;
        bool removed = player.Inventory.TryRemove(m_selected.InstanceId);
        view.ShowInventoryMessage(removed ? "已回收：" + name : "未找到可回收的物品");
    }

    private void RefreshDetails(CharacterStatsSnapshot stats)
    {
        if (IsOpen) view.ShowSelection(m_selected, player.Character);
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        if (player != null)
        {
            player.Inventory.Changed -= RefreshItems;
            if (player.Character != null) player.Character.Changed -= RefreshDetails;
        }
        if (view != null)
        {
            view.Selected -= Select;
            view.UpgradeRequested -= UpgradeSelected;
            view.CloseRequested -= Close;
            view.RecycleRequested -= RecycleSelected;
            view.CategoryRequested -= ShowCategory;
        }
        if (session != null) session.Ending -= Close;
    }
}
