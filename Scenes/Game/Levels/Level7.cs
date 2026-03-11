using Godot;
using Components;

/// <summary>
/// Level 7 ── 异位同心（Separated Yet United）
///
/// 谜题设计：
///   两块压板分处不同高度——PlateA 在上层走廊（玩家可直接踩到），
///   PlateB 在下层区域（需要先跳下去录制路径）。
///   中间的 Door（OneShot）仅在两块压板【同时】被踩住时才打开。
///
/// 解题路径（引导玩家自发发现）：
///   ① 玩家探索，发现上层有门挡路，附近有 PlateA
///   ② 玩家跳到下层，发现 PlateB（录制走到 PlateB 的路径）
///   ③ 在 PlateB 附近回溯 → 回声重走下层路径，抵达并踩住 PlateB
///   ④ 玩家回溯落点回到上层 → 走向 PlateA 踩住
///   ⑤ PlateA（玩家）+ PlateB（回声）同时激活 → 门开 → 跑向终点
///
/// 核心教学：回声可以帮玩家"守住"自己无法分身的位置。
/// </summary>
public partial class Level7 : BaseLevel
{
    private DoorComponent _door;
    private Area2D        _plateA;
    private Area2D        _plateB;

    private bool _plateAActive;
    private bool _plateBActive;
    private bool _doorOpened;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _plateA = GetNodeOrNull<Area2D>("Mechanics/PlateA");
        _plateB = GetNodeOrNull<Area2D>("Mechanics/PlateB");

        if (_door   == null) { GD.PushWarning("[Level7] Door 节点未找到");   return; }
        if (_plateA == null) { GD.PushWarning("[Level7] PlateA 节点未找到"); return; }
        if (_plateB == null) { GD.PushWarning("[Level7] PlateB 节点未找到"); return; }

        _plateA.Connect("pressed_state_changed", Callable.From<bool>(OnPlateAChanged));
        _plateB.Connect("pressed_state_changed", Callable.From<bool>(OnPlateBChanged));
    }

    private void OnPlateAChanged(bool pressed)
    {
        _plateAActive = pressed;
        TryOpenDoor();
    }

    private void OnPlateBChanged(bool pressed)
    {
        _plateBActive = pressed;
        TryOpenDoor();
    }

    private void TryOpenDoor()
    {
        if (!_doorOpened && _plateAActive && _plateBActive)
        {
            _doorOpened = true;
            _door?.Open();
        }
    }

    public override void _Process(double delta) { }
}
