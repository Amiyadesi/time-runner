# TimeRunner 原型关卡设计

> 基于固定能量池系统的关卡设计  
> 能量规则：玩家初始能量 + 关卡内水晶 = 总可用能量，预留 50 点容错空间

---

## 能量系统设计原则

### 核心规则
- 玩家不自动恢复能量
- 每关初始能量：100 点
- 关卡内放置能量水晶（每个 30 点）
- 设计目标：最优解消耗 + 50 点容错 = 总能量

### 能力消耗参考
| 能力 | 消耗 | 说明 |
|---|---:|---|
| Slow | 20 | 持续 2.5s |
| Fast | 20 | 持续 1.2s |
| Freeze | 30 | 持续 1.5s |
| Rewind | 10 起始 + 18/s | 最多 2s = 46 总消耗 |
| Echo | 15/s | 最多 3s = 45 总消耗 |
| Immunity | 70 | 持续 3s |

---

## 原型关卡 1：慢放入门 + 基础移动

### 关卡目标
- 教学：Slow 能力的使用
- 教学：能量水晶的拾取
- 验证：基础跳跃 + 冲刺手感

### 关卡布局（32x18 格）
```
起点 → [2格尖刺坑] → [能量水晶] → [移动平台段] → [3格尖刺坑] → 终点
```

### 详细设计

**段落 1：安全教学区（0-8 格）**
- 起点平台（4x2 格）
- 提示文字："按 [Slow] 减慢时间"
- 2 格尖刺坑（可直接跳过，或用 Slow 降低难度）

**段落 2：能量水晶引入（8-12 格）**
- 平台上放置第一个能量水晶（+30 能量）
- 提示："拾取水晶恢复能量"

**段落 3：移动平台挑战（12-20 格）**
- 3 个移动平台（3x1 格，速度 2 格/秒）
- 平台间距 4 格（需要跑跳）
- 不用 Slow：需要精确时机
- 用 Slow：平台变慢，容易跳上

**段落 4：综合测试（20-28 格）**
- 3 格尖刺坑（需要冲刺或 Slow + 跑跳）
- 第二个能量水晶（+30 能量）
- 终点平台

### 能量计算
- 初始能量：100
- 水晶 x2：+60
- 总能量：160

**最优解消耗：**
- Slow x2（移动平台 + 尖刺坑）= 40
- 剩余：120（容错 120 点，非常宽松）

**预期消耗：**
- 新手可能用 3-4 次 Slow = 60-80
- 剩余：80-100（仍有充足容错）

---

## 原型关卡 2：Freeze 入门 + Echo 协作

### 关卡目标
- 教学：Freeze 能力
- 教学：Echo 能力的录制与回放
- 核心机制：双压力板解谜

### 关卡布局
```
起点 → [激光段] → [双压力板谜题] → [能量水晶] → 终点
```

### 详细设计

**段落 1：Freeze 教学（0-10 格）**
- 起点平台
- 周期激光（1.5s 开/1.5s 关）
- 提示："按 [Freeze] 冻结时间"
- 解法：Freeze 后穿过静止的激光

**段落 2：双压力板谜题（10-22 格）**
- 房间布局：
  - 左侧：压力板 A
  - 右侧：压力板 B
  - 中间：门（需要 A+B 同时踩下）
- 提示："使用 Echo 创建分身"
- 解法：
  1. 录制 Echo：走到压力板 A 并停留
  2. 回放 Echo（Ghost 踩住 A）
  3. 本体去踩压力板 B
  4. 门开启

**段落 3：奖励与终点（22-28 格）**
- 能量水晶 x2（+60 能量）
- 终点平台

### 能量计算
- 初始能量：100
- 水晶 x2：+60
- 总能量：160

**最优解消耗：**
- Freeze x1（激光段）= 30
- Echo x1（2 秒录制）= 30
- 总消耗：60
- 剩余：100（容错 100 点）

**预期消耗：**
- Freeze x2（失败重试）= 60
- Echo x1-2 = 30-60
- 总消耗：90-120
- 剩余：40-70（仍有容错）

---

## 原型关卡 3：Immunity 穿梭 + 综合挑战

### 关卡目标
- 教学：Immunity 能力
- 综合：Freeze + Immunity 组合
- 挑战：能量管理（紧张但可行）

### 关卡布局
```
起点 → [快速移动障碍] → [能量水晶] → [压缩板 + 激光组合] → [终点]
```

### 详细设计

**段落 1：Immunity 教学（0-12 格）**
- 起点平台
- 快速移动的摆锤（速度 4 格/秒，无法正常通过）
- 提示："Freeze 冻结时间，然后用 Immunity 穿过"
- 解法：
  1. Freeze 冻结摆锤
  2. 开启 Immunity（保持正常移动速度）
  3. 穿过静止的摆锤

**段落 2：能量补给站（12-16 格）**
- 安全平台
- 能量水晶 x3（+90 能量）
- 提示："前方需要精确的能量管理"

**段落 3：综合挑战（16-28 格）**
- 压缩板（2 秒周期）
- 交替激光（1.2 秒周期）
- 移动平台（速度 2.5 格/秒）
- 解法（多种）：
  - 方案 A：Slow 降速 + 精确跳跃
  - 方案 B：Freeze + Immunity 直接穿过
  - 方案 C：Rewind 容错

**段落 4：终点（28-32 格）**
- 终点平台

