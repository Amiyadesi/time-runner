# Project Structure

## Architecture Pattern

TimeRunner follows a component-based architecture where game entities are composed of reusable components. All C# components inherit from `ComponentBase` which extends Godot's `Node` class.

## Directory Organization

### Core Systems (`/Core`)
Foundation classes and global systems:
- `ComponentBase.cs`: Base class for all components, provides lifecycle hooks
- `EventBusBridge.cs` / `event_bus.gd`: Global event system for decoupled communication
- `GameEvents.cs`: Typed event emission helpers
- `StateCoordinator.cs`: Manages component state transitions
- `ObjectPool.cs`: Object pooling for performance

### Character & Movement (`/CharacterComponents`)
Player character implementation and movement components:
- `/Character`: Player entity definitions
- `/Components`: Movement components (jump, dash, wall climb, etc.)

### Combat System (`/Combat`)
Health, damage, and combat-related components:
- `HealthComponent.cs`: Health management
- `HitBoxComponent.cs` / `HurtBoxComponent.cs`: Collision-based damage system
- `AttackComponent.cs`: Attack behavior
- `BuffComponent.cs`: Status effects and buffs
- `KnockbackComponent.cs`: Physics-based knockback
- `RespawnComponent.cs`: Death and respawn handling

### Game Systems (`/Systems`)
Specialized game systems organized by feature:
- `/Audio`: Sound management
- `/Camera`: Camera control
- `/Checkpoint`: Save point system
- `/Debug`: Development tools
- `/GhostReplay`: Echo ability implementation (ghost recording/playback)
- `/Hazards`: Environmental hazards (spikes, crushers, lasers, projectile spikes, scaling spikes)
- `/LevelTimer`: Level timing
- `/Platform`: Moving platforms
- `/Save`: Save/load system
- `/Score`: Scoring system
- `/Time`: Time manipulation core
- `/TimeRewind`: Rewind ability implementation
- `/TimeZone`: Time-affecting areas
- `/Trigger`: Interactive triggers

### Visual Effects (`/VFX`)
Visual feedback systems:
- `/CanYing`: Afterimage effects
- `/DeathAnimated`: Death animations
- `/FloatingText`: Damage numbers and text popups
- `/HitFlash`: Hit feedback effects
- `/ScreenEffect`: Screen-space effects
- `/Trail`: Motion trails

### Content (`/Scenes`)
Game scenes and UI:
- `/Game`: Level scenes
- `/UI`: User interface screens

### Resources
- `/Assets`: Sprites, textures, tilesets
- `/Shader`: Custom shaders and shader effects
- `/Helpers`: Utility classes (Math helpers, TimeController)
- `/Docs`: Design documents (in Chinese)

## Naming Conventions

- C# files: PascalCase (e.g., `HealthComponent.cs`)
- GDScript files: snake_case (e.g., `event_bus.gd`)
- Scene files: PascalCase with .tscn extension (e.g., `health_component.tscn`)
- Components typically have both a .cs script and .tscn scene file

## Component Pattern

Components are designed to be:
1. Attached to scene nodes via composition
2. Self-contained with clear responsibilities
3. Communicate via signals/events rather than direct references
4. Configurable through exported properties in the Godot Inspector

Example: A player character node might have HealthComponent, JumpComponent, DashComponent, and TimeAbilityComponent as children.

## Autoloads (Singletons)

Global systems accessible from anywhere:
- `EventBus`: Event communication hub
- `SaveManager`: Save/load operations
- `StateCoordinator`: State management
- `TimeController`: Global time scale control
- `GuiTransitions`: UI transition effects
