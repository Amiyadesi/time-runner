# Design Document: Level Scenes Setup

## Overview

本功能旨在完成 TimeRunner 游戏前三关的场景搭建工作。主要包括三个部分：
1. 删除之前添加的 EnergyPickup 组件及相关文件
2. 使用现有组件实现 Laser（激光）和 Crusher（压缩板）场景预制件
3. 基于关卡设计文档搭建前三关完整场景

设计采用 Godot 的组件化架构，复用现有的 TriggerZoneComponent、HitBoxComponent、DoorComponent 等基础组件，通过场景组合和脚本配置实现所需的游戏机关。

## Architecture

```mermaid
graph TD
    A[Level Scenes] --> B[GameOrgan Prefabs]
    B --> C[Laser]
    B --> D[Crusher]
    B --> E[Existing Components]
    E --> F[TriggerZoneComponent]
    E --> G[HitBoxComponent]
    E --> H[DoorComponent]
    E --> I[MovingPlatformComponent]
    A --> J[Level 1: Slow Intro]
    A --> K[Level 2: Freeze Echo]
    A --> L[Level 3: Immunity Challenge]
```

## Main Workflow

```mermaid
sequenceDiagram
    participant Dev as Developer
    participant Files as File System
    participant Godot as Godot Editor
    
    Dev->>Files: Delete EnergyPickup files
    Dev->>Godot: Create Laser.tscn
    Dev->>Godot: Create Crusher.tscn
    Dev->>Godot: Build Level1_SlowIntro.tscn
    Dev->>Godot: Build Level2_FreezeEcho.tscn
    Dev->>Godot: Build Level3_ImmunityChallenge.tscn
    Godot->>Dev: Test and iterate
```


## Components and Interfaces

### 1. Laser Component (已实现)

**Purpose**: 创建周期性开关的激光障碍物，接触时对玩家造成伤害

**Implementation Strategy**: 组合使用 HitBoxComponent + AnimationPlayer

**Interface**:
```csharp
public partial class LaserComponent : Node2D
{
    [Export] public float CycleTime { get; set; } = 3.0f;  // 完整周期时间
    [Export] public float OnDuration { get; set; } = 1.5f;  // 激光开启时长
    [Export] public float Damage { get; set; } = 10f;
    [Export] public bool StartActive { get; set; } = true;
    [Export] public Color LaserColor { get; set; } = Colors.Red;
    
    public bool IsActive { get; private set; }
    
    public void Activate();
    public void Deactivate();
    public void SetCycle(float cycleTime, float onDuration);
}
```

**Responsibilities**:
- 管理激光的开关周期
- 控制 HitBoxComponent 的启用/禁用
- 提供视觉反馈（Line2D 或 Sprite2D）
- 响应时间缩放（通过 TimeController）

**Scene Structure**:
```
LaserComponent (Node2D)
├── HitBoxComponent (Area2D)
│   └── CollisionShape2D
├── Visual (Line2D or Sprite2D)
└── AnimationPlayer
```

### 1.5. Projectile Spike Component (已实现)

**Purpose**: 创建周期性发射飞刺的陷阱，给玩家反应时间后发射投射物

**Implementation Strategy**: 警告系统 + 投射物管理 + HitBoxComponent

**Interface**:
```csharp
public partial class ProjectileSpikeComponent : Node2D
{
    [Export] public float ShootInterval { get; set; } = 2.0f;  // 发射间隔
    [Export] public float ProjectileSpeed { get; set; } = 200f;  // 投射物速度
    [Export] public float WarningTime { get; set; } = 0.8f;  // 警告时间
    [Export] public float MaxDistance { get; set; } = 300f;  // 最大飞行距离
    [Export] public float Damage { get; set; } = 15f;
    [Export] public float ShootDirection { get; set; } = 0f;  // 发射方向（度）
    [Export] public bool AffectedByTimeScale { get; set; } = true;
    [Export] public bool ProjectileReturns { get; set; } = false;  // 投射物是否返回
    
    public bool IsWarning { get; private set; }
    public int ActiveProjectileCount { get; }
    
    public void ForceShoot();
    public void ClearAllProjectiles();
    public void ResetTimer();
}
```

**Responsibilities**:
- 管理发射周期（警告 → 发射 → 等待）
- 显示警告指示器（闪烁动画）
- 创建和管理投射物实例
- 更新投射物位置和生命周期
- 响应时间缩放（通过 TimeController）

**Scene Structure**:
```
ProjectileSpikeComponent (Node2D)
├── WarningIndicator (Node2D)
│   └── Sprite2D (闪烁的警告图标)
├── LauncherSprite (Sprite2D)
└── [Projectiles spawned at runtime]
    └── Projectile (Area2D)
        ├── HitBoxComponent
        │   └── CollisionShape2D
        └── Sprite2D
```

### 2. Crusher Component (新建)

**Purpose**: 创建周期性上下移动的压缩板，可以压扁玩家

**Implementation Strategy**: 组合使用 AnimatableBody2D + HitBoxComponent + AnimationPlayer

