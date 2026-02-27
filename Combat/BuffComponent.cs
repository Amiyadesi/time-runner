using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// Buff 效果定义（C# struct 版，低 GC）
/// </summary>
public struct BuffEffectData
{
    public StringName Id;
    public string DisplayName;
    public BuffType Type;
    public float Value;
    public float Duration;
    public int MaxStacks;
    public bool RefreshOnStack;
    public bool IsDebuff;
    public StringName CustomKey;

    public enum BuffType : byte
    {
        SpeedMultiply, SpeedAdd, GravityMultiply, JumpMultiply,
        DamageMultiply, Invincible, Freeze, TimeScale, Custom
    }

    public static BuffEffectData Create(StringName id, BuffType type, float value, float duration, int maxStacks = 1)
    {
        return new BuffEffectData
        {
            Id = id, Type = type, Value = value,
            Duration = duration, MaxStacks = maxStacks,
            RefreshOnStack = true, CustomKey = ""
        };
    }
}

/// <summary>
/// Buff 管理组件 C# 版 - 高性能 Buff/Debuff 管理
/// </summary>
public partial class BuffComponent : CharacterComponentBase
{
    public event System.Action<StringName> BuffAdded;
    public event System.Action<StringName> BuffRemoved;
    public event System.Action<StringName, int> BuffStacked;
    public event System.Action BuffsChanged;

    private struct ActiveBuff
    {
        public BuffEffectData Effect;
        public float RemainingTime;
        public int CurrentStacks;
        public bool IsPermanent;
    }

    private readonly Dictionary<StringName, ActiveBuff> _activeBuffs = new();
    private readonly List<StringName> _expiredBuffer = new();
    private bool _cacheDirty = true;

    // Cached aggregated values
    private float _speedMultiply = 1f, _speedAdd, _gravityMultiply = 1f;
    private float _jumpMultiply = 1f, _damageMultiply = 1f, _timeScale = 1f;
    private bool _isInvincible, _isFrozen;
    private readonly Dictionary<StringName, float> _customValues = new();

    public override void _Process(double delta) => TickBuffs((float)delta);

    #region Add / Remove

    public void AddBuff(BuffEffectData effect)
    {
        GD.Print("add buff");
        if (effect.Id == "") return;

        if (_activeBuffs.TryGetValue(effect.Id, out var existing))
        {
            if (existing.CurrentStacks < effect.MaxStacks)
            {
                existing.CurrentStacks++;
                BuffStacked?.Invoke(effect.Id, existing.CurrentStacks);
            }
            if (effect.RefreshOnStack)
                existing.RemainingTime = effect.Duration;
            _activeBuffs[effect.Id] = existing;
            MarkDirty();
            return;
        }

        _activeBuffs[effect.Id] = new ActiveBuff
        {
            Effect = effect,
            RemainingTime = effect.Duration,
            CurrentStacks = 1,
            IsPermanent = effect.Duration < 0
        };
        MarkDirty();
        BuffAdded?.Invoke(effect.Id);
    }

    public void RemoveBuff(StringName id)
    {
        if (!_activeBuffs.Remove(id)) return;
        MarkDirty();
        BuffRemoved?.Invoke(id);
    }

    public void ClearAll()
    {
        var ids = new List<StringName>(_activeBuffs.Keys);
        _activeBuffs.Clear();
        MarkDirty();
        foreach (var id in ids)
            BuffRemoved?.Invoke(id);
    }

    #endregion

    #region Query

    public float GetSpeedMultiplier() { EnsureCache(); return _speedMultiply; }
    public float GetSpeedAdd() { EnsureCache(); return _speedAdd; }
    public float GetGravityMultiplier() { EnsureCache(); return _gravityMultiply; }
    public float GetJumpMultiplier() { EnsureCache(); return _jumpMultiply; }
    public float GetDamageMultiplier() { EnsureCache(); return _damageMultiply; }
    public float GetTimeScale() { EnsureCache(); return _timeScale; }
    public bool IsInvincible() { EnsureCache(); return _isInvincible; }
    public bool IsFrozen() { EnsureCache(); return _isFrozen; }
    public bool HasBuff(StringName id) => _activeBuffs.ContainsKey(id);

