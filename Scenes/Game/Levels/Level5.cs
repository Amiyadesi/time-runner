using Godot;
using Components;
using Systems.Connection;

/// <summary>
/// Level 5 ── 第一道光（First Light）
///
/// 谜题设计：
///   上层走廊从左延伸到右侧，右端有一道门（门后是终点★）。
///   左侧有一处缺口，可以跳下到下层左侧平台。
///   门旁边有一个连接感应器（◇），光束经过时门才打开。
///
/// 解题路径：
///   ① 玩家发现门无法直接打开，向左跳下缺口，到达下层平台（录制路径）
///   ② 回溯 → 回声停在下层左侧；玩家回到上层走廊
///   ③ 玩家站到右侧（门附近），此时 玩家（右上）↔ 回声（左下）的连接光束
///      斜穿过感应器 → 门自动打开
///   ④ 玩家走过门 → ★
///
/// 核心教学：
///   光束不只是视觉装饰——两人的站位决定光束角度，
///   找到正确站位让光束穿过感应器是本关的核心谜题。
/// </summary>
public partial class Level5 : BaseLevel
{
    private DoorComponent     _door;
    private ConnectionSensor  _sensor;
    private ConnectionBeam    _beam;

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");
        _beam   = GetNodeOrNull<ConnectionBeam>("ConnectionBeam");

        if (_door   == null) { GD.PushWarning("[Level5] Door 未找到");            return; }
        if (_sensor == null) { GD.PushWarning("[Level5] ConnectionSensor 未找到"); return; }
        if (_beam   == null) { GD.PushWarning("[Level5] ConnectionBeam 未找到");   return; }

        // 感应器激活 → 开门；失活 → 关门
        _sensor.Activated   += OnSensorActivated;
        _sensor.Deactivated += OnSensorDeactivated;

    }

    private void OnSensorActivated()
    {
        _door?.Open();
    }

    private void OnSensorDeactivated()
    {
        // 若玩家已经通过，不再关门（防止 _isGameOver 后仍触发）
        if (!_isGameOver)
            _door?.Close();
    }

    public override void _Process(double delta) { }
}
