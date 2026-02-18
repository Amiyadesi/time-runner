using Godot;

namespace Components;

[GlobalClass]
public partial class EnemyComponent : CharacterComponent
{
    [Signal] public delegate void DiedEventHandler();
    [Signal] public delegate void ReplayStartedEventHandler();
    [Signal] public delegate void ReplayFinishedEventHandler();

    [ExportCategory("Replay Settings")]
    [Export] public CharacterBody2D PlayerTarget { get; set; }
    [Export] public bool AutoStart { get; set; }

    private Node _canyingComponent;
    private bool _isDead;

    private RecordComponent _recordComp;
    private ReplayComponent _replayComp;
    private InputComponent _inputComp;

    public override void _Ready()
    {
        base._Ready();

        _canyingComponent = GetNodeOrNull<Node>("%CanyingComponent");

        _inputComp = GetComponent<InputComponent>();
        if (_inputComp != null)
            _inputComp.Source = InputComponent.InputSource.AI;

        _recordComp = GetNodeOrNull<RecordComponent>("%RecordComponent");
        _replayComp = GetNodeOrNull<ReplayComponent>("%ReplayComponent");
        if (_recordComp != null && PlayerTarget != null)
            _recordComp.Target = PlayerTarget;

        if (_replayComp != null)
        {
            _replayComp.OnReplayStarted += () => EmitSignal(SignalName.ReplayStarted);
            _replayComp.OnReplayEnded += () => EmitSignal(SignalName.ReplayFinished);
            _replayComp.OnAboutToAppear += OnAboutToAppear;

            if (_canyingComponent != null)
            {
                _replayComp.OnActionDashStarted += OnDashStart;
                _replayComp.OnActionDashEnded += OnDashEnd;
            }
        }

        var health = GetNodeOrNull<Node>("%HealthComponent");
        if (health != null)
            health.Connect("died", new Callable(this, nameof(OnDied)));

        if (AutoStart)
            Start();
    }

    private void OnDashStart(Vector2 _direction)
    {
        _canyingComponent?.Call("set_enable", true);
    }

    private void OnDashEnd()
    {
        _canyingComponent?.Call("set_enable", false);
    }

    public void Start()
    {
        if (_recordComp.Target == null)
        {
            if (PlayerTarget != null) _recordComp.Target = PlayerTarget;
            else GD.PrintErr(" PlayerTarget is null");
        }
        _recordComp?.StartRecording();
    }

    private void OnAboutToAppear()
    {
        if (PlayerTarget != null)
            GlobalPosition = PlayerTarget.GlobalPosition;
    }

    public void Stop()
    {
        _recordComp?.StopRecording();
        if (_replayComp != null)
            _replayComp.Enabled = false;
    }

    private void OnDied()
    {
        if (_isDead) return;
        _isDead = true;
        Stop();
        Freeze();
        EmitSignal(SignalName.Died);
    }

    public void Die()
    {
        var health = GetNodeOrNull<Node>("%HealthComponent");
        if (health != null)
        {
            Variant max = health.Get("max_health");
            health.Call("damage", max);
        }
        else
        {
            OnDied();
        }
    }

    public Godot.Collections.Dictionary GetComponentData()
    {
        var data = GetAllComponentData();
        data["is_dead"] = _isDead;
        data["heading"] = Heading;
        data["velocity"] = Velocity;
        return data;
    }

    public Godot.Collections.Dictionary get_component_data() => GetComponentData();
}
