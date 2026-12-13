using UnityEngine;

[CreateAssetMenu(fileName = "EngineData",menuName = "Demo/Engine Data")]
public class EngineData : ScriptableObject
{
    [SerializeField] private Sprite icon;
    [SerializeField] private int attackBonus;
    [SerializeField, Min(0)] private int defenseBonus;
    [SerializeField] private string displayName;
    [SerializeField] private string id;
    [SerializeField] private UnityEngine.Video.VideoClip previewVideo;
    [Header("强化数值（由 GameConfig.xlsx 导入）")]
    [SerializeField, Min(0)] private int attackPerLevel = 2;
    [SerializeField, Min(0)] private int defensePerLevel = 1;
    [SerializeField] private EquipmentGrowth growth;

    public Sprite Icon => icon;
    public int AttackBonus => attackBonus;
    public int DefenseBonus => defenseBonus;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string Id => id;
    public UnityEngine.Video.VideoClip PreviewVideo => previewVideo;
    public virtual bool IsDriveDisc => false;
    public virtual int LevelLimit => EngineItem.MaxLevel;
    public int AttackPerLevel => attackPerLevel;
    public int DefensePerLevel => defensePerLevel;
    public EquipmentGrowth Growth => growth;

#if UNITY_EDITOR
    public void ImportStats(int attack, int defense, int attackStep, int defenseStep, EquipmentGrowth shared)
    {
        attackBonus = attack;
        defenseBonus = defense;
        attackPerLevel = attackStep;
        defensePerLevel = defenseStep;
        growth = shared;
    }
#endif
}
