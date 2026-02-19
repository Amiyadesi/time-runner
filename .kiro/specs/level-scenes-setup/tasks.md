# Implementation Plan: Level Scenes Setup

## Overview

本实现计划将创建 TimeRunner 游戏前三关的完整场景搭建。主要包括：
1. 创建 Laser、Crusher、飞刺、缩放刺等新机关组件
2. 平衡玩家移动和技能数值
3. 搭建三个教学关卡（使用现有的 checkpoint、spike、移动平台、一次性平台等组件）
4. 确保所有陷阱给予玩家足够反应时间（不像 iWanna 那样坑人）
5. 让玩家能够使用不同的时间能力来通关

所有组件使用 C# 实现，遵循 Godot 4.6 的组件化架构。

游戏参数：
- 视口大小：640x360 像素（32x18 格）
- 格子大小：20x20 像素
- 玩家/敌人/tile 都是 1 格大小
- 当前玩家最大移动速度：200 px/s（20 格/秒）
- 当前跳跃速度区间：200-600 px/s
- 当前重力：1960.0px
- 当前冲刺速度：400 px/s，持续 0.1 秒

## Tasks

- [x] 2. 创建 LaserComponent 核心功能
  - [x] 2.1 实现 LaserComponent.cs 基础类
    - 在 Systems/Hazards/ 目录创建 LaserComponent.cs
    - 继承自 Node2D，实现周期性开关逻辑
    - 添加导出属性：CycleTime, OnDuration, Damage, StartActive, LaserColor
    - 实现 _PhysicsProcess 中的周期计算和状态更新
    - 实现 TimeController 时间缩放支持
    - _Requirements: 1.1, 1.5, 10.1_
  
  - [ ]* 2.2 为 LaserComponent 编写属性测试
    - **Property 1: Laser Hitbox State Consistency**
    - **Property 3: Laser Cycle Determinism**
    - **Property 4: Laser Time Scale Proportionality**
    - **Validates: Requirements 1.2, 1.3, 1.1, 1.5, 10.1, 10.3_
  
  - [x] 2.3 创建 Laser.tscn 场景文件
    - 在 Scenes/Game/GameOrgan/ 创建 Laser.tscn
    - 添加 LaserComponent 作为根节点
    - 添加 HitBoxComponent 子节点并配置碰撞形状
    - 添加 Line2D 或 Sprite2D 作为视觉表现
    - 添加 AnimationPlayer 用于视觉效果
    - _Requirements: 1.2, 1.3, 1.4, 14.1_
  
  - [ ]* 2.4 为 Laser 场景编写单元测试
    - 测试激光周期正确性
    - 测试 HitBox 启用/禁用与激光状态一致
    - 测试视觉更新匹配激活状态
    - 测试无效配置处理（OnDuration > CycleTime）
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.6_

- [x] 3. 创建 CrusherComponent 核心功能
  - [x] 3.1 实现 CrusherComponent.cs 基础类
    - 在 Systems/Hazards/ 创建 CrusherComponent.cs
    - 继承自 AnimatableBody2D，实现周期性移动逻辑
    - 添加导出属性：CycleTime, CrushDuration, MoveDistance, Damage, StartUp
    - 实现状态机：Wait -> Crush Down -> Wait -> Rise Up
    - 实现缓动曲线插值（ApplyEaseCurve）
    - 实现 TimeController 时间缩放支持
    - _Requirements: 2.1, 2.4, 2.5, 10.1_
  
  - [ ]* 3.2 为 CrusherComponent 编写属性测试
    - **Property 6: Crusher Hitbox Phase Consistency**
    - **Property 7: Crusher Phase Cycling**
    - **Property 8: Crusher Position Bounds**
    - **Property 10: Crusher Time Scale Proportionality**
    - **Validates: Requirements 2.2, 2.3, 2.1, 2.6, 2.5, 10.1_
  
  - [x] 3.3 创建 Crusher.tscn 场景文件
    - 在 Scenes/Game/GameOrgan/ 创建 Crusher.tscn
    - 添加 CrusherComponent (AnimatableBody2D) 作为根节点
    - 添加 CollisionShape2D 用于物理碰撞
    - 添加 HitBoxComponent 子节点用于伤害区域
    - 添加 Sprite2D 作为视觉表现
    - 添加 AnimationPlayer 用于动画效果
    - _Requirements: 2.2, 2.3, 2.6_
  
  - [ ]* 3.4 为 Crusher 场景编写单元测试
    - 测试压缩板循环所有阶段
    - 测试位置插值平滑性
    - 测试 HitBox 仅在压缩阶段启用
    - 测试时间缩放影响移动速度
    - 测试重置功能返回起始位置
    - _Requirements: 2.1, 2.4, 2.2, 2.5_

