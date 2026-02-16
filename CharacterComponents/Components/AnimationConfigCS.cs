using Godot;

namespace Components;

/// <summary>
/// 动画配置资源 C# 版 - 定义逻辑动画名到实际动画名的映射
/// 
/// 不同角色可使用不同的 AnimationConfigCS，实现相同逻辑、不同动画名
/// 在编辑器中创建 .tres 资源并填写动画名映射
/// </summary>
[GlobalClass]
public partial class AnimationConfigCS : Resource
{
    #region 基础

    [ExportGroup("基础")]
    [Export] public StringName Idle { get; set; } = "idle";
    [Export] public StringName Move { get; set; } = "run";

    #endregion

    #region 跳跃

    [ExportGroup("跳跃")]
    [Export] public StringName JumpStart { get; set; } = "jump_start";
    [Export] public StringName JumpRise { get; set; } = "jump_rise";
    [Export] public StringName JumpApex { get; set; } = "jump_apex";
    [Export] public StringName Fall { get; set; } = "fall";
    [Export] public StringName Land { get; set; } = "land";

    #endregion

    #region 冲刺

    [ExportGroup("冲刺")]
    [Export] public StringName DashBegin { get; set; } = "dash_begin";
    [Export] public StringName Dash { get; set; } = "dash";
    [Export] public StringName DashEnd { get; set; } = "dash_end";
    [Export] public StringName DashUp { get; set; } = "";
    [Export] public StringName DashDown { get; set; } = "";

    #endregion

    #region 滑墙

    [ExportGroup("滑墙")]
    [Export] public StringName WallSlide { get; set; } = "wall_slide";
    [Export] public StringName WallJump { get; set; } = "wall_jump";

    #endregion

    #region 受击

    [ExportGroup("受击")]
    [Export] public StringName Hit { get; set; } = "hit";
    [Export] public StringName Death { get; set; } = "death";

    #endregion

    #region 工具方法

    /// <summary>获取冲刺方向对应的动画名</summary>
    public StringName GetDashAnim(Vector2 direction)
    {
        if (direction.Y < -0.5f && !string.IsNullOrEmpty(DashUp))
            return DashUp;
        if (direction.Y > 0.5f && !string.IsNullOrEmpty(DashDown))
            return DashDown;
        return Dash;
    }

    /// <summary>检查动画名是否已配置（非空）</summary>
    public bool HasAnim(StringName animName)
    {
        return animName != null && (string)animName != "" && (string)animName != "<empty>";
    }

    #endregion
}