### 能量计算
- 初始能量：100
- 水晶 x3：+90
- 总能量：190

**最优解消耗：**
- Freeze x1 = 30
- Immunity x1 = 70
- Slow x1（综合段）= 20
- 总消耗：120
- 剩余：70（容错 70 点）

**预期消耗：**
- Freeze x2 = 60
- Immunity x1 = 70
- Slow x2 或 Rewind x1 = 40-46
- 总消耗：170-176
- 剩余：14-20（紧张但可行）

---

## 关卡制作清单

### 必需组件
- [x] EnergyComponent（已修改为不自动恢复）
- [x] EnergyPickupComponent（能量水晶）
- [x] LaserComponent（激光）- 已实现
- [x] CrusherComponent（压缩板）- 已实现
- [x] ProjectileSpikeComponent（飞刺）- 已实现
- [x] ScalingSpikeComponent（缩放刺）- 已实现
- [x] SpikeComponent（尖刺）
- [x] PressurePlateComponent（压力板）
- [x] MovingPlatformComponent（已存在）
- [x] DoorComponent（已存在）

### ProjectileSpikeComponent 实现细节
- 位置：`Systems/Hazards/ProjectileSpikeComponent.cs`
- 继承自：`Node2D`
- 工作流程：警告阶段 → 发射阶段 → 飞刺移动 → 消失/返回
- 关键参数：
  - `ShootInterval`: 发射间隔（默认 2.0 秒）
  - `ProjectileSpeed`: 投射物速度（默认 200 像素/秒）
  - `WarningTime`: 警告时间（默认 0.8 秒，给玩家反应时间）
  - `MaxDistance`: 最大飞行距离（默认 300 像素）
  - `Damage`: 伤害值（默认 15）
  - `ShootDirection`: 发射方向（0=右，90=下，180=左，270=上）
  - `AffectedByTimeScale`: 是否受时间缩放影响（默认 true）
  - `ProjectileReturns`: 投射物是否返回（默认 false=消失）
- 特性：
  - 警告阶段显示闪烁指示器，给玩家 0.5-1 秒反应时间
  - 支持时间缩放（通过 TimeController）
  - 投射物可配置为消失或返回发射器
  - 自动验证配置（警告时间过短会提示）
  - 支持多个投射物同时活跃

### CrusherComponent 实现细节
- 位置：`Systems/Hazards/CrusherComponent.cs`
- 继承自：`AnimatableBody2D`
- 状态机：Wait → Crush Down → Wait → Rise Up（循环）
- 关键参数：
  - `CycleTime`: 完整周期时间（默认 4.0 秒）
  - `CrushDuration`: 压下持续时间（默认 1.0 秒）
  - `MoveDistance`: 移动距离（默认 100 像素）
  - `Damage`: 伤害值（默认 20）
  - `StartUp`: 是否从上方开始（默认 true）
  - `AffectedByTimeScale`: 是否受时间缩放影响（默认 true）
- 特性：
  - 仅在压缩阶段启用 HitBoxComponent 造成伤害
  - 使用 ease in-out 曲线实现平滑移动
  - 支持时间缩放（通过 TimeController）
  - 自动计算等待时间以匹配周期

### ScalingSpikeComponent 实现细节
- 位置：`Systems/Hazards/ScalingSpikeComponent.cs`
- 继承自：`Node2D`
- 状态机：Warning → Scaling Up → Holding → Scaling Down → Waiting（循环）
- 关键参数：
  - `ScaleMin`: 最小缩放值（默认 0.5）
  - `ScaleMax`: 最大缩放值（默认 2.0）
  - `ScaleDuration`: 缩放持续时间（默认 1.0 秒）
  - `HoldDuration`: 最大缩放保持时间（默认 0.5 秒）
  - `WarningTime`: 警告时间（默认 0.8 秒，给玩家反应时间）
  - `Damage`: 伤害值（默认 15）
  - `AffectedByTimeScale`: 是否受时间缩放影响（默认 true）
  - `EnablePathMovement`: 是否沿路径移动（默认 false）
  - `MovePath`: 移动路径（Path2D 节点路径）
  - `MoveSpeed`: 沿路径移动速度（默认 50 像素/秒）
- 特性：
  - 警告阶段显示闪烁效果（橙色闪烁），给玩家 0.5-1 秒反应时间
  - 平滑缩放动画使用 ease in-out cubic 曲线
  - 碰撞形状随缩放同步调整
  - 支持时间缩放（通过 TimeController）
  - 可选的路径移动功能（沿 Path2D 循环移动）
  - 仅在缩放和保持阶段启用伤害
  - 自动验证配置（警告时间过短或缩放范围无效会提示）

### 场景文件需求
1. `Level1_SlowIntro.tscn`
2. `Level2_FreezeEcho.tscn`
3. `Level3_ImmunityChallenge.tscn`

### 测试要点
- [ ] 能量消耗是否符合设计
- [ ] 容错空间是否足够（50 点目标）
- [ ] 教学提示是否清晰
- [ ] 机关时序是否合理
- [ ] Ghost 是否能正确触发压力板

---

## 后续优化方向

1. **动态难度**：根据玩家失败次数增加能量水晶
2. **可选挑战**：隐藏路线消耗更少能量但难度更高
3. **能量显示**：UI 显示当前能量 / 推荐剩余能量
4. **失败分析**：记录玩家最常用的能力，优化教学