- [x] 4. 创建飞刺陷阱组件
  - [x] 4.1 实现 ProjectileSpikeComponent.cs
    - 在 Systems/Hazards/ 创建 ProjectileSpikeComponent.cs
    - 继承自 Area2D，实现周期性发射飞刺逻辑
    - 添加导出属性：ShootInterval, ProjectileSpeed, WarningTime, MaxDistance, Damage
    - 实现警告阶段（给玩家反应时间，例如 0.5-1 秒闪烁提示）
    - 实现飞刺发射和移动逻辑
    - 飞刺到达最大距离后消失或返回
    - 响应时间缩放
    - _Requirements: 新增需求_
  
  - [x] 4.2 创建 ProjectileSpike.tscn 场景
    - 在 Scenes/Game/GameOrgan/ 创建 ProjectileSpike.tscn
    - 添加发射器节点（Sprite2D 显示发射口）
    - 添加警告指示器（AnimatedSprite2D 或闪烁效果）
    - 配置飞刺预制件（Area2D + HitBoxComponent + Sprite2D）
    - 添加 AnimationPlayer 用于警告动画
    - _Requirements: 新增需求_
  
  - [x] 4.3 测试飞刺陷阱
    - 测试警告时间给玩家足够反应时间
    - 测试飞刺速度和间隔合理（不像 iWanna 那样坑人）
    - 测试时间缩放影响飞刺速度
    - 测试玩家可以使用 Slow/Freeze 能力躲避
    - _Requirements: 新增需求_

- [x] 5. 创建缩放移动刺陷阱组件
  - [x] 5.1 实现 ScalingSpikeComponent.cs
    - 在 Systems/Hazards/ 创建 ScalingSpikeComponent.cs
    - 继承自 Node2D，实现刺的放大缩小和移动逻辑
    - 添加导出属性：ScaleMin, ScaleMax, ScaleDuration, MovePath, MoveSpeed, WarningTime, Damage
    - 实现警告阶段（缩放前闪烁或颜色变化，给玩家 0.5-1 秒反应时间）
    - 实现平滑的缩放动画（使用缓动曲线）
    - 实现沿路径移动（可选）
    - 碰撞形状随缩放同步调整
    - 响应时间缩放
    - _Requirements: 新增需求_
  
  - [x] 5.2 创建 ScalingSpike.tscn 场景
    - 在 Scenes/Game/GameOrgan/ 创建 ScalingSpike.tscn
    - 添加 ScalingSpikeComponent 作为根节点
    - 添加 HitBoxComponent + CollisionShape2D（随缩放调整）
    - 添加 Sprite2D 作为刺的视觉
    - 添加警告效果（闪烁、颜色变化等）
    - 添加 AnimationPlayer 用于缩放和警告动画
    - _Requirements: 新增需求_
  
  - [x] 5.3 测试缩放刺陷阱
    - 测试警告时间给玩家足够反应时间
    - 测试缩放速度和范围合理（不突然放大压死玩家）
    - 测试碰撞形状正确随缩放调整
    - 测试时间缩放影响动画速度
    - 测试玩家可以使用时间能力应对
    - _Requirements: 新增需求_

- [x] 6. 平衡玩家移动和技能数值
  - [x] 6.1 分析当前数值和关卡需求
    - 当前玩家移动速度：400 像素/秒（20 格/秒）
    - 当前跳跃速度：200-600 像素/秒
    - 当前冲刺速度：800 像素/秒，持续 0.1 秒
    - 视口大小：640x360（32x18 格）
    - 格子大小：20x20 像素
    - 分析关卡中的跳跃距离、平台间隔、陷阱时机
    - _Requirements: 新增需求_
  
  - [x] 6.2 调整玩家基础移动数值
    - 根据 20x20 格子大小调整移动速度（建议 300-400 px/s，15-20 格/秒）
    - 调整跳跃高度以适应 2-3 格高度的平台
    - 调整冲刺距离以适应 3-4 格的间隙
    - 确保玩家在正常速度下可以完成基础跳跃
    - 确保使用 Slow 能力后仍可控制
    - _Requirements: 新增需求_
  
  - [x] 6.3 调整时间能力数值
    - 验证 Slow (0.4x) 下玩家移动和陷阱速度合理
    - 验证 Fast (1.8x) 下游戏仍可控
    - 调整能量消耗速率（确保关卡能量预算合理）
    - 调整能力冷却时间
    - 测试 Immunity 能力在 Freeze 状态下的移动速度
    - _Requirements: 新增需求_
  
  - [x] 6.4 测试数值平衡
    - 测试玩家可以完成所有基础跳跃和移动
    - 测试陷阱给予足够反应时间但仍有挑战性
    - 测试能量系统不会过于紧张或过于宽松
    - 测试不同技能组合都可行
    - 根据测试结果微调数值
    - _Requirements: 新增需求_

