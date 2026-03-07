## jump_debug_overlay.gd
## @tool 节点：在编辑器和运行时实时绘制玩家跳跃轨迹及滑动小球
## v2 - 修复 @tool 模式下 int*float 类型推断问题
## 使用方法：
##   1. 将此节点作为 Node2D 子节点添加到 Player 场景（推荐命名 JumpDebugOverlay）
##   2. 在 Inspector 中将 JumpComp / MoveComp 分别指向对应的 JumpComponent / MoveComponent 节点
##   3. 编辑器与运行时均可实时预览
##
## 轨迹逻辑：
##   - 水平方向：以 MoveComponent.BaseSpeed 为最大速度均速运动
##   - 垂直方向：按 JumpComponent 的 RiseCurve / FallCurve 数值积分模拟实际速度曲线
##   - 绘制的是"满速最大跳跃"抛物线（MaxRiseHeight，满速水平运动）
@tool
extends Node2D

# ── 开关 ────────────────────────────────────────────────────────────────────
@export var enabled: bool = true:
	set(v):
		enabled = v
		queue_redraw()

# ── 组件引用（留空则自动搜索父节点的子节点） ────────────────────────────────
@export var jump_comp: Node
@export var move_comp: Node

# ── 外观 ─────────────────────────────────────────────────────────────────────
@export_group("Appearance")
@export var trajectory_color: Color = Color(0.25, 0.85, 1.0, 0.8)
@export var ground_color:     Color = Color(0.4, 1.0, 0.4, 0.4)
@export var info_color:       Color = Color(1.0, 1.0, 0.0, 0.9)
@export var ball_color:       Color = Color(1.0, 0.45, 0.1, 1.0)
@export var ball_radius:      float = 5.0
@export var line_width:       float = 2.0
@export var samples:          int   = 80    # 轨迹采样点数，越多越平滑

# ── 滑动小球速度（相对于实际飞行时间的倍率） ──────────────────────────────
@export_group("Ball")
@export var ball_speed_multiplier: float = 1.0

# ── 内部状态 ─────────────────────────────────────────────────────────────────
var _ball_time:   float = 0.0   # 小球在轨迹上的当前时间（秒）
var _total_time:  float = 1.0   # 轨迹总时长（RiseTime + FallTime）
var _traj_points: PackedVector2Array  # 缓存的轨迹点（局部坐标）


func _ready() -> void:
	_try_auto_find_components()
	queue_redraw()


func _process(delta: float) -> void:
	if not enabled:
		return

	# 读取最新参数并重新缓存轨迹（每帧都检查，支持运行时实时修改参数）
	_build_trajectory()

	# 推进小球时间
	_ball_time += delta * ball_speed_multiplier
	if _total_time > 0.0 and _ball_time > _total_time:
		_ball_time = fmod(_ball_time, _total_time)

	queue_redraw()


func _draw() -> void:
	if not enabled:
		return

	_try_auto_find_components()

	if jump_comp == null:
		_draw_no_component_hint()
		return

	_build_trajectory()
	if _traj_points.size() < 2:
		return

	var total_width: float = _traj_points[-1].x

	# ── 地面线 ──────────────────────────────────────────────────
	draw_line(
		Vector2(0.0, 0.0),
		Vector2(total_width + 40.0, 0.0),
		ground_color, 1.0
	)

	# ── 轨迹折线 ────────────────────────────────────────────────
	draw_polyline(_traj_points, trajectory_color, line_width, true)

	# ── 起点 / 终点标记 ─────────────────────────────────────────
	draw_circle(Vector2.ZERO, ball_radius * 0.7, trajectory_color)
	draw_circle(_traj_points[-1], ball_radius * 0.7, trajectory_color)

	# ── 最高点标记 ──────────────────────────────────────────────
	var apex_pos := _get_apex_position()
	var rise_h   := _get_param("MaxRiseHeight", 200.0)
	draw_line(apex_pos, Vector2(apex_pos.x, 0.0),
		trajectory_color * Color(1, 1, 1, 0.35), 1.0)
	draw_string(ThemeDB.fallback_font,
		apex_pos + Vector2(6, -4),
		"h=%.0fpx" % rise_h,
		HORIZONTAL_ALIGNMENT_LEFT, -1, 11, info_color)

	# ── 时间标注 ─────────────────────────────────────────────────
	var rise_t := _get_param("RiseTime", 0.38)
	var fall_t := _get_param("FallTime", 0.28)
	var speed  := _get_param("BaseSpeed", 400.0)
	draw_string(ThemeDB.fallback_font,
		Vector2(4, -rise_h - 24),
		"↑%.2fs  ↓%.2fs  vx=%.0f" % [rise_t, fall_t, speed],
		HORIZONTAL_ALIGNMENT_LEFT, -1, 10, info_color)

	# ── 速度曲线可视化（miniature 示意图） ───────────────────────
	_draw_curve_previews(rise_t, fall_t)

	# ── 滑动小球 ─────────────────────────────────────────────────
	var ball_pos := _sample_trajectory(_ball_time)
	draw_circle(ball_pos, ball_radius, ball_color)
	# 小球外圆（轮廓）
	draw_arc(ball_pos, ball_radius + 2.0, 0.0, TAU, 16, ball_color * Color(1,1,1,0.5), 1.5)


