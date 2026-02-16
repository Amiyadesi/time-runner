using Godot;
using System.Collections.Generic;

namespace SaveSystem;

/// <summary>
/// 存档数据条目 - 对应 GDS 版本的 SaveData Resource
/// C# 版本使用纯数据类，序列化为 JSON 而非 Godot Resource
/// </summary>
public class SaveDataEntry
{
    public string NodeUuid { get; set; } = "";
    public Dictionary<string, Variant> Data { get; set; } = new();

    public SaveDataEntry() { }

    public SaveDataEntry(string uuid, Dictionary<string, Variant> data)
    {
        NodeUuid = uuid;
        Data = data;
    }

    /// <summary>转换为 Godot Dictionary 以便 JSON 序列化</summary>
    public Dictionary<string, Variant> ToDict()
    {
        var dict = new Dictionary<string, Variant>
        {
            ["node_uuid"] = NodeUuid,
            ["data"] = Data
        };
        return dict;
    }

    /// <summary>从 Godot Dictionary 还原</summary>
    public static SaveDataEntry FromDict(Dictionary<string, Variant> dict)
    {
        var entry = new SaveDataEntry
        {
            NodeUuid = dict.TryGetValue("node_uuid", out var uuid) ? uuid.AsString() : "",
        };
        if (dict.TryGetValue("data", out var data))
        {
            entry.Data = data.AsGodotDictionary<string, Variant>();
        }
        return entry;
    }
}