**Interface**:
```csharp
public partial class CrusherComponent : AnimatableBody2D
{
    [Export] public float CycleTime { get; set; } = 4.0f;  // 完整周期时间
    [Export] public float CrushDuration { get; set; } = 1.0f;  // 压下持续时间
    [Export] public float MoveDistance { get; set; } = 100f;  // 移动距离
    [Export] public float Damage { get; set; } = 20f;
    [Export] public bool StartUp { get; set; } = true;
    [Export] public AnimationCurve MoveCurve { get; set; }
    
    public bool IsCrushing { get; private set; }
    
    public void StartCrushing();
    public void StopCrushing();
    public void ResetPosition();
}
```

**Responsibilities**:
- 管理压缩板的上下移动周期
- 在压下时造成伤害
- 提供视觉和音效反馈
- 响应时间缩放

**Scene Structure**:
```
CrusherComponent (AnimatableBody2D)
├── CollisionShape2D (物理碰撞)
├── HitBoxComponent (伤害区域)
│   └── CollisionShape2D
├── Sprite2D (视觉)
└── AnimationPlayer
```

### 3. Energy Crystal (使用现有 TriggerZoneComponent)

**Purpose**: 能量水晶拾取物，恢复玩家能量

**Implementation Strategy**: 不创建新组件，直接使用 TriggerZoneComponent + EventBus

**Configuration**:
```csharp
// 在场景中配置 TriggerZoneComponent
Mode = TriggerMode.OnEnter
MaxTriggers = 1
EventName = "energy_crystal_collected"
CustomData = { "energy_amount": 30 }
RequiredGroup = "player"
```

**Scene Structure**:
```
EnergyCrystal (Node2D)
├── TriggerZoneComponent (Area2D)
│   └── CollisionShape2D
├── Sprite2D (水晶视觉)
└── AnimationPlayer (闪烁动画)
```

### 4. Pressure Plate (使用现有 Button.tscn)

**Purpose**: 压力板，踩下时触发事件（开门等）

**Implementation**: 已存在 Button.tscn，使用 TriggerZoneComponent

**Configuration**:
```csharp
Mode = TriggerMode.OnStay
StayInterval = 0.1f
EventName = "pressure_plate_activated"
CustomData = { "plate_id": "plate_a" }
```

## Data Models

### LaserState
```csharp
public struct LaserState
{
    public bool IsActive;
    public float Timer;
    public float CycleProgress;  // 0.0 to 1.0
}
```

### CrusherState
```csharp
public struct CrusherState
{
    public bool IsCrushing;
    public float Timer;
    public Vector2 StartPosition;
    public Vector2 TargetPosition;
    public float Progress;  // 0.0 to 1.0
}
```

### LevelConfig
```csharp
public struct LevelConfig
{
    public string LevelName;
    public int InitialEnergy;
    public int EnergyCrystalCount;
    public int TotalAvailableEnergy;
    public int OptimalEnergyCost;
    public int ErrorMargin;
}
```


## Algorithmic Pseudocode

### Laser Cycle Algorithm

```csharp
// LaserComponent.cs - _PhysicsProcess
public override void _PhysicsProcess(double delta)
{
    float dt = (float)delta;
    
    // Apply time scale if affected by time manipulation
    if (AffectedByTimeScale && TimeController.Instance != null)
    {
        dt *= TimeController.Instance.EngineTimeScale;
    }
    
    _timer += dt;
    
    // Calculate cycle progress
    float cycleProgress = _timer % CycleTime;
    
    // Determine if laser should be active
    bool shouldBeActive = cycleProgress < OnDuration;
    
    if (shouldBeActive != IsActive)
    {
        IsActive = shouldBeActive;
        UpdateLaserState();
    }
}

private void UpdateLaserState()
{
    // Enable/disable hitbox
    if (_hitBox != null)
    {
        _hitBox.Enabled = IsActive;
    }
    
    // Update visual
    if (_visual != null)
    {
        _visual.Visible = IsActive;
        _visual.Modulate = IsActive ? LaserColor : Colors.Transparent;
    }
    
    // Play sound effect
    if (IsActive && _activateSound != null)
    {
        _activateSound.Play();
    }
}
```

**Preconditions**:
- LaserComponent is properly initialized with valid CycleTime and OnDuration
- HitBoxComponent child node exists
- TimeController singleton is available

**Postconditions**:
- Laser state (active/inactive) matches the cycle timing
- HitBox is enabled only when laser is active
- Visual feedback reflects current state

**Loop Invariants**:
- _timer always increases monotonically
- IsActive state is consistent with cycleProgress < OnDuration

### Crusher Movement Algorithm

