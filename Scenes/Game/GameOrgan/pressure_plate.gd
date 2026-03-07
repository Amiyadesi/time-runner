extends Area2D
## PressurePlate — 踩上变色，离开恢复

signal pressed_state_changed(pressed: bool)

@export var color_idle: Color = Color(0.5, 1.0, 0.4, 1.0)
@export var color_pressed: Color = Color(1.0, 0.45, 0.2, 1.0)
@export var tween_duration: float = 0.08

@onready var pad: Polygon2D = $Pad

var _press_count: int = 0

func is_pressed() -> bool:
	return _press_count > 0

func _ready() -> void:
	body_entered.connect(_on_body_entered)
	body_exited.connect(_on_body_exited)
	if pad:
		pad.color = color_idle

func _on_body_entered(_body: Node2D) -> void:
	_press_count += 1
	if _press_count == 1:
		_tween_pad(color_pressed)
		emit_signal("pressed_state_changed", true)

func _on_body_exited(_body: Node2D) -> void:
	_press_count = max(0, _press_count - 1)
	if _press_count == 0:
		_tween_pad(color_idle)
		emit_signal("pressed_state_changed", false)

func _tween_pad(target: Color) -> void:
	if not pad:
		return
	var tw: Tween = create_tween()
	tw.tween_property(pad, "color", target, tween_duration)