# ── 构建轨迹点数组 ────────────────────────────────────────────────────────────
func _build_trajectory() -> void:
	var rise_t := _get_param("RiseTime",     0.38)
	var fall_t := _get_param("FallTime",     0.28)

	_total_time = rise_t + fall_t
	if _total_time <= 0.0:
		_traj_points = PackedVector2Array()
		return

	var pts := PackedVector2Array()
	pts.resize(samples + 1)

	for i in range(samples + 1):
		var t := i * _total_time / samples
		pts[i] = _sample_trajectory(t)

	_traj_points = pts


## 通过数值积分计算轨迹上时间 t 处的位置（局部坐标，向上为负 Y）
func _sample_trajectory(t: float) -> Vector2:
	var rise_t := _get_param("RiseTime",     0.38)
	var fall_t := _get_param("FallTime",     0.28)
	var rise_h := _get_param("MaxRiseHeight",200.0)
	var speed  := _get_param("BaseSpeed",    400.0)

	t = clamp(t, 0.0, rise_t + fall_t)
	var x := t * speed

	if t <= rise_t and rise_t > 0.0:
		# 上升：y = -rise_h × integral[0..tn] of curve_flipped(u) du
		# 直接用数值积分（步长小，误差可控）
		var y := _integrate_rise(t, rise_t, rise_h)
		return Vector2(x, y)
	else:
		# 下降
		var tf  := t - rise_t
		var y   := _integrate_fall(tf, fall_t, rise_h)
		return Vector2(x, y)


func _integrate_rise(t: float, rise_t: float, rise_h: float) -> float:
	## 累积速度积分 → y 坐标（屏幕向下为正，故起点 y=0，向上为负）
	const STEPS: int = 60
	var safe_t: float = maxf(rise_t, 0.001)
	var dt: float     = t / 60.0
	var y: float      = 0.0
	var v0: float     = 2.0 * rise_h / safe_t
	for i in range(STEPS):
		var fi: float  = float(i)
		var cur: float = (fi + 0.5) * dt
		var tn: float  = cur / safe_t
		var c: float   = _sample_rise_curve(1.0 - tn)
		y += -v0 * c * dt
	return y


func _integrate_fall(tf: float, fall_t: float, rise_h: float) -> float:
	## 从顶点开始下落，返回当前高度（屏幕坐标，负值为向上）
	const STEPS: int = 60
	var safe_ft: float = maxf(fall_t, 0.001)
	var dt: float      = tf / 60.0
	var y: float       = -rise_h   # 顶点高度
	var vy: float      = 0.0       # 顶点速度为 0
	var fall_g: float  = 2.0 * rise_h / maxf(fall_t * fall_t, 0.001)
	for i in range(STEPS):
		var fi: float   = float(i)
		var cur: float  = (fi + 0.5) * dt
		var tf_n: float = cur / safe_ft
		var grav: float = fall_g * _sample_fall_curve(tf_n)
		vy += grav * dt
		y  += vy * dt
	return y


# ── 曲线采样（null 时退回线性） ────────────────────────────────────────────────
func _sample_rise_curve(x: float) -> float:
	x = clamp(x, 0.0, 1.0)
	if jump_comp == null:
		return x
	var curve: Curve = jump_comp.get("RiseCurve") as Curve
	if curve == null:
		return x
	return clamp(curve.sample(x), 0.0, 1.0)