```csharp
// CrusherComponent.cs - _PhysicsProcess
public override void _PhysicsProcess(double delta)
{
    float dt = (float)delta;
    
    if (AffectedByTimeScale && TimeController.Instance != null)
    {
        dt *= TimeController.Instance.EngineTimeScale;
    }
    
    _timer += dt;
    float cycleProgress = _timer % CycleTime;
    
    // State machine: Wait -> Crush Down -> Wait -> Rise Up -> Wait
    if (cycleProgress < WaitDuration)
    {
        // Waiting at top
        IsCrushing = false;
        Position = _startPosition;
    }
    else if (cycleProgress < WaitDuration + CrushDuration)
    {
        // Crushing down
        IsCrushing = true;
        float crushProgress = (cycleProgress - WaitDuration) / CrushDuration;
        float eased = ApplyEaseCurve(crushProgress);
        Position = _startPosition.Lerp(_targetPosition, eased);
        
        // Enable damage during crush
        if (_hitBox != null)
        {
            _hitBox.Enabled = true;
        }
    }
    else if (cycleProgress < WaitDuration + CrushDuration + WaitDuration)
    {
        // Waiting at bottom
        IsCrushing = false;
        Position = _targetPosition;
        
        if (_hitBox != null)
        {
            _hitBox.Enabled = false;
        }
    }
    else
    {
        // Rising up
        IsCrushing = false;
        float riseProgress = (cycleProgress - WaitDuration * 2 - CrushDuration) / CrushDuration;
        float eased = ApplyEaseCurve(riseProgress);
        Position = _targetPosition.Lerp(_startPosition, eased);
        
        if (_hitBox != null)
        {
            _hitBox.Enabled = false;
        }
    }
}

private float ApplyEaseCurve(float t)
{
    // Ease in-out for smooth acceleration/deceleration
    return t < 0.5f 
        ? 2f * t * t 
        : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
}
```

**Preconditions**:
- CrusherComponent is initialized with valid CycleTime, CrushDuration, MoveDistance
- _startPosition and _targetPosition are calculated correctly
- HitBoxComponent child exists

**Postconditions**:
- Crusher position is always between _startPosition and _targetPosition
- HitBox is enabled only during crushing phase
- Movement follows the ease curve for smooth motion

**Loop Invariants**:
- _timer increases monotonically
- Position is always valid and within bounds
- IsCrushing state matches the current phase

### Energy Crystal Collection Algorithm

```csharp
// Event handler in player's EnergyComponent or global system
private void OnEnergyCrystalCollected(Godot.Collections.Dictionary data)
{
    if (!data.ContainsKey("energy_amount")) return;
    
    float amount = (float)data["energy_amount"];
    Node trigger = data["trigger"] as Node;
    
    // Restore energy
    if (_energyComponent != null)
    {
        float oldEnergy = _energyComponent.CurrentEnergy;
        _energyComponent.Restore(amount);
        float newEnergy = _energyComponent.CurrentEnergy;
        
        // Visual feedback
        ShowFloatingText($"+{amount} Energy", Colors.Cyan);
        PlayCollectionSound();
        
        // Destroy crystal
        if (trigger != null)
        {
            // Play collection animation before destroying
            PlayCollectionAnimation(trigger);
            trigger.QueueFree();
        }
    }
}
```

**Preconditions**:
- Event data contains valid "energy_amount" key
- EnergyComponent exists on player
- Trigger node is valid

**Postconditions**:
- Player energy is increased by the specified amount (capped at max)
- Crystal is removed from scene
- Visual and audio feedback is provided


## Key Functions with Formal Specifications

### LaserComponent.UpdateLaserState()

```csharp
private void UpdateLaserState()
{
    if (_hitBox != null)
        _hitBox.Enabled = IsActive;
    
    if (_visual != null)
    {
        _visual.Visible = IsActive;
        _visual.Modulate = IsActive ? LaserColor : Colors.Transparent;
    }
}
```

**Preconditions**:
- LaserComponent is initialized
- IsActive field has been updated

**Postconditions**:
- HitBox.Enabled matches IsActive state
- Visual visibility matches IsActive state
- Visual color is LaserColor when active, transparent when inactive

**Loop Invariants**: N/A (no loops)

### CrusherComponent.CalculatePosition()

```csharp
private Vector2 CalculatePosition(float cycleProgress)
{
    if (cycleProgress < WaitDuration)
        return _startPosition;
    
    if (cycleProgress < WaitDuration + CrushDuration)
    {
        float t = (cycleProgress - WaitDuration) / CrushDuration;
        return _startPosition.Lerp(_targetPosition, ApplyEaseCurve(t));
    }
    
    if (cycleProgress < WaitDuration * 2 + CrushDuration)
        return _targetPosition;
    
    float riseT = (cycleProgress - WaitDuration * 2 - CrushDuration) / CrushDuration;
    return _targetPosition.Lerp(_startPosition, ApplyEaseCurve(riseT));
}
```

**Preconditions**:
- cycleProgress is in range [0, CycleTime]
- _startPosition and _targetPosition are valid Vector2 values
- CrushDuration > 0 and WaitDuration >= 0

**Postconditions**:
- Returns a position between _startPosition and _targetPosition
- Position follows the defined cycle phases
- Movement is smooth due to ease curve application

**Loop Invariants**: N/A (no loops)

### DoorComponent.Open() (Existing)

```csharp
public void Open()
{
    IsOpen = true;
    _autoCloseTimer = 0f;
    UpdateCollision(true);
    UpdateVisual();
}
```

**Preconditions**:
- DoorComponent is initialized
- CollisionShape2D children exist

