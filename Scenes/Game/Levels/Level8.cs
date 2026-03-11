using Godot;
using Components;
using Systems.Connection;

/// <summary>
/// Level 8 ── 借光（Borrowed Light）
///
/// 谜题设计：
///   出口在下层右侧，被一扇门（OneShot）挡住。
///   门必须在【连接感应器被激活】AND【PlateA 被踩住】同时满足时才打开。
///
///   连接感应器位于玩家与回声之间的连线上：
///   当玩家站在 PlateA（(120,97) 上层左侧）而回声停在下层右侧 (435,295) 时，
///   连接光束在 x=275 处经过 y≈194，恰好穿过位于 (275,191) 的感应器（感应区域 60×80）。
///   两个条件同时成立 → 门开。
///
/// 解题路径：
///   ① 玩家走到下层右侧目标区域（录制路径）
///   ② 回溯 → 回声重走路径，停在下层右侧
///   ③ 玩家回溯落点回到上层 → 走向 PlateA 踩住
///   ④ 玩家（PlateA）↔ 回声（下层右）的连接光束穿过感应器 → 两个条件同时成立
///   ⑤ 门开（OneShot，永久打开）→ 玩家跳到下层，走过门，到达终点
///
/// 核心教学：
///   光束的方向取决于玩家与回声的相对位置，找到"正确站位"是关键。
///   本关引入"压板 + 感应器"的复合触发机制。
/// </summary>
public partial class Level8 : BaseLevel
{
    private DoorComponent    _door;
    private ConnectionSensor _sensor;
    private Area2D           _plateA;

    private bool _plateActive;
    private bool _sensorActive;
    private bool _doorOpened;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");
        _plateA = GetNodeOrNull<Area2D>("Mechanics/PlateA");

        if (_door   == null) { GD.PushWarning("[Level8] Door 节点未找到");             return; }
        if (_sensor == null) { GD.PushWarning("[Level8] ConnectionSensor 节点未找到"); return; }
        if (_plateA == null) { GD.PushWarning("[Level8] PlateA 节点未找到");           return; }

        _sensor.Activated   += OnSensorActivated;
        _sensor.Deactivated += OnSensorDeactivated;
        _plateA.Connect("pressed_state_changed", Callable.From<bool>(OnPlateAChanged));
    }

    private void OnSensorActivated()
    {
        _sensorActive = true;
        TryOpenDoor();
    }

    private void OnSensorDeactivated()
    {
        _sensorActive = false;
    }

    private void OnPlateAChanged(bool pressed)
    {
        _plateActive = pressed;
        TryOpenDoor();
    }

    private void TryOpenDoor()
    {
        if (!_doorOpened && _plateActive && _sensorActive)
        {
            _doorOpened = true;
            _door?.Open();
        }
    }

    public override void _Process(double delta) { }
}
