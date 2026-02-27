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
public partial class StateCoordinator : ComponentBase
{
    public static StateCoordinator Instance { get; private set; }

    // ---- Godot Signal（供 GDScript 连接）----
    [Signal] public delegate void StateActivatedEventHandler(StringName stateName);
    [Signal] public delegate void StateDeactivatedEventHandler(StringName stateName);

    // ---- C# Event（供 C# 组件订阅，零开销）----
    public event Action<StringName> OnStateActivated;
    public event Action<StringName> OnStateDeactivated;

    public enum StateAction
    {
        Disable,
        Enable,
        LowGravity,
        NoGravity,
        SetProperty,
        CallMethod,
        Custom
    }

    private sealed class StateRule
    {
        public StringName TargetComponent;
        public StateAction Action;
        public int Priority;

        public StringName PropertyName;
        public Variant PropertyValue;

        public StringName MethodName;
        public Godot.Collections.Array<Variant> MethodArgs;
        public StringName RevertMethodName;
        public Godot.Collections.Array<Variant> RevertMethodArgs;

        public Action<Node> CustomApply;
        public Action<Node> CustomRevert;

        public StateRule(StringName targetComponent, StateAction action, int priority = 0)
        {
            TargetComponent = targetComponent;
            Action = action;
            Priority = priority;
            MethodArgs = new Godot.Collections.Array<Variant>();
            RevertMethodArgs = new Godot.Collections.Array<Variant>();
        }
    }

    // {stateName: List<StateRule>}
    private readonly Dictionary<StringName, List<StateRule>> _rules = new();
    private readonly HashSet<StringName> _activeStates = new();
    private readonly Dictionary<StringName, Node> _componentMap = new();
    private readonly Dictionary<StringName, int> _disableCounts = new();
    private readonly Dictionary<string, Variant> _propertyBackups = new();

    [Export] public Node ComponentsParent { get; set; }
    [Export] public bool AutoDiscoverOnReady { get; set; } = true;

    public override void _EnterTree()
    {
        base._EnterTree();

        if (IsAutoloadSingleton())
        {
            if (Instance != null && Instance != this)
                GD.PushWarning("[StateCoordinator] 检测到重复全局实例，后加载实例将覆盖旧实例");
            Instance = this;
        }
    }

    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;