- [x] 7. Checkpoint - 确保所有新组件测试通过
  - 在 Godot 编辑器中测试 Laser、Crusher、飞刺、缩放刺场景
  - 验证所有陷阱给予玩家足够反应时间
  - 验证时间缩放正确影响所有机关
  - 验证伤害应用正确
  - 验证玩家数值平衡合理
  - 如有问题请询问用户

- [~] 8. 创建能量水晶和压力板场景
  - [x] 8.1 配置 EnergyPickup.tscn（使用现有场景）
    - 验证现有 EnergyPickup.tscn 使用 EnergyPickupComponent
    - 配置 RecoveryAmount = 30（标准水晶）
    - 配置 DestroyOnPickup = true
    - 确保有合适的视觉效果（发光宝石 Sprite）
    - 添加或验证闪烁动画（AnimationPlayer）
    - _Requirements: 3.1, 3.2, 3.5_
  
  - [x] 8.2 验证能量水晶收集机制
    - 验证 EnergyPickupComponent 通过 EventBus 的 "GainEnergy" 事件工作
    - 验证玩家的 EnergyComponent 正确接收能量
    - 添加视觉反馈（FloatingText 显示能量增加）
    - 添加音效反馈（收集音效）
    - 验证水晶收集后正确销毁
    - _Requirements: 3.1, 3.3, 3.4_
  
  - [x] 8.3 配置压力板场景
    - 验证现有 Button.tscn 可用作压力板
    - 配置 TriggerZoneComponent：Mode=OnStay, StayInterval=0.1f
    - 添加视觉状态反馈（按下/释放）
    - _Requirements: 4.1, 4.2, 4.3, 4.4, 14.5_

- [x] 9. 搭建 Level 1: Slow Intro
  - [x] 9.1 创建 Level1_SlowIntro.tscn 基础场景
    - 在 Scenes/Game/Levels/ 创建 Level1_SlowIntro.tscn
    - 设置场景大小为 32x18 tiles (640x360 像素)
    - 添加 TileMap 节点用于平台和墙壁
    - 添加玩家起始点（使用 Marker2D 或直接放置玩家场景）
    - 添加 Checkpoint 节点作为重生点
    - 添加终点标记
    - _Requirements: 6.1_
  
  - [x] 9.2 搭建 Level 1 的四个区域
    - 区域 1 (0-8 tiles): 安全教学区，添加 2-tile spike pit（使用 spike.tscn）
    - 区域 2 (8-12 tiles): 放置第一个能量水晶 (+30 energy)，添加 Checkpoint
    - 区域 3 (12-20 tiles): 添加 3 个移动平台（使用 MovingPlatform.tscn，速度 2 tiles/sec）
    - 区域 4 (20-28 tiles): 添加 3-tile spike pit 和第二个能量水晶，添加 Checkpoint
    - 添加 UI 提示节点（Label 或 RichTextLabel："Press [Slow] to slow time" 等）
    - _Requirements: 6.2, 6.3, 6.4, 6.5_
  
  - [x] 9.3 配置 Level 1 能量预算
    - 设置玩家初始能量为 100
    - 验证总可用能量为 160 (100 + 60)
    - 验证最优成本为 40 (2 × Slow)
    - 验证容错空间为 120
    - _Requirements: 6.1, 6.2, 9.1, 9.2, 9.3_

