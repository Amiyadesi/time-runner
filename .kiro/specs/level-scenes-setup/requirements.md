# Requirements Document: Level Scenes Setup

## Introduction

本需求文档定义了 TimeRunner 游戏前三关场景搭建功能的详细需求。该功能包括创建激光（Laser）和压缩板（Crusher）两种新的游戏机关组件，以及使用这些组件和现有组件搭建三个完整的教学关卡。这些关卡将逐步引导玩家学习游戏的核心时间操控机制。

## Glossary

- **System**: TimeRunner 游戏引擎和关卡系统
- **LaserComponent**: 周期性开关的激光障碍物组件
- **CrusherComponent**: 周期性上下移动的压缩板组件
- **EnergyPickupComponent**: 现有的能量水晶拾取组件
- **TriggerZoneComponent**: 现有的触发区域组件
- **HitBoxComponent**: 现有的伤害区域组件
- **DoorComponent**: 现有的门组件
- **Player**: 玩家角色实体
- **Ghost**: Echo 能力创建的幽灵回放实体
- **TimeController**: 全局时间缩放控制器
- **EventBus**: 全局事件通信系统
- **Cycle**: 周期性组件的完整循环（如激光的开-关-开）
- **Energy_Budget**: 关卡中可用的总能量值
- **Pressure_Plate**: 压力板，可被玩家或幽灵触发

## Requirements

### Requirement 1: Laser Hazard Component

**User Story:** 作为关卡设计师，我想要创建周期性开关的激光障碍物，以便设计需要时机把握的挑战。

#### Acceptance Criteria

1. WHEN LaserComponent is initialized with valid CycleTime and OnDuration THEN THE System SHALL create a functional laser that cycles between active and inactive states
2. WHEN the laser is in active state THEN THE LaserComponent SHALL enable its HitBoxComponent
3. WHEN the laser is in inactive state THEN THE LaserComponent SHALL disable its HitBoxComponent
4. WHEN the laser transitions between states THEN THE LaserComponent SHALL update its visual representation to match the current state
5. WHEN TimeController.EngineTimeScale changes AND LaserComponent.AffectedByTimeScale is true THEN THE LaserComponent SHALL adjust its cycle timing proportionally
6. WHEN OnDuration exceeds CycleTime THEN THE System SHALL clamp OnDuration to CycleTime and log a warning
7. WHEN Player collides with an active laser THEN THE HitBoxComponent SHALL apply the configured damage amount

### Requirement 2: Crusher Hazard Component

**User Story:** 作为关卡设计师，我想要创建周期性上下移动的压缩板，以便设计动态的危险区域。

#### Acceptance Criteria

1. WHEN CrusherComponent is initialized with valid parameters THEN THE System SHALL create a crusher that cycles through wait-crush-wait-rise phases
2. WHEN the crusher is in crushing phase THEN THE CrusherComponent SHALL enable its HitBoxComponent
3. WHEN the crusher is not in crushing phase THEN THE CrusherComponent SHALL disable its HitBoxComponent
4. WHEN the crusher moves THEN THE CrusherComponent SHALL interpolate position smoothly using an ease curve
5. WHEN TimeController.EngineTimeScale changes AND CrusherComponent.AffectedByTimeScale is true THEN THE CrusherComponent SHALL adjust its movement speed proportionally
6. WHEN the crusher position is calculated THEN THE System SHALL ensure the position is always between StartPosition and TargetPosition
7. WHEN Player collides with a crushing crusher THEN THE HitBoxComponent SHALL apply the configured damage amount

### Requirement 3: Energy Crystal Collection

**User Story:** 作为玩家，我想要收集能量水晶来恢复能量，以便继续使用时间操控能力。

#### Acceptance Criteria

1. WHEN Player enters an energy crystal's trigger zone THEN THE EnergyPickupComponent SHALL restore the configured energy amount to the player
2. WHEN an energy crystal is collected THEN THE System SHALL remove the crystal from the scene
3. WHEN an energy crystal is collected THEN THE System SHALL provide visual feedback (floating text showing energy gained)
4. WHEN an energy crystal is collected THEN THE System SHALL provide audio feedback (collection sound effect)
5. WHEN Player attempts to collect the same crystal multiple times THEN THE System SHALL only allow collection once

### Requirement 4: Pressure Plate Mechanism