**Postconditions**:
- IsOpen is true
- All CollisionShape2D children are disabled
- Visual modulate is set to _openColor
- _autoCloseTimer is reset to 0

**Loop Invariants**: N/A (no loops)

## Example Usage

### Creating a Laser Hazard

```csharp
// In Godot scene or via code
var laser = new LaserComponent
{
    CycleTime = 3.0f,
    OnDuration = 1.5f,
    Damage = 10f,
    LaserColor = Colors.Red,
    AffectedByTimeScale = true
};

// Add to scene
AddChild(laser);

// Laser will automatically cycle on/off
// When player touches active laser, they take damage via HitBoxComponent
```

### Creating a Crusher

```csharp
var crusher = new CrusherComponent
{
    CycleTime = 4.0f,
    CrushDuration = 1.0f,
    MoveDistance = 100f,
    Damage = 20f,
    StartUp = true
};

AddChild(crusher);

// Crusher will automatically cycle: wait -> crush down -> wait -> rise up
```

### Setting up Energy Crystal

```csharp
// In Godot scene editor:
// 1. Create Node2D named "EnergyCrystal"
// 2. Add TriggerZoneComponent as child
// 3. Configure TriggerZoneComponent:
//    - Mode: OnEnter
//    - MaxTriggers: 1
//    - EventName: "energy_crystal_collected"
//    - CustomData: { "energy_amount": 30 }
//    - RequiredGroup: "player"
// 4. Add Sprite2D for visual
// 5. Add AnimationPlayer for idle animation

// In player's energy system:
EventBusHelper.Subscribe("energy_crystal_collected", OnEnergyCrystalCollected);
```

### Setting up Pressure Plate + Door Puzzle

```csharp
// Scene setup:
// 1. Create two Button.tscn instances (pressure plates A and B)
// 2. Create Door.tscn instance
// 3. Configure each button:
//    - Mode: OnStay
//    - EventName: "pressure_plate_a" / "pressure_plate_b"
//    - CustomData: { "plate_id": "a" } / { "plate_id": "b" }

// In level script:
private bool _plateAPressed = false;
private bool _plateBPressed = false;

public override void _Ready()
{
    EventBusHelper.Subscribe("pressure_plate_a", OnPlateATriggered);
    EventBusHelper.Subscribe("pressure_plate_b", OnPlateBTriggered);
}

private void OnPlateATriggered(Godot.Collections.Dictionary data)
{
    _plateAPressed = true;
    CheckDoorCondition();
}

private void OnPlateBTriggered(Godot.Collections.Dictionary data)
{
    _plateBPressed = true;
    CheckDoorCondition();
}

private void CheckDoorCondition()
{
    if (_plateAPressed && _plateBPressed)
    {
        _door.Open();
    }
}
```


## Level Design Specifications

### Level 1: Slow Intro (关卡 1：慢放入门)

**File**: `Scenes/Game/Levels/Level1_SlowIntro.tscn`

**Objectives**:
- Teach Slow ability usage
- Teach energy crystal collection
- Verify basic jump + dash mechanics

**Layout** (32x18 tiles):
```
[Start] → [2-tile spike pit] → [Crystal] → [Moving platforms] → [3-tile spike pit] → [Crystal] → [End]
```

**Segments**:

1. **Safe Tutorial Zone (0-8 tiles)**
   - Start platform (4x2 tiles)
   - UI hint: "Press [Slow] to slow time"
   - 2-tile spike pit (can jump over, or use Slow for easier timing)

2. **Energy Crystal Introduction (8-12 tiles)**
   - Platform with first energy crystal (+30 energy)
   - UI hint: "Collect crystals to restore energy"

3. **Moving Platform Challenge (12-20 tiles)**
   - 3 moving platforms (3x1 tiles, speed 2 tiles/sec)
   - Platform spacing: 4 tiles (requires running jump)
   - Without Slow: requires precise timing
   - With Slow: platforms move slower, easier to land

4. **Comprehensive Test (20-28 tiles)**
   - 3-tile spike pit (requires dash or Slow + running jump)
   - Second energy crystal (+30 energy)
   - End platform

**Energy Budget**:
- Initial: 100
- Crystals: +60 (2 × 30)
- Total: 160
- Optimal cost: 40 (2 × Slow)
- Error margin: 120

**Required Components**:
- spike.tscn (existing)
- MovingPlatform.tscn (existing)
- EnergyCrystal (TriggerZoneComponent setup)
- TileMap for platforms

### Level 2: Freeze Echo (关卡 2：冻结与回声)

**File**: `Scenes/Game/Levels/Level2_FreezeEcho.tscn`

**Objectives**:
- Teach Freeze ability
- Teach Echo ability recording/playback
- Core mechanic: dual pressure plate puzzle

**Layout**:
```
[Start] → [Laser section] → [Dual pressure plate puzzle] → [Crystals] → [End]
```

**Segments**:

1. **Freeze Tutorial (0-10 tiles)**
   - Start platform
   - Cyclic laser (1.5s on / 1.5s off)
   - UI hint: "Press [Freeze] to freeze time"
   - Solution: Freeze, then walk through static laser

