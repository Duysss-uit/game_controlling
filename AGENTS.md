# Repository Guidelines

## Project Structure & Module Organization
The codebase is a Windows-focused .NET app under `src/GameController`.

- `Program.cs`: composition root and startup flow.
- `Core/`: runtime loops (for example `FastLoop`).
- `Vision/`: screen capture, YOLO detection, color-based analyzers.
- `State/`: transforms raw detections into shared `GameState`.
- `Agent/` and `Agent/Tools/`: LLM agent loop and tool-call surface.
- `Input/`: keyboard/mouse control via Win32 wrappers.
- `Profiles/`: per-game/profile coordinates and behavior contracts.
- `PLAN.md`: high-level architecture and delivery plan.

Do not edit `bin/` or `obj/`; they are build artifacts.

## Build, Test, and Development Commands
Run commands from repository root:

- `dotnet restore src/GameController/GameController.csproj` - restore NuGet packages.
- `dotnet build src/GameController/GameController.csproj -c Debug` - compile locally.
- `dotnet run --project src/GameController/GameController.csproj` - run the controller.

No test project is committed yet. When tests are added, prefer a `tests/` sibling folder and run `dotnet test`.

## Coding Style & Naming Conventions
Follow existing C# conventions in this repo:

- 4-space indentation, file-scoped namespaces, nullable enabled.
- `PascalCase` for types/methods/properties, `camelCase` for locals/parameters, `_camelCase` for private fields.
- Keep interfaces prefixed with `I` (for example `IGameProfile`).
- Async methods should end with `Async` (for example `RunControlLoopAsync`).
- Keep classes focused by module boundary (`Vision`, `State`, `Agent`, `Input`).

## Testing Guidelines
Preferred stack: xUnit + `dotnet test`.

- Name test files as `<ClassName>Tests.cs`.
- Name tests as `MethodName_Condition_ExpectedResult`.
- Prioritize coverage for `StateBuilder`, `GameToolsPlugin`, and failure paths in `FastLoop`/`GameAgent`.

## Commit & Pull Request Guidelines
Git metadata is not available in this workspace, so no existing commit pattern could be derived here. Use:

- Conventional-style commits, e.g. `feat(agent): add wait tool throttling`.
- Small, scoped commits with clear intent and affected module.
- PRs should include: summary, risk/rollback notes, test evidence (`dotnet build`/`dotnet test` output), and linked issue/task.

## Security & Configuration Tips
Keep secrets out of source control.

- Store `LLM:ApiKey` outside committed config (environment variables or local overrides).
- Keep model paths and window titles configurable via `appsettings.json`.
