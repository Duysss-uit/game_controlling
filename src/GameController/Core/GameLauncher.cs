using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Vanara.PInvoke;

namespace GameController.Core;

public class GameLauncher
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
    private readonly IGameLaunchPlatform _platform;

    public GameLauncher() : this(new SystemGameLaunchPlatform())
    {
    }

    internal GameLauncher(IGameLaunchPlatform platform)
    {
        _platform = platform;
    }

    public async Task EnsureGameReadyAsync(
        string executablePath,
        string windowTitle,
        TimeSpan launchTimeout,
        TimeSpan postLaunchDelay,
        CancellationToken cancellationToken)
    {
        var processName = Path.GetFileNameWithoutExtension(executablePath);
        if (string.IsNullOrWhiteSpace(processName))
        {
            throw new InvalidOperationException($"Could not derive process name from executable path: {executablePath}");
        }

        if (_platform.IsProcessRunning(processName))
        {
            Console.WriteLine($"[GameLauncher] Game process '{processName}' is already running.");
            await WaitForWindowAsync(windowTitle, launchTimeout, null, cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException($"Game executable was not found: {executablePath}", executablePath);
        }

        Console.WriteLine($"[GameLauncher] Launching game: {executablePath}");

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? Directory.GetCurrentDirectory(),
            UseShellExecute = true
        };

        var launchedProcess = _platform.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start game executable: {executablePath}");

        await _platform.DelayAsync(postLaunchDelay, cancellationToken);
        await WaitForWindowAsync(windowTitle, launchTimeout, launchedProcess, cancellationToken);
    }

    private async Task WaitForWindowAsync(
        string windowTitle,
        TimeSpan launchTimeout,
        ILaunchedGameProcess? launchedProcess,
        CancellationToken cancellationToken)
    {
        var deadline = _platform.UtcNow.Add(launchTimeout);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_platform.WindowExists(windowTitle))
            {
                Console.WriteLine($"[GameLauncher] Game window '{windowTitle}' is ready.");
                return;
            }

            if (launchedProcess?.HasExited == true)
            {
                throw new InvalidOperationException("Game process exited before the game window became available.");
            }

            if (_platform.UtcNow >= deadline)
            {
                throw new TimeoutException($"Timed out waiting for game window '{windowTitle}' after {launchTimeout.TotalSeconds:0} seconds.");
            }

            await _platform.DelayAsync(PollInterval, cancellationToken);
        }
    }
}

internal interface IGameLaunchPlatform
{
    DateTimeOffset UtcNow { get; }

    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);

    bool IsProcessRunning(string processName);

    ILaunchedGameProcess? Start(ProcessStartInfo startInfo);

    bool WindowExists(string windowTitle);
}

internal interface ILaunchedGameProcess
{
    bool HasExited { get; }
}

internal sealed class SystemGameLaunchPlatform : IGameLaunchPlatform
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        return Task.Delay(delay, cancellationToken);
    }

    public bool IsProcessRunning(string processName)
    {
        return Process.GetProcessesByName(processName).Length > 0;
    }

    public ILaunchedGameProcess? Start(ProcessStartInfo startInfo)
    {
        var process = Process.Start(startInfo);
        return process is null ? null : new SystemLaunchedGameProcess(process);
    }

    public bool WindowExists(string windowTitle)
    {
        return !User32.FindWindow(null, windowTitle).IsNull;
    }
}

internal sealed class SystemLaunchedGameProcess : ILaunchedGameProcess
{
    private readonly Process _process;

    public SystemLaunchedGameProcess(Process process)
    {
        _process = process;
    }

    public bool HasExited => _process.HasExited;
}


