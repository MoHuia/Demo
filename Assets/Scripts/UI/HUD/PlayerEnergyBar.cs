using System;
using UnityEngine;
using UnityEngine.UI;

public class PlayerEnergyBar : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private Image fill;
    [SerializeField] private Image marker;
    [SerializeField] private Sprite readyMarker;
    [SerializeField] private Sprite notReadyMarker;
    [SerializeField] private GameObject specialReadyGlyph;
    [SerializeField] private GameObject specialNormalGlyph;

    private static readonly Color ReadyColor = new Color32(104, 123, 246, 255);
    private static readonly Color NotReadyColor = new Color32(128, 128, 128, 255);

    private void LateUpdate()
    {
        if (player == null || fill == null)
        {
            return;
        }

        int energy = player.specialEnergy;
        bool ready = energy >= player.EnhancedSpecialCost;

        // 按能量是否达标显示对应的圆形图案
        if (specialReadyGlyph != null && specialNormalGlyph != null)
        {
            specialReadyGlyph.SetActive(ready);
            specialNormalGlyph.SetActive(!ready);
        }

        // 当前能量决定这一条有多长
        fill.fillAmount = Mathf.Clamp01((float)player.specialEnergy / player.MaxSpecialEnergy);
        fill.color = ready ? ReadyColor : NotReadyColor;

        if (marker != null)
        {
            float threshold = Mathf.Clamp01((float)player.EnhancedSpecialCost / player.MaxSpecialEnergy);

            // 让沙漏中心对准强化所需的能量位置
            Vector2 anchor = new Vector2(threshold, 0.5f);
            RectTransform rect = marker.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);

            marker.sprite = ready ? readyMarker : notReadyMarker;
        }
    }
}
