using Godot;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// GDScript EventBus 静态访问助手
/// 
/// 提供从 C# 访问 GDScript Autoload EventBus 的便捷方法，
/// 是跨语言通信的基础设施。
///
/// 用法示例：
///   // 发射 EventBus 预定义信号
///   EventBusHelper.EmitSignal("player_died", data);
///
///   // 连接 EventBus 信号
///   EventBusHelper.Connect("time_scale_changed", new Callable(this, MethodName.OnTimeScaleChanged));
///
///   // 订阅 EventBus 动态事件（GDScript subscribe/emit_event 系统）
///   EventBusHelper.Subscribe("custom_event", new Callable(this, MethodName.OnCustomEvent));
///   EventBusHelper.EmitEvent("custom_event", new() { ["key"] = "value" });
///
///   // 一次性订阅
///   EventBusHelper.SubscribeOnce("level_loaded", new Callable(this, MethodName.OnLevelLoaded));
/// </summary>
public static class EventBusHelper
{
    private static Node _bus;

    /// <summary>
    /// 获取 GDScript EventBus Autoload 节点
    /// 首次访问时缓存，节点失效时自动刷新
    /// </summary>
    public static Node Bus
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (GodotObject.IsInstanceValid(_bus)) return _bus;
            var tree = Engine.GetMainLoop() as SceneTree;
            _bus = tree?.Root?.GetNodeOrNull("EventBus");
            return _bus;
        }
    }

    /// <summary>EventBus 是否可用</summary>
    public static bool IsAvailable => Bus != null;

    #region 预定义信号（直接发射 EventBus 上的 signal）

    /// <summary>发射 EventBus 预定义信号（无参数）</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void EmitSignal(StringName signalName)
    {
        Bus?.EmitSignal(signalName);
    }

    /// <summary>发射 EventBus 预定义信号（1 个参数）</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void EmitSignal(StringName signalName, Variant arg1)
    {
        Bus?.EmitSignal(signalName, arg1);
    }

    /// <summary>发射 EventBus 预定义信号（2 个参数）</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void EmitSignal(StringName signalName, Variant arg1, Variant arg2)
    {
        Bus?.EmitSignal(signalName, arg1, arg2);
    }

    /// <summary>发射 EventBus 预定义信号（3 个参数）</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void EmitSignal(StringName signalName, Variant arg1, Variant arg2, Variant arg3)
    {
        Bus?.EmitSignal(signalName, arg1, arg2, arg3);
    }

    #endregion

    #region 预定义信号连接

    /// <summary>连接 EventBus 预定义信号</summary>
    public static Error Connect(StringName signalName, Callable callable)
    {
        var bus = Bus;
        if (bus == null) return Error.Failed;
        if (bus.IsConnected(signalName, callable)) return Error.Ok;
        return bus.Connect(signalName, callable);
    }

    /// <summary>断开 EventBus 信号连接</summary>
    public static void Disconnect(StringName signalName, Callable callable)
    {
        if (GodotObject.IsInstanceValid(_bus) && _bus.IsConnected(signalName, callable))
            _bus.Disconnect(signalName, callable);
    }

    #endregion

    #region 动态事件系统（EventBus 的 subscribe/emit_event）

    /// <summary>
    /// 订阅 EventBus 动态事件
    /// 对应 GDScript: EventBus.subscribe("event_name", callback)
    /// </summary>
    public static void Subscribe(string eventName, Callable callback)
    {
        Bus?.Call("subscribe", eventName, callback);
    }

    /// <summary>
    /// 取消订阅 EventBus 动态事件
    /// 对应 GDScript: EventBus.unsubscribe("event_name", callback)
    /// </summary>
    public static void Unsubscribe(string eventName, Callable callback)
    {
        Bus?.Call("unsubscribe", eventName, callback);
    }

    /// <summary>
    /// 发射 EventBus 动态事件
    /// 对应 GDScript: EventBus.emit_event("event_name", data)
    /// </summary>
    public static void EmitEvent(string eventName, Godot.Collections.Dictionary data = null)
    {
        Bus?.Call("emit_event", eventName, data ?? new Godot.Collections.Dictionary());
    }

    /// <summary>
    /// 一次性订阅（触发后自动取消）
    /// 对应 GDScript: EventBus.subscribe_once("event_name", callback)
    /// </summary>
    public static void SubscribeOnce(string eventName, Callable callback)
    {
        Bus?.Call("subscribe_once", eventName, callback);
    }

    /// <summary>清除某个动态事件的所有监听</summary>
    public static void ClearEvent(string eventName)
    {
        Bus?.Call("clear_event", eventName);
    }

    #endregion

    /// <summary>强制刷新 EventBus 缓存（场景树重建后调用）</summary>
    public static void Refresh()
    {
        _bus = null;
    }
}
