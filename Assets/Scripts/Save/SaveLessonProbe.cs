using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 加载角色和背包进度，合并短时间内的变更后自动保存
/// </summary>
[DefaultExecutionOrder(-150)]
public class SaveLessonProbe : MonoBehaviour
{
    [SerializeField] private EngineCatalog catalog;
    // 从备份恢复后，下一次保存要保留这份有效备份
    private bool m_preserveBackup;
    // 是否有尚未成功保存的变化
    private bool m_dirty;
    // 到达这个时间后可以尝试保存
    private float m_dueAt;
    // 已完成读取并允许保存的角色，暂时停用时保留它以便重试
    private CharacterRuntimeData m_watchedCharacter;
    private InventoryModel m_watchedInventory;

    private void Awake()
    {
        ReadPreview();
    }

    private void Update()
    {
        if (m_watchedCharacter == null) return;
        Tick(Time.unscaledTime);
    }

    private void OnDisable()
    {
        SavePending(Time.unscaledTime);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SavePending(Time.unscaledTime);
    }

    private void OnApplicationQuit()
    {
        SavePending(Time.unscaledTime);
    }

    private void OnDestroy()
    {
        SavePending(Time.unscaledTime);
        StopAutoSave();
    }

    /// <summary>
    /// 开始自动保存
    /// </summary>
    private void BeginAutoSave(CharacterRuntimeData character)
    {
        StopAutoSave();
        m_watchedCharacter = character;
        m_watchedCharacter.Changed += OnCharacterChanged;
        m_watchedInventory = GetComponent<Player>().Inventory;
        m_watchedInventory.Changed += OnInventoryChanged;
        Debug.Log("[自动保存] 已开始监听角色变化", this);
    }

    /// <summary>
    /// 停止自动保存
    /// </summary>
    private void StopAutoSave()
    {
        if (m_watchedCharacter != null)
            m_watchedCharacter.Changed -= OnCharacterChanged;
        if (m_watchedInventory != null) m_watchedInventory.Changed -= OnInventoryChanged;
        m_watchedInventory = null;
        m_watchedCharacter = null;
        m_dirty = false;
    }

    /// <summary>
    /// 角色改变事件
    /// </summary>
    private void OnCharacterChanged(CharacterStatsSnapshot stats)
    {
        MarkDirty(Time.unscaledTime);
    }

    private void OnInventoryChanged() => MarkDirty(Time.unscaledTime);

    /// <summary>
    /// 每帧检查是否需要保存
    /// </summary>
    private void Tick(float now)
    {
        if (!m_dirty || now < m_dueAt) return;
        SavePending(now);
    }

    /// <summary>
    /// 收集最新角色数据，成功才清除待保存标记
    /// </summary>
    private void SavePending(float now)
    {
        if (m_watchedCharacter == null || !m_dirty) return;

        PlayerSaveData snapshot = Capture();
        if (!TrySave(snapshot, out string error))
        {
            // 保留 m_dirty，等待两秒后再重试，避免每帧写盘和刷警告
            m_dueAt = now + 2f;
            Debug.LogWarning("[自动保存失败] " + error, this);
            return;
        }

        m_dirty = false;
        Debug.Log("[自动保存成功] 最新进度已写入文件", this);
    }

    /// <summary>
    /// 收集当前角色的最新进度
    /// </summary>
    private PlayerSaveData Capture()
    {
        var character = m_watchedCharacter;
        if (character == null) return null;

        var inventory = GetComponent<Player>().Inventory;
        var items = new EngineItemSaveData[inventory.Count];
        for (int i = 0; i < inventory.Count; i++)
        {
            EngineItem item = inventory.Items[i];
            items[i] = new EngineItemSaveData { instanceId = item.InstanceId, engineId = item.Data.Id, level = item.Level, position = item.Position };
        }
        var discIds = new string[6];
        for (int i = 0; i < 6; i++) discIds[i] = character.GetDriveDisc(i + 1)?.InstanceId ?? "";
        return new PlayerSaveData()
        {
            level = character.Level,
            upgradeItemCount = character.UpgradeItemCount,
            equippedEngineId = character.EquippedEngine != null ? character.EquippedEngine.Id : "",
            equippedEngineInstanceId = character.EquippedEngineItem != null ? character.EquippedEngineItem.InstanceId : "",
            engineItems = items,
            equippedDriveDiscIds = discIds
        };

    }

