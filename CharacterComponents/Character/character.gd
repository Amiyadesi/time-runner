extends CharacterBody2D
class_name CharacterComponent
## 角色基类 - 轻量级组件容器
##
## 使用方式：
##   角色只负责物理（move_and_slide）和朝向管理
##   所有能力由子节点的组件提供（MoveComponent、JumpComponent 等）
##   通过 get_component() 获取组件引用
##
## 驱动模式（self_driven）：
##   组件 self_driven=true  → 组件自行运行 _process/_physics_process（默认，适合独立测试）
##   组件 self_driven=false → Character 统一调用 physics_tick(delta)/tick(delta)
##                            子类可重写 _get_physics_delta/_get_process_delta 传入补偿 delta
##
## 最小可运行场景：
##   CharacterBody2D (character.gd)
##     └─ CollisionShape2D
##   即使没有任何组件也不会报错

signal heading_changed(new_heading: Vector2)

@onready var body: Node2D = get_node_or_null("%Body")
@onready var components: Node = get_node_or_null("Components")

## 是否免疫全局时间缩放
@export var time_immune: bool = false:
	set(v):
		if time_immune == v: return
		time_immune = v
		_sync_time_immune_registration()

## 角色朝向（只有 LEFT 和 RIGHT）
var heading: Vector2 = Vector2.RIGHT:
	set(v):
		if heading == v: return
		heading = v
		heading_changed.emit(heading)
		_update_body_scale()

## 是否暂停（禁用所有组件）
var is_paused: bool = false

#region 组件快捷访问（按需缓存）

var _component_cache: Dictionary = {}

## 获取指定类型的组件（缓存结果）
func get_component(type: GDScript) -> CharacterComponentBase:
	var type_name := str(type)
	if _component_cache.has(type_name):
		var cached = _component_cache[type_name]
		if is_instance_valid(cached):
			return cached
		_component_cache.erase(type_name)

	for child in components.get_children():
		if is_instance_of(child, type):
			_component_cache[type_name] = child
			return child as CharacterComponentBase
	return null

## 按名称获取组件（跨语言兼容 - 可查找 C# 组件）
func get_component_by_name(component_name: StringName) -> Node:
	if not components: return null
	return components.get_node_or_null(NodePath(component_name))

## 获取所有能力组件（包括 GDScript 和 C# 组件）
## C# 组件通过 duck-typing 识别（has get_component_data 方法）
func get_all_components(parent: Node) -> Array:
	var result: Array = []
	for child in parent.get_children():
		if child is CharacterComponentBase:
			result.append(child)
		elif child.has_method("get_component_data"):
			# C# 组件通过 ComponentBaseCS.get_component_data() 别名识别
			result.append(child)
	return result

## 获取所有组件的自省数据
func get_all_component_data() -> Dictionary:
	var data := {}
	for comp in get_all_components(components):
		if comp is CharacterComponentBase:
			data[comp.name] = comp.get_component_data()
		elif comp.has_method("get_component_data"):
			data[comp.name] = comp.call("get_component_data")
	return data

#endregion

#region 物理

func _process(delta: float) -> void:
	var drive_delta := _get_process_delta(delta)
	for comp in get_all_components(components):
		if _is_externally_driven(comp):
			_call_tick(comp, drive_delta)

func _physics_process(delta: float) -> void:
	var drive_delta := _get_physics_delta(delta)
	for comp in get_all_components(components):
		if _is_externally_driven(comp):
			_call_physics_tick(comp, drive_delta)

	if _should_apply_time_compensation():
		var factor := TimeController.get_compensation_factor()
		velocity *= factor
		move_and_slide()
		velocity /= factor
	else:
		move_and_slide()
	_auto_update_heading()

## 跨语言组件驱动辅助 - 判断组件是否由外部驱动（SelfDriven=false）
func _is_externally_driven(comp: Node) -> bool:
	if comp is CharacterComponentBase:
		return not comp.self_driven
	# C# 组件通过 _Get 重写支持 snake_case 访问
	var val = comp.get("self_driven")
	if val != null: return not val
	return false  # 默认自驱动

## 跨语言组件驱动 - 调用 physics_tick
func _call_physics_tick(comp: Node, delta: float) -> void:
	if comp is CharacterComponentBase:
		comp.physics_tick(delta)
	elif comp.has_method("physics_tick"):
		comp.call("physics_tick", delta)

## 跨语言组件驱动 - 调用 tick
func _call_tick(comp: Node, delta: float) -> void:
	if comp is CharacterComponentBase:
		comp.tick(delta)
	elif comp.has_method("tick"):
		comp.call("tick", delta)

## 子类重写此方法来提供补偿后的 physics delta
## 例如玩家免疫时间缩放时返回 TimeController.get_real_delta(delta)
func _get_physics_delta(delta: float) -> float:
	if time_immune and _has_time_controller():
		return TimeController.get_real_delta(delta)
	return delta

## 子类重写此方法来提供补偿后的 process delta
func _get_process_delta(delta: float) -> float:
	if time_immune and _has_time_controller():
		return TimeController.get_real_delta(delta)
	return delta

func _auto_update_heading() -> void:
	if absf(velocity.x) > 1.0:
		heading = Vector2.RIGHT if velocity.x > 0 else Vector2.LEFT

func _update_body_scale() -> void:
	if not body: return
	if heading == Vector2.LEFT:
		body.scale.x = -absf(body.scale.x)
	else:
		body.scale.x = absf(body.scale.x)

func _enter_tree() -> void:
	_sync_time_immune_registration()

func _exit_tree() -> void:
	if _has_time_controller():
		TimeController.include(self)

func _sync_time_immune_registration() -> void:
	if not _has_time_controller():
		return
	if time_immune:
		TimeController.exclude(self)
	else:
		TimeController.include(self)

func _should_apply_time_compensation() -> bool:
	return time_immune and _has_time_controller() and TimeController.engine_time_scale > 0.0

func _has_time_controller() -> bool:
	return Engine.has_singleton("TimeController") or get_node_or_null("/root/TimeController") != null

#endregion

#region 暂停控制

func set_paused(paused: bool) -> void:
	is_paused = paused
	for comp in get_all_components(components):
		if comp is CharacterComponentBase:
			comp.enabled = not paused
		else:
			# C# 组件通过 _Set 重写支持 snake_case 属性
			comp.set("enabled", not paused)

func freeze() -> void:
	velocity = Vector2.ZERO
	set_paused(true)

#endregion