    #endregion

    #region Internal

    private void TickBuffs(float delta)
    {
        _expiredBuffer.Clear();
        // Use a copy of keys to allow modification during iteration
        var keys = new List<StringName>(_activeBuffs.Keys);
        foreach (var id in keys)
        {
            var buff = _activeBuffs[id];
            if (buff.IsPermanent) continue;
            buff.RemainingTime -= delta;
            _activeBuffs[id] = buff;
            if (buff.RemainingTime <= 0f)
                _expiredBuffer.Add(id);
        }
        foreach (var id in _expiredBuffer)
            RemoveBuff(id);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MarkDirty()
    {
        _cacheDirty = true;
        RecalculateCache();
        _cacheDirty = false;
        BuffsChanged?.Invoke();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureCache()
    {
        if (!_cacheDirty) return;
        RecalculateCache();
        _cacheDirty = false;
    }

    private void RecalculateCache()
    {
        _speedMultiply = 1f; _speedAdd = 0f; _gravityMultiply = 1f;
        _jumpMultiply = 1f; _damageMultiply = 1f; _timeScale = 1f;
        _isInvincible = false; _isFrozen = false;
        _customValues.Clear();

        foreach (var (_, active) in _activeBuffs)
        {
            var eff = active.Effect;
            int stacks = active.CurrentStacks;

            switch (eff.Type)
            {
                case BuffEffectData.BuffType.SpeedMultiply:
                    for (int i = 0; i < stacks; i++) _speedMultiply *= eff.Value;
                    break;
                case BuffEffectData.BuffType.SpeedAdd:
                    _speedAdd += eff.Value * stacks;
                    break;
                case BuffEffectData.BuffType.GravityMultiply:
                    for (int i = 0; i < stacks; i++) _gravityMultiply *= eff.Value;
                    break;
                case BuffEffectData.BuffType.JumpMultiply:
                    for (int i = 0; i < stacks; i++) _jumpMultiply *= eff.Value;
                    break;
                case BuffEffectData.BuffType.DamageMultiply:
                    for (int i = 0; i < stacks; i++) _damageMultiply *= eff.Value;
                    break;
                case BuffEffectData.BuffType.Invincible:
                    _isInvincible = true;
                    break;
                case BuffEffectData.BuffType.Freeze:
                    _isFrozen = true;
                    break;
                case BuffEffectData.BuffType.TimeScale:
                    _timeScale = MathF.Min(_timeScale, eff.Value);
                    break;
                case BuffEffectData.BuffType.Custom:
                    if (eff.CustomKey != "")
                    {
                        _customValues.TryGetValue(eff.CustomKey, out float prev);
                        _customValues[eff.CustomKey] = prev + eff.Value * stacks;
                    }
                    break;
            }
        }

        ApplyBuffsToComponents();
    }

    private void ApplyBuffsToComponents()
    {
        if (Character == null) return;

        var move = Character.GetComponent<MoveComponent>();
        if (move != null)
        {
            float baseSpeed = move.BaseSpeed;
            float speedMultiplier = move.SpeedMultiplier * _speedMultiply;
            float speedAdd = _speedAdd;
            move.Speed = baseSpeed * speedMultiplier + speedAdd;
            
        }

        var jump = Character.GetComponent<JumpComponent>();
        if (jump != null)
        {
            jump.MinJumpSpeed = jump.BaseMinJumpSpeed * _jumpMultiply;
            jump.MaxJumpSpeed = jump.BaseMaxJumpSpeed * _jumpMultiply;
        }

        var dash = Character.GetComponent<DashComponent>();
        if (dash != null)
        {
            dash.DashSpeed = dash.BaseDashSpeed * _speedMultiply;
        }

        var gravity = Character.GetComponent<GravityComponent>();
        if (gravity != null)
        {
            gravity.GravityForce = gravity.BaseGravityForce * _gravityMultiply;
        }
    }

    #endregion
}
