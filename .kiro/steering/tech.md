# Technology Stack

## Engine & Framework

- Godot Engine 4.6 (GL Compatibility renderer)
- .NET 8.0 / C# for game logic
- GDScript for utility scripts and event systems
- Physics: Jolt Physics (3D), Godot's built-in 2D physics

## Project Structure

TimeRunner uses a hybrid C#/GDScript architecture:
- Core game logic and components are written in C#
- Event bus and utility helpers use GDScript
- Scene files (.tscn) define entity composition

### C#/GDScript Interop

When connecting to C# signals from GDScript:
- C# signals use PascalCase naming (e.g., `AbilityTriggered`)
- GDScript signals use snake_case naming (e.g., `ability_triggered`)
- Always check if signal exists using `has_signal()` before connecting
- Example: `if comp.has_signal("AbilityTriggered"): comp.connect("AbilityTriggered", callback)`

## Build System

The project uses Godot.NET.Sdk 4.6.1 with the following configuration:
- Target Framework: .NET 8.0 (net9.0 for Android builds)
- Dynamic loading enabled for hot-reload support
- Assembly name: TimeRunner

## Common Commands

Since this is a Godot project, most operations are performed through the Godot Editor:

- Open project: Launch Godot Editor and open `project.godot`
- Run game: Press F5 in Godot Editor or use "Run Project" button
- Build C# solution: Godot automatically builds when running, or use "Build" menu in editor
- Export: Use "Project > Export" in Godot Editor

For C# development:
- The solution file is `TimeRunner.sln`
- Can be opened in Rider, Visual Studio, or VS Code with C# extensions
- Godot handles compilation automatically when running the project

## Dependencies

- Godot addon: simple-gui-transitions (for UI transitions)
- No external NuGet packages (uses Godot's built-in APIs)

## Configuration Files

- `project.godot`: Main engine configuration, autoloads, input mappings, display settings
- `TimeRunner.csproj`: C# project configuration
- `.editorconfig`: UTF-8 encoding standard
