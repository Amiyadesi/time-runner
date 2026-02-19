# Time Runner 当前实现状态总结 (v0.2)

> 基于现有代码库的实际实现情况梳理，涵盖已完成的核心机制与参数。

## 1. 核心架构与系统

| 系统模块 | 实现状态 | 详细说明 |
|---|---|---|
| **时间控制器** | ✅ 已完成 | `TimeController` 单例，支持全局 `Engine.TimeScale` 控制，支持 `Exclude` 排除列表（时间免疫基础）。 |
| **能量系统** | ✅ 已完成 | `EnergyComponent`，支持消耗判定、手动补充（`AddEnergy`）、不足回调。默认关闭自动恢复，改为水晶拾取补充机制。 |
| **能力总控** | ✅ 已完成 | `TimeAbilityComponent`，统一管理 Slow/Fast/Freeze/Rewind/Echo/Immunity 六大能力。 |
| **时间倒流** | ✅ 已完成 | `TimeRewindComponent`，支持玩家状态回溯。 |
| **输入系统** | ✅ 已完成 | `InputComponent`，支持缓冲（Buffer）、多端输入（AI/Player）。 |
| **存档系统** | ✅ 已完成 | `SaveManager`，支持 JSON 序列化。 |

---

## 2. 玩家能力与数值 (基于 CharacterComponents)

### 移动与跳跃
| 能力 | 参数 (当前代码值) | 说明 |
|---|---|---|
| **跳跃** | 200~600 Speed | 支持蓄力跳（长按跳得高）。 |
| **二段跳** | ✅ 支持 | `JumpComponent` 新增 `MaxJumpCount`，支持空中跳跃。 |
| **土狼时间** | 0.2s | `CoyoteTime`，离开平台后短暂时间内仍可起跳。 |
| **预输入** | 0.15s | `PreJumpTime`，落地前提前按跳可触发。 |
| **冲刺** | 800 Speed, 0.1s | 瞬间速度爆发，支持多段冲刺 (`MaxDashCount` 可配置)。 |
| **墙面动作** | ✅ 支持 | `WallClimbComponent`，支持滑墙 (`WallSlide`)、墙跳 (`WallJump`)、墙面冲刺蓄力。 |

### 时间能力 (TimeAbilityComponent)
所有能力均受 `EnergyComponent` 限制，且支持动态解锁 (`Unlocked` 开关)。

| 能力 | 效果 | 消耗/冷却 | 实现逻辑 |
|---|---|---|---|
| **慢放 (Slow)** | 0.4x 时间流速 | 20 能量, 4s CD | 修改 `Engine.TimeScale`。 |
| **快进 (Fast)** | 1.8x 时间流速 | 20 能量, 5s CD | 修改 `Engine.TimeScale`。 |
| **冻结 (Freeze)** | 全局静止 (0x) | 30 能量, 6s CD | `TimeController.SetTimeFreeze(true)`。 |
| **倒流 (Rewind)** | 回溯 2.0s | 10 起始 + 18/s | `TimeRewindComponent` 记录快照并插值回放。 |
| **回声 (Echo)** | 生成残影回放 | 15/s, 3s CD | `GhostReplayComponent` 录制玩家动作并生成具象化 Ghost (带碰撞)。 |
| **免疫 (Immunity)**| 自身不受时间影响 | 70 能量, 15s CD | 激活 `Character.TimeImmune`，在冻结/慢放时保持原速。 |

---

## 3. 机关与交互

| 组件 | 状态 | 说明 |
|---|---|---|
| **Ghost** | ✅ 实体化 | Ghost 拥有碰撞体，可触发压力板、挡子弹等物理交互。 |
| **时间区域** | ✅ `TimeZone` | 进入区域改变时间流速，支持对玩家/敌人分别生效。 |
| **门/机关** | ✅ 基础 | 支持信号连接 (`DoorComponent`)。 |
| **复活** | ✅ `Respawn` | 支持死亡回调、位置重置、状态恢复。 |

### 环境陷阱 (Hazards)
| 陷阱类型 | 参数 | 说明 |
|---|---|---|
| **尖刺 (Spike)** | 伤害: 1.0, 间隔: 0.5s | `SpikeComponent` - 接触伤害区域，支持即死模式 (`InstantKill`)。 |
| **挤压机关 (Crusher)** | 伤害: 5.0, 周期可配置 | `CrusherComponent` - 周期性挤压陷阱，支持预警、挤压、回缩状态，可受时间缩放影响。 |

---

## 4. 差异点备注

- **Grid 系统**: 目前维持 **20x20** (MVP 设计)，未采用 24x24。
- **冲刺**: 实现为瞬间冲刺 (Dash)，而非持续奔跑 (Sprint)。
- **Ghost**: 已实现为物理实体，符合“时间回声”的高级需求。
- **附着物体倒流**: `TimeRewindComponent` 支持检测并同步倒流附近的平台、陷阱等物体（通过 `RewindAttachedObjects` 和 `AttachedObjectGroups` 配置，检测半径 `AttachedObjectDetectionRadius` 默认 50px）。
