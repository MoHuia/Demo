using TMPro;
using UnityEngine;

public sealed class CharacterBasicPage : MonoBehaviour
{
    [SerializeField] private TMP_Text maxHealth;
    [SerializeField] private TMP_Text attack;
    [SerializeField] private TMP_Text critChance;
    [SerializeField] private TMP_Text critDamage;
    [SerializeField] private TMP_Text defense;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text maxLevelText;

    private CharacterRuntimeData m_character;

    public void Bind(CharacterRuntimeData character)
    {
        if (m_character != null) m_character.Changed -= Refresh;
        m_character = character;
        Subscribe();
    }

    public void Unbind()
    {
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
        if (levelText != null) levelText.text = $"等级{m_character.Level}";
        if (maxLevelText != null) maxLevelText.text = CharacterRuntimeData.MaxLevel.ToString();
        if (maxHealth != null) maxHealth.text = stats.MaxHealth.ToString(); // 最大生命值
        if (attack != null) attack.text = stats.Attack.ToString(); // 攻击力
        if (defense != null) defense.text = stats.Defense.ToString(); // 防御力
        if (critChance != null) critChance.text = $"{stats.CritChance * 100f:0.#}%"; // 暴击率
        if (critDamage != null) critDamage.text = $"{(stats.CritDamageMultiplier - 1f) * 100f:0.#}%"; // 暴击伤害
    }

    private void OnDisable()
    {
        if (m_character != null) m_character.Changed -= Refresh;
    }
}
