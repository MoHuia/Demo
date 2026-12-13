using UnityEngine;
using UnityEngine.UI;

public class IconPressFeedback : MonoBehaviour
{
    private enum ActionType
    {
        Attack,
        Dodge
    }

    [SerializeField] private ActionType action = ActionType.Attack;

    [SerializeField] private PlayerInputManager PlayerInputManager;
    [SerializeField] private Image glyph;

    private Image background;
    private Color normalGlyph;
    private Color normalBackground;
    private bool showingPressed;

    private void Awake()
    {
        background = GetComponent<Image>(); // 获取组件

        if (PlayerInputManager == null || glyph == null)
        {
            Debug.LogError("请给按键图标绑定 Player Input 和 Glyph。", this);
            enabled = false;
            return;
        }

        // 场景里原来的颜色，松开恢复
        normalBackground = background.color;
        normalGlyph = glyph.color;
    }

    private void Update()
    {
        if (PlayerInputManager == null)
        {
            SetPressed(false);
            return;
        }

        // 每个图标读取自己选中的动作。
        bool pressed = action switch
        {
            ActionType.Attack => PlayerInputManager.IsAttackHeld,
            ActionType.Dodge => PlayerInputManager.IsDashHeld,
            _ => false
        };

        SetPressed(pressed);
    }

    private void OnDisable()
    {
        // HUD 隐藏时恢复默认颜色
        SetPressed(false);
    }

    private void SetPressed(bool pressed)
    {
        // 只有按下和松开时才更新颜色
        if (showingPressed == pressed) return;

        showingPressed = pressed;
        background.color = pressed ? Color.white : normalBackground; // 背景设置白色
        glyph.color = pressed ? Color.black : normalGlyph; // 字形设置为黑色
    }
}
