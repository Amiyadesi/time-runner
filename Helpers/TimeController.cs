using Godot;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 全局时间控制器 - 控制时间流速，支持排除特定节点
/// 
/// 用法:
///   TimeController.Instance.EngineTimeScale = 0.5f;  // 引擎慢放（物理 + 渲染）
///   TimeController.Instance.AudioTimeScale = 0.5f;   // 音频慢放（独立控制）
///   TimeController.Instance.SetAllTimeScale(0.5f);   // 同时设置两者
///   TimeController.Instance.Exclude(player);          // player 不受影响
///   TimeController.Instance.Include(player);          // player 重新受影响
///
/// 被排除节点在 _Process/_PhysicsProcess 中使用补偿 delta:
///   var realDelta = TimeController.Instance.GetRealDelta(delta);
///
/// C# 优势：HashSet 提供 O(1) 排除查找，回调模式避免临时列表分配
/// </summary>
public partial class TimeController : Node
{
    /// <summary>单例访问</summary>
    public static TimeController Instance { get; private set; }

    #region 信号

    [Signal] public delegate void TimeScaleChangedEventHandler(float newScale);

    #endregion

    #region 属性

    private float _engineTimeScale = 1.0f;
    private float _audioTimeScale = 1.0f;

    private bool _isTimeFrozen;
    private readonly Dictionary<ulong, ProcessModeEnum> _preFreezeModes = new();

    /// <summary>当前是否处于冻结状态</summary>
    public bool IsTimeFrozen => _isTimeFrozen;

    /// <summary>引擎时间缩放（影响 Engine.TimeScale）</summary>
    [Export]
    public float EngineTimeScale
    {
        get => _engineTimeScale;
        set
        {
            if (value < 0f) return;
            _engineTimeScale = value;
            Engine.TimeScale = value;
            CompensateExcludedAudio();
            EmitSignal(SignalName.TimeScaleChanged, value);
            GameEvents.EmitTimeScaleChanged(value);
        }
    }

    /// <summary>音频时间缩放（独立于引擎时间缩放）</summary>
    [Export]
    public float AudioTimeScale
    {
        get => _audioTimeScale;
        set
        {
            if (value < 0f) return;
            _audioTimeScale = value;
            AudioServer.PlaybackSpeedScale = value;
            CompensateExcludedAudio();
        }
    }

    /// <summary>同时设置引擎和音频时间缩放</summary>
    public void SetAllTimeScale(float scale)
    {
        if (scale < 0f) return;
        // 先设置音频（不触发二次补偿），再设引擎（会触发一次补偿）
        AudioTimeScale = scale;
        EngineTimeScale = scale;
    }

    /// <summary>
    /// 开启/关闭时间冻结（暂停）。
    /// 开启时：整个场景树暂停（GetTree().Paused = true），但 Excluded 节点会被设为 Always 处理模式从而继续运行。
    /// 关闭时：恢复场景树运行，Excluded 节点恢复原来的处理模式。
    /// </summary>
    public void SetTimeFreeze(bool active)
    {
        if (_isTimeFrozen == active) return;
        var tree = GetTree();
        if (tree == null) return;

        _isTimeFrozen = active;

        if (active)
        {
            // 记录当前 Excluded 节点处理模式并设为 Always（在 paused 时仍可处理）
            _preFreezeModes.Clear();
            foreach (var node in _excludedNodes)
            {
                if (!IsInstanceValid(node)) continue;
                _preFreezeModes[node.GetInstanceId()] = node.ProcessMode;
                node.ProcessMode = ProcessModeEnum.Always;
            }

            tree.Paused = true;
            GameEvents.EmitTimeFreezeStarted(0f);
        }
        else
        {
            tree.Paused = false;

            // 恢复 Excluded 节点冻结前处理模式
            foreach (var node in _excludedNodes)
            {
                if (!IsInstanceValid(node)) continue;
                if (_preFreezeModes.TryGetValue(node.GetInstanceId(), out var mode))
                {
                    node.ProcessMode = mode;
                }
                else
                {
                    node.ProcessMode = ProcessModeEnum.Inherit;
                }
            }

            _preFreezeModes.Clear();
            GameEvents.EmitTimeFreezeEnded();
        }
    }

