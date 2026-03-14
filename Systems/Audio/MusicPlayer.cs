using Godot;
using System;
using System.Collections.Generic;
using Components; // for GameEvents

public partial class MusicPlayer : Node
{
    public enum BUS { MASTER, SFX, BGM }
    
    public static MusicPlayer Instance = null;

    [Signal] public delegate void SfxFinishEventHandler();

    [Export] public NodePath SfxPath { get; set; } = "SFX";
    [Export] public NodePath BgmPlayerPath { get; set; } = "BGMPlayer";

    private Node _sfx;
    private AudioStreamPlayer _bgmPlayer;

    // 淡入淡出配置
    private float _defaultBgmFadePercent = 0.02f;
    private float _defaultSfxFadePercent = 0.10f;
    private float _minFadeDuration = 0.1f;
    private float _maxFadeDuration = 5.0f;

    private Dictionary<string, Tween> _activeTweens = new();
    private bool _isRewinding;
    private float _bgmPositionAtRewindStart;
    private float _bgmRewindElapsed;

    // used to safely disconnect Finished callbacks when stopping looping SFX
    private readonly Dictionary<string, Action> _loopingSfxCallbacks = new();

    // rewind support only keeps track of position; no reverse playback

    public override void _Ready()
    {
        Instance = this;
        _sfx = GetNode(SfxPath);
        _bgmPlayer = GetNode<AudioStreamPlayer>(BgmPlayerPath);

        GameEvents.TimeRewindStarted += OnGlobalRewindStarted;
        GameEvents.TimeRewindEnded += OnGlobalRewindEnded;
    }

    public override void _ExitTree()
    {
        GameEvents.TimeRewindStarted -= OnGlobalRewindStarted;
        GameEvents.TimeRewindEnded -= OnGlobalRewindEnded;
    }

    private void OnGlobalRewindStarted()
    {
        _isRewinding = true;
        _bgmRewindElapsed = 0f;
        if (_bgmPlayer.Playing)
        {
            _bgmPositionAtRewindStart = (float)(double)_bgmPlayer.Call("get_playback_position");
        }
    }

    private void OnGlobalRewindEnded()
    {
        _isRewinding = false;
        // nothing special to do when rewind ends; audio continues normally
    }

    public override void _Process(double delta)
    {
        if (!_isRewinding || _bgmPlayer == null || !_bgmPlayer.Playing) return;
        // keep playing normally; no pitch or seek adjustments
    }

