using Godot;
using Components;
using Systems.Connection;


public partial class Level8 : BaseLevel
{
    private DoorComponent    _door;
    [Export] private Godot.Collections.Array<ConnectionSensor> _sensor_array;
    

    public override void _Ready()
    {
        base._Ready();

        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");

        foreach (var sensor in _sensor_array)
        {
            
            sensor.Activated   += _door.OnTriggerEntered;
            sensor.Deactivated += _door.OnTriggerExited;
        }
    }

}
