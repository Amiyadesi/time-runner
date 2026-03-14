using Godot;
using Components;
using Systems.Connection;


public partial class Level4 : BaseLevel
{
    private DoorComponent     _door;
    private ConnectionSensor  _sensor;

    public override void _Ready()
    {
        base._Ready();
        
        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");

        if (_door   == null) { GD.PushWarning("[Level5] Door 未找到");            return; }
        if (_sensor == null) { GD.PushWarning("[Level5] ConnectionSensor 未找到"); return; }

        // 感应器激活 → 开门；失活 → 关门
        _sensor.Activated   += OnSensorActivated;
    }
    
    private void OnSensorActivated()
    {
        _door?.Open();
    }

}
