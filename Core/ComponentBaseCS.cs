using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 组件基类 C# 版 - 所有 C# 组件的根基类
/// 
/// 对应 GDScript 的 ComponentBase，提供：
///   1. Enabled 开关 + C# event EnabledChanged（零开销、类型安全）
///   2. ComponentReady() 初始化钩子（替代 _Ready 避免忘调 base）
///   3. GetComponentData() 自省接口（GDScript 可通过 get_component_data() 调用）
///   4. FindSibling&lt;T&gt;() / FindSiblings&lt;T&gt;() 泛型组件查找
///
/// C# event vs Godot [Signal]：
///   - 组件内部状态（如 EnabledChanged）→ C# event（零编排开销、编译期类型检查）
///   - 需要被 GDScript 监听的 → 保留 Godot [Signal] 或通过 EventBus 桥接
///   - 全局游戏事件 → GameEvents 静态类（自动桥接到 GDScript EventBus）
///
/// 跨语言兼容：
///   - _Set/_Get 重写提供 snake_case 属性别名（enabled）
///   - get_component_data() 方法别名保证 GDScript duck-typing 兼容
///   - GDScript 和 C# 代码都可以无感使用
/// </summary>
[GlobalClass]
public partial class ComponentBaseCS : Node
{
    #region 启用/禁用

    /// <summary>
    /// C# 事件 - 组件启用状态变化时触发
    /// 比 Godot Signal 更快（直接委托调用，不经过引擎中转）
    /// </summary>
    public event Action<bool> EnabledChanged;

    private bool _enabled = true;

    /// <summary>组件是否启用</summary>
    [Export]
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            EnabledChanged?.Invoke(_enabled);
            if (_enabled) OnEnable();
            else OnDisable();
        }
    }

    /// <summary>子类重写：启用时的回调</summary>
    protected virtual void OnEnable() { }

    /// <summary>子类重写：禁用时的回调</summary>
    protected virtual void OnDisable() { }

    #endregion

    #region 生命周期

    public override void _Ready()
    {
        ComponentReady();
    }

    /// <summary>
    /// 子类重写此方法进行初始化（替代 _Ready）
    /// 如果子类覆盖了 _Ready()，需手动调用 base._Ready() 或 ComponentReady()
    /// </summary>
    protected virtual void ComponentReady() { }

    #endregion

    #region 自省

    /// <summary>
    /// 获取组件自省数据 - 子类应重写并合并 base 数据
    /// C# 代码调用 GetComponentData()，GDScript 调用 get_component_data()
    /// </summary>
    public virtual Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = _enabled,
            ["type"] = GetType().Name,
        };
    }

    /// <summary>GDScript 兼容别名 - 使 HasMethod("get_component_data") 为 true</summary>
    public Godot.Collections.Dictionary get_component_data() => GetComponentData();

    #endregion

    #region 同级组件查找（泛型，类型安全）

    /// <summary>
    /// 查找同级第一个匹配类型的 C# 组件
    /// 搜索范围：Owner（或 Parent）的所有子节点，排除自身
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T FindSibling<T>() where T : Node
    {
        var root = Owner ?? GetParent();
        if (root == null) return null;

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = root.GetChild(i);
            if (child != this && child is T typed)
                return typed;
        }
        return null;
    }

    /// <summary>查找同级所有匹配类型的组件</summary>
    public List<T> FindSiblings<T>() where T : Node
    {
        var result = new List<T>();
        var root = Owner ?? GetParent();
        if (root == null) return result;

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = root.GetChild(i);
            if (child != this && child is T typed)
                result.Add(typed);
        }
        return result;
    }

    /// <summary>
    /// 按节点名查找同级组件（跨语言兼容 - 查找 GDScript 组件）
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Node FindSiblingByName(StringName nodeName)
    {
        var root = Owner ?? GetParent();
        return root?.GetNodeOrNull(new NodePath(nodeName));
    }

    /// <summary>
    /// 按节点名查找同级组件（不同于 FindSibling&lt;T&gt; 做的是类型查找，
    /// 这个方法搜索匹配类名字符串的节点，适用于查找未知类型的组件）
    /// </summary>
    public Node FindSiblingByClassName(string className)
    {
        var root = Owner ?? GetParent();
        if (root == null) return null;

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = root.GetChild(i);
            if (child != this && child.GetType().Name == className)
                return child;
        }
        return null;
    }

    #endregion

    #region 跨语言兼容（snake_case 属性别名）

    /// <summary>
    /// 处理 GDScript 的 snake_case 属性访问
    /// 例如：comp.enabled = false (GDScript) → Enabled = false (C#)
    /// </summary>
    public override bool _Set(StringName property, Variant value)
    {
        if (property == "enabled")
        {
            Enabled = value.AsBool();
            return true;
        }
        return base._Set(property, value);
    }

    /// <summary>处理 GDScript 的 snake_case 属性读取</summary>
    public override Variant _Get(StringName property)
    {
        if (property == "enabled")
            return Enabled;
        return default;
    }

    #endregion
}
