using Godot;
using Components;
using Systems.Connection;


public partial class Level6 : BaseLevel
{
    private DoorComponent     _door;
    private DoorComponent     _door2;
    private ConnectionSensor  _sensor;
    

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _door2 = GetNodeOrNull<DoorComponent>("Mechanics/Door2");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");

        if (_door   == null) { GD.PushWarning("[Level5] Door 未找到");            return; }
        if (_sensor == null) { GD.PushWarning("[Level5] ConnectionSensor 未找到"); return; }

        // 感应器激活 → 开门；失活 → 关门
        _sensor.Activated   += OnSensorActivated;
        _sensor.Deactivated += OnSensorDeactivated;

    }

    private void OnSensorActivated()
    {
        _door?.Open();
        _door2?.Open();
    }

    private void OnSensorDeactivated()
    {
        // 若玩家已经通过，不再关门（防止 _isGameOver 后仍触发）
        if (!_isGameOver)
        {
            _door?.Close();
            _door2?.Close();
        }
    }

}