2. **Dual Pressure Plate Puzzle (10-22 tiles)**
   - Room layout:
     - Left: Pressure plate A
     - Right: Pressure plate B
     - Center: Door (requires A + B simultaneously)
   - UI hint: "Use [Echo] to create a ghost"
   - Solution:
     1. Record Echo: walk to plate A and stay
     2. Playback Echo (ghost steps on A)
     3. Player steps on plate B
     4. Door opens

3. **Reward and End (22-28 tiles)**
   - 2 energy crystals (+60 energy)
   - End platform

**Energy Budget**:
- Initial: 100
- Crystals: +60 (2 × 30)
- Total: 160
- Optimal cost: 60 (Freeze 30 + Echo 30)
- Error margin: 100

**Required Components**:
- Laser.tscn (new)
- Button.tscn (existing, for pressure plates)
- Door.tscn (existing)
- EnergyCrystal (TriggerZoneComponent setup)
- Level script for pressure plate logic

### Level 3: Immunity Challenge (关卡 3：免疫挑战)

**File**: `Scenes/Game/Levels/Level3_ImmunityChallenge.tscn`

**Objectives**:
- Teach Immunity ability
- Combine Freeze + Immunity
- Challenge: tight energy management

**Layout**:
```
[Start] → [Fast moving obstacles] → [Crystals] → [Crusher + Laser combo] → [End]
```

**Segments**:

1. **Immunity Tutorial (0-12 tiles)**
   - Start platform
   - Fast moving pendulum (speed 4 tiles/sec, impossible to pass normally)
   - UI hint: "Freeze time, then use [Immunity] to move through"
   - Solution:
     1. Freeze to stop pendulum
     2. Activate Immunity (maintain normal movement speed)
     3. Walk through frozen pendulum

2. **Energy Supply Station (12-16 tiles)**
   - Safe platform
   - 3 energy crystals (+90 energy)
   - UI hint: "Ahead requires precise energy management"

3. **Comprehensive Challenge (16-28 tiles)**
   - Crusher (2s cycle)
   - Alternating lasers (1.2s cycle)
   - Moving platform (speed 2.5 tiles/sec)
   - Solutions (multiple approaches):
     - Plan A: Slow to reduce speed + precise jumping
     - Plan B: Freeze + Immunity to walk through
     - Plan C: Rewind for error correction

4. **End (28-32 tiles)**
   - End platform

**Energy Budget**:
- Initial: 100
- Crystals: +90 (3 × 30)
- Total: 190
- Optimal cost: 120 (Freeze 30 + Immunity 70 + Slow 20)
- Error margin: 70

**Required Components**:
- Crusher.tscn (new)
- Laser.tscn (new)
- MovingPlatform.tscn (existing)
- EnergyCrystal (TriggerZoneComponent setup)
- Custom pendulum obstacle (AnimatableBody2D + HitBoxComponent)


## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system—essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Laser Hitbox State Consistency

*For any* laser component at any point in time, the hitbox enabled state must match the laser's active state.

**Validates: Requirements 1.2, 1.3**

### Property 2: Laser Visual State Consistency

*For any* laser component, when the laser transitions between active and inactive states, the visual representation must update to match the current state.

**Validates: Requirements 1.4, 14.1**

### Property 3: Laser Cycle Determinism

*For any* laser component with valid CycleTime and OnDuration, the laser state at any time t must be deterministically calculable from the cycle parameters.

**Validates: Requirements 1.1**

### Property 4: Laser Time Scale Proportionality

*For any* laser component with AffectedByTimeScale enabled, when TimeController.EngineTimeScale changes, the cycle timing must adjust proportionally while maintaining phase consistency.

**Validates: Requirements 1.5, 10.1, 10.3**

### Property 5: Laser Damage Application

*For any* active laser, when a player collides with it, the configured damage amount must be applied exactly once per collision.

**Validates: Requirements 1.7, 13.1**

### Property 6: Crusher Hitbox Phase Consistency

*For any* crusher component at any point in time, the hitbox must be enabled if and only if the crusher is in the crushing phase.

**Validates: Requirements 2.2, 2.3**

### Property 7: Crusher Phase Cycling

*For any* crusher component with valid parameters, the crusher must cycle through all phases (wait-crush-wait-rise) in the correct sequence.

**Validates: Requirements 2.1**

### Property 8: Crusher Position Bounds

*For any* crusher component at any point in time, the position must always be between StartPosition and TargetPosition (inclusive).

**Validates: Requirements 2.6**

### Property 9: Crusher Movement Smoothness

*For any* crusher component during movement phases, position interpolation must follow the configured ease curve.

**Validates: Requirements 2.4**

### Property 10: Crusher Time Scale Proportionality

*For any* crusher component with AffectedByTimeScale enabled, when TimeController.EngineTimeScale changes, the movement speed must adjust proportionally.

**Validates: Requirements 2.5, 10.1**

### Property 11: Crusher Damage Application

*For any* crusher in crushing phase, when a player collides with it, the configured damage amount must be applied.

**Validates: Requirements 2.7, 13.1**

### Property 12: Energy Crystal Single Collection

*For any* energy crystal, when collected by a player, it must restore energy exactly once and then be removed from the scene.