    public void PlaySfx(string name)
    {
        if (_sfx == null) return;
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null) return;
        player.PitchScale = (float)GD.RandRange(0.8, 1.2);
        player.Play();
        EmitSignal(SignalName.SfxFinish);
    }

    private HashSet<string> _loopingSfx = new();

    public void PlaySfxLooping(string name)
    {
        if (_sfx == null) return;
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null) return;
        if (player.Playing) return;
        player.Play();
        player.PitchScale = (float)GD.RandRange(0.8, 1.2);

        if (!_loopingSfx.Contains(name))
        {
            _loopingSfx.Add(name);
            var callback = (Action)(() => OnLoopingSfxFinished(name));
            _loopingSfxCallbacks[name] = callback;
            player.Finished += callback;
        }
    }

    private void OnLoopingSfxFinished(string name)
    {
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null) return;
        // 如果仍然在循环集合中则继续播放
        if (_loopingSfx.Contains(name))
        {
            player.Play();
            player.PitchScale = (float)GD.RandRange(0.8, 1.2);
        }
    }

    public void PlayBgm(AudioStream stream = null)
    {
        if (_bgmPlayer.Stream == stream && _bgmPlayer.Playing) return;
        if (stream != null)
        {
            _bgmPlayer.Stream = stream;
        }
        _bgmPlayer.Play();
        // normal pitch; rewinding uses alternate stream instead of negative scale
        _bgmPlayer.PitchScale = 1f;
    }

    public void PlayBgmFadeIn(AudioStream stream, float fadeDuration = -1f)
    {
        if (_bgmPlayer.Stream == stream && _bgmPlayer.Playing) return;
        if (fadeDuration < 0)
        {
            float audioLength = (float)(stream?.GetLength() ?? 0f);
            fadeDuration = Mathf.Clamp(audioLength * _defaultBgmFadePercent, _minFadeDuration, _maxFadeDuration);
        }
        _CancelTween("bgm");
        _bgmPlayer.Stream = stream;
        _bgmPlayer.VolumeDb = -80f;
        _bgmPlayer.Play();
        _bgmPlayer.PitchScale = 1f;
        var tween = CreateTween();
        _activeTweens["bgm"] = tween;
        tween.TweenProperty(_bgmPlayer, "volume_db", 0f, fadeDuration);
        tween.Finished += () => OnTweenFinished("bgm");
    }

    public void StopBgmFadeOut(float fadeDuration = -1f)
    {
        if (!_bgmPlayer.Playing) return;
        if (fadeDuration < 0)
        {
            float audioLength = (float)(_bgmPlayer.Stream?.GetLength() ?? 0.0);
            fadeDuration = Mathf.Clamp(audioLength * _defaultBgmFadePercent, _minFadeDuration, _maxFadeDuration);
        }
        _CancelTween("bgm");
        var tween = CreateTween();
        _activeTweens["bgm"] = tween;
        tween.TweenProperty(_bgmPlayer, "volume_db", -80f, fadeDuration);
        tween.Finished += () => {
            _bgmPlayer.Stop();
            _bgmPlayer.VolumeDb = 0f;
            _activeTweens.Remove("bgm");
        };
    }

    public async void CrossfadeBgm(AudioStream newStream, float fadeDuration = -1f)
    {
        if (_bgmPlayer.Stream == newStream && _bgmPlayer.Playing) return;
        if (!_bgmPlayer.Playing)
        {
            PlayBgmFadeIn(newStream, fadeDuration);
            return;
        }
        if (fadeDuration < 0)
        {
            float audioLength = (float)(newStream?.GetLength() ?? 0.0);
            fadeDuration = Mathf.Clamp(audioLength * _defaultBgmFadePercent, _minFadeDuration, _maxFadeDuration);
        }
        _CancelTween("bgm");
        var fadeOutTween = CreateTween();
        _activeTweens["bgm"] = fadeOutTween;
        float half = fadeDuration * 0.5f;
        fadeOutTween.TweenProperty(_bgmPlayer, "volume_db", -80f, half);

        await ToSignal(fadeOutTween, Tween.SignalName.Finished);

        // If another operation replaced the bgm tween while awaiting, abort this stale flow.
        if (!_activeTweens.TryGetValue("bgm", out var currentTween) || currentTween != fadeOutTween)
            return;

        _bgmPlayer.Stream = newStream;
        _bgmPlayer.Play();
        _bgmPlayer.PitchScale = 1f;

        var fadeInTween = CreateTween();
        _activeTweens["bgm"] = fadeInTween;
        fadeInTween.TweenProperty(_bgmPlayer, "volume_db", 0f, half);
        fadeInTween.Finished += () => OnTweenFinished("bgm");
    }

    private void OnTweenFinished(string key)
    {
        _activeTweens.Remove(key);
    }

    public void SetupUiSounds(Node node)
    {
        if (node is Button button)
        {
            button.Pressed += () => PlaySfx("UIPress");
            button.FocusEntered += () => PlaySfx("UIFocus");
            button.MouseEntered += () => button.GrabFocus();
        }
        else if (node is Slider slider)
        {
            slider.ValueChanged += (_) => PlaySfx("UIPress");
            slider.FocusEntered += () => PlaySfx("UIFocus");
            slider.MouseEntered += () => slider.GrabFocus();
        }
        foreach (Node child in node.GetChildren())
            SetupUiSounds(child);
    }

    public void StopSfx(string name)
    {
        if (_sfx == null) return;
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null) return;
        if (_loopingSfx.Contains(name))
        {
            _loopingSfx.Remove(name);
            if (_loopingSfxCallbacks.TryGetValue(name, out var callback))
            {
                player.Finished -= callback;
                _loopingSfxCallbacks.Remove(name);
            }
        }
        player.Stop();
    }

    public void PlaySfxFadeIn(string name, float fadeDuration = -1f)
    {
        if (_sfx == null) return;
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null) return;
        if (fadeDuration < 0)
        {
            float audioLength = (float)(player.Stream?.GetLength() ?? 0.0);
            fadeDuration = Mathf.Clamp(audioLength * _defaultSfxFadePercent, _minFadeDuration, _maxFadeDuration);
        }
        _CancelTween("sfx_" + name);
        float originalVolume = player.VolumeDb;
        player.VolumeDb = -80f;
        player.Play();
        player.PitchScale = (float)GD.RandRange(0.8, 1.2);
        var tween = CreateTween();
        _activeTweens["sfx_" + name] = tween;
        tween.TweenProperty(player, "volume_db", originalVolume, fadeDuration);
        tween.Finished += () => {
            _activeTweens.Remove("sfx_" + name);
            EmitSignal(SignalName.SfxFinish);
        };
    }

    public void StopSfxFadeOut(string name, float fadeDuration = -1f)
    {
        if (_sfx == null) return;
        var player = _sfx.GetNodeOrNull<AudioStreamPlayer>(name);
        if (player == null || !player.Playing) return;
        if (fadeDuration < 0)
        {
            float audioLength = (float)(player.Stream?.GetLength() ?? 0.0);
            fadeDuration = Mathf.Clamp(audioLength * _defaultSfxFadePercent, _minFadeDuration, _maxFadeDuration);
        }
        if (_loopingSfx.Contains(name))
        {
            _loopingSfx.Remove(name);
            if (_loopingSfxCallbacks.TryGetValue(name, out var callback))
            {
                player.Finished -= callback;
                _loopingSfxCallbacks.Remove(name);
            }
        }
        _CancelTween("sfx_" + name);
        float originalVolume = player.VolumeDb;
        var tween = CreateTween();
        _activeTweens["sfx_" + name] = tween;
        tween.TweenProperty(player, "volume_db", -80f, fadeDuration);
        tween.Finished += () => {
            player.Stop();
            player.VolumeDb = originalVolume;
            _activeTweens.Remove("sfx_" + name);
        };
    }

    public void StopAllSfx()
    {
        if (_sfx == null) return;
        foreach (AudioStreamPlayer player in _sfx.GetChildren())
            player.Stop();
        _loopingSfx.Clear();
        _loopingSfxCallbacks.Clear();
    }

    public void StopMusic() => _bgmPlayer.Stop();

    private void _CancelTween(string key)
    {
        if (_activeTweens.TryGetValue(key, out var tween) && tween != null && tween.IsValid())
        {
            tween.Kill();
        }
        _activeTweens.Remove(key);
    }

    public void SetBgmFadePercent(float percent) => _defaultBgmFadePercent = Mathf.Clamp(percent, 0.001f, 0.5f);
    public void SetSfxFadePercent(float percent) => _defaultSfxFadePercent = Mathf.Clamp(percent, 0.001f, 0.5f);
    public void SetFadeLimits(float minDuration, float maxDuration)
    {
        _minFadeDuration = Math.Max(0.01f, minDuration);
        _maxFadeDuration = Math.Max(_minFadeDuration, maxDuration);
    }

    public float GetVolume(int busIndex)
    {
        float db = AudioServer.GetBusVolumeDb(busIndex);
        return Mathf.DbToLinear(db);
    }

    public void SetVolume(int busIndex, float v)
    {
        float db = Mathf.LinearToDb(v);
        AudioServer.SetBusVolumeDb(busIndex, db);
    }
}
