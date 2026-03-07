using Godot;
using Components;

/// <summary>
/// Level 3 ── 抢先一步（Ahead of Time）
///
/// 谜题设计：
///   上层平台分为左右两段，中间有门挡住通道。
///   上层左侧有一个缺口，可跳下到下层走廊。
///   下层走廊尽头有一块压板，踩下后门会打开（AutoClose=5s）。
///   从压板跑回门口耗时 > 5s → 单人无法完成。
///
/// 解题路径：
///   ① 从上层左侧跳下缺口到下层走廊，走到压板踩住（录制路径）
///   ② 回溯 → 回声重走下层到达压板
///   ③ 玩家在上层直接走向门口等待
///   ④ 回声到达压板 → 门开 5s → 玩家通过 → ★
///
/// 核心教学：回声负责耗时任务，玩家利用时间差走捷径。
/// </summary>
public partial class Level3 : BaseLevel
{
    private DoorComponent _door;
    private Area2D        _plate;
    private CameraComponent _camera;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _plate  = GetNodeOrNull<Area2D>("Mechanics/Plate");
        _camera = GetNodeOrNull<CameraComponent>("CameraComponent");

        if (_door == null)  { GD.PushWarning("[Level3] Door 节点未找到");  return; }
        if (_plate == null) { GD.PushWarning("[Level3] Plate 节点未找到"); return; }

        // 压板按下 → 开门（RequiredCount=0，由 AutoClose 自动关门）
        _plate.Connect("pressed_state_changed", Callable.From<bool>(OnPlateStateChanged));

        if (_camera != null && Player != null)
            _camera.Target = Player;
    }

    private void OnPlateStateChanged(bool pressed)
    {
        if (_door == null) return;
        if (pressed)
            _door.Open();
        // 不调用 Close()，由 AutoClose 定时关门
    }

    public override void _Process(double delta) { }
}