**Validates: Requirements 3.2, 3.5**

### Property 13: Energy Crystal Restoration

*For any* energy crystal with a configured energy amount, when collected by a player, the player's energy must increase by that amount (capped at maximum).

**Validates: Requirements 3.1**

### Property 14: Energy Crystal Feedback

*For any* energy crystal, when collected, the system must provide both visual feedback (floating text) and audio feedback (collection sound).

**Validates: Requirements 3.3, 3.4**

### Property 15: Pressure Plate Activation

*For any* pressure plate, when a player or ghost entity enters its trigger zone, the plate must be marked as pressed.

**Validates: Requirements 4.1**

### Property 16: Pressure Plate Deactivation

*For any* pressure plate, when all player and ghost entities exit its trigger zone, the plate must be marked as not pressed.

**Validates: Requirements 4.2**

### Property 17: Pressure Plate Event Emission

*For any* pressure plate, when its state changes (pressed/not pressed), an event must be emitted via EventBus.

**Validates: Requirements 4.3**

### Property 18: Pressure Plate Group Filtering

*For any* pressure plate with RequiredGroup configuration, only entities in the required group must trigger the plate.

**Validates: Requirements 4.4**

### Property 19: Door Opening Logic

*For any* door with required pressure plates, the door must be open if and only if all required plates are pressed simultaneously.

**Validates: Requirements 5.1**

### Property 20: Door Collision State

*For any* door, the collision must be disabled when open and enabled when closed.

**Validates: Requirements 5.3, 5.4**

### Property 21: Door Visual State

*For any* door, when the door state changes (open/close), the visual representation must update to match.

**Validates: Requirements 5.5**

### Property 22: Door Auto-Close

*For any* door with AutoClose enabled, when any required pressure plate is released, the door must close.

**Validates: Requirements 5.2**

### Property 23: Level Energy Conservation

*For any* level, the total available energy must equal the initial energy plus the sum of all energy crystal amounts.

**Validates: Requirements 9.1**

### Property 24: Level Energy Margin

*For any* level, the error margin must be at least 50 energy points, and total available energy must be at least optimal cost plus error margin.

**Validates: Requirements 9.2, 9.3**

### Property 25: Level Completion with Error Margin

*For any* level, if a player uses more energy than optimal but stays within the error margin, level completion must still be possible.

**Validates: Requirements 9.4**

### Property 26: Time Scale Delta Multiplication

*For any* component with AffectedByTimeScale enabled, the effective delta time must equal the base delta multiplied by TimeController.EngineTimeScale.

**Validates: Requirements 10.1**

### Property 27: Time Scale Immediate Effect

*For any* time-scaled component, when TimeController.EngineTimeScale changes, the effect must be visible in the next physics frame.

**Validates: Requirements 10.2**

### Property 28: Hazard Disable Safety

*For any* hazard that is disabled, no damage must be applied even if collision occurs.

**Validates: Requirements 13.2**

### Property 29: Pressure Plate Visual Feedback

*For any* pressure plate, when pressed or released, the visual state must update to reflect the current state.

**Validates: Requirements 14.5**

### Property 30: Crusher Impact Audio

*For any* crusher, when it reaches the bottom position (impact), an impact sound effect must be played.

**Validates: Requirements 14.3**

## Error Handling

### Error Scenario 1: Missing Energy Component

**Condition**: Energy crystal is collected but player has no EnergyComponent
**Response**: Log error message, do not crash, crystal is still consumed
**Recovery**: Player continues without energy restoration

```csharp
private void OnEnergyCrystalCollected(Godot.Collections.Dictionary data)
{
    var energy = FindEnergyComponent(player);
    if (energy == null)
    {
        GD.PrintErr("[EnergyCrystal] Player has no EnergyComponent");
        // Still destroy crystal to prevent repeated errors
        QueueFree();
        return;
    }
    energy.Restore(amount);
    QueueFree();
}
```

### Error Scenario 2: Invalid Laser Configuration

**Condition**: LaserComponent has OnDuration > CycleTime
**Response**: Clamp OnDuration to CycleTime, log warning
**Recovery**: Laser functions with corrected values

```csharp
public override void _Ready()
{
    if (OnDuration > CycleTime)
    {
        GD.PushWarning($"[LaserComponent] OnDuration ({OnDuration}) > CycleTime ({CycleTime}), clamping");
        OnDuration = CycleTime;
    }
}
```

### Error Scenario 3: Crusher Missing HitBox

**Condition**: CrusherComponent initialized without HitBoxComponent child
**Response**: Log error, disable damage functionality, continue movement
**Recovery**: Crusher moves but doesn't deal damage

```csharp
public override void _Ready()
{
    _hitBox = GetNodeOrNull<HitBoxComponent>("HitBoxComponent");
    if (_hitBox == null)
    {
        GD.PrintErr("[CrusherComponent] No HitBoxComponent found, damage disabled");
    }
    // Continue initialization
}
```

### Error Scenario 4: Door Without Required Plates

**Condition**: Door is configured but no pressure plates reference it
**Response**: Log warning, door remains closed
**Recovery**: Level designer must fix configuration

