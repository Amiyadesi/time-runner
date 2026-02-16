using Godot;
using System;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 角色组件基类 C# 版 - 所有角色能力 C# 组件的基类
/// 
/// 对应 GDScript 的 CharacterComponentBase，额外提供：
///   - Character 自动绑定（CharacterBody2D）
///   - SelfDriven 双驱动模式
///   - PhysicsTick / Tick 外部驱动接口
///   - FindComponent&lt;T&gt;() 在 Components 容器中查找
///
/// 驱动模式：
///   SelfDriven = true  → 内部 _Process/_PhysicsProcess 自动运行（默认，适合独立测试）
///   SelfDriven = false → 关闭内部 Process，由 Character 统一调用 PhysicsTick/Tick
///                         Character 可传入补偿 delta（如时间免疫的玩家）
///
/// 跨语言兼容：
///   GDScript character.gd 通过 duck-typing 驱动 C# 组件：
///     comp.self_driven  → _Get("self_driven") → SelfDriven
///     comp.physics_tick(delta) → physics_tick(delta) → PhysicsTick(delta)
///     comp.tick(delta)  → tick(delta) → Tick(delta)
///     comp.get_component_data() → GetComponentData()
/// </summary>
[GlobalClass]
public partial class CharacterComponentBaseCS : ComponentBaseCS
{
    /// <summary>组件绑定的角色</summary>
    public CharacterBody2D Character { get; private set; }

    /// <summary>
    /// 是否自驱动
    /// true = 内部 _Process/_PhysicsProcess 自动运行
    /// false = 由 Character 统一调用 PhysicsTick/Tick
    /// </summary>
    [Export] public bool SelfDriven { get; set; } = true;

    #region 生命周期

    protected sealed override void ComponentReady()
    {
        AutoBindCharacter();

        if (!SelfDriven)
        {
            SetProcess(false);
            SetPhysicsProcess(false);
        }

        CharacterComponentReady();
    }

    /// <summary>
    /// 子类重写此方法初始化（替代 ComponentReady）
    /// 在 Character 绑定完成后调用，可安全使用 Character 引用
    /// </summary>
    protected virtual void CharacterComponentReady() { }

    /// <summary>自动绑定角色引用</summary>
    private void AutoBindCharacter()
    {
        if (Owner is CharacterBody2D cb)
            Character = cb;
        else if (GetParent() is CharacterBody2D parent)
            Character = parent;
        else
            GD.PushWarning($"[{GetType().Name}] CharacterBody2D not found, component may not work correctly");
    }

    #endregion

    #region 外部驱动接口

    /// <summary>
    /// 物理帧驱动 - 子类重写
    /// 当 SelfDriven=false 时，由 Character 统一调用，可传入补偿 delta
    /// </summary>
    public virtual void PhysicsTick(float delta) { }

    /// <summary>帧驱动 - 子类重写</summary>
    public virtual void Tick(float delta) { }

    #endregion

    #region 组件查找

    /// <summary>
    /// 查找同角色下的 C# 组件（类型安全）
    /// 搜索 GetParent() 的所有子节点（通常是 Components 容器）
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T FindComponent<T>() where T : Node
    {
        var parent = GetParent();
        if (parent == null) return null;

        int count = parent.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (parent.GetChild(i) is T typed)
                return typed;
        }
        return null;
    }

    /// <summary>
    /// 按名称查找同级组件（跨语言 - 查找 GDScript 组件）
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Node FindComponentByName(string name)
    {
        return GetParent()?.GetNodeOrNull(new NodePath(name));
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        var data = base.GetComponentData();
        data["self_driven"] = SelfDriven;
        data["has_character"] = Character != null;
        return data;
    }

    #endregion

    #region 跨语言兼容（GDScript snake_case 别名）

    // ---- 方法别名 ----
    // GDScript character.gd 调用 comp.physics_tick(delta) 和 comp.tick(delta)
    // 需要有对应的 snake_case 方法名

    /// <summary>GDScript 别名: comp.physics_tick(delta)</summary>
    public void physics_tick(float delta) => PhysicsTick(delta);

    /// <summary>GDScript 别名: comp.tick(delta)</summary>
    public void tick(float delta) => Tick(delta);

    // ---- 属性别名（通过 _Set/_Get 重写） ----

    public override bool _Set(StringName property, Variant value)
    {
        if (property == "self_driven")
        {
            SelfDriven = value.AsBool();
            return true;
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        if (property == "self_driven")
            return SelfDriven;
        return base._Get(property);
    }

    #endregion
}