    private void MarkDirty(float now)
    {
        m_dirty = true;
        // 连续操作只在最后一次变更后写盘
        m_dueAt = now + 0.35f;
    }

    [ContextMenu("打印存档路径")]
    private void PrintPath()
    {
        string folder = Path.Combine(Application.persistentDataPath, "Saves");
        Directory.CreateDirectory(folder);
        Debug.Log(folder);

        string path = Path.Combine(folder, "lesson-preview.json");
        Debug.Log(path);
    }

    [ContextMenu("读取存档")]
    private void ReadPreview()
    {
        // 读取失败时停止自动写入，防止用当前角色覆盖有问题的存档
        StopAutoSave();
        var player = GetComponent<Player>();
        var character = player != null ? player.Character : null;
        if (character == null) { Debug.LogWarning("角色数据尚未初始化，停止读取进度", this); return; }
        if (catalog == null) { Debug.LogWarning("未绑定装备目录，停止读取进度", this); return; }
        try
        {
            catalog.Build();
        }
        catch (InvalidOperationException e)
        {
            Debug.LogWarning("装备目录配置无效：" + e.Message, this);
            return;
        }

        string folder = Path.Combine(Application.persistentDataPath, "Saves");
        string path = Path.Combine(folder, "lesson-preview.json");

        SaveLoadResult result = Load(path);

        // NotFound 表示主档和备份均不存在，按首次游戏处理
        if (result.status == SaveLoadStatus.NotFound)
        {
            string startingId = character.EquippedEngine != null ? character.EquippedEngine.Id : "";
            if (!catalog.TryResolve(startingId, out EngineData startingEngine) || startingEngine != character.EquippedEngine)
            {
                Debug.LogWarning("默认音擎未正确登记到装备目录，停止自动保存", this);
                return;
            }

            m_preserveBackup = false;
            BeginAutoSave(character);
            MarkDirty(Time.unscaledTime);
            Debug.Log("[存档初始化] 没有已有存档，将保存当前默认进度", this);
            return;
        }

        if (result.status != SaveLoadStatus.Loaded && result.status != SaveLoadStatus.RecoveredBackup)
        {
            Debug.LogWarning(result.message);
            return;
        }

        PlayerSaveData playerSaveData = result.data;

        bool success = catalog.TryResolve(playerSaveData.equippedEngineId, out EngineData engine);
        if (!success) { Debug.LogWarning("无法解析音擎 ID：" + playerSaveData.equippedEngineId); return; }

        EngineItem equippedItem = null;
        if (playerSaveData.engineItems != null)
        {
            var restoredItems = new System.Collections.Generic.List<EngineItem>();
            foreach (EngineItemSaveData item in playerSaveData.engineItems)
            {
                if (!catalog.TryResolve(item.engineId, out EngineData data) || data == null)
                { Debug.LogWarning("无法解析背包音擎 ID：" + item.engineId, this); return; }
                var restored = new EngineItem(item.instanceId, data, item.level, item.position);
                restoredItems.Add(restored);
                if (restored.InstanceId == playerSaveData.equippedEngineInstanceId) equippedItem = restored;
            }
            if (!string.IsNullOrEmpty(playerSaveData.equippedEngineInstanceId) &&
                (equippedItem == null || equippedItem.Data != engine))
            { Debug.LogWarning("存档装备实例与配置不一致，停止恢复", this); return; }
            if (engine != null && equippedItem == null)
            { Debug.LogWarning("存档缺少正在装备的持有记录，停止恢复", this); return; }
            player.Inventory.Restore(restoredItems);
        }
        else
        {
            // 旧档只有装备种类：保留初始清单，为旧装备关联一件持有记录
            foreach (EngineItem item in player.Inventory.Items)
                if (item.Data == engine) { equippedItem = item; break; }
            if (engine != null && equippedItem == null)
            {
                equippedItem = new EngineItem("legacy_equipped", engine, 0);
                player.Inventory.TryAdd(equippedItem);
            }
        }
        character.RestoreProgress(playerSaveData.level,playerSaveData.upgradeItemCount,engine);
        if (equippedItem != null) character.EquipItem(equippedItem);
        if (playerSaveData.equippedDriveDiscIds != null)
            foreach (string id in playerSaveData.equippedDriveDiscIds)
                if (!string.IsNullOrEmpty(id) && player.Inventory.TryGet(id, out EngineItem disc)) character.EquipItem(disc);
        m_preserveBackup = result.status == SaveLoadStatus.RecoveredBackup;
        if (m_preserveBackup) Debug.LogWarning(result.message);
        // 先恢复再监听，读档本身不算玩家的新操作
        BeginAutoSave(character);
        // 旧格式成功恢复后，交给现有安全保存流程写回新版
        if (result.migrated) MarkDirty(Time.unscaledTime);
    }

