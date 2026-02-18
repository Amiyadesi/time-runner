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
    public Godot.Collections.Dictionary ToGodotDict()
    {
        var dict = new Godot.Collections.Dictionary
        {
            ["node_uuid"] = NodeUuid,
            ["data"] = ToGodotData(Data)
        };
        return dict;
    }

    /// <summary>从 Godot Dictionary 还原</summary>
    public static SaveDataEntry FromGodotDict(Godot.Collections.Dictionary dict)
    {
        var entry = new SaveDataEntry
        {
            NodeUuid = dict.ContainsKey("node_uuid") ? dict["node_uuid"].AsString() : "",
        };

        if (dict.ContainsKey("data"))
        {
            var dataVar = (Variant)dict["data"];
            if (dataVar.VariantType == Variant.Type.Dictionary)
            {
                var gdData = dataVar.AsGodotDictionary();
                entry.Data = FromGodotData(gdData);
            }
        }

        return entry;
    }

    private static Godot.Collections.Dictionary ToGodotData(Dictionary<string, Variant> data)
    {
        var gd = new Godot.Collections.Dictionary();
        foreach (var (key, value) in data)
            gd[key] = value;
        return gd;
    }

    private static Dictionary<string, Variant> FromGodotData(Godot.Collections.Dictionary gd)
    {
        var data = new Dictionary<string, Variant>();
        foreach (Variant keyVar in gd.Keys)
        {
            string key = keyVar.VariantType == Variant.Type.StringName
                ? keyVar.AsStringName().ToString()
                : keyVar.AsString();
            data[key] = (Variant)gd[keyVar];
        }
        return data;
    }
}
