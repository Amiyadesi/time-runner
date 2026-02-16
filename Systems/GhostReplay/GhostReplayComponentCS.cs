using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

/// <summary>
/// 幽灵回放组件 C# 版 —— 高性能录制与回放
/// 
/// 为什么 C# 适合？
///   一局 3 分钟关卡，20fps 录制 = 3600 帧
///   struct 数组 vs RefCounted 数组，内存差距约 5-10 倍
///   Lerp 插值每帧都算，AggressiveInlining 减少调用开销
/// </summary>
[GlobalClass]
public partial class GhostReplayComponentCS : Node2D
{
    [Signal] public delegate void RecordingStartedEventHandler();
    [Signal] public delegate void RecordingStoppedEventHandler(int frameCount);
    [Signal] public delegate void PlaybackStartedEventHandler();
    [Signal] public delegate void PlaybackFinishedEventHandler();

    [Export] public int RecordFps { get; set; } = 20;
    [Export(PropertyHint.Range, "0,1,0.01")] public float GhostAlpha { get; set; } = 0.35f;
    [Export] public Color GhostColor { get; set; } = new(0.5f, 0.8f, 1f, 0.35f);
    [Export] public bool LoopPlayback { get; set; } = false;
    [Export] public SpriteFrames GhostSpriteFrames { get; set; }

    [StructLayout(LayoutKind.Sequential)]
    public struct GhostFrame
    {
        public float Time;
        public Vector2 Position;
        public int Heading;
        public int AnimationHash; // StringName hash for zero-alloc comparison
        public int FrameIndex;
    }

    // Recording
    private readonly List<GhostFrame> _recorded = new(4096);
    private bool _isRecording;
    private float _recordTimer;
    private float _recordInterval;
    private float _recordElapsed;
    private CharacterBody2D _recordTarget;

    // Playback
    private GhostFrame[] _playbackData;
    private int _playbackCount;
    private bool _isPlaying;
    private float _playbackTime;
    private int _playbackIndex;

    // Visual
    private Node2D _ghostContainer;
    private AnimatedSprite2D _ghostSprite;

    public override void _Ready()
    {
        _recordInterval = 1f / RecordFps;
        SetupGhostVisual();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_isRecording) TickRecording(dt);
        else if (_isPlaying) TickPlayback(dt);
    }

    #region Recording

    public void StartRecording(CharacterBody2D target)
    {
        _recordTarget = target;
        _recorded.Clear();
        _recordTimer = 0;
        _recordElapsed = 0;
        _isRecording = true;
        EmitSignal(SignalName.RecordingStarted);
    }

    public void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        _recordTarget = null;
        EmitSignal(SignalName.RecordingStopped, _recorded.Count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void TickRecording(float delta)
    {
        if (!IsInstanceValid(_recordTarget)) { StopRecording(); return; }

        _recordElapsed += delta;
        _recordTimer += delta;
        if (_recordTimer < _recordInterval) return;
        _recordTimer -= _recordInterval;

        var gf = new GhostFrame
        {
            Time = _recordElapsed,
            Position = _recordTarget.GlobalPosition,
            Heading = _recordTarget.Get("heading").VariantType == Variant.Type.Int
                ? _recordTarget.Get("heading").AsInt32() : 1,
        };

        var animSprite = _recordTarget.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
        if (animSprite != null)
        {
            gf.AnimationHash = animSprite.Animation.GetHashCode();
            gf.FrameIndex = animSprite.Frame;
        }

        _recorded.Add(gf);
    }

    #endregion

    #region Playback

    public void PlayGhost(GhostFrame[] data = null)
    {
        if (data != null && data.Length > 0)
        {
            _playbackData = data;
            _playbackCount = data.Length;
        }
        else
        {
            _playbackData = _recorded.ToArray();
            _playbackCount = _playbackData.Length;
        }

        if (_playbackCount == 0) { GD.PushWarning("[GhostReplayCS] No data"); return; }

        _playbackTime = 0;
        _playbackIndex = 0;
        _isPlaying = true;
        ShowGhost(true);
        EmitSignal(SignalName.PlaybackStarted);
    }

    public void StopPlayback()
    {
        _isPlaying = false;
        ShowGhost(false);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void TickPlayback(float delta)
    {
        _playbackTime += delta;
        if (_playbackCount == 0) return;

        float totalTime = _playbackData[_playbackCount - 1].Time;
        if (_playbackTime >= totalTime)
        {
            if (LoopPlayback)
            {
                _playbackTime %= totalTime;
                _playbackIndex = 0;
            }
            else
            {
                _isPlaying = false;
                ShowGhost(false);
                EmitSignal(SignalName.PlaybackFinished);
                return;
            }
        }

        // Advance index
        while (_playbackIndex < _playbackCount - 1 && _playbackData[_playbackIndex + 1].Time <= _playbackTime)
            _playbackIndex++;

        ref readonly var a = ref _playbackData[_playbackIndex];
        int nextIdx = Math.Min(_playbackIndex + 1, _playbackCount - 1);
        ref readonly var b = ref _playbackData[nextIdx];

        float dt2 = b.Time - a.Time;
        float t = dt2 > 0.001f ? Mathf.Clamp((_playbackTime - a.Time) / dt2, 0f, 1f) : 0f;

        if (_ghostContainer != null)
        {
            _ghostContainer.GlobalPosition = a.Position.Lerp(b.Position, t);
            int h = t > 0.5f ? b.Heading : a.Heading;
            if (h != 0)
            {
                var s = _ghostContainer.Scale;
                s.X = Mathf.Abs(s.X) * Mathf.Sign(h);
                _ghostContainer.Scale = s;
            }
        }
    }

    #endregion

    #region Serialization

    public Godot.Collections.Array<Godot.Collections.Dictionary> ExportFrames()
    {
        var arr = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (var f in _recorded)
        {
            arr.Add(new Godot.Collections.Dictionary
            {
                ["t"] = f.Time, ["px"] = f.Position.X, ["py"] = f.Position.Y,
                ["h"] = f.Heading, ["fi"] = f.FrameIndex,
            });
        }
        return arr;
    }

    public GhostFrame[] ImportFrames(Godot.Collections.Array<Godot.Collections.Dictionary> arr)
    {
        var result = new GhostFrame[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var d = arr[i];
            result[i] = new GhostFrame
            {
                Time = d["t"].AsSingle(),
                Position = new Vector2(d["px"].AsSingle(), d["py"].AsSingle()),
                Heading = d["h"].AsInt32(),
                FrameIndex = d["fi"].AsInt32(),
            };
        }
        return result;
    }

    #endregion

    #region Ghost Visual

    private void SetupGhostVisual()
    {
        _ghostContainer = new Node2D { Name = "GhostContainer" };
        AddChild(_ghostContainer);

        _ghostSprite = new AnimatedSprite2D
        {
            Name = "GhostSprite",
            Modulate = GhostColor,
            SpriteFrames = GhostSpriteFrames,
        };
        _ghostContainer.AddChild(_ghostSprite);
        ShowGhost(false);
    }

    private void ShowGhost(bool vis)
    {
        if (_ghostContainer != null) _ghostContainer.Visible = vis;
    }

    public void CopySpriteFrom(CharacterBody2D target)
    {
        var source = target.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
        if (source?.SpriteFrames != null)
            _ghostSprite.SpriteFrames = source.SpriteFrames;
    }

    #endregion

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["is_recording"] = _isRecording,
        ["is_playing"] = _isPlaying,
        ["recorded_frames"] = _recorded.Count,
        ["playback_time"] = _playbackTime,
    };
}
