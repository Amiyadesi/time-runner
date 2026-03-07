---
description: Rules for AI when working on the TimeRunner Godot project
applyTo: "**"
---

# TimeRunner Godot 项目 AI 行为准则

## 核心游戏设计约束（每关必须遵守）

1. **每个谜题关卡必须同时用到"回溯(Rewind)"和"回声(Echo)"两个核心机制**
   - 玩家先到某处执行一个动作（如踩压板、推球），录制路径
   - 然后回溯，生成回声重复之前的路径
   - 回声和玩家当前位置共同完成谜题（如同时踩住两块压板）
   - 绝不能设计仅靠玩家一人就能完成的谜题

2. **关卡设计必须有明确的顺序步骤**，引导玩家自然发现回声的用途

## 场景搭建规则（严禁违反）

3. **搭建/修改场景节点一律用 MCP node/scene 工具**，绝不手写或修改 .tscn 文件文本
   - 工具：mcp__satelliteofl_scene（开场景/保存）、mcp__satelliteofl_node（增删改节点）
   - 原因：手写 .tscn 文本极易出现格式错误导致解析失败

4. **MCP 操作场景前，必须先 open 目标场景，再验证 get_state**
   - mcp__satelliteofl_scene open scene_path → mcp__satelliteofl_editor get_state
   - 确认当前场景名称正确后，才能增删节点

5. **使用 tile_map 模板搭建关卡地形**（res://Scenes/Game/Levels/tile_map.tscn），
   配合 res://Scenes/Game/Levels/mechanics_map.tscn 放置机关，参考 level_2.tscn

6. **SpawnPoint 必须用 NodePath 明确指向 Marker2D 节点**（不能留 null）
   - Level{N}.cs 导出属性 SpawnPoint 的值必须是 "Marker2D" 对应的 NodePath

7. **禁止用 StaticBody2D + ColorRect 代替 tile_map 做地形**
   - StaticBody2D 必须有 CollisionShape2D 子节点才有碰撞；tile_map 内置物理层更可靠

## 测试规则

8. **测试游玩流程一律运行 res://Scenes/Game/level_manager.tscn**
   - level_manager.tscn 的 level 属性设为要测试的关卡编号
   - 不要直接运行 level_2.tscn / level_3.tscn 等来测试游玩

9. **只需验证某个场景是否能解析/打开时，才直接运行具体 .tscn**

## GDScript 编码规则

10. **@tool 脚本中 for 循环变量与浮点运算必须显式转型**
    - 错误写法：for i: int in range(n): pos.y = i + 0.5（产生 Variant，编辑器报错）
    - 正确写法：for i in range(n): var fi: float = float(i)，再用 fi + 0.5

11. **int + float 直接相加在 Godot 4.6 严格类型模式下产生 Variant**，必须显式 float() 转换

## 碰撞层约定

| 节点 | collision_layer | collision_mask |
|---|---|---|
| 地形（tile_map 物理层） | 1 | - |
| Player | 2 | 1+4 |
| EchoBody | 2 | 1 |
| PhysicsBox | 1 | 7 |
| PhysicsBall | 3 (1+2) | 7 |
| PressurePlate（Area2D） | 4 | 6 (2+4) |

## 关卡节点结构模板

Node2D [Level{N}.cs]
├── TileMapLayer (res://Scenes/Game/Levels/tile_map.tscn)
├── MechanicsLayer (res://Scenes/Game/Levels/mechanics_map.tscn)
├── Marker2D (name="Marker2D", SpawnPoint)
├── Mechanics/
│   ├── Door (door_component.tscn)
│   ├── PlateA (pressure_plate.tscn)
│   └── PlateB (pressure_plate.tscn)
└── CameraComponent (camera_component.tscn)

## 已知错误记录（曾被用户纠正）

- [错误] 用 PowerShell 写 .tscn 文本 → 格式错误无法解析
- [错误] 直接运行 level_2.tscn 测试游玩 → 应运行 level_manager.tscn
- [错误] 创建节点前没检查当前活动场景 → 误向 PhysicsBall.tscn 添加了关卡节点
- [错误] 没有设置 SpawnPoint NodePath → 玩家生成在世界原点 (0,0)
- [错误] 关卡谜题只需玩家单独操作即可完成 → 违反每关必须用到 Rewind+Echo 的约束