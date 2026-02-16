using Godot;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 时间控制器 - C# 版本
/// 
/// 适合用 C# 的原因：
///   1. HashSet&lt;Node&gt; 的 Contains() 是 O(1)，GDS Array.has() 是 O(n)
///      排除列表越大差异越明显
///   2. 递归搜索音频节点时 C# 更高效（无 Variant 装箱）
///   3. 类型安全的泛型集合
///   4. WeakReference 可避免因排除列表保持引用导致节点无法被释放
/// 
/// 用法（从 GDScript 调用）：
///   TimeControllerCS.Instance.GlobalTimeScale = 0.5
///   TimeControllerCS.Instance.Exclude(myNode)
///   var realDelta = TimeControllerCS.Instance.GetRealDelta(delta)
/// </summary>
public partial class TimeControllerCS : Node
{
    /// <summary>单例访问</summary>
    public static TimeControllerCS Instance { get; private set; }

    #region 信号

    [Signal] public delegate void TimeScaleChangedEventHandler(float newScale);

    #endregion

    #region 属性

    private float _globalTimeScale = 1.0f;

    [Export]
    public float GlobalTimeScale
    {
        get => _globalTimeScale;
        set
        {
            if (value < 0f) return;
            _globalTimeScale = value;
            Engine.TimeScale = value;
            AudioServer.PlaybackSpeedScale = value;
            CompensateExcludedAudio();
            EmitSignal(SignalName.TimeScaleChanged, value);
        }
    }

    #endregion

    #region 内部状态

    /// <summary>O(1) 查找的排除集合，对比 GDS 的 Array.has() 是 O(n)</summary>
    private readonly HashSet<Node> _excludedNodes = new();

    /// <summary>用于迭代时避免修改集合</summary>
    private readonly List<Node> _iterBuffer = new();

    #endregion

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    #region 排除 / 包含 API

    /// <summary>将节点加入排除列表</summary>
    public void Exclude(Node node)
    {
        if (!_excludedNodes.Add(node)) return; // 已存在
        node.TreeExiting += () => OnExcludedNodeExiting(node);
        CompensateAudioForNode(node);
    }

    /// <summary>将节点从排除列表移除</summary>
    public void Include(Node node)
    {
        if (!_excludedNodes.Remove(node)) return;
        RestoreAudioForNode(node);
    }

    /// <summary>O(1) 检查节点是否被排除</summary>
    public bool IsExcluded(Node node) => _excludedNodes.Contains(node);

    #endregion

    #region Delta 补偿

    /// <summary>获取真实 delta（被排除节点使用）</summary>
    public float GetRealDelta(float scaledDelta)
    {
        return _globalTimeScale <= 0f ? 0f : scaledDelta / _globalTimeScale;
    }

    /// <summary>获取补偿因子</summary>
    public float GetCompensationFactor()
    {
        return _globalTimeScale <= 0f ? 1f : 1f / _globalTimeScale;
    }

    #endregion

    #region 音频补偿（内部）

    private void CompensateExcludedAudio()
    {
        // 复制到缓冲区避免迭代时修改
        _iterBuffer.Clear();
        _iterBuffer.AddRange(_excludedNodes);

        foreach (var node in _iterBuffer)
        {
            if (IsInstanceValid(node))
            {
                CompensateAudioForNode(node);
            }
        }
    }

    private void CompensateAudioForNode(Node node)
    {
        float factor = GetCompensationFactor();
        FindAudioPlayers(node, (player) =>
        {
            if (!player.HasMeta("_original_pitch_scale"))
            {
                player.SetMeta("_original_pitch_scale", player.Get("pitch_scale"));
            }
            float original = player.GetMeta("_original_pitch_scale").AsSingle();
            player.Set("pitch_scale", original * factor);
        });
    }

    private void RestoreAudioForNode(Node node)
    {
        FindAudioPlayers(node, (player) =>
        {
            if (player.HasMeta("_original_pitch_scale"))
            {
                player.Set("pitch_scale", player.GetMeta("_original_pitch_scale"));
                player.RemoveMeta("_original_pitch_scale");
            }
        });
    }

    /// <summary>
    /// 递归查找音频播放器并执行操作
    /// 使用回调模式避免分配临时列表
    /// </summary>
    private static void FindAudioPlayers(Node node, System.Action<Node> action)
    {
        if (node is AudioStreamPlayer || node is AudioStreamPlayer2D || node is AudioStreamPlayer3D)
        {
            action(node);
        }
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            FindAudioPlayers(node.GetChild(i), action);
        }
    }

    private void OnExcludedNodeExiting(Node node)
    {
        _excludedNodes.Remove(node);
    }

    #endregion

    #region 调试

    public Dictionary<string, Variant> GetComponentData()
    {
        var names = new Godot.Collections.Array<string>();
        foreach (var node in _excludedNodes)
        {
            if (IsInstanceValid(node))
                names.Add(node.Name);
        }

        return new Dictionary<string, Variant>
        {
            ["type"] = "TimeControllerCS",
            ["global_time_scale"] = _globalTimeScale,
            ["excluded_count"] = _excludedNodes.Count,
            ["excluded_nodes"] = names,
            ["engine_time_scale"] = (float)Engine.TimeScale,
            ["physics_ticks"] = Engine.PhysicsTicksPerSecond,
        };
    }

    #endregion
}
