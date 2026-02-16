using Godot;
using System.Collections.Generic;

namespace SaveSystem;

/// <summary>
/// 可存档接口 - C# 用接口替代 GDS 的继承多态
/// 
/// 使用方式：
///   任何 Node 实现此接口即可被 SaveManagerCS 管理
///   不需要继承特定基类（这是 C# 版本相比 GDS 版本的核心优势）
/// 
/// 示例：
///   public partial class PlayerData : Node, ISaveable
///   {
///       public string NodeUuid { get; set; } = "player_data";
///       public bool IsStatic => false;
///       public Dictionary&lt;string, Variant&gt; GetSaveData() => new() { ["hp"] = 100 };
///       public void ApplySaveData(Dictionary&lt;string, Variant&gt; data) { ... }
///   }
/// </summary>
public interface ISaveable
{
    /// <summary>唯一标识符</summary>
    string NodeUuid { get; set; }

    /// <summary>是否为静态节点（不随场景销毁而注销）</summary>
    bool IsStatic { get; }

    /// <summary>收集需要保存的数据</summary>
    Dictionary<string, Variant> GetSaveData();

    /// <summary>应用加载的数据</summary>
    void ApplySaveData(Dictionary<string, Variant> data);
}