```csharp
public override void _Ready()
{
    if (_requiredPlates.Count == 0)
    {
        GD.PushWarning($"[DoorComponent] {Name} has no required pressure plates");
    }
}
```

### Error Scenario 5: Time Controller Unavailable

**Condition**: TimeController singleton is null when component tries to access it
**Response**: Use default time scale (1.0), log warning once
**Recovery**: Component functions without time manipulation effects

```csharp
private float GetEffectiveDelta(float delta)
{
    if (!AffectedByTimeScale) return delta;
    
    var tc = TimeController.Instance;
    if (tc == null)
    {
        if (!_timeControllerWarningShown)
        {
            GD.PushWarning($"[{GetType().Name}] TimeController not available");
            _timeControllerWarningShown = true;
        }
        return delta;
    }
    
    return delta * tc.EngineTimeScale;
}
```


## Testing Strategy

### Unit Testing Approach

**Test Coverage Goals**: 80% code coverage for new components

**Key Test Cases**:

1. **LaserComponent Tests**
   - Test laser cycles correctly with given CycleTime and OnDuration
   - Test hitbox enables/disables with laser state
   - Test time scale affects cycle timing
   - Test visual updates match active state
   - Test invalid configuration handling (OnDuration > CycleTime)

2. **CrusherComponent Tests**
   - Test crusher moves through all cycle phases correctly
   - Test position interpolation is smooth
   - Test hitbox only enabled during crushing phase
   - Test time scale affects movement speed
   - Test reset functionality returns to start position

3. **Energy Crystal Tests**
   - Test crystal triggers on player enter
   - Test energy is restored correctly
   - Test crystal is destroyed after collection
   - Test MaxTriggers = 1 prevents double collection
   - Test RequiredGroup filters non-player entities

4. **Pressure Plate + Door Tests**
   - Test single plate triggers correctly
   - Test dual plate logic (both required)
   - Test door opens only when all plates pressed
   - Test ghost entities can trigger plates
   - Test door auto-close if configured

### Property-Based Testing Approach

**Property Test Library**: Not applicable for Godot C# (no standard PBT library)

**Manual Property Verification**:

1. **Laser Cycle Property**
   - Property: For any valid CycleTime and OnDuration, laser state at time t should be deterministic
   - Verification: Run laser for 100 cycles, verify state matches expected pattern

2. **Crusher Position Property**
   - Property: Crusher position should always be between StartPosition and TargetPosition
   - Verification: Sample position every frame for 10 cycles, assert bounds

3. **Energy Conservation Property**
   - Property: Total energy collected should never exceed sum of all crystals
   - Verification: Track all energy gains, compare to expected total

4. **Time Scale Invariance Property**
   - Property: Cycle completion count should be independent of time scale (only timing changes)
   - Verification: Run same scenario at 0.5x, 1.0x, 2.0x speed, verify same number of cycles

### Integration Testing Approach

**Test Scenarios**:

1. **Level 1 Playthrough**
   - Automated player input simulation
   - Verify all crystals can be collected
   - Verify energy budget is sufficient
   - Verify player can reach end with optimal path

2. **Level 2 Puzzle Solution**
   - Test Echo recording and playback
   - Test ghost can trigger pressure plate
   - Test door opens when both plates pressed
   - Test door blocks player when closed

3. **Level 3 Combined Mechanics**
   - Test Freeze + Immunity combination
   - Test crusher + laser timing
   - Test energy management under pressure
   - Test multiple solution paths work

4. **Cross-Level Consistency**
   - Test all levels use same component versions
   - Test energy system works consistently
   - Test time manipulation affects all components
   - Test save/load preserves level state

**Integration Test Tools**:
- Godot's built-in scene runner
- Manual playtesting
- Debug visualization overlays
- Energy consumption tracking UI

## Performance Considerations

### Optimization Strategies

1. **Object Pooling for Crystals**
   - Reuse crystal instances instead of destroying
   - Reduces GC pressure in levels with many collectibles
   - Implementation: Use existing ObjectPool.cs

2. **Efficient Collision Detection**
   - Use appropriate collision layers/masks
   - Disable monitoring when hazards are inactive
   - Minimize collision shape complexity

3. **Animation Optimization**
   - Use AnimationPlayer for complex movements
   - Cache frequently accessed nodes
   - Avoid GetNode calls in _PhysicsProcess

4. **Time Scale Performance**
   - Cache TimeController.Instance reference
   - Only check time scale if AffectedByTimeScale = true
   - Use delta time multiplication instead of complex calculations

**Performance Targets**:
- 60 FPS on target hardware (mid-range PC)
- < 5ms per frame for all hazard updates
- < 1ms for pressure plate logic
- Instant response to player input (< 16ms)

### Memory Management

- Energy crystals: ~100 bytes each, max 10 per level = 1KB
- Lasers: ~200 bytes each, max 5 per level = 1KB
- Crushers: ~300 bytes each, max 3 per level = 1KB
- Total per level: < 5KB for all hazards (negligible)

## Security Considerations

**Not Applicable**: Single-player offline game, no network or user data concerns.

