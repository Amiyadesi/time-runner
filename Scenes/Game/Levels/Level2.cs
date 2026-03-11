using Godot;
using Components;

/// <summary>
/// Level 2 ── 双手门（Dual Presence Door）
///
/// 谜题设计：
///   两块压板 A（左，靠近出生点）和 B（右，靠近终点）必须【同时】被踩住，
///   中间的 Door（RequiredCount=2）才开门。
///
/// 解题路径（引导玩家自发发现）：
///   ① 向右走到 PlateB，踩住（录制这段路径）
///   ② 在 B 附近回溯 → 回声从起点重走向 PlateB 停住
///   ③ 玩家回溯落点在 PlateA 附近 → 站上 PlateA
///   ④ PlateA + PlateB 同时有实体 → 门开 → 冲过门到达终点
/// </summary>
public partial class Level2 : BaseLevel
{
    private DoorComponent    _door;
    private CameraComponent _c;
    private Area2D           _plateA;
    private Area2D           _plateB;
    private bool _plateAActive;
    private bool _plateBActive;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _plateA = GetNodeOrNull<Area2D>("Mechanics/PlateA");
        _plateB = GetNodeOrNull<Area2D>("Mechanics/PlateB");
        _c     = GetNodeOrNull<CameraComponent>("CameraComponent");
        
        if (_door == null)   { GD.PushWarning("[Level2] Door 节点未找到");   return; }
        if (_plateA == null) { GD.PushWarning("[Level2] PlateA 节点未找到"); return; }
        if (_plateB == null) { GD.PushWarning("[Level2] PlateB 节点未找到"); return; }
        if (_c != null)
            _c.Target = Player;
        _door.RequiredCount = 2;
        // 用压板「按下状态变化」接入门计数，避免玩家+回声同时站在同一压板导致重复计数
        _plateA.Connect("pressed_state_changed", Callable.From<bool>(OnPlateAStateChanged));
        _plateB.Connect("pressed_state_changed", Callable.From<bool>(OnPlateBStateChanged));

        // 相机跟随玩家
    }

    private void OnPlateAStateChanged(bool pressed)
    {
        if (_door == null || _plateAActive == pressed) return;
        _plateAActive = pressed;
        if (pressed) _door.OnTriggerEntered(_plateA);
        else _door.OnTriggerExited(_plateA);
    }

    private void OnPlateBStateChanged(bool pressed)
    {
        if (_door == null || _plateBActive == pressed) return;
        _plateBActive = pressed;
        if (pressed) _door.OnTriggerEntered(_plateB);
        else _door.OnTriggerExited(_plateB);
    }

    public override void _Process(double delta) { }
}
