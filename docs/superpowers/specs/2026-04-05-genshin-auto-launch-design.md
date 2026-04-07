# Genshin Auto-Launch Design

## Goal

Allow the controller to launch `GenshinImpact.exe` directly, wait until the game window is available, and only then start screen capture, the CV loop, and the LLM agent loop.

The controller does not create accounts, does not perform login, and does not interact with the launcher in this design. The user is responsible for ensuring the game can be launched directly and that any login has already been completed before the controller is used for gameplay automation.

## Scope

In scope:

- Launch `GenshinImpact.exe` from a configured absolute path
- Wait for the configured game window title to appear
- Fail startup clearly if the executable cannot be found, the process cannot be started, or the game window never appears before timeout
- Start `ScreenCapture`, `FastLoop`, and `GameAgent` only after the game window is available

Out of scope:

- Launcher automation
- Account creation
- Login automation
- Automatic game restart after runtime failure
- Recovery logic for patching, anti-cheat dialogs, or unexpected pre-game prompts

## Configuration

The existing `Game` configuration section will be extended with:

- `ExecutablePath`
- `WindowTitle`
- `LaunchTimeoutSeconds`
- `PostLaunchDelayMs`

Expected values for the current machine:

- `ExecutablePath`: `C:\Program Files\HoYoPlay\games\Genshin Impact game\GenshinImpact.exe`
- `WindowTitle`: `Genshin Impact`

## Architecture

A new `GameLauncher` component will be added under `src/GameController/Core`.

Responsibilities:

- Validate launch configuration
- Start the game executable with `Process.Start`
- Wait briefly after process creation to allow the window to initialize
- Poll for the configured window title until success or timeout
- Return success or throw a clear exception for startup failures

`Program.cs` remains the composition root and orchestrates startup in this order:

1. Read configuration
2. Launch and wait for the game window
3. Create `ScreenCapture`
4. Create and start `FastLoop`
5. Create and run `GameAgent`

## Data Flow

Startup flow:

1. Read `Game:ExecutablePath`
2. Validate the file exists
3. Start the executable
4. Wait `Game:PostLaunchDelayMs`
5. Repeatedly check whether `ScreenCapture` can find the configured `Game:WindowTitle`
6. Once found, continue normal application initialization

Runtime flow after startup remains unchanged:

- `FastLoop` captures frames and updates CV-derived state at 30 Hz
- `SharedFrameBuffer` provides the latest frame for LLM vision requests
- `GameAgent` reads the latest frame and shared state at a lower frequency

## Failure Handling

Startup failures are treated as fatal and stop the application:

- Missing executable path
- Invalid executable path
- `Process.Start` failure
- Window not found before timeout

Runtime failures remain owned by the existing loop-specific retry logic in `FastLoop` and `GameAgent`.

The first version intentionally does not attempt to relaunch the game after a startup or runtime failure. This keeps behavior predictable and avoids spawning duplicate processes.

## Verification

Verification for the initial implementation:

- `dotnet build src\GameController\GameController.csproj -c Debug`
- Run the application and confirm logs show:
  - the configured executable path is being launched
  - the game window is detected
  - `FastLoop` starts
  - `GameAgent` starts

## Implementation Notes

- No code comments should be added as part of this change
- The design should minimize changes outside `Program.cs`, configuration, and the new launcher component
- `ScreenCapture` should continue to attach by window title and should not take on process-launch responsibilities
