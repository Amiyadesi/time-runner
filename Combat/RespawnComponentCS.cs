using Godot;
using System.Runtime.CompilerServices;

/// <summary>
/// 重生组件 C# 版 —— 死亡→等待→传送→恢复的完整流程
/// </summary>
[GlobalClass]
public partial class RespawnComponentCS : Node
{
    [Signal] public delegate void RespawnStartedEventHandler();
    [Signal] public delegate void RespawnCompletedEventHandler();
    [Signal] public delegate void DeathCountChangedEventHandler(int count);

    [Export] public float RespawnDelay { get; set; } = 0.8f;
    [Export] public float InvincibilityDuration { get; set; } = 1.5f;
    [Export] public bool AutoConnect { get; set; } = true;
    [Export] public Vector2 DefaultRespawnPosition { get; set; }

    public int DeathCount { get; private set; }
    public bool IsRespawning { get; private set; }

    private CharacterBody2D _character;
    private Node _healthComp;

    public override void _Ready()
    {
        if (Owner is CharacterBody2D cb) _character = cb;
        else if (GetParent() is CharacterBody2D p) _character = p;

        if (_character == null)
        {
            GD.PushWarning("[RespawnComponentCS] CharacterBody2D not found");
            return;
        }

        if (DefaultRespawnPosition == Vector2.Zero)
            DefaultRespawnPosition = _character.GlobalPosition;

        if (AutoConnect)
            CallDeferred(nameof(ConnectDeferred));
    }

    private void ConnectDeferred()
    {
        foreach (var child in _character.GetChildren())
        {
            if (child.HasSignal("died") && child.GetType().Name.Contains("Health"))
            {
                _healthComp = child;
                child.Connect("died", new Callable(this, nameof(OnDied)));
                break;
            }
        }
    }

    public void TriggerDeath() => OnDied();

    private async void OnDied()
    {
        if (IsRespawning) return;
        IsRespawning = true;
        DeathCount++;
        EmitSignal(SignalName.DeathCountChanged, DeathCount);

        // 通知 EventBus
        var eb = GetNodeOrNull("/root/EventBus");
        if (eb != null)
            eb.EmitSignal("player_died", new Godot.Collections.Dictionary
            {
                ["position"] = _character.GlobalPosition,
                ["death_count"] = DeathCount
            });

        // 1. 禁用角色
        SetCharacterEnabled(false);

        // 2. 等待
        await ToSignal(GetTree().CreateTimer(RespawnDelay), SceneTreeTimer.SignalName.Timeout);

        // 3. 传送
        TeleportToRespawn();

        // 4. 恢复
        RestoreCharacter();
        SetCharacterEnabled(true);

        IsRespawning = false;
        EmitSignal(SignalName.RespawnCompleted);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Vector2 GetRespawnPosition()
    {
        // 尝试获取 GDScript CheckpointComponent 的 respawn_position
        var checkpointScript = GD.Load<Script>("res://Systems/Checkpoint/checkpoint_component.gd");
        if (checkpointScript != null)
        {
            var pos = checkpointScript.Get("respawn_position");
            if (pos.VariantType == Variant.Type.Vector2)
            {
                var v = pos.AsVector2();
                if (v != Vector2.Zero) return v;
            }
        }
        return DefaultRespawnPosition;
    }

    private void TeleportToRespawn()
    {
        _character.GlobalPosition = GetRespawnPosition();
        _character.Velocity = Vector2.Zero;
    }

    private void SetCharacterEnabled(bool value)
    {
        foreach (var child in _character.GetChildren())
        {
            if (child == this) continue;
            if (child.HasMethod("set") && child.Get("enabled").VariantType == Variant.Type.Bool)
                child.Set("enabled", value);
        }
    }

    private void RestoreCharacter()
    {
        if (_healthComp != null)
        {
            var maxHp = _healthComp.Get("max_health");
            if (maxHp.VariantType != Variant.Type.Nil)
            {
                _healthComp.Set("current_health", maxHp.AsDouble());
                _healthComp.Call("health_changed", 1.0f);
            }
        }
    }

    public void ResetDeathCount()
    {
        DeathCount = 0;
        EmitSignal(SignalName.DeathCountChanged, 0);
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["death_count"] = DeathCount,
        ["is_respawning"] = IsRespawning,
        ["respawn_delay"] = RespawnDelay,
    };
}