**User Story:** 作为关卡设计师，我想要创建压力板机关，以便设计需要多个实体协作的谜题。

#### Acceptance Criteria

1. WHEN a Player or Ghost entity enters a pressure plate's trigger zone THEN THE System SHALL mark the plate as pressed
2. WHEN a Player or Ghost entity exits a pressure plate's trigger zone THEN THE System SHALL mark the plate as not pressed
3. WHEN a pressure plate state changes THEN THE System SHALL emit an event via EventBus
4. WHEN entities from other groups enter the trigger zone THEN THE System SHALL ignore them based on RequiredGroup configuration

### Requirement 5: Door Opening Logic

**User Story:** 作为关卡设计师，我想要创建需要多个压力板同时激活才能打开的门，以便设计协作谜题。

#### Acceptance Criteria

1. WHEN all required pressure plates are pressed simultaneously THEN THE DoorComponent SHALL open
2. WHEN any required pressure plate is released THEN THE DoorComponent SHALL close (if AutoClose is enabled)
3. WHEN a door opens THEN THE System SHALL disable collision on the door
4. WHEN a door closes THEN THE System SHALL enable collision on the door
5. WHEN a door state changes THEN THE System SHALL update its visual representation

### Requirement 6: Level 1 - Slow Intro

**User Story:** 作为玩家，我想要通过第一关学习 Slow 能力的使用，以便掌握基础的时间减速机制。

#### Acceptance Criteria

1. WHEN Level 1 starts THEN THE System SHALL provide the player with 100 initial energy
2. WHEN Player collects all energy crystals in Level 1 THEN THE System SHALL have provided a total of 160 energy (100 initial + 60 from crystals)
3. WHEN Player uses optimal strategy (2 Slow abilities) THEN THE System SHALL allow completion with 40 energy cost
4. WHEN Player reaches the moving platform section without Slow THEN THE System SHALL require precise timing to succeed
5. WHEN Player uses Slow on moving platforms THEN THE System SHALL reduce platform speed making jumps easier
6. WHEN Player completes Level 1 THEN THE System SHALL have taught Slow ability usage and energy crystal collection

### Requirement 7: Level 2 - Freeze Echo

**User Story:** 作为玩家，我想要通过第二关学习 Freeze 和 Echo 能力，以便掌握时间冻结和幽灵回放机制。

#### Acceptance Criteria

1. WHEN Level 2 starts THEN THE System SHALL provide the player with 100 initial energy
2. WHEN Player encounters the cyclic laser THEN THE System SHALL provide UI hint to use Freeze ability
3. WHEN Player uses Freeze on the laser THEN THE System SHALL stop the laser in its current state
4. WHEN Player reaches the dual pressure plate puzzle THEN THE System SHALL require both plates to be pressed simultaneously to open the door
5. WHEN Player records an Echo THEN THE System SHALL create a ghost that replays the recorded actions
6. WHEN the Echo ghost steps on pressure plate A AND Player steps on pressure plate B THEN THE DoorComponent SHALL open
7. WHEN Player collects all energy crystals in Level 2 THEN THE System SHALL have provided a total of 160 energy

### Requirement 8: Level 3 - Immunity Challenge

**User Story:** 作为玩家，我想要通过第三关学习 Immunity 能力和复杂的能量管理，以便掌握高级时间操控技巧。

#### Acceptance Criteria

1. WHEN Level 3 starts THEN THE System SHALL provide the player with 100 initial energy
2. WHEN Player encounters fast moving obstacles THEN THE System SHALL provide UI hint to combine Freeze and Immunity
3. WHEN Player uses Freeze THEN THE System SHALL stop all time-affected obstacles
4. WHEN Player activates Immunity during frozen time THEN THE System SHALL allow the player to move at normal speed
5. WHEN Player collects all energy crystals in Level 3 THEN THE System SHALL have provided a total of 190 energy
6. WHEN Player uses optimal strategy THEN THE System SHALL allow completion with 120 energy cost
7. WHEN Player faces the crusher and laser combination THEN THE System SHALL provide multiple valid solution approaches

### Requirement 9: Energy Budget Balance

**User Story:** 作为关卡设计师，我想要确保每个关卡的能量预算平衡，以便玩家有足够的容错空间但仍需谨慎使用能力。

#### Acceptance Criteria