        base._ExitTree();
    }

    protected override void ComponentReady()
    {
		if (IsAutoloadSingleton() && !AutoDiscoverOnReady)
			return;

        ComponentsParent ??= Owner?.GetNodeOrNull("Components") ?? GetParent();
        if (ComponentsParent != null)
            DiscoverComponents();
    }

	private bool IsAutoloadSingleton()
	{
		var tree = GetTree();
		if (tree == null) return false;
		return GetParent() == tree.Root && Name == "StateCoordinator";
	}

    #region Component Discovery

    public void DiscoverComponents()
    {
        _componentMap.Clear();
        foreach (var child in ComponentsParent.GetChildren())
        {
            // 同时识别 GDScript 组件（snake_case）和 C# 组件（类型检查）
            if (child is ComponentBase || child.HasMethod("get_component_data"))
                _componentMap[child.Name] = child;
        }
    }

    /// <summary>
    /// 手动注册一个组件实例。某些使用 GDScript 编写、无法继承 ComponentBase 的
    /// 自定义节点（例如 CanyingComponent）可以通过此接口告诉协调器它的存在。
    /// 其它系统（Rewind、buff 等）可通过 GetComponent("name") 获取它。
    /// </summary>
    public void RegisterComponent(StringName name, Node component)
    {
        if (name == (StringName)default || component == null) return;
        _componentMap[name] = component;
    }

    /// <summary>
    /// 便捷静态调用，若全局实例已建立则将请求转给它。
    /// </summary>
    public static void Register(Node component, StringName name)
    {
        Instance?.RegisterComponent(name, component);
    }

    public Node GetComponent(StringName name) =>
        _componentMap.TryGetValue(name, out var comp) ? comp : null;

    public void BindComponentsParent(Node parent, bool forceRediscover = false)
    {
        if (parent == null) return;
        if (!forceRediscover && ComponentsParent == parent) return;
        ComponentsParent = parent;
        DiscoverComponents();
    }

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

        list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public void AddPropertyRule(StringName stateName, StringName target, StringName propertyName, Variant value, int priority = 0)
    {
        if (!_rules.TryGetValue(stateName, out var list))
        {
            list = new List<StateRule>();
            _rules[stateName] = list;
        }

        list.Add(new StateRule(target, StateAction.SetProperty, priority)
        {
            PropertyName = propertyName,
            PropertyValue = value,
        });

        list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public void AddMethodRule(StringName stateName, StringName target, StringName methodName, Godot.Collections.Array<Variant> args = null, int priority = 0, StringName revertMethodName = default, Godot.Collections.Array<Variant> revertArgs = null)
    {
        if (!_rules.TryGetValue(stateName, out var list))
        {
            list = new List<StateRule>();
            _rules[stateName] = list;
        }

        list.Add(new StateRule(target, StateAction.CallMethod, priority)
        {
            MethodName = methodName,
            MethodArgs = args ?? new Godot.Collections.Array<Variant>(),
            RevertMethodName = revertMethodName,
            RevertMethodArgs = revertArgs ?? new Godot.Collections.Array<Variant>(),
        });

        list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public void AddCustomRule(StringName stateName, StringName target, Action<Node> onApply, Action<Node> onRevert = null, int priority = 0)
    {
        if (!_rules.TryGetValue(stateName, out var list))
        {
            list = new List<StateRule>();
            _rules[stateName] = list;
        }

        list.Add(new StateRule(target, StateAction.Custom, priority)
        {
            CustomApply = onApply,
            CustomRevert = onRevert,
        });

        list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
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
        // 同时触发 C# event 与 Godot Signal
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
                TrySetGravityMode(comp, 1);
                break;
            case StateAction.NoGravity:
                TrySetGravityMode(comp, 2);
                break;
            case StateAction.SetProperty:
                if (rule.PropertyName != (StringName)default)
                {
                    string key = MakePropertyBackupKey(rule, rule.PropertyName);
                    if (!_propertyBackups.ContainsKey(key))
                        _propertyBackups[key] = comp.Get(rule.PropertyName);
                    comp.Set(rule.PropertyName, rule.PropertyValue);
                }
                break;
            case StateAction.CallMethod:
                CallIfExists(comp, rule.MethodName, rule.MethodArgs);
                break;
            case StateAction.Custom:
                rule.CustomApply?.Invoke(comp);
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
                    TrySetGravityMode(comp, 0);
                break;
            case StateAction.SetProperty:
                if (rule.PropertyName != (StringName)default)
                {
                    string key = MakePropertyBackupKey(rule, rule.PropertyName);
                    if (_propertyBackups.TryGetValue(key, out var oldValue))
                    {
                        comp.Set(rule.PropertyName, oldValue);
                        _propertyBackups.Remove(key);
                    }
                }
                break;
            case StateAction.CallMethod:
                if (rule.RevertMethodName != (StringName)default)
                    CallIfExists(comp, rule.RevertMethodName, rule.RevertMethodArgs);
                break;
            case StateAction.Custom:
                rule.CustomRevert?.Invoke(comp);
                break;
        }
    }

    private static void TrySetGravityMode(Node comp, int mode)
    {
        if (comp.HasMethod("set_mode"))
            comp.Call("set_mode", mode);
        else if (comp.HasMethod("SetMode"))
            comp.Call("SetMode", mode);
    }

    private static void CallIfExists(Node comp, StringName methodName, Godot.Collections.Array<Variant> args)
    {
        if (methodName == (StringName)default || !comp.HasMethod(methodName)) return;

        if (args == null || args.Count == 0)
        {
            comp.Call(methodName);
            return;
        }

        var invokeArgs = new Godot.Collections.Array();
        for (int i = 0; i < args.Count; i++) invokeArgs.Add(args[i]);
        comp.Callv(methodName, invokeArgs);
    }

    private static string MakePropertyBackupKey(StateRule rule, StringName propertyName)
    {
        return $"{rule.TargetComponent}::{propertyName}::{rule.Priority}";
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
