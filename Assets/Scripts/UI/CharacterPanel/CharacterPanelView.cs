using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 绑定当前已经制作的图标和攻击文字，属性仍读取统一的运行数据
public sealed class CharacterPanelView : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private Image engineIcon;
    [SerializeField] private CharacterPanelTabs tabs;
    [SerializeField] private CharacterPreviewController preview;
    [SerializeField] private CharacterBasicPage basicPage;
    [SerializeField] private CharacterUpgradePopup upgradePopup;
    [SerializeField] private CharacterEquipmentPage equipmentPage;

    private CharacterRuntimeData m_character;

    public void Bind()
    {
        if (player == null || player.Character == null)
            throw new System.InvalidOperationException("角色窗口没有绑定玩家运行数据");

        Unbind();
        m_character = player.Character;
        basicPage?.Bind(m_character);
        upgradePopup?.Bind(m_character);
        equipmentPage?.Bind(m_character);
        if (tabs != null) tabs.BindPreview(preview);
        Subscribe();
    }

    public void Unbind()
    {
        basicPage?.Unbind();
        upgradePopup?.Unbind();
        equipmentPage?.Unbind();
        if (m_character != null) m_character.Changed -= Refresh;
        m_character = null;
    }

    private void OnEnable() => Subscribe();

    private void Subscribe()
    {
        if (m_character == null || !isActiveAndEnabled) return;
        m_character.Changed -= Refresh;
        m_character.Changed += Refresh;
        Refresh(m_character.Stats);
    }

    private void Refresh(CharacterStatsSnapshot stats)
    {
        if (engineIcon != null)
        {
            EngineData engine = m_character.EquippedEngine;
            engineIcon.sprite = engine != null ? engine.Icon : null;
            engineIcon.gameObject.SetActive(engineIcon.sprite != null);
        }
    }

    private void OnDisable() => Unbind();
}