1. WHEN a level is designed THEN THE System SHALL ensure TotalAvailableEnergy equals InitialEnergy plus sum of all crystal energy amounts
2. WHEN a level's energy budget is calculated THEN THE System SHALL ensure ErrorMargin is at least 50 energy points
3. WHEN a level's energy budget is calculated THEN THE System SHALL ensure TotalAvailableEnergy is at least OptimalEnergyCost plus ErrorMargin
4. WHEN Player uses more energy than optimal THEN THE System SHALL still allow level completion if within error margin

### Requirement 10: Time Scale Consistency

**User Story:** 作为开发者，我想要确保所有时间相关组件正确响应时间缩放，以便时间操控能力能够一致地影响游戏世界。

#### Acceptance Criteria

1. WHEN a component has AffectedByTimeScale set to true THEN THE System SHALL multiply the component's delta time by TimeController.EngineTimeScale
2. WHEN TimeController.EngineTimeScale changes THEN THE System SHALL immediately affect all time-scaled components in the next physics frame
3. WHEN a laser or crusher is affected by time scale THEN THE System SHALL maintain cycle phase consistency (only timing changes, not cycle count)
4. WHEN time is frozen (EngineTimeScale = 0) THEN THE System SHALL stop all time-affected component updates

### Requirement 11: Component Error Handling

**User Story:** 作为开发者，我想要组件能够优雅地处理配置错误和缺失依赖，以便提高开发调试效率。

#### Acceptance Criteria

1. WHEN LaserComponent has invalid configuration (OnDuration > CycleTime) THEN THE System SHALL clamp values and log a warning
2. WHEN CrusherComponent is missing HitBoxComponent child THEN THE System SHALL log an error and disable damage functionality but continue movement
3. WHEN an energy crystal is collected but Player has no EnergyComponent THEN THE System SHALL log an error and destroy the crystal without crashing
4. WHEN TimeController singleton is unavailable THEN THE System SHALL use default time scale (1.0) and log a warning once
5. WHEN DoorComponent has no required pressure plates configured THEN THE System SHALL log a warning

### Requirement 12: Ghost Replay Determinism

**User Story:** 作为玩家，我想要 Echo 幽灵的回放行为是确定性的，以便我能够可靠地使用它们解决谜题。

#### Acceptance Criteria

1. WHEN an Echo recording is played back multiple times THEN THE System SHALL produce identical ghost behavior each time
2. WHEN a ghost interacts with pressure plates THEN THE System SHALL trigger the plates in the same way as the player
3. WHEN a ghost replay completes THEN THE System SHALL remove the ghost entity from the scene

### Requirement 13: Hazard Collision Detection

**User Story:** 作为玩家，我想要危险物的碰撞检测准确可靠，以便游戏体验公平且可预测。

#### Acceptance Criteria

1. WHEN Player collides with an enabled hazard THEN THE System SHALL apply damage exactly once per collision
2. WHEN a hazard is disabled THEN THE System SHALL not apply damage even if collision occurs
3. WHEN Player has invincibility frames active THEN THE System SHALL not apply hazard damage
4. WHEN collision shapes overlap THEN THE System SHALL use Godot's physics engine to detect collisions accurately

### Requirement 14: Visual and Audio Feedback

**User Story:** 作为玩家，我想要清晰的视觉和音频反馈，以便我能够理解游戏状态和我的行动结果。

#### Acceptance Criteria

1. WHEN a laser activates THEN THE System SHALL make the laser visual visible and play activation sound
2. WHEN a laser deactivates THEN THE System SHALL hide the laser visual
3. WHEN a crusher impacts THEN THE System SHALL play impact sound effect
4. WHEN an energy crystal is collected THEN THE System SHALL display floating text showing energy gained and play collection sound
5. WHEN a pressure plate is pressed THEN THE System SHALL update the plate's visual state
6. WHEN a door opens or closes THEN THE System SHALL play animation and update visual state

### Requirement 15: Performance Requirements

**User Story:** 作为玩家，我想要游戏保持流畅的帧率，以便获得良好的游戏体验。

#### Acceptance Criteria

1. WHEN a level is running THEN THE System SHALL maintain at least 60 FPS on target hardware
2. WHEN all hazards update per frame THEN THE System SHALL complete updates within 5ms
3. WHEN pressure plate logic executes THEN THE System SHALL complete within 1ms
4. WHEN Player input is received THEN THE System SHALL respond within 16ms (one frame at 60 FPS)
