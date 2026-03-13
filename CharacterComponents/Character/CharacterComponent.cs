using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class CharacterComponent : CharacterBody2D
{
    [Signal] public delegate void HeadingChangedEventHandler(Vector2 newHeading);

    [ExportGroup("Physics Push")]
    [Export] public bool EnableRigidPush { get; set; } = true;
    [Export] public float RigidPushForce { get; set; } = 1800f;
    [Export] public float MaxRigidPushSpeed { get; set; } = 120f;

    private Node2D _body;
    private Node _components;
    private readonly Dictionary<string, Node> _componentCache = new();

    private bool _timeImmune;
    private float _locolTimeScale = 1.0f;
    [Export]
    public bool TimeImmune
    {
        get => _timeImmune;
        set
        {
            if (_timeImmune == value) return;
            _timeImmune = value;
            SyncTimeImmuneRegistration();
        }
    }

    public float LocolTimeScale
    {
        get => _locolTimeScale;
        set => _locolTimeScale = value;
    }

    private Vector2 _heading = Vector2.Right;
    public Vector2 Heading
    {
        get => _heading;
        set
        {
            if (_heading == value) return;
            _heading = value;
            EmitSignal(SignalName.HeadingChanged, _heading);
            UpdateBodyScale();
        }
    }

    public bool IsPaused { get; private set; }

    public override void _Ready()
    {
        _body = GetNodeOrNull<Node2D>("%Body");
        _components = GetNodeOrNull<Node>("%Components") ?? GetNodeOrNull<Node>("Components");
        BuffComponent buffComponent = GetComponent<BuffComponent>();
        if (buffComponent != null)
        {
            buffComponent.BuffAdded += OnBuffAdded;
            buffComponent.BuffRemoved += OnBuffRemoved;
        }
        BindStateCoordinatorContext();
        
    }

    private void OnBuffAdded(StringName info)
    {
        if (info == "TimeScale")
            LocolTimeScale = GetComponent<BuffComponent>().GetTimeScale();
    }

    private void OnBuffRemoved(StringName info)
    {
        if (info == "TimeScale")
            LocolTimeScale = 1.0f;
    }

    public override void _EnterTree()
    {
        SyncTimeImmuneRegistration();
    }

    public override void _ExitTree()
    {
        var buffComponent = GetComponent<BuffComponent>();
        if (buffComponent != null)
        {
            buffComponent.BuffAdded -= OnBuffAdded;
            buffComponent.BuffRemoved -= OnBuffRemoved;
        }

        var tc = GetTimeController();
        if (tc != null)
            tc.Include(this);
    }

    #region Component access

    public T GetComponent<T>() where T : Node
    {
        string key = typeof(T).FullName ?? typeof(T).Name;
        if (_componentCache.TryGetValue(key, out var cached) && IsInstanceValid(cached))
            return cached as T;

        // Lazily resolve _components so child components can call GetComponent during their own
        // _Ready(), which runs before CharacterComponent._Ready() in Godot's bottom-up ready order.
        _components ??= GetNodeOrNull<Node>("%Components") ?? GetNodeOrNull<Node>("Components");
        if (_components == null) return null;

        foreach (Node child in _components.GetChildren())
        {
            if (child is T typed)
            {
                _componentCache[key] = child;
                return typed;
            }
        }

        _componentCache.Remove(key);
        return null;
    }

    public Node GetComponentByName(StringName componentName)
    {
        return _components?.GetNodeOrNull(new NodePath(componentName));
    }

    public List<Node> GetAllComponents()
    {
        var result = new List<Node>();
        if (_components == null) return result;
        foreach (Node child in _components.GetChildren())
        {
            result.Add(child);
        }
        return result;
    }

    public Godot.Collections.Dictionary GetAllComponentData()
    {
        var data = new Godot.Collections.Dictionary();
        foreach (var comp in GetAllComponents())
            data[comp.Name] = GetComponentDataSafely(comp);
        return data;
    }

    #endregion

    #region Process driving

    public override void _Process(double delta)
    {
        float driveDelta = GetRealDelta((float)delta) * _locolTimeScale;
        foreach (var comp in GetAllComponents())
        {
            if (IsExternallyDriven(comp))
                CallTick(comp, driveDelta);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float driveDelta = GetRealDelta((float)delta) * _locolTimeScale;
        foreach (var comp in GetAllComponents())
        {
            if (IsExternallyDriven(comp))
                CallPhysicsTick(comp, driveDelta);
        }

        if (ShouldApplyTimeCompensation())
        {
            float factor = GetTimeController().GetCompensationFactor()/_locolTimeScale;
            Velocity *= factor;
            MoveAndSlide();
            PushRigidBodiesFromSlides();
            Velocity /= factor;
        }
        else
        {
            float factor = 1/_locolTimeScale;
            Velocity *= factor;
            MoveAndSlide();
            PushRigidBodiesFromSlides();
            Velocity /= factor;
        }

        AutoUpdateHeading();
    }

    private void PushRigidBodiesFromSlides()
    {
        if (!EnableRigidPush || Mathf.IsZeroApprox(RigidPushForce))
            return;

        int collisionCount = GetSlideCollisionCount();
        if (collisionCount <= 0)
            return;

        for (int i = 0; i < collisionCount; i++)
        {
            var collision = GetSlideCollision(i);
            if (collision == null)
                continue;

            if (collision.GetCollider() is not RigidBody2D rigid)
                continue;

            if (rigid.Freeze)
                continue;
            if (rigid.Sleeping)
                rigid.Sleeping = false;

            Vector2 normal = collision.GetNormal();
            Vector2 approach = -normal;
            if (Mathf.Abs(approach.X) < 0.1f)
                continue;

            float moveTowardX = Mathf.Sign(approach.X);
            float playerSpeedX = Velocity.X * moveTowardX;
            if (playerSpeedX <= 0f)
                continue;

            float targetSpeedX = Mathf.Min(Mathf.Abs(Velocity.X), MaxRigidPushSpeed) * moveTowardX;
            if ((targetSpeedX > 0f && rigid.LinearVelocity.X >= targetSpeedX) ||
                (targetSpeedX < 0f && rigid.LinearVelocity.X <= targetSpeedX))
                continue;

            rigid.ApplyCentralForce(new Vector2(moveTowardX * RigidPushForce, 0f));
        }
    }

    private static bool IsExternallyDriven(Node comp)
    {
        if (comp is CharacterComponentBase ccb)
            return !ccb.SelfDriven;

        Variant val = comp.Get("self_driven");
        if (val.VariantType != Variant.Type.Nil)
            return !val.AsBool();

        val = comp.Get("SelfDriven");
        if (val.VariantType != Variant.Type.Nil)
            return !val.AsBool();

        return false;
    }

    private static void CallPhysicsTick(Node comp, float delta)
    {
        if (comp is CharacterComponentBase ccb)
        {
            ccb.PhysicsTick(delta);
            return;
        }

        if (comp.HasMethod("physics_tick"))
            comp.Call("physics_tick", delta);
        else if (comp.HasMethod("PhysicsTick"))
            comp.Call("PhysicsTick", delta);
    }

    private static void CallTick(Node comp, float delta)
    {
        if (comp is CharacterComponentBase ccb)
        {
            ccb.Tick(delta);
            return;
        }

        if (comp.HasMethod("tick"))
            comp.Call("tick", delta);
        else if (comp.HasMethod("Tick"))
            comp.Call("Tick", delta);
    }

    private static Variant GetComponentDataSafely(Node comp)
    {
        if (comp is IComponentWithData provider)
            return provider.GetComponentData();
        if (comp.HasMethod("get_component_data"))
            return comp.Call("get_component_data");
        if (comp.HasMethod("GetComponentData"))
            return comp.Call("GetComponentData");
        return new Godot.Collections.Dictionary
        {
            ["name"] = comp.Name,
            ["type"] = comp.GetType().Name,
            ["warning"] = "component_has_no_data_method"
        };
    }

    protected virtual float GetRealDelta(float delta)
    {
        var tc = GetTimeController();
        if (TimeImmune && tc != null)
            return tc.GetRealDelta(delta);
        return delta;
    }

    

    private void AutoUpdateHeading()
    {
    // prefer actual player input when available; fallback to velocity for inertia
    Vector2 dir = Vector2.Zero;
    var inputComp = GetComponent<InputComponent>();
    if (inputComp != null)
        dir = inputComp.GetDirection();

    if (dir.X != 0)
    {
        Heading = dir.X > 0 ? Vector2.Right : Vector2.Left;
    }
    else if (Mathf.Abs(Velocity.X) > 1.0f)
    {
        Heading = Velocity.X > 0 ? Vector2.Right : Vector2.Left;
    }
    }
    private void UpdateBodyScale()
    {
        if (_body == null) return;
        _body.Scale = new Vector2(Heading == Vector2.Left ? -Mathf.Abs(_body.Scale.X) : Mathf.Abs(_body.Scale.X), _body.Scale.Y);
    }

    #endregion

    private void BindStateCoordinatorContext()
    {
        if (_components == null) return;
        StateCoordinator.Instance?.BindComponentsParent(_components);
    }

    #region Time controller

    private TimeController GetTimeController()
    {
        if (TimeController.Instance != null) return TimeController.Instance;
        var tree = GetTree();
        if (tree == null) return null;
        return tree.Root.GetNodeOrNull<TimeController>("TimeController");
    }

    private void SyncTimeImmuneRegistration()
    {
        if (!IsInsideTree()) return;
        var tc = GetTimeController();
        if (tc == null) return;
        if (TimeImmune)
            tc.Exclude(this);
        else
            tc.Include(this);
    }

    private bool ShouldApplyTimeCompensation()
    {
        if (!IsInsideTree()) return false;
        var tc = GetTimeController();
        return TimeImmune && tc != null && tc.EngineTimeScale > 0.0f;
    }

    #endregion

    #region Pause helpers

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        foreach (var comp in GetAllComponents())
            comp.Set("enabled", !paused);
    }

    public void Freeze()
    {
        Velocity = Vector2.Zero;
        SetPaused(true);
    }

    #endregion
}
