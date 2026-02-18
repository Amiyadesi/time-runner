using Godot;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Components;

/// <summary>
/// 回放帧数据 - C# struct 版本
/// 
/// 适合用 C# 的原因：
///   1. struct 是值类型，分配在栈上，不产生 GC 压力
///   2. 对比 GDS RefCounted：每帧记录一个 frame，GDS 每次都分配堆对象
///   3. 数组中连续存储，CPU 缓存友好（GDS Array[RefCounted] 是指针数组）
///   4. 录制 60fps * 300秒 = 18000 帧，struct 数组 vs RefCounted 数组差异巨大
///   5. [StructLayout(Sequential)] 保证内存布局可预测
/// 
/// 内存估算（每帧）：
///   GDS RefCounted: ~200+ bytes（对象头 + Dictionary 开销 + GC 追踪）
///   C# struct:      ~64 bytes（纯数据，无额外开销）
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ReplayFrame
{
    /// <summary>录制时间（秒）</summary>
    public float Time;

    /// <summary>位置</summary>
    public Vector2 Position;

    /// <summary>速度</summary>
    public Vector2 Velocity;

    /// <summary>输入方向</summary>
    public Vector2 InputDirection;

    /// <summary>朝向（1 = 右，-1 = 左）</summary>
    public int Heading;

    /// <summary>动画名</summary>
    public string AnimationName;

    /// <summary>动作标记（跳跃、冲刺等）</summary>
    public FrameActions Actions;

    /// <summary>自定义扩展数据（仅需要时分配）</summary>
    public Dictionary<string, Variant> Extra;

    /// <summary>
    /// 动作标记 - 用 Flags 枚举替代 Dictionary，极致轻量
    /// 一个 int 即可表示所有布尔动作，无需 Dictionary 分配
    /// </summary>
    [System.Flags]
    public enum FrameActions : byte
    {
        None       = 0,
        Jump       = 1 << 0,
        Dash       = 1 << 1,
        Attack     = 1 << 2,
        Special    = 1 << 3,
        // 可扩展至 8 个标记（byte = 8 bits）
    }

    #region 工厂方法

    /// <summary>从 CharacterBody2D 快速采样一帧</summary>
    public static ReplayFrame Sample(
        CharacterBody2D character,
        float time,
        Vector2 inputDir = default,
        FrameActions actions = FrameActions.None,
        string animName = null,
        int heading = 1)
    {
        return new ReplayFrame
        {
            Time = time,
            Position = character.GlobalPosition,
            Velocity = character.Velocity,
            InputDirection = inputDir,
            Heading = heading,
            AnimationName = animName ?? "",
            Actions = actions,
            Extra = null, // 按需分配
        };
    }

    /// <summary>在两帧之间插值（用于 PATH 模式平滑回放）</summary>
    public static ReplayFrame Lerp(in ReplayFrame a, in ReplayFrame b, float t)
    {
        return new ReplayFrame
        {
            Time = Mathf.Lerp(a.Time, b.Time, t),
            Position = a.Position.Lerp(b.Position, t),
            Velocity = a.Velocity.Lerp(b.Velocity, t),
            InputDirection = a.InputDirection.Lerp(b.InputDirection, t),
            Heading = t < 0.5f ? a.Heading : b.Heading,
            AnimationName = t < 0.5f ? a.AnimationName : b.AnimationName,
            Actions = t < 0.5f ? a.Actions : b.Actions,
            Extra = null,
        };
    }

    #endregion

    #region 序列化（存档用）

    public Dictionary<string, Variant> ToDict()
    {
        var dict = new Dictionary<string, Variant>
        {
            ["t"] = Time,
            ["px"] = Position.X,
            ["py"] = Position.Y,
            ["vx"] = Velocity.X,
            ["vy"] = Velocity.Y,
            ["ix"] = InputDirection.X,
            ["iy"] = InputDirection.Y,
            ["h"] = Heading,
            ["a"] = AnimationName ?? "",
            ["act"] = (byte)Actions,
        };
        return dict;
    }

    public Godot.Collections.Dictionary ToGodotDict()
    {
        var dict = new Godot.Collections.Dictionary
        {
            ["t"] = Time,
            ["px"] = Position.X,
            ["py"] = Position.Y,
            ["vx"] = Velocity.X,
            ["vy"] = Velocity.Y,
            ["ix"] = InputDirection.X,
            ["iy"] = InputDirection.Y,
            ["h"] = Heading,
            ["a"] = AnimationName ?? "",
            ["act"] = (byte)Actions,
        };
        return dict;
    }

    public static ReplayFrame FromDict(Dictionary<string, Variant> d)
    {
        return new ReplayFrame
        {
            Time = d.TryGetValue("t", out var t) ? t.AsSingle() : 0f,
            Position = new Vector2(
                d.TryGetValue("px", out var px) ? px.AsSingle() : 0f,
                d.TryGetValue("py", out var py) ? py.AsSingle() : 0f),
            Velocity = new Vector2(
                d.TryGetValue("vx", out var vx) ? vx.AsSingle() : 0f,
                d.TryGetValue("vy", out var vy) ? vy.AsSingle() : 0f),
            InputDirection = new Vector2(
                d.TryGetValue("ix", out var ix) ? ix.AsSingle() : 0f,
                d.TryGetValue("iy", out var iy) ? iy.AsSingle() : 0f),
            Heading = d.TryGetValue("h", out var h) ? h.AsInt32() : 1,
            AnimationName = d.TryGetValue("a", out var a) ? a.AsString() : "",
            Actions = d.TryGetValue("act", out var act) ? (FrameActions)act.AsByte() : FrameActions.None,
            Extra = null,
        };
    }

    #endregion

    public readonly bool HasAction(FrameActions action) => (Actions & action) != 0;

    public override readonly string ToString()
        => $"[Frame t={Time:F3} pos={Position} vel={Velocity} act={Actions}]";
}

/// <summary>
/// 回放录制缓冲区 - 高效环形缓冲区
/// 使用数组而非 List，避免扩容时的 GC
/// </summary>
public class ReplayBuffer
{
    private readonly ReplayFrame[] _frames;
    private int _count;
    private int _head; // 写入位置

    public int Count => _count;
    public int Capacity => _frames.Length;
    public bool IsFull => _count >= _frames.Length;

    public ReplayBuffer(int capacity = 18000) // 默认 60fps * 300秒
    {
        _frames = new ReplayFrame[capacity];
        _count = 0;
        _head = 0;
    }

    /// <summary>压入一帧（环形覆盖最旧的帧）</summary>
    public void Push(in ReplayFrame frame)
    {
        _frames[_head] = frame;
        _head = (_head + 1) % _frames.Length;
        if (_count < _frames.Length) _count++;
    }

    /// <summary>按时间顺序获取第 i 帧（0 = 最旧）</summary>
    public ref ReplayFrame Get(int index)
    {
        int start = _count < _frames.Length ? 0 : _head;
        int actual = (start + index) % _frames.Length;
        return ref _frames[actual];
    }

    /// <summary>清空缓冲区</summary>
    public void Clear()
    {
        _count = 0;
        _head = 0;
    }

    /// <summary>导出为列表（用于存档）</summary>
    public List<ReplayFrame> ToList()
    {
        var list = new List<ReplayFrame>(_count);
        for (int i = 0; i < _count; i++)
        {
            list.Add(Get(i));
        }
        return list;
    }

    /// <summary>从列表导入</summary>
    public void FromList(List<ReplayFrame> frames)
    {
        Clear();
        foreach (var f in frames)
        {
            Push(in f);
        }
    }
}
