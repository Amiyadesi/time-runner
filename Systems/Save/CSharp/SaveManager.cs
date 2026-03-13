using Godot;
using System.Collections.Generic;
using System.Linq;

namespace SaveSystem;

/// <summary>
/// C# 版存档管理器
/// 
/// 与 GDS 版本的核心区别：
///   1. 使用 ISaveable 接口替代继承
///   2. 使用 JSON 替代 Godot Resource（.tres）序列化
///   3. 泛型集合提供类型安全
///   4. Dictionary 提供 O(1) 查找
/// 
/// 使用方式：
///   作为 Autoload 或通过 GetNode 获取此节点
///   实现 ISaveable 的节点会自动注册（需调用 Register）
///   
/// 存档格式：JSON 文件，路径 user://save_cs_{slot}.json
/// </summary>
public partial class SaveManager : Node
{
    public static SaveManager Instance { get; private set; }

    public override void _Ready()
    {
        base._Ready();
        Instance = this;
    }

    #region 信号

    [Signal] public delegate void SaveStartedEventHandler();
    [Signal] public delegate void SaveCompletedEventHandler();
    [Signal] public delegate void LoadStartedEventHandler();
    [Signal] public delegate void LoadCompletedEventHandler();

    #endregion

    #region 配置

    [Export] public string SaveDir { get; set; } = "user://";
    [Export] public string SavePrefix { get; set; } = "save_cs_";
    [Export] public string SaveExtension { get; set; } = ".json";
    [Export] public int CurrentSlot { get; set; } = 0;

    #endregion

    #region 内部状态

    /// <summary>UUID 到 ISaveable 节点映射</summary>
    private readonly Dictionary<string, ISaveable> _saveables = new();

    /// <summary>UUID 到 SaveDataEntry 已加载数据映射</summary>
    private readonly Dictionary<string, SaveDataEntry> _loadedData = new();

    #endregion

    #region 注册 / 注销

    /// <summary>注册一个可存档节点</summary>
    public void Register(ISaveable saveable)
    {
        if (string.IsNullOrEmpty(saveable.NodeUuid))
        {
            GD.PushWarning($"[SaveManager] 注册失败: NodeUuid 为空");
            return;
        }
        _saveables[saveable.NodeUuid] = saveable;

        // 如果已有加载数据，立即应用
        if (_loadedData.TryGetValue(saveable.NodeUuid, out var entry))
        {
            saveable.ApplySaveData(entry.Data);
        }
    }

    /// <summary>注销一个可存档节点</summary>
    public void Unregister(ISaveable saveable)
    {
        _saveables.Remove(saveable.NodeUuid);
    }

    /// <summary>自动注册：扫描树中所有实现 ISaveable 的节点</summary>
    public void AutoRegisterAll(Node root = null)
    {
        root ??= GetTree().Root;
        if (root is ISaveable saveable)
        {
            Register(saveable);
        }
        foreach (var child in root.GetChildren())
        {
            AutoRegisterAll(child);
        }
    }

    #endregion

    #region 存档 / 读档

    /// <summary>保存当前游戏状态到文件</summary>
    public Error SaveGame(int? slot = null)
    {
        slot ??= CurrentSlot;
        EmitSignal(SignalName.SaveStarted);

        // 收集所有 saveable 的数据
        var allData = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (var (uuid, saveable) in _saveables)
        {
            var entry = new SaveDataEntry(uuid, saveable.GetSaveData());
            allData.Add(entry.ToGodotDict());

            // 同步更新内存缓存
            _loadedData[uuid] = entry;
        }

        // 序列化为 JSON
        var jsonString = Json.Stringify(allData, "\t");
        var path = GetSavePath(slot.Value);

        // 写入文件
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
        {
            GD.PushError($"[SaveManager] 无法打开文件: {path}, 错误: {FileAccess.GetOpenError()}");
            return FileAccess.GetOpenError();
        }

        file.StoreString(jsonString);
        EmitSignal(SignalName.SaveCompleted);
        GD.Print($"[SaveManager] 存档完成: {path}");
        return Error.Ok;
    }

    /// <summary>从文件加载游戏状态</summary>
    public Error LoadGame(int? slot = null)
    {
        slot ??= CurrentSlot;
        var path = GetSavePath(slot.Value);

        if (!FileAccess.FileExists(path))
        {
            GD.PushWarning($"[SaveManager] 存档不存在: {path}");
            return Error.FileNotFound;
        }

        EmitSignal(SignalName.LoadStarted);

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushError($"[SaveManager] 无法打开文件: {path}");
            return FileAccess.GetOpenError();
        }

        var jsonString = file.GetAsText();
        var json = new Json();
        var parseResult = json.Parse(jsonString);
        if (parseResult != Error.Ok)
        {
            GD.PushError($"[SaveManager] JSON 解析失败: {json.GetErrorMessage()}");
            return parseResult;
        }

        // 重建内存数据
        _loadedData.Clear();
        var array = json.Data.AsGodotArray<Godot.Collections.Dictionary>();
        foreach (var dict in array)
        {
            var entry = SaveDataEntry.FromGodotDict(dict);
            _loadedData[entry.NodeUuid] = entry;
        }

        // 应用到已注册的节点
        foreach (var (uuid, saveable) in _saveables)
        {
            if (_loadedData.TryGetValue(uuid, out var entry))
            {
                saveable.ApplySaveData(entry.Data);
            }
        }

        EmitSignal(SignalName.LoadCompleted);
        GD.Print($"[SaveManager] 读档完成: {path}");
        return Error.Ok;
    }

    #endregion

    #region 查询

    /// <summary>获取指定 UUID 的存档数据</summary>
    public Dictionary<string, Variant> GetData(string uuid)
    {
        return _loadedData.TryGetValue(uuid, out var entry) ? entry.Data : null;
    }

    /// <summary>检查指定存档槽是否存在</summary>
    public bool HasSave(int? slot = null)
    {
        slot ??= CurrentSlot;
        return FileAccess.FileExists(GetSavePath(slot.Value));
    }

    /// <summary>删除指定存档</summary>
    public Error DeleteSave(int? slot = null)
    {
        slot ??= CurrentSlot;
        var path = GetSavePath(slot.Value);
        if (!FileAccess.FileExists(path))
            return Error.FileNotFound;
        return DirAccess.RemoveAbsolute(path);
    }

    /// <summary>获取所有已注册 UUID 列表</summary>
    public List<string> GetRegisteredUuids() => _saveables.Keys.ToList();

    #endregion

    #region 工具方法

    private string GetSavePath(int slot)
    {
        return $"{SaveDir}{SavePrefix}{slot}{SaveExtension}";
    }

    /// <summary>获取组件信息（与 GDS 版统一的调试接口）</summary>
    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["type"] = "SaveManager",
            ["current_slot"] = CurrentSlot,
            ["registered_count"] = _saveables.Count,
            ["loaded_data_count"] = _loadedData.Count,
            ["registered_uuids"] = string.Join(", ", _saveables.Keys),
        };
    }

    #endregion
}
