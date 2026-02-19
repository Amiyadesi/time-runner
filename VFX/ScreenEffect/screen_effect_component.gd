extends CanvasLayer
class_name ScreenEffectComponent
## 全屏后处理特效组件 - 时间操控的视觉反馈
##
## 有什么用？
##   玩家按下"时间慢放"键，如果只是物体变慢了但画面没变化——
##   玩家感受不到"我在操控时间"。
##   
##   但如果按下的瞬间：
##     - 画面边缘出现蓝色渐晕
##     - 色彩饱和度降低
##     - 轻微径向模糊
##   玩家立刻感受到：时间被我掌控了！
##
##   这就是"Game Feel（游戏手感）"——不改变玩法，但极大提升体验。
##
## 预设效果：
##   TIME_SLOW   → 降饱和度 + 蓝色渐晕 + 色差
##   TIME_FREEZE → 几乎全灰 + 静止噪波 + 强渐晕
##   TIME_REWIND → 反色调 + 扫描线 + 屏幕抖动
##   SPEED_BOOST → 径向模糊 + 暖色调 + 屏幕挤压
##   DAMAGE_HIT  → 红色闪烁 + 快速淡出
##   CUSTOM      → 手动设置各参数
##
## 使用方式：
##   screen_fx.apply_preset(ScreenEffectComponent.Preset.TIME_SLOW, 0.3)
##   screen_fx.fade_out(0.5)
##   
##   或连接 EventBus 自动触发：
##     EventBus.time_freeze_started.connect(func(d): screen_fx.apply_preset(Preset.TIME_FREEZE))

signal effect_started(preset_name: String)
signal effect_ended

## 预设类型
enum Preset { NONE, TIME_SLOW, TIME_FREEZE, TIME_REWIND, SPEED_BOOST, DAMAGE_HIT, CUSTOM }

## 当前激活的预设
@export var current_preset: Preset = Preset.NONE

## 是否自动监听 EventBus
@export var auto_listen_events: bool = true

## ========= 特效参数 =========

## 渐晕强度 (0 = 无, 1 = 强)
@export_range(0.0, 1.0, 0.01) var vignette_intensity: float = 0.0

## 渐晕颜色
@export var vignette_color: Color = Color(0.0, 0.1, 0.3, 0.8)

## 色彩饱和度 (1 = 正常, 0 = 全灰)
@export_range(0.0, 1.5, 0.01) var saturation: float = 1.0

## 色差强度
@export_range(0.0, 10.0, 0.1) var chromatic_aberration: float = 0.0

## 整体色调叠加
@export var color_overlay: Color = Color(1, 1, 1, 0)

## 过渡时间（秒）
@export var transition_speed: float = 0.3

## ========= 内部节点 =========
@onready var _color_rect: ColorRect = get_node_or_null("ColorRect")
var _tween: Tween

## 目标参数（Tween 将当前值趋向目标值）
var _target_vignette: float = 0.0
var _target_saturation: float = 1.0
var _target_aberration: float = 0.0
var _target_overlay: Color = Color(1, 1, 1, 0)

# time-echo / immunity targets (these are fed to shader uniforms)
var _echo_strength: float = 0.0
var _echo_samples: int = 0
var _target_echo_strength: float = 0.0
var _target_echo_samples: float = 0.0

var _immunity_intensity: float = 0.0
var _target_immunity_intensity: float = 0.0
var _target_immunity_color: Color = Color(1, 0.9, 0.3, 0.6)

## Shader 材质
var _material: ShaderMaterial

func _ready() -> void:
	layer = 100  # 最顶层
	_material = _color_rect.material
	
	if auto_listen_events:
		_connect_events.call_deferred()
		# also try to connect to player's TimeAbilityComponent after tree is ready
		call_deferred("_connect_player_signals")


func _process(delta: float) -> void:
	if not _material: return
	
	# 平滑过渡到目标值
	var speed := delta / maxf(transition_speed, 0.01)
	
	vignette_intensity = lerpf(vignette_intensity, _target_vignette, speed)
	saturation = lerpf(saturation, _target_saturation, speed)
	chromatic_aberration = lerpf(chromatic_aberration, _target_aberration, speed)
	color_overlay = color_overlay.lerp(_target_overlay, speed)

	# echo / immunity smooth targets
	_echo_strength = lerpf(_echo_strength, _target_echo_strength, speed)
	var echo_samples_f = lerpf(float(_echo_samples), _target_echo_samples, speed)
	_echo_samples = int(round(clamp(echo_samples_f, 0.0, 6.0)))

	_immunity_intensity = lerpf(_immunity_intensity, _target_immunity_intensity, speed)
	
	# 更新 Shader uniforms
	_material.set_shader_parameter("vignette_intensity", vignette_intensity)
	_material.set_shader_parameter("vignette_color", vignette_color)
	_material.set_shader_parameter("saturation", saturation)
	_material.set_shader_parameter("chromatic_aberration", chromatic_aberration)
	_material.set_shader_parameter("color_overlay", color_overlay)

	# echo / immunity parameters
	_material.set_shader_parameter("echo_strength", _echo_strength)
	_material.set_shader_parameter("echo_samples", _echo_samples)
	_material.set_shader_parameter("immune_intensity", _immunity_intensity)
	_material.set_shader_parameter("immune_color", _target_immunity_color)


#region 预设