**Relevant Considerations**:
- Save file integrity: Use checksums to detect corruption
- Mod safety: Validate scene files before loading
- Resource limits: Cap max hazards per level to prevent performance issues

## Dependencies

### Existing Components (Required)
- `Core/ComponentBase.cs` - Base class for all components
- `Core/EventBusBridge.cs` + `Core/event_bus.gd` - Event system
- `Systems/Trigger/TriggerZoneComponent.cs` - Trigger zones
- `Combat/HitBoxComponent.cs` - Damage areas
- `Combat/HurtBoxComponent.cs` - Damage receivers
- `Scenes/Game/GameOrgan/DoorComponent.cs` - Doors
- `Systems/Platform/MovingPlatformComponent.cs` - Moving platforms
- `Helpers/TimeController.cs` - Time manipulation

### New Components (To Be Created)
- ✅ `Systems/Hazards/LaserComponent.cs` - Laser hazard (COMPLETED)
- ✅ `Systems/Hazards/CrusherComponent.cs` - Crusher hazard (COMPLETED)
- ✅ `Systems/Hazards/ProjectileSpikeComponent.cs` - Projectile spike hazard (COMPLETED)
- ✅ `Scenes/Game/GameOrgan/Laser.tscn` - Laser scene (COMPLETED)
- ✅ `Scenes/Game/GameOrgan/Crusher.tscn` - Crusher scene (COMPLETED)
- ⏳ `Scenes/Game/GameOrgan/ProjectileSpike.tscn` - Projectile spike scene (PENDING)
- ⏳ `Scenes/Game/GameOrgan/EnergyCrystal.tscn` - Energy crystal scene (PENDING)

### Level Scenes (To Be Created)
- `Scenes/Game/Levels/Level1_SlowIntro.tscn`
- `Scenes/Game/Levels/Level2_FreezeEcho.tscn`
- `Scenes/Game/Levels/Level3_ImmunityChallenge.tscn`

### Assets Required
- Laser sprite/texture (red beam)
- Crusher sprite/texture (heavy block)
- Energy crystal sprite (glowing gem)
- Pressure plate sprite (button/pad)
- Tileset for platforms and walls
- Sound effects: laser activate, crusher impact, crystal collect

### Godot Engine Features
- AnimatableBody2D - For moving hazards
- Area2D - For trigger zones and hitboxes
- AnimationPlayer - For complex animations
- TileMap - For level geometry
- CollisionShape2D - For all collision detection

## Files to Delete

### EnergyPickup Component Removal

The following files must be deleted as part of this feature:

1. **C# Script**:
   - `CharacterComponents/Components/EnergyPickupComponent.cs`
   - `CharacterComponents/Components/EnergyPickupComponent.cs.uid`

2. **Scene File**:
   - `Scenes/Game/GameOrgan/EnergyPickup.tscn`

3. **Editor Cache** (auto-cleaned by Godot):
   - `.godot/editor/EnergyPickup.tscn-folding-*.cfg`
   - `.godot/editor/EnergyPickup.tscn-editstate-*.cfg`

**Reason for Removal**: 
EnergyPickupComponent was a specialized component that duplicates functionality available through TriggerZoneComponent + EventBus. Using the existing trigger system provides more flexibility and maintains architectural consistency.

**Replacement Strategy**:
Energy crystals will be implemented using TriggerZoneComponent with EventBus integration, following the same pattern as other interactive objects in the game (buttons, triggers, etc.).

## Implementation Checklist

### Phase 1: Cleanup
- [ ] Delete EnergyPickupComponent.cs and .uid
- [ ] Delete EnergyPickup.tscn
- [ ] Verify no references to EnergyPickupComponent in other files
- [ ] Test project builds successfully

### Phase 2: Create Hazard Components
- [x] Create LaserComponent.cs in Systems/Hazards/ - COMPLETED
- [x] Create CrusherComponent.cs in Systems/Hazards/ - COMPLETED
- [x] Create ProjectileSpikeComponent.cs in Systems/Hazards/ - COMPLETED
- [x] Create Laser.tscn in Scenes/Game/GameOrgan/ - COMPLETED
- [x] Create Crusher.tscn in Scenes/Game/GameOrgan/ - COMPLETED
- [ ] Create ProjectileSpike.tscn in Scenes/Game/GameOrgan/
- [ ] Test hazards in isolation

### Phase 3: Create Supporting Scenes
- [ ] Create EnergyCrystal.tscn using TriggerZoneComponent
- [ ] Configure Button.tscn for pressure plates
- [ ] Test energy collection
- [ ] Test pressure plate + door interaction

### Phase 4: Build Levels
- [ ] Create Level1_SlowIntro.tscn
- [ ] Create Level2_FreezeEcho.tscn
- [ ] Create Level3_ImmunityChallenge.tscn
- [ ] Add level scripts for puzzle logic
- [ ] Place all hazards, platforms, and collectibles

### Phase 5: Testing & Polish
- [ ] Playtest each level for completion
- [ ] Verify energy budgets are correct
- [ ] Test all abilities work as expected
- [ ] Add visual polish (sprites, animations)
- [ ] Add audio feedback
- [ ] Performance testing

