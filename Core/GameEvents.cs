using Godot;
using System;

namespace Components;

/// <summary>
/// C# 全局事件系统 - 替代 Godot Signal 用于 C# 组件间通信
///
/// 设计理念：
///   C#→C# : 直接 C# event 委托调用（快速、类型安全、IDE 完整支持）
///   C#→GDS : Emit 方法自动转发到 GDScript EventBus（GDScript 监听者无感知）
///   GDS→C# : EventBusBridge 节点监听 EventBus 信号，转发到 C# event（无循环）
///
/// 用法示例：
///   // 订阅（C# 端）
///   GameEvents.PlayerDied += OnPlayerDied;
///   GameEvents.TimeScaleChanged += OnTimeScaleChanged;
///
///   // 发射（C# 端，自动通知 GDScript EventBus）
///   GameEvents.EmitPlayerDied(new() { ["position"] = pos });
///   GameEvents.EmitTimeScaleChanged(0.5f);
///
///   // 清理（务必在 _ExitTree 中解除订阅防止内存泄漏）
///   GameEvents.PlayerDied -= OnPlayerDied;
///
/// vs Godot [Signal] 的优势：
///   1. 零 marshaling（纯 CLR 委托调用，不经 Godot 引擎中转）
///   2. 编译期类型检查（拼错名字直接编译错误）
///   3. IDE 支持完整（F12 转到定义、查找所有引用、重命名）
///   4. 不需要 [Signal] 声明 + EmitSignal 字符串匹配
///
/// 注意：
///   - 场景切换时 EventBusBridge 会自动调用 ClearAll() 防止委托泄漏
///   - 如果某组件只在 C# 内部使用，直接用 C# event 即可，无需经过此类
///   - 此类用于 **全局** 游戏事件（等价于 GDScript EventBus 的预定义信号）
/// </summary>
public static class GameEvents
{
    /// <summary>防止 Bridge 回调循环触发的标记</summary>
    private static bool _bridging;

    #region ===== 玩家事件 =====

    /// <summary>玩家死亡</summary>
    public static event Action<Godot.Collections.Dictionary> PlayerDied;

    /// <summary>玩家重生</summary>
    public static event Action<Godot.Collections.Dictionary> PlayerRespawned;

    /// <summary>玩家到达检查点</summary>
    public static event Action<Godot.Collections.Dictionary> PlayerCheckpointReached;

    public static void EmitPlayerDied(Godot.Collections.Dictionary data = null)
    {
        data ??= new();
        PlayerDied?.Invoke(data);
        if (!_bridging) EventBusHelper.EmitSignal("player_died", data);
    }

    public static void EmitPlayerRespawned(Godot.Collections.Dictionary data = null)
    {
        data ??= new();
        PlayerRespawned?.Invoke(data);
        if (!_bridging) EventBusHelper.EmitSignal("player_respawned", data);
    }

    public static void EmitPlayerCheckpointReached(Godot.Collections.Dictionary data = null)
    {
        data ??= new();
        PlayerCheckpointReached?.Invoke(data);
        if (!_bridging) EventBusHelper.EmitSignal("player_checkpoint_reached", data);
    }

    #endregion

    #region ===== 时间控制事件（核心玩法）=====

    /// <summary>全局时间缩放变化</summary>
    public static event Action<float> TimeScaleChanged;

    /// <summary>时间冻结开始</summary>
    public static event Action<float> TimeFreezeStarted;

    /// <summary>时间冻结结束</summary>
    public static event Action TimeFreezeEnded;

    /// <summary>时间倒流开始</summary>
    public static event Action TimeRewindStarted;

    /// <summary>时间倒流结束</summary>
    public static event Action TimeRewindEnded;

    public static void EmitTimeScaleChanged(float newScale)
    {
        TimeScaleChanged?.Invoke(newScale);
        if (!_bridging) EventBusHelper.EmitSignal("time_scale_changed", newScale);
    }

    public static void EmitTimeFreezeStarted(float duration)
    {
        TimeFreezeStarted?.Invoke(duration);
        if (!_bridging) EventBusHelper.EmitSignal("time_freeze_started", duration);
    }

    public static void EmitTimeFreezeEnded()
    {
        TimeFreezeEnded?.Invoke();
        if (!_bridging) EventBusHelper.EmitSignal("time_freeze_ended");
    }

    public static void EmitTimeRewindStarted()
    {
        TimeRewindStarted?.Invoke();
        if (!_bridging) EventBusHelper.EmitSignal("time_rewind_started");
    }

    public static void EmitTimeRewindEnded()
    {
        TimeRewindEnded?.Invoke();
        if (!_bridging) EventBusHelper.EmitSignal("time_rewind_ended");
    }

    #endregion

    #region ===== 战斗事件 =====

    /// <summary>实体受伤 (target, damage, source)</summary>
    public static event Action<Node, float, Node> EntityDamaged;

    /// <summary>实体死亡</summary>
    public static event Action<Node> EntityDied;

    /// <summary>实体治疗 (target, amount)</summary>
    public static event Action<Node, float> EntityHealed;

    public static void EmitEntityDamaged(Node target, float amount, Node source)
    {
        EntityDamaged?.Invoke(target, amount, source);
        if (!_bridging) EventBusHelper.EmitSignal("entity_damaged", target, amount, source);
    }

    public static void EmitEntityDied(Node entity)
    {
        EntityDied?.Invoke(entity);
        if (!_bridging) EventBusHelper.EmitSignal("entity_died", entity);
    }