    /// <summary>
    /// 检查存档是否合法
    /// </summary>
    private bool Validate(PlayerSaveData data,out string error)
    {
        error = "";

        if (data == null)
        {
            error = "没有解析出存档数据";
            return false;
        }

        // 版本、等级、材料三项检查
        if (data.schemaVersion != 3) { error = "不支持的存档版本：" + data.schemaVersion; return false; }
        if (data.level < 1 || data.level > 60) { error = "存档等级不合法，停止恢复"; return false; }
        if (data.upgradeItemCount < 0) { error = "道具数量不合法，停止恢复"; return false; }

        if (data.engineItems == null || data.equippedDriveDiscIds == null || data.equippedDriveDiscIds.Length != 6)
        { error = "存档缺少完整装备清单，停止恢复"; return false; }
        if (data.engineItems != null)
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            var rows = new System.Collections.Generic.Dictionary<string, EngineItemSaveData>();
            foreach (EngineItemSaveData item in data.engineItems)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.instanceId) || string.IsNullOrWhiteSpace(item.engineId) ||
                    item.level < 0 || !ids.Add(item.instanceId))
                { error = "背包装备记录不合法，停止恢复"; return false; }
                if (catalog == null || !catalog.TryResolve(item.engineId, out EngineData resolved) || resolved == null)
                { error = "背包中存在未知音擎，停止恢复"; return false; }
                if (item.level > resolved.LevelLimit || (resolved.IsDriveDisc ? item.position < 1 || item.position > 6 : item.position != 0))
                { error = "装备等级或槽位不合法，停止恢复"; return false; }
                rows.Add(item.instanceId, item);
            }
            if (!string.IsNullOrEmpty(data.equippedEngineInstanceId) && !ids.Contains(data.equippedEngineInstanceId))
            { error = "找不到存档中装备的实例，停止恢复"; return false; }
            if (!string.IsNullOrEmpty(data.equippedEngineId))
            {
                if (string.IsNullOrEmpty(data.equippedEngineInstanceId) ||
                    !rows.TryGetValue(data.equippedEngineInstanceId, out EngineItemSaveData worn) ||
                    worn.position != 0 || worn.engineId != data.equippedEngineId)
                { error = "音擎装备关联不一致，停止恢复"; return false; }
            }
            else if (!string.IsNullOrEmpty(data.equippedEngineInstanceId))
            { error = "未装备状态与实例编号不一致，停止恢复"; return false; }
            for (int i = 0; i < 6; i++)
            {
                string id = data.equippedDriveDiscIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (!rows.TryGetValue(id, out EngineItemSaveData disc) || disc.position != i + 1)
                { error = "驱动盘装备关联不一致，停止恢复"; return false; }
            }
        }

        return true;
    }

    /// <summary>
    /// v1 没有装备记录，迁移到 v2 时保留角色等级和材料数量
    /// </summary>
    private PlayerSaveData MigrateV1(PlayerSaveData oldData)
    {
        PlayerSaveData playerSaveData = new PlayerSaveData();
        playerSaveData.schemaVersion = 2;
        playerSaveData.level = oldData.level;
        playerSaveData.upgradeItemCount = oldData.upgradeItemCount;
        playerSaveData.equippedEngineId = "";

        return playerSaveData;
    }

    private PlayerSaveData MigrateV2(PlayerSaveData data)
    {
        var records = new System.Collections.Generic.List<EngineItemSaveData>();
        var player = GetComponent<Player>();
        if (player != null)
            foreach (EngineItem item in player.Inventory.Items)
                records.Add(new EngineItemSaveData { instanceId = item.InstanceId, engineId = item.Data.Id, level = item.Level, position = item.Position });
        data.equippedEngineInstanceId = "";
        if (!string.IsNullOrEmpty(data.equippedEngineId))
        {
            foreach (EngineItemSaveData item in records)
                if (item.position == 0 && item.engineId == data.equippedEngineId) { data.equippedEngineInstanceId = item.instanceId; break; }
            if (string.IsNullOrEmpty(data.equippedEngineInstanceId))
            {
                data.equippedEngineInstanceId = "legacy_equipped";
                records.Add(new EngineItemSaveData { instanceId = "legacy_equipped", engineId = data.equippedEngineId, level = 0 });
            }
        }
        data.engineItems = records.ToArray();
        data.equippedDriveDiscIds = new string[6];
        data.schemaVersion = 3;
        return data;
    }

    /// <summary>
    /// 解析、迁移、校验，并返回结果对象
    /// </summary>
    private SaveLoadResult Decode(string json)
    {
        PlayerSaveData playerSaveData;
        try { playerSaveData = JsonUtility.FromJson<PlayerSaveData>(json); }
        catch (ArgumentException e)
        {
            return new SaveLoadResult()
            {
                status = SaveLoadStatus.InvalidData,
                data = null,
                message = "存档解析失败：" + e.Message
            };
        }

        if (playerSaveData != null && playerSaveData.schemaVersion > 3)
        {
            return new SaveLoadResult
            {
                status = SaveLoadStatus.FutureVersion,
                data = null,
                message = "存档来自更新版本，停止恢复"
            };
        }

        bool migrated = playerSaveData != null && (playerSaveData.schemaVersion == 1 || playerSaveData.schemaVersion == 2);
        if (playerSaveData != null && playerSaveData.schemaVersion == 1) playerSaveData = MigrateV1(playerSaveData);
        if (playerSaveData != null && playerSaveData.schemaVersion == 2) playerSaveData = MigrateV2(playerSaveData);

        if (!Validate(playerSaveData, out string error))
        {
            return new SaveLoadResult
            {
                status = SaveLoadStatus.InvalidData,
                data = null,
                message = error
            };
        }

        return new SaveLoadResult
        {
            status = SaveLoadStatus.Loaded,
            data = playerSaveData,
            migrated = migrated,
            message = "存档解析和校验成功"
        };
    }

    /// <summary>
    /// 读取单个文件并解析
    /// </summary>
    private SaveLoadResult ReadOne(string path)
    {
        try
        {
            string json = File.ReadAllText(path);
            return Decode(json);
        }
        catch (FileNotFoundException e)
        {
            return new SaveLoadResult
            {
                status = SaveLoadStatus.NotFound,
                data = null,
                message = e.Message
            };
        }
        catch (DirectoryNotFoundException e)
        {
            return new SaveLoadResult()
            {
                status = SaveLoadStatus.NotFound,
                data = null,
                message = e.Message
            };
        }
        catch (IOException e)
        {
            return new SaveLoadResult()
            {
                status = SaveLoadStatus.IoError,
                data = null,
                message = e.Message
            };
        }
        catch (UnauthorizedAccessException e)
        {
            return new SaveLoadResult()
            {
                status = SaveLoadStatus.IoError,
                data = null,
                message = e.Message
            };
        }
    }

    /// <summary>
    /// 先读取主档，允许时再尝试备份
    /// </summary>
    private SaveLoadResult Load(string mainPath)
    {
        SaveLoadResult main = ReadOne(mainPath);
        if (!CanTryBackup(main.status)) return main;

        SaveLoadResult backup = ReadOne(mainPath + ".bak");
        if (backup.status == SaveLoadStatus.Loaded)
        {
            return new SaveLoadResult
            {
                status = SaveLoadStatus.RecoveredBackup,
                data = backup.data,
                migrated = backup.migrated,
                message = "已从备份恢复，下次保存将保留有效备份"
            };
        }

        if (backup.status == SaveLoadStatus.FutureVersion || backup.status == SaveLoadStatus.IoError)
            return backup;

        if (main.status == SaveLoadStatus.NotFound && backup.status == SaveLoadStatus.NotFound)
            return main;

        return new SaveLoadResult
        {
            status = SaveLoadStatus.InvalidData,
            data = null,
            message = "主档和备份均无法恢复，保留原文件"
        };
    }

    /// <summary>
    /// 主档不存在或数据无效时允许尝试备份
    /// </summary>
    private bool CanTryBackup(SaveLoadStatus status)
    {
        if (status == SaveLoadStatus.Loaded) return false;
        if (status == SaveLoadStatus.NotFound || status == SaveLoadStatus.InvalidData) return true;
        if (status == SaveLoadStatus.FutureVersion || status == SaveLoadStatus.IoError) return false;

        return false;
    }

    /// <summary>
    /// 保存存档
    /// </summary>
    private bool TrySave(PlayerSaveData data, out string error)
    {
        if (!Validate(data, out error))
        {
            return false;
        }

        try
        {
            string folder = Path.Combine(Application.persistentDataPath, "Saves");
            Directory.CreateDirectory(folder);

            string mainPath = Path.Combine(folder, "lesson-preview.json"); //正式存档，读档仍然读它
            string tempPath = mainPath + ".tmp"; // 本次正在写的新版内容
            string backupPath = mainPath + ".bak"; // 备份

            // 生成 JSON，先写临时文件
            string json = JsonUtility.ToJson(data, true);
            WriteTempFile(tempPath, json);

            CommitTempFile(tempPath, mainPath, backupPath);
            m_preserveBackup = false;

            return true;
        }
        catch (IOException e)
        {
            error = e.Message;
            return false;
        }
        catch (UnauthorizedAccessException e)
        {
            error = e.Message;
            return false;
        }
    }

    /// <summary>
    /// 提交临时文件，从备份恢复后的首次保存保留有效备份
    /// </summary>
    private void CommitTempFile(string tempPath, string mainPath, string backupPath)
    {
        if (m_preserveBackup)
        {
            // 隔离坏主档，避免把它覆盖进唯一的有效备份
            if (File.Exists(mainPath)) File.Move(mainPath, mainPath + ".corrupt-" + Guid.NewGuid().ToString("N"));
            File.Move(tempPath, mainPath);
        }
        else if (File.Exists(mainPath))
        {
            File.Replace(tempPath, mainPath, backupPath);
        }
        else
        {
            File.Move(tempPath, mainPath);
        }
    }

    /// <summary>
    /// 写入并刷新临时文件
    /// </summary>
    private void WriteTempFile(string tempPath, string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);

        using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(true);
        }
    }
}
