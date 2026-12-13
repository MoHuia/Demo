using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 角色面板 UI
/// </summary>
[DefaultExecutionOrder(-300)]
public class CharacterPanelToggle : MonoBehaviour
{
    [SerializeField] private PlayerInputManager playerInput;
    [SerializeField] private GameObject panel;
    [SerializeField] private GameObject previewRig;

    [SerializeField] private GameSession session;
    [SerializeField] private CharacterPanelView view;
    [SerializeField] private EquipmentDetailsPopup equipmentPopup;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private CharacterUpgradePopup upgradePopup;

    private System.IDisposable m_menuLease;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (previewRig != null) previewRig.SetActive(false);
        if (equipmentPopup != null) equipmentPopup.gameObject.SetActive(false);
        if (upgradePopup != null) upgradePopup.gameObject.SetActive(false);

        if (playerInput == null || panel == null || previewRig == null || session == null)
        {
            Debug.LogError("角色面板需要指定会话、玩家输入、面板和展示角色", this);
            enabled = false;
            return;
        }

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        session.Ending += Close;
    }

    private void Update()
    {
        if (IsOpen && !panel.activeSelf) Close();

        if (playerInput.GetCharacterPanelDown())
        {
            // 其他完整菜单打开时，不把角色页再叠上去
            if (!IsOpen && GameSession.IsPaused) return;
            if (IsOpen && TryClosePopup()) return;

            SetOpen(!IsOpen);
        }
        else if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (!TryClosePopup()) Close();
        }
    }

    public void Close() => SetOpen(false);

    public void SetOpen(bool opening)
    {
        if (IsOpen == opening) return;
        if (opening)
        {
            if (!isActiveAndEnabled || session == null) return;
            m_menuLease = session.AcquireMenu();
            try
            {
                IsOpen = true;
                previewRig.SetActive(true);
                view?.Bind();
                panel.SetActive(true);
            }
            catch
            {
                Close();
                throw;
            }
        }
        else
        {
            IsOpen = false;
            if (upgradePopup != null) upgradePopup.Close();
            if (equipmentPopup != null) equipmentPopup.Close();
            if (panel != null) panel.SetActive(false);
            view?.Unbind();
            if (previewRig != null) previewRig.SetActive(false);
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            m_menuLease?.Dispose();
            m_menuLease = null;
        }
    }

    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (session != null) session.Ending -= Close;
    }

    private bool TryClosePopup()
    {
        if (upgradePopup != null && upgradePopup.IsOpen)
        {
            upgradePopup.Close();
            return true;
        }

        if (equipmentPopup != null && equipmentPopup.IsOpen)
        {
            if (!equipmentPopup.TryCloseUpgrade()) equipmentPopup.Close();
            return true;
        }

        return false;
    }
}