func _sample_fall_curve(x: float) -> float:
	x = clamp(x, 0.0, 1.0)
	if jump_comp == null:
		return x
	var curve: Curve = jump_comp.get("FallCurve") as Curve
	if curve == null:
		return x
	return clamp(curve.sample(x), 0.0, 1.0)


# ── 绘制曲线预览小图（右上角） ────────────────────────────────────────────────
func _draw_curve_previews(rise_t: float, fall_t: float) -> void:
	var rise_h    := _get_param("MaxRiseHeight", 200.0)
	var preview_w := 60.0
	var preview_h := 30.0
	var margin    := Vector2(8.0, -rise_h - 60.0)

	# 上升曲线框
	var origin_r := margin
	draw_rect(Rect2(origin_r, Vector2(preview_w, preview_h)),
		Color(1,1,1,0.08), true)
	draw_string(ThemeDB.fallback_font, origin_r + Vector2(0, -3),
		"Rise", HORIZONTAL_ALIGNMENT_LEFT, -1, 9, trajectory_color)

	# 下降曲线框（稍右）
	var origin_f := margin + Vector2(preview_w + 8.0, 0.0)
	draw_rect(Rect2(origin_f, Vector2(preview_w, preview_h)),
		Color(1,1,1,0.08), true)
	draw_string(ThemeDB.fallback_font, origin_f + Vector2(0, -3),
		"Fall", HORIZONTAL_ALIGNMENT_LEFT, -1, 9, trajectory_color)

	const PREV_STEPS := 30
	var pts_r := PackedVector2Array()
	var pts_f := PackedVector2Array()
	for i in range(PREV_STEPS + 1):
		var u: float = float(i) / float(PREV_STEPS)
		var cv_r := _sample_rise_curve(1.0 - u)   # 速度倍率：1→0
		var cv_f := _sample_fall_curve(u)           # 重力倍率：0→1
		pts_r.append(origin_r + Vector2(u * preview_w, (1.0 - cv_r) * preview_h))
		pts_f.append(origin_f + Vector2(u * preview_w, (1.0 - cv_f) * preview_h))

	if pts_r.size() >= 2:
		draw_polyline(pts_r, trajectory_color * Color(1,1,1,0.7), 1.5)
	if pts_f.size() >= 2:
		draw_polyline(pts_f, Color(1.0, 0.6, 0.2, 0.7), 1.5)


# ── 最高点位置（轨迹中 y 最小的点） ─────────────────────────────────────────
func _get_apex_position() -> Vector2:
	var rise_t := _get_param("RiseTime",     0.38)
	var rise_h := _get_param("MaxRiseHeight",200.0)
	# 解析解：顶点在 x = speed × rise_t，y = -rise_h
	var speed  := _get_param("BaseSpeed",    400.0)
	return Vector2(speed * rise_t, -rise_h)


# ── 从父节点自动搜索组件 ──────────────────────────────────────────────────────
func _try_auto_find_components() -> void:
	if jump_comp != null and move_comp != null:
		return
	var parent := get_parent()
	if parent == null:
		return
	for child in parent.get_children():
		var cls := child.get_class()
		if jump_comp == null and (cls == "JumpComponent" or "JumpComponent" in cls):
			jump_comp = child
		if move_comp == null and (cls == "MoveComponent" or "MoveComponent" in cls):
			move_comp = child


# ── 读取组件属性（带默认值） ─────────────────────────────────────────────────
func _get_param(prop: String, default_val: float) -> float:
	# 先从 JumpComponent 读，再从 MoveComponent 读
	if jump_comp != null:
		var v: Variant = jump_comp.get(prop)
		if v != null:
			return float(v)
	if move_comp != null:
		var v: Variant = move_comp.get(prop)
		if v != null:
			return float(v)
	return default_val


# ── 无组件时的提示 ────────────────────────────────────────────────────────────
func _draw_no_component_hint() -> void:
	draw_string(ThemeDB.fallback_font,
		Vector2(0, -20),
		"[JumpDebugOverlay] 请在 Inspector 中指定 JumpComp",
		HORIZONTAL_ALIGNMENT_LEFT, -1, 11,
		Color(1, 0.4, 0.4, 0.9))
