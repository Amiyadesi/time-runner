using Godot;
using Components;
using Systems.Connection;

/// <summary>
/// Level 9 ── 三重奏（Triple Convergence）
///
/// 谜题设计：
///   这是最终关卡，融合前几关的所有机制：
///     - PlateA（玩家踩）
///     - PlateB（回声踩）
///     - ConnectionSensor（连接光束穿越感应器）
///   三个条件必须【同时】满足，才能打开出口的门（AutoClose=8s）。
///
///   当玩家站在 PlateA（(120,97) 上层左）、回声站在 PlateB（(435,295) 下层右）时，
///   连接光束在 x=275 处经过 y≈194，恰好穿过位于 (275,191) 的感应器（感应区域 60×80）。
///   三个条件同时成立 → 门开（8秒自动关闭）→ 玩家必须迅速跑向右侧出口。
///
/// 解题路径：
///   ① 玩家走到下层右侧 PlateB（录制路径，在压板上停留数秒）
///   ② 回溯 → 回声重走路径，到达并踩住 PlateB（下层右侧）
///   ③ 玩家回到上层 → 走向 PlateA 踩住
///   ④ PlateA（玩家，上层左）+ PlateB（回声，下层右）→ 光束穿过中间感应器
///   ⑤ 三条件同时满足 → 门打开（8s 后自动关闭！）
///   ⑥ 玩家立即向右冲刺，在门关闭前通过 → 到达终点 ★
///
/// 核心教学：
///   时间窗口是有限的——条件成立的瞬间就是行动的时机。
///   玩家需要预判门开后的路线，提前准备好冲刺方向。
/// </summary>
public partial class Level9 : BaseLevel
{
    private DoorComponent    _door;
    private ConnectionSensor _sensor;
    private Area2D           _plateA;
    private Area2D           _plateB;

    private bool _plateAActive;
    private bool _plateBActive;
    private bool _sensorActive;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");
        _plateA = GetNodeOrNull<Area2D>("Mechanics/PlateA");
        _plateB = GetNodeOrNull<Area2D>("Mechanics/PlateB");

        if (_door   == null) { GD.PushWarning("[Level9] Door 节点未找到");             return; }
        if (_sensor == null) { GD.PushWarning("[Level9] ConnectionSensor 节点未找到"); return; }
        if (_plateA == null) { GD.PushWarning("[Level9] PlateA 节点未找到");           return; }
        if (_plateB == null) { GD.PushWarning("[Level9] PlateB 节点未找到");           return; }

        _sensor.Activated   += OnSensorActivated;
        _sensor.Deactivated += OnSensorDeactivated;
        _plateA.Connect("pressed_state_changed", Callable.From<bool>(OnPlateAChanged));
        _plateB.Connect("pressed_state_changed", Callable.From<bool>(OnPlateBChanged));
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
        if (_plateAActive && _plateBActive && _sensorActive)
            _door?.Open();
    }

    public override void _Process(double delta) { }
}
