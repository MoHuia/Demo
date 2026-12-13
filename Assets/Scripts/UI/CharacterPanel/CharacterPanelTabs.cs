using TMPro;
using UnityEngine;

// 当前页是唯一的选择状态，按钮、内容和展示目标都由它产生
public sealed class CharacterPanelTabs : MonoBehaviour
{
    [System.Serializable]
    private sealed class Tab
    {
        public GameObject page;
        public GameObject selected;
        public TMP_Text label;
    }

    [SerializeField] private Tab[] tabs = { new Tab(), new Tab(), new Tab() };
    private CharacterPreviewController m_preview;

    public int CurrentPage { get; private set; }

    public void BindPreview(CharacterPreviewController preview) => m_preview = preview;

    private void OnEnable()
    {
        CurrentPage = 0;
        RefreshTabs();
        m_preview?.ResetToBasic();
    }

    public void ShowBasic() => SelectPage(0);
    public void ShowSkills() => SelectPage(1);
    public void ShowEquipment() => SelectPage(2);

    public void SelectPage(int index)
    {
        if (!isActiveAndEnabled || index < 0 || index >= tabs.Length || index == CurrentPage) return;
        CurrentPage = index;
        RefreshTabs();
        m_preview?.ShowPage(index);
    }

    private void RefreshTabs()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            Tab tab = tabs[i];
            if (tab == null) continue;
            bool selected = i == CurrentPage;
            if (tab.page != null) tab.page.SetActive(selected);
            if (tab.selected != null) tab.selected.SetActive(selected);
            if (tab.label != null) tab.label.color = selected ? Color.black : Color.white;
        }
    }
}
