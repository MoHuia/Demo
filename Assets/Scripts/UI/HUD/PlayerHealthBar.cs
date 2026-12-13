using UnityEngine;
using UnityEngine.UI;

// 把当前和最大血量显示成填充比例和文字。
public class PlayerHealthBar : MonoBehaviour
{
    // 界面要显示的玩家生命值来源。
    [SerializeField] private Health playerHealth;
    // 用 fillAmount 显示生命比例的 Image。
    [SerializeField] private Image fill;
    // 显示当前血量和最大血量的文本控件。
    [SerializeField] private Text value;

    // 上次显示的当前血量，用于检测 UI 是否需要更新。
    private int m_shownHealth = -1;
    // 上次显示的最大血量，用 -1 保证首次刷新。
    private int m_shownMaxHealth = -1;

    private void LateUpdate()
    {
        if (playerHealth == null || fill == null || value == null)
        {
            return;
        }

        int current = playerHealth.currentHealth;
        int max = playerHealth.MaxHealth;

        // 数值没变时跳过 UI 赋值，避免每帧刷新文本。
        if (current == m_shownHealth && max == m_shownMaxHealth)
        {
            return;
        }

        m_shownHealth = current;
        m_shownMaxHealth = max;
        fill.fillAmount = Mathf.Clamp01((float)current / Mathf.Max(1, max));
        value.text = $"{current}/{max}";
    }
}