    #endregion

    #region 内部状态

    /// <summary>O(1) 查找的排除集合</summary>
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

    /// <summary>将节点加入排除列表，其 process delta 和子树中的音频不受全局时间缩放影响</summary>
    public void Exclude(Node node)
    {
        if (!_excludedNodes.Add(node)) return;

        // 冻结期间新加入免疫节点，立即切换到 Always
        if (_isTimeFrozen)
        {
            _preFreezeModes[node.GetInstanceId()] = node.ProcessMode;
            node.ProcessMode = ProcessModeEnum.Always;
        }

        node.TreeExiting += () => OnExcludedNodeExiting(node);
        CompensateAudioForNode(node);
    }

    /// <summary>将节点从排除列表移除，恢复受全局时间缩放影响</summary>
    public void Include(Node node)
    {
        if (!_excludedNodes.Remove(node)) return;

        if (_isTimeFrozen)
        {
            if (_preFreezeModes.TryGetValue(node.GetInstanceId(), out var mode))
            {
                node.ProcessMode = mode;
                _preFreezeModes.Remove(node.GetInstanceId());
            }
            else
            {
                node.ProcessMode = ProcessModeEnum.Inherit;
            }
        }

        RestoreAudioForNode(node);
    }

    /// <summary>O(1) 检查节点是否被排除</summary>
    public bool IsExcluded(Node node) => _excludedNodes.Contains(node);

    #endregion

    #region Delta 补偿

    /// <summary>获取真实（未缩放的）delta。被排除节点在 _Process/_PhysicsProcess 中调用</summary>
    public float GetRealDelta(float scaledDelta)
    {
        return _engineTimeScale <= 0f ? 0f : scaledDelta / _engineTimeScale;
    }

    /// <summary>获取当前补偿因子（1.0 / EngineTimeScale）</summary>
    public float GetCompensationFactor()
    {
        return _engineTimeScale <= 0f ? 1f : 1f / _engineTimeScale;
    }

#endregion

#region 音频补偿（内部）

    private void CompensateExcludedAudio()
    {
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

    /// <summary>递归查找音频播放器并执行操作（回调模式避免分配临时列表）</summary>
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
        _preFreezeModes.Remove(node.GetInstanceId());
    }

    #endregion

    #region 跨语言兼容（snake_case 属性别名）

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "engine_time_scale":
                EngineTimeScale = value.AsSingle();
                return true;
            case "audio_time_scale":
                AudioTimeScale = value.AsSingle();
                return true;
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return ((string)property) switch
        {
            "engine_time_scale" => EngineTimeScale,
            "audio_time_scale" => AudioTimeScale,
            _ => default,
        };
    }

    #endregion

    #region 调试

    public Godot.Collections.Dictionary GetComponentData()
    {
        var names = new Godot.Collections.Array<string>();
        foreach (var node in _excludedNodes)
        {
            if (IsInstanceValid(node))
                names.Add(node.Name);
        }

        return new Godot.Collections.Dictionary
        {
            ["engine_time_scale"] = _engineTimeScale,
            ["audio_time_scale"] = _audioTimeScale,
            ["excluded_count"] = _excludedNodes.Count,
            ["excluded_nodes"] = names,
            ["engine_time_scale_actual"] = (float)Engine.TimeScale,
            ["audio_playback_speed"] = AudioServer.PlaybackSpeedScale,
            ["physics_ticks"] = Engine.PhysicsTicksPerSecond,
        };
    }

    public Godot.Collections.Dictionary get_component_data() => GetComponentData();

    #endregion
}
