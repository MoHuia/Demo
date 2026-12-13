using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;

public sealed class CharacterUpgradePopup : MonoBehaviour
{
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button maxButton;

    private bool m_previousInteractable;
    private CharacterRuntimeData m_character;

    public bool IsOpen { get; private set; }

    public void Bind(CharacterRuntimeData character)
    {
        m_character = character;
    }

    public void Unbind()
    {
        m_character = null;
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;

        // 保存底层面板原来的交互状态，再暂时禁用
        if (panelGroup != null)
        {
            m_previousInteractable = panelGroup.interactable;
            panelGroup.interactable = false;
        }

        // 保证整个弹窗处在同级对象的最上层
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        Refresh();

        // 清掉之前选中的按钮，避免继续向底层发送提交操作
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void Close()
    {
        if (!IsOpen) return;

        gameObject.SetActive(false);
    }

    public void UpgradeOnce()
    {
        if (m_character == null) return;

        if (m_character.TryUpgrade())
            Refresh();
    }

    public void UpgradeToMax()
    {
        if (m_character == null) return;

        // 每次正常扣材料，满级或材料不足就结束
        while (m_character.TryUpgrade())
        {
        }

        Refresh();
    }

    private void Refresh()
    {
        if (m_character == null) return;

        int level = m_character.Level;
        int count = m_character.UpgradeItemCount;
        int cost = m_character.GetUpgradeCost();
        bool isMaxLevel = level >= CharacterRuntimeData.MaxLevel;

        if (levelText != null)
        {
            levelText.text = isMaxLevel
                ? $"等级 {level} 已满级"
                : $"等级 {level} > {level + 1}";
        }

        if (countText != null)
        {
            countText.text = isMaxLevel
                ? $"拥有：{count}\n已满级"
                : $"拥有：{count}\n本次消耗：{cost}\n升级后剩余：{count - cost}";
        }

        if (upgradeButton != null)
            upgradeButton.interactable = !isMaxLevel && count >= cost;
        if (maxButton != null)
            maxButton.interactable = !isMaxLevel && count >= cost;
    }

    private void OnDisable()
    {
        if (!IsOpen) return;

        IsOpen = false;

        // 弹窗隐藏后恢复底层交互
        if (panelGroup != null)
            panelGroup.interactable = m_previousInteractable;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}