- [x] 10. 搭建 Level 2: Freeze Echo
  - [x] 10.1 创建 Level2_FreezeEcho.tscn 基础场景
    - 在 Scenes/Game/Levels/ 创建 Level2_FreezeEcho.tscn
    - 设置场景大小和 TileMap
    - 添加玩家起始点、Checkpoint、终点标记
    - _Requirements: 7.1_
  
  - [x] 10.2 搭建 Level 2 的三个区域
    - 区域 1 (0-10 tiles): Freeze 教学区，添加周期性 Laser (1.5s on / 1.5s off)，添加 Checkpoint
    - 区域 2 (10-22 tiles): 双压力板谜题，添加两个 Button.tscn 和一个 Door.tscn，添加 Checkpoint
    - 区域 3 (22-28 tiles): 添加 2 个能量水晶 (+60 energy)
    - 添加 UI 提示节点（"Press [Freeze]", "Use [Echo] to create a ghost"）
    - 可选：添加一次性平台（CollapsePlatform.tscn）增加挑战
    - _Requirements: 7.2, 7.3, 7.4_
  
  - [x] 10.3 实现 Level 2 双压力板谜题逻辑
    - 创建关卡脚本（C#）附加到场景根节点
    - 在 _Ready 中订阅两个压力板事件（"pressure_plate_a", "pressure_plate_b"）
    - 实现 OnPlateATriggered 和 OnPlateBTriggered 方法
    - 实现 CheckDoorCondition 方法：两个压力板同时按下时调用 Door.Open()
    - 测试 Echo 幽灵可以触发压力板
    - _Requirements: 7.5, 7.6, 12.2_
  
  - [x] 10.4 配置 Level 2 能量预算
    - 设置玩家初始能量为 100
    - 验证总可用能量为 160 (100 + 60)
    - 验证最优成本为 60 (Freeze 30 + Echo 30)
    - 验证容错空间为 100
    - _Requirements: 7.1, 7.7, 9.1, 9.2, 9.3_

- [x] 11. 搭建 Level 3: Immunity Challenge
  - [x] 11.1 创建 Level3_ImmunityChallenge.tscn 基础场景
    - 在 Scenes/Game/Levels/ 创建 Level3_ImmunityChallenge.tscn
    - 设置场景大小和 TileMap
    - 添加玩家起始点、多个 Checkpoint、终点标记
    - _Requirements: 8.1_
  
  - [x] 11.2 搭建 Level 3 的四个区域
    - 区域 1 (0-12 tiles): Immunity 教学区，创建快速移动摆锤（使用 AnimatableBody2D + HitBoxComponent），添加 Checkpoint
    - 区域 2 (12-16 tiles): 安全平台，添加 3 个能量水晶 (+90 energy)，添加 Checkpoint
    - 区域 3 (16-28 tiles): 综合挑战区，添加 Crusher (2s cycle) + 交替 Laser (1.2s cycle) + 移动平台 (2.5 tiles/sec)
    - 可选：添加飞刺陷阱或缩放刺陷阱增加挑战（确保给玩家反应时间）
    - 区域 4 (28-32 tiles): 终点平台
    - 添加 UI 提示节点（"Freeze time, then use [Immunity]", "Ahead requires precise energy management"）
    - _Requirements: 8.2, 8.3, 8.4_
  
  - [x] 11.3 创建自定义摆锤障碍物
    - 在 Scenes/Game/GameOrgan/ 创建 Pendulum.tscn
    - 使用 AnimatableBody2D 作为根节点
    - 添加 HitBoxComponent 用于伤害
    - 使用 AnimationPlayer 实现周期性摆动动画（速度 4 tiles/sec）
    - 配置为受时间缩放影响（通过 AnimationPlayer.speed_scale）
    - _Requirements: 8.2_
  
  - [x] 11.4 配置 Level 3 能量预算
    - 设置玩家初始能量为 100
    - 验证总可用能量为 190 (100 + 90)
    - 验证最优成本为 120 (Freeze 30 + Immunity 70 + Slow 20)
    - 验证容错空间为 70
    - _Requirements: 8.1, 8.5, 9.1, 9.2, 9.3_

- [x] 12. Checkpoint - 确保所有关卡可玩且平衡
  - 手动游玩测试每个关卡的完整流程
  - 验证所有能量预算计算正确
  - 验证所有时间能力按预期工作
  - 验证所有 UI 提示正确显示
  - 验证 Checkpoint 系统正常工作
  - 验证玩家数值平衡合理（移动、跳跃、冲刺）
  - 验证陷阱给予足够反应时间但仍有挑战性
  - 如有问题请询问用户

