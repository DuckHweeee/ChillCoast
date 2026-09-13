# Technical Preferences

<!-- Populated by /setup-engine. Updated as the user makes decisions throughout development. -->
<!-- All agents reference this file for project-specific standards and conventions. -->

## Engine & Language

- **Engine**: Unity 6000.2.8f1 (Unity 6)
- **Language**: C#
- **Rendering**: Universal Render Pipeline (URP 17.2.0) — Render Graph enabled by default
- **Physics**: Unity Physics (built-in)
- **Input**: Input System 1.14.2 (New Input System — legacy Input API deprecated)

## Naming Conventions

- **Classes**: PascalCase (e.g., `RoomLightHandler`)
- **Public Fields/Properties**: PascalCase (e.g., `MoveSpeed`)
- **Private Fields**: _camelCase (e.g., `_moveSpeed`)
- **Methods**: PascalCase (e.g., `TakeDamage()`)
- **Events/Actions**: PascalCase (e.g., `OnRoomStatusChanged`)
- **Files**: PascalCase matching class (e.g., `RoomLightHandler.cs`)
- **Scenes**: PascalCase (e.g., `MainScene.unity`)
- **Prefabs**: PascalCase (e.g., `RoomPanel.prefab`)
- **Constants**: PascalCase or UPPER_SNAKE_CASE

## Performance Budgets

- **Target Framerate**: 60fps (WebGL target)
- **Frame Budget**: 16.6ms
- **Draw Calls**: [TO BE CONFIGURED]
- **Memory Ceiling**: [TO BE CONFIGURED]

## Testing

- **Framework**: Unity Test Framework (NUnit — built-in)
- **Minimum Coverage**: [TO BE CONFIGURED]
- **Required Tests**: API sync logic, RBAC auth, room state management

## Forbidden Patterns

<!-- Add patterns that should never appear in this project's codebase -->
- [None configured yet — add as architectural decisions are made]

## Allowed Libraries / Addons

<!-- Add approved third-party dependencies here -->
- [None configured yet — add as dependencies are approved]

## Architecture Decisions Log

<!-- Quick reference linking to full ADRs in docs/architecture/ -->
- [No ADRs yet — use /architecture-decision to create one]
