using Godot;
using System;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 状态协调器 C# 版 - 管理组件间的互斥关系和状态转换
/// 
/// 使用方式：
///   1. 作为 CharacterBody2D 的子节点添加
///   2. 调用 AddRule("dash", new[]{"MoveComponent"}, StateAction.Disable)
///   3. 调用 ActivateState("dash") / DeactivateState("dash")
///
/// 事件模型：
///   - C# 监听者使用 C# event: StateActivated += handler;
///   - GDScript 监听者使用 Godot Signal: connect("StateActivated", callable)
///   - 两者同时触发，使用方选择自己方便的方式
/// </summary>
public partial class StateCoordinatorCS : ComponentBaseCS
{
    // ---- Godot Signal（供 GDScript 连接）----
    [Signal] public delegate void StateActivatedEventHandler(StringName stateName);
    [Signal] public delegate void StateDeactivatedEventHandler(StringName stateName);

    // ---- C# Event（供 C# 组件订阅，零开销）----
    public event Action<StringName> OnStateActivated;
    public event Action<StringName> OnStateDeactivated;

    public enum StateAction { Disable, Enable, LowGravity, NoGravity }

    private record struct StateRule(StringName TargetComponent, StateAction Action, int Priority = 0);

    // {stateName: List<StateRule>}
    private readonly Dictionary<StringName, List<StateRule>> _rules = new();
    private readonly HashSet<StringName> _activeStates = new();
    private readonly Dictionary<StringName, Node> _componentMap = new();
    private readonly Dictionary<StringName, int> _disableCounts = new();

    [Export] public Node ComponentsParent { get; set; }

    protected override void ComponentReady()
    {
        ComponentsParent ??= Owner?.GetNodeOrNull("Components") ?? GetParent();
        if (ComponentsParent != null)
            DiscoverComponents();
    }

    #region Component Discovery

    public void DiscoverComponents()
    {
        _componentMap.Clear();
        foreach (var child in ComponentsParent.GetChildren())
        {
            // 同时识别 GDScript 组件（snake_case）和 C# 组件（类型检查）
            if (child is ComponentBaseCS || child.HasMethod("get_component_data"))
                _componentMap[child.Name] = child;
        }
    }

    public Node GetComponent(StringName name) =>
        _componentMap.TryGetValue(name, out var comp) ? comp : null;

    #endregion

    #region Rule Management

    public void AddRule(StringName stateName, string[] targets, StateAction action, int priority = 0)
    {
        if (!_rules.TryGetValue(stateName, out var list))
        {
            list = new List<StateRule>();
            _rules[stateName] = list;
        }
        foreach (var target in targets)
            list.Add(new StateRule(target, action, priority));
    }

    public void RemoveRules(StringName stateName) => _rules.Remove(stateName);
    public void ClearRules() => _rules.Clear();

    #endregion

    #region State Activation

    public void ActivateState(StringName stateName)
    {
        if (!_activeStates.Add(stateName)) return;

        if (_rules.TryGetValue(stateName, out var rules))
        {
            foreach (var rule in rules)
                ApplyRule(rule);
        }
        // 同时触发 C# event 和 Godot Signal
        OnStateActivated?.Invoke(stateName);
        EmitSignal(SignalName.StateActivated, stateName);
    }

    public void DeactivateState(StringName stateName)
    {
        if (!_activeStates.Remove(stateName)) return;

        if (_rules.TryGetValue(stateName, out var rules))
        {
            foreach (var rule in rules)
                RevertRule(rule);
        }
        OnStateDeactivated?.Invoke(stateName);
        EmitSignal(SignalName.StateDeactivated, stateName);
    }

    public bool IsStateActive(StringName stateName) => _activeStates.Contains(stateName);

    #endregion

    #region Rule Application

    private void ApplyRule(StateRule rule)
    {
        var comp = GetComponent(rule.TargetComponent);
        if (comp == null) return;

        switch (rule.Action)
        {
            case StateAction.Disable:
                _disableCounts.TryGetValue(rule.TargetComponent, out int count);
                _disableCounts[rule.TargetComponent] = count + 1;
                comp.Set("enabled", false);
                break;
            case StateAction.Enable:
                comp.Set("enabled", true);
                break;
            case StateAction.LowGravity:
                comp.Call("set_mode", 1); // GravityMode.LOW = 1
                break;
            case StateAction.NoGravity:
                comp.Call("set_mode", 2); // GravityMode.NONE = 2
                break;
        }
    }

    private void RevertRule(StateRule rule)
    {
        var comp = GetComponent(rule.TargetComponent);
        if (comp == null) return;

        switch (rule.Action)
        {
            case StateAction.Disable:
                if (_disableCounts.TryGetValue(rule.TargetComponent, out int count))
                {
                    count--;
                    if (count <= 0)
                    {
                        _disableCounts.Remove(rule.TargetComponent);
                        comp.Set("enabled", true);
                    }
                    else
                    {
                        _disableCounts[rule.TargetComponent] = count;
                    }
                }
                break;
            case StateAction.LowGravity:
            case StateAction.NoGravity:
                bool stillModified = false;
                foreach (var state in _activeStates)
                {
                    if (!_rules.TryGetValue(state, out var otherRules)) continue;
                    foreach (var other in otherRules)
                    {
                        if (other.TargetComponent == rule.TargetComponent &&
                            (other.Action == StateAction.LowGravity || other.Action == StateAction.NoGravity))
                        {
                            stillModified = true;
                            break;
                        }
                    }
                    if (stillModified) break;
                }
                if (!stillModified)
                    comp.Call("set_mode", 0); // GravityMode.NORMAL = 0
                break;
        }
    }

    #endregion

    #region Debug

    public override Godot.Collections.Dictionary GetComponentData()
    {
        var data = base.GetComponentData();

        var activeArr = new Godot.Collections.Array<string>();
        foreach (var s in _activeStates) activeArr.Add(s);

        var ruleKeys = new Godot.Collections.Array<string>();
        foreach (var k in _rules.Keys) ruleKeys.Add(k);

        data["active_states"] = activeArr;
        data["registered_rules"] = ruleKeys;
        data["component_count"] = _componentMap.Count;
        return data;
    }

    #endregion
}