- [~] 13. 添加视觉和音效资源
  - [x] 13.1 为机关添加视觉资源
    - 为 Laser 添加红色光束 Sprite 或配置 Line2D（宽度、颜色）
    - 为 Crusher 添加重型方块 Sprite（可使用简单的 ColorRect 或 Sprite2D）
    - 为 EnergyPickup 验证或添加发光宝石 Sprite
    - 为压力板验证或添加按钮/踏板 Sprite
    - 为飞刺添加尖刺投射物 Sprite
    - 为缩放刺添加可缩放的尖刺 Sprite
    - 为摆锤添加摆锤视觉（链条 + 重物）
    - _Requirements: 14.1, 14.2, 14.5_
  
  - [x] 13.2 为机关添加音效
    - 为 Laser 添加激活音效（嗡嗡声或电流声）
    - 为 Crusher 添加撞击音效（重物落地声）
    - 为 EnergyPickup 验证或添加收集音效（清脆的叮当声）
    - 为压力板添加按下音效（咔哒声）
    - 为 Door 添加开关动画和音效（机械门声）
    - 为飞刺添加发射音效（嗖的一声）
    - 为缩放刺添加缩放音效（可选）
    - _Requirements: 14.1, 14.3, 14.4, 14.6_
  
  - [x] 13.3 添加警告视觉效果
    - 为飞刺添加警告指示器（闪烁的红色箭头或感叹号）
    - 为缩放刺添加警告效果（颜色变化或闪烁）
    - 为 Crusher 添加下落前的抖动或闪烁
    - 确保所有警告给予玩家 0.5-1 秒反应时间
    - _Requirements: 新增需求_

- [~] 14. 错误处理和边界情况
  - [x] 14.1 实现组件错误处理
    - 在 LaserComponent 中添加配置验证（OnDuration > CycleTime）
    - 在 CrusherComponent 中添加缺失 HitBox 检查
    - 在 ProjectileSpikeComponent 中添加配置验证
    - 在 ScalingSpikeComponent 中添加配置验证
    - 在所有时间缩放组件中添加 TimeController 可用性检查
    - 在 DoorComponent 中添加缺失压力板配置警告
    - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5_

- [~] 15. 性能优化和验证
  - [x] 15.1 实现性能优化
    - 配置正确的碰撞层和碰撞掩码（玩家、敌人、陷阱、触发器等）
    - 在机关不活跃时禁用碰撞监听
    - 缓存 TimeController.Instance 引用
    - 缓存频繁访问的节点引用（避免 _PhysicsProcess 中的 GetNode）
    - 使用 AnimationPlayer 而非代码实现简单动画
    - _Requirements: 15.2, 15.3_
  
  - [x] 15.2 验证性能达标
    - 在 Godot 编辑器中运行每个关卡，监控 FPS
    - 使用 Godot Profiler 检查性能瓶颈
    - 确保所有关卡保持 60 FPS
    - 确保玩家输入响应流畅（< 16ms）
    - _Requirements: 15.1, 15.2, 15.3, 15.4_

- [~] 16. Final Checkpoint - 完整测试和打磨
  - [x] 16.1 完整游玩测试
    - 从头到尾游玩所有三个关卡
    - 测试不同的技能组合和策略
    - 测试死亡和 Checkpoint 重生系统
    - 测试能量系统和水晶收集
    - 验证所有谜题可解
    - _Requirements: 所有需求_
  
  - [x] 16.2 平衡性调整
    - 根据测试结果调整陷阱时机和难度
    - 调整能量预算（如果太紧张或太宽松）
    - 调整玩家移动数值（如果感觉不流畅）
    - 调整平台间距和跳跃距离
    - 确保游戏有挑战性但不令人沮丧
    - _Requirements: 所有需求_
  
  - [x] 16.3 打磨和细节
    - 添加背景音乐（可选）
    - 添加环境装饰（背景、粒子效果等）
    - 优化 UI 提示的位置和时机
    - 添加关卡过渡效果
    - 添加胜利/失败反馈
    - _Requirements: 14.x_
  
  - [x] 16.4 最终验证
    - 验证所有机关、谜题、能量系统正常工作
    - 验证所有视觉和音效反馈正确
    - 验证性能达标
    - 验证没有明显的 bug 或卡点
    - 如有问题请询问用户，否则标记为完成
    - _Requirements: 所有需求_

## Notes

- 标记 `*` 的任务为可选任务，可以跳过以加快 MVP 开发
- 每个任务都引用了具体的需求编号以便追溯
- Checkpoint 任务确保增量验证
- 属性测试验证通用正确性属性
- 单元测试验证具体示例和边界情况
- 所有代码使用 C# 编写，遵循 Godot 4.6 和 .NET 8.0 标准
