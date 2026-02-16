using Godot;

namespace Components;

/// <summary>
/// EventBus ↔ GameEvents 双向桥接节点
///
/// 将 GDScript EventBus 的预定义信号自动桥接到 C# GameEvents 系统
///
/// 桥接方向：
///   GDScript EventBus (signal) → C# GameEvents (event)   ← 本节点负责
///   C# GameEvents (Emit*)     → GDScript EventBus         ← GameEvents 内部自动处理
///
/// 安装方式（二选一）：
///   1. 在 project.godot 中添加为 Autoload（推荐）
///   2. 在 EventBus 节点下添加为子节点
///   3. 在任意场景的 _ready 中调用 EventBusBridge.EnsureExists()
///
/// 防循环机制：
///   GameEvents.Emit*() 发射 C# event + EventBus signal
///   EventBusBridge 收到 EventBus signal → 调用 GameEvents.Bridge*()
///   Bridge*() 设置 _bridging=true，仅触发 C# event，不再发回 EventBus
/// </summary>
[GlobalClass]
public partial class EventBusBridge : Node
{
    public static EventBusBridge Instance { get; private set; }

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        var bus = EventBusHelper.Bus;
        if (bus == null)
        {
            GD.PushWarning("[EventBusBridge] GDScript EventBus not found. " +
                "Ensure EventBus is registered as Autoload before this node.");
            return;
        }
        ConnectAll(bus);
    }

    /// <summary>
    /// 确保 Bridge 存在于场景树中
    /// 可在任意 C# 节点的 _Ready 中调用
    /// </summary>
    public static void EnsureExists()
    {
        if (GodotObject.IsInstanceValid(Instance)) return;

        var tree = Engine.GetMainLoop() as SceneTree;
        if (tree?.Root == null) return;

        var bridge = new EventBusBridge { Name = "EventBusBridge" };
        tree.Root.CallDeferred("add_child", bridge);
    }

    #region 信号连接

    private void ConnectAll(Node bus)
    {
        // 玩家
        SafeConnect(bus, "player_died", MethodName.OnPlayerDied);
        SafeConnect(bus, "player_respawned", MethodName.OnPlayerRespawned);
        SafeConnect(bus, "player_checkpoint_reached", MethodName.OnPlayerCheckpointReached);

        // 时间控制
        SafeConnect(bus, "time_scale_changed", MethodName.OnTimeScaleChanged);
        SafeConnect(bus, "time_freeze_started", MethodName.OnTimeFreezeStarted);
        SafeConnect(bus, "time_freeze_ended", MethodName.OnTimeFreezeEnded);
        SafeConnect(bus, "time_rewind_started", MethodName.OnTimeRewindStarted);
        SafeConnect(bus, "time_rewind_ended", MethodName.OnTimeRewindEnded);

        // 战斗
        SafeConnect(bus, "entity_damaged", MethodName.OnEntityDamaged);
        SafeConnect(bus, "entity_died", MethodName.OnEntityDied);
        SafeConnect(bus, "entity_healed", MethodName.OnEntityHealed);

        // 关卡
        SafeConnect(bus, "level_started", MethodName.OnLevelStarted);
        SafeConnect(bus, "level_completed", MethodName.OnLevelCompleted);
        SafeConnect(bus, "game_paused", MethodName.OnGamePaused);
        SafeConnect(bus, "game_resumed", MethodName.OnGameResumed);

        // UI
        SafeConnect(bus, "ui_notification", MethodName.OnUiNotification);
        SafeConnect(bus, "score_changed", MethodName.OnScoreChanged);
    }

    /// <summary>安全连接 - 避免信号不存在时崩溃</summary>
    private void SafeConnect(Node bus, StringName signalName, StringName methodName)
    {
        if (bus.HasSignal(signalName))
            bus.Connect(signalName, new Callable(this, methodName));
        else
            GD.PushWarning($"[EventBusBridge] Signal '{signalName}' not found on EventBus");
    }

    #endregion

    #region Bridge 回调

    // 玩家
    private void OnPlayerDied(Godot.Collections.Dictionary data)
        => GameEvents.BridgePlayerDied(data);
    private void OnPlayerRespawned(Godot.Collections.Dictionary data)
        => GameEvents.BridgePlayerRespawned(data);
    private void OnPlayerCheckpointReached(Godot.Collections.Dictionary data)
        => GameEvents.BridgePlayerCheckpointReached(data);

    // 时间
    private void OnTimeScaleChanged(float newScale)
        => GameEvents.BridgeTimeScaleChanged(newScale);
    private void OnTimeFreezeStarted(float duration)
        => GameEvents.BridgeTimeFreezeStarted(duration);
    private void OnTimeFreezeEnded()
        => GameEvents.BridgeTimeFreezeEnded();
    private void OnTimeRewindStarted()
        => GameEvents.BridgeTimeRewindStarted();
    private void OnTimeRewindEnded()
        => GameEvents.BridgeTimeRewindEnded();

    // 战斗
    private void OnEntityDamaged(Node target, float amount, Node source)
        => GameEvents.BridgeEntityDamaged(target, amount, source);
    private void OnEntityDied(Node entity)
        => GameEvents.BridgeEntityDied(entity);
    private void OnEntityHealed(Node target, float amount)
        => GameEvents.BridgeEntityHealed(target, amount);

    // 关卡
    private void OnLevelStarted(string levelName)
        => GameEvents.BridgeLevelStarted(levelName);
    private void OnLevelCompleted(string levelName)
        => GameEvents.BridgeLevelCompleted(levelName);
    private void OnGamePaused()
        => GameEvents.BridgeGamePaused();
    private void OnGameResumed()
        => GameEvents.BridgeGameResumed();

    // UI
    private void OnUiNotification(string message, string type)
        => GameEvents.BridgeUiNotification(message, type);
    private void OnScoreChanged(int newScore)
        => GameEvents.BridgeScoreChanged(newScore);

    #endregion

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        // 场景切换时清理所有 C# 事件订阅，防止委托泄漏
        GameEvents.ClearAll();
    }
}