func apply_preset(preset: Preset, fade_time: float = -1.0) -> void:
	current_preset = preset
	if fade_time >= 0:
		transition_speed = fade_time
	
	match preset:
		Preset.NONE:
			_set_targets(0.0, 1.0, 0.0, Color(1, 1, 1, 0))
			vignette_color = Color(0, 0, 0, 0.8)
		
		Preset.TIME_SLOW:
			vignette_color = Color(0.0, 0.1, 0.4, 0.7)
			_set_targets(0.5, 0.6, 2.0, Color(0.8, 0.85, 1.0, 0.1))
		
		Preset.TIME_FREEZE:
			vignette_color = Color(0.0, 0.05, 0.2, 0.9)
			_set_targets(0.8, 0.15, 4.0, Color(0.6, 0.7, 1.0, 0.15))
		
		Preset.TIME_REWIND:
			vignette_color = Color(0.3, 0.0, 0.3, 0.6)
			_set_targets(0.4, 0.5, 5.0, Color(1.0, 0.8, 0.6, 0.1))
		
		Preset.SPEED_BOOST:
			vignette_color = Color(0.3, 0.15, 0.0, 0.5)
			_set_targets(0.3, 1.2, 1.0, Color(1.0, 0.95, 0.85, 0.05))
		
		Preset.DAMAGE_HIT:
			vignette_color = Color(0.5, 0.0, 0.0, 0.8)
			_set_targets(0.7, 0.8, 3.0, Color(1.0, 0.3, 0.3, 0.2))
			# 自动淡出
			if _tween: _tween.kill()
			_tween = create_tween()
			_tween.tween_callback(func(): apply_preset(Preset.NONE, 0.4)).set_delay(0.15)
		
		Preset.CUSTOM:
			pass  # 手动设置参数
	
	effect_started.emit(Preset.keys()[preset])

## 淡出当前效果
func fade_out(duration: float = 0.5) -> void:
	transition_speed = duration
	apply_preset(Preset.NONE, duration)

func _set_targets(vig: float, sat: float, aber: float, overlay: Color) -> void:
	_target_vignette = vig
	_target_saturation = sat
	_target_aberration = aber
	_target_overlay = overlay

#endregion

#region EventBus 自动连接

func _connect_events() -> void:
	if not EventBus: return
	
	EventBus.time_freeze_started.connect(func(_d): apply_preset(Preset.TIME_FREEZE))
	EventBus.time_freeze_ended.connect(func(): fade_out(0.3))
	EventBus.time_scale_changed.connect(_on_time_scale_changed)
	EventBus.time_rewind_started.connect(func(): apply_preset(Preset.TIME_REWIND))
	EventBus.time_rewind_ended.connect(func(): fade_out(0.3))
	EventBus.entity_damaged.connect(func(_t, _a, _s): 
		apply_preset(Preset.DAMAGE_HIT, 0.05)
	)
	
	# attempt to bind player TimeAbilityComponent ability signals so screen FX can respond to echo/immunity
	_connect_player_signals()

func _on_time_scale_changed(new_scale: float) -> void:
	if new_scale < 0.8:
		apply_preset(Preset.TIME_SLOW, 0.3)
	elif new_scale > 1:
		apply_preset(Preset.SPEED_BOOST, 0.2)
	else:
		fade_out(0.3)

#endregion



#region 自省

#region Player ability hookup / extra effects

func _connect_player_signals() -> void:
	var players = get_tree().get_nodes_in_group("player")
	if players.size() == 0:
		return
	var player = players[0]
	var comp = player.get_node_or_null("Components/TimeAbilityComponent")
	if not comp:
		return
	# C# signals use PascalCase, need to check if signal exists first
	if comp.has_signal("AbilityTriggered") and not comp.is_connected("AbilityTriggered", _on_ability_triggered):
		comp.connect("AbilityTriggered", _on_ability_triggered)

func _on_ability_triggered(ability) -> void:
	var name = str(ability)
	match name:
		"immunity":
			# visual immunity feedback (golden glow)
			apply_immunity(3.0)
		"echo":
			# time-echo (ghosting)
			apply_time_echo(0.9, 1.2, 4)
		"rewind":
			apply_preset(Preset.TIME_REWIND, 0.15)

func apply_time_echo(strength: float = 0.6, duration: float = 1.0, samples: int = 3) -> void:
	_target_echo_strength = clamp(strength, 0.0, 1.0)
	_target_echo_samples = clamp(float(samples), 0.0, 6.0)
	# schedule revert
	if _tween: _tween.kill()
	_tween = create_tween()
	_tween.tween_callback(func(): _target_echo_strength = 0.0; _target_echo_samples = 0).set_delay(duration)

func apply_immunity(duration: float = 3.0, color: Color = Color(1.0, 0.9, 0.3, 0.2), intensity: float = 1.0) -> void:
	_target_immunity_intensity = clamp(intensity, 0.0, 1.0)
	_target_immunity_color = color
	if _tween: _tween.kill()
	_tween = create_tween()
	_tween.tween_callback(func(): _target_immunity_intensity = 0.0).set_delay(duration)

#endregion

#region 自省

func get_component_data() -> Dictionary:
	return {
		"current_preset": Preset.keys()[current_preset],
		"vignette_intensity": vignette_intensity,
		"saturation": saturation,
		"chromatic_aberration": chromatic_aberration,
		"echo_strength": _echo_strength,
		"echo_samples": _echo_samples,
		"immunity_intensity": _immunity_intensity,
	}

#endregion