    public static void EmitEntityHealed(Node target, float amount)
    {
        EntityHealed?.Invoke(target, amount);
        if (!_bridging) EventBusHelper.EmitSignal("entity_healed", target, amount);
    }

    #endregion

    #region ===== 关卡事件 =====

    /// <summary>关卡开始</summary>
    public static event Action<string> LevelStarted;

    /// <summary>关卡完成</summary>
    public static event Action<string> LevelCompleted;

    /// <summary>游戏暂停</summary>
    public static event Action GamePaused;

    /// <summary>游戏恢复</summary>
    public static event Action GameResumed;

    public static void EmitLevelStarted(string levelName)
    {
        LevelStarted?.Invoke(levelName);
        if (!_bridging) EventBusHelper.EmitSignal("level_started", levelName);
    }

    public static void EmitLevelCompleted(string levelName)
    {
        LevelCompleted?.Invoke(levelName);
        if (!_bridging) EventBusHelper.EmitSignal("level_completed", levelName);
    }

    public static void EmitGamePaused()
    {
        GamePaused?.Invoke();
        if (!_bridging) EventBusHelper.EmitSignal("game_paused");
    }

    public static void EmitGameResumed()
    {
        GameResumed?.Invoke();
        if (!_bridging) EventBusHelper.EmitSignal("game_resumed");
    }

    #endregion

    #region ===== UI 事件 =====

    /// <summary>UI 通知 (message, type)</summary>
    public static event Action<string, string> UiNotification;

    /// <summary>分数变化</summary>
    public static event Action<int> ScoreChanged;

    public static void EmitUiNotification(string message, string type = "info")
    {
        UiNotification?.Invoke(message, type);
        if (!_bridging) EventBusHelper.EmitSignal("ui_notification", message, type);
    }

    public static void EmitScoreChanged(int newScore)
    {
        ScoreChanged?.Invoke(newScore);
        if (!_bridging) EventBusHelper.EmitSignal("score_changed", newScore);
    }

    #endregion

    #region ===== Bridge 入口（仅由 EventBusBridge 调用，不回写 EventBus）=====

    // 这些方法由 EventBusBridge 在收到 GDScript EventBus 信号时调用
    // _bridging 标记确保不会将事件再发回 EventBus 造成循环

    internal static void BridgePlayerDied(Godot.Collections.Dictionary d)
    { _bridging = true; PlayerDied?.Invoke(d); _bridging = false; }

    internal static void BridgePlayerRespawned(Godot.Collections.Dictionary d)
    { _bridging = true; PlayerRespawned?.Invoke(d); _bridging = false; }

    internal static void BridgePlayerCheckpointReached(Godot.Collections.Dictionary d)
    { _bridging = true; PlayerCheckpointReached?.Invoke(d); _bridging = false; }

    internal static void BridgeTimeScaleChanged(float v)
    { _bridging = true; TimeScaleChanged?.Invoke(v); _bridging = false; }

    internal static void BridgeTimeFreezeStarted(float v)
    { _bridging = true; TimeFreezeStarted?.Invoke(v); _bridging = false; }

    internal static void BridgeTimeFreezeEnded()
    { _bridging = true; TimeFreezeEnded?.Invoke(); _bridging = false; }

    internal static void BridgeTimeRewindStarted()
    { _bridging = true; TimeRewindStarted?.Invoke(); _bridging = false; }

    internal static void BridgeTimeRewindEnded()
    { _bridging = true; TimeRewindEnded?.Invoke(); _bridging = false; }

    internal static void BridgeEntityDamaged(Node t, float a, Node s)
    { _bridging = true; EntityDamaged?.Invoke(t, a, s); _bridging = false; }

    internal static void BridgeEntityDied(Node e)
    { _bridging = true; EntityDied?.Invoke(e); _bridging = false; }

    internal static void BridgeEntityHealed(Node t, float a)
    { _bridging = true; EntityHealed?.Invoke(t, a); _bridging = false; }

    internal static void BridgeLevelStarted(string n)
    { _bridging = true; LevelStarted?.Invoke(n); _bridging = false; }

    internal static void BridgeLevelCompleted(string n)
    { _bridging = true; LevelCompleted?.Invoke(n); _bridging = false; }

    internal static void BridgeGamePaused()
    { _bridging = true; GamePaused?.Invoke(); _bridging = false; }

    internal static void BridgeGameResumed()
    { _bridging = true; GameResumed?.Invoke(); _bridging = false; }

    internal static void BridgeUiNotification(string m, string t)
    { _bridging = true; UiNotification?.Invoke(m, t); _bridging = false; }

    internal static void BridgeScoreChanged(int v)
    { _bridging = true; ScoreChanged?.Invoke(v); _bridging = false; }

    #endregion

    #region ===== 清理 =====

    /// <summary>
    /// 清除所有订阅 - 防止场景切换时委托泄漏
    /// 由 EventBusBridge._ExitTree() 自动调用
    /// </summary>
    public static void ClearAll()
    {
        PlayerDied = null;
        PlayerRespawned = null;
        PlayerCheckpointReached = null;

        TimeScaleChanged = null;
        TimeFreezeStarted = null;
        TimeFreezeEnded = null;
        TimeRewindStarted = null;
        TimeRewindEnded = null;

        EntityDamaged = null;
        EntityDied = null;
        EntityHealed = null;

        LevelStarted = null;
        LevelCompleted = null;
        GamePaused = null;
        GameResumed = null;

        UiNotification = null;
        ScoreChanged = null;
    }

    #endregion
}
