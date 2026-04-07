using GameController.Core;
using System.Diagnostics;
using Xunit;

namespace GameController.Tests.Core;

public class GameLauncherTests
{
    [Fact]
    public async Task EnsureGameReadyAsync_WhenExecutableDoesNotExist_ThrowsFileNotFoundException()
    {
        var launcher = new GameLauncher();

        var act = () => launcher.EnsureGameReadyAsync(
            @"C:\missing\GenshinImpact.exe",
            "Genshin Impact",
            TimeSpan.FromSeconds(1),
            TimeSpan.Zero,
            CancellationToken.None);

        await Assert.ThrowsAsync<FileNotFoundException>(act);
    }

    [Fact]
    public async Task EnsureGameReadyAsync_WhenProcessIsAlreadyRunning_SkipsLaunchAndWaitsForWindow()
    {
        var executablePath = CreateExecutablePath();

        try
        {
            var platform = new FakeGameLaunchPlatform
            {
                ProcessRunning = true,
                WindowChecks = [false, true]
            };
            var launcher = new GameLauncher(platform);

            await launcher.EnsureGameReadyAsync(
                executablePath,
                "Genshin Impact",
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(3),
                CancellationToken.None);

            Assert.Equal(["GenshinImpact"], platform.ProcessNameChecks);
            Assert.Empty(platform.StartRequests);
            Assert.Equal([TimeSpan.FromMilliseconds(500)], platform.Delays);
        }
        finally
        {
            DeleteExecutablePath(executablePath);
        }
    }

    [Fact]
    public async Task EnsureGameReadyAsync_WhenProcessIsNotRunning_LaunchesExecutableAndWaitsForWindow()
    {
        var executablePath = CreateExecutablePath();

        try
        {
            var launchedProcess = new FakeLaunchedGameProcess();
            var platform = new FakeGameLaunchPlatform
            {
                ProcessRunning = false,
                WindowChecks = [false, true],
                LaunchedProcess = launchedProcess
            };
            var launcher = new GameLauncher(platform);

            await launcher.EnsureGameReadyAsync(
                executablePath,
                "Genshin Impact",
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(3),
                CancellationToken.None);

            var startInfo = Assert.Single(platform.StartRequests);
            Assert.Equal(executablePath, startInfo.FileName);
            Assert.Equal(Path.GetDirectoryName(executablePath), startInfo.WorkingDirectory);
            Assert.True(startInfo.UseShellExecute);
            Assert.Equal(["GenshinImpact"], platform.ProcessNameChecks);
            Assert.Equal([TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(500)], platform.Delays);
        }
        finally
        {
            DeleteExecutablePath(executablePath);
        }
    }

    [Fact]
    public async Task EnsureGameReadyAsync_WhenLaunchReturnsNull_ThrowsInvalidOperationException()
    {
        var executablePath = CreateExecutablePath();

        try
        {
            var platform = new FakeGameLaunchPlatform
            {
                ProcessRunning = false,
                ReturnNullOnStart = true
            };
            var launcher = new GameLauncher(platform);

            var act = () => launcher.EnsureGameReadyAsync(
                executablePath,
                "Genshin Impact",
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(3),
                CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(act);
        }
        finally
        {
            DeleteExecutablePath(executablePath);
        }
    }

    [Fact]
    public async Task EnsureGameReadyAsync_WhenStartedProcessExitsBeforeWindowAppears_ThrowsInvalidOperationException()
    {
        var executablePath = CreateExecutablePath();

        try
        {
            var launchedProcess = new FakeLaunchedGameProcess();
            var platform = new FakeGameLaunchPlatform
            {
                ProcessRunning = false,
                WindowChecks = [false, false],
                LaunchedProcess = launchedProcess,
                OnDelay = (_, count) =>
                {
                    if (count == 2)
                    {
                        launchedProcess.HasExitedValue = true;
                    }
                }
            };
            var launcher = new GameLauncher(platform);

            var act = () => launcher.EnsureGameReadyAsync(
                executablePath,
                "Genshin Impact",
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(3),
                CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(act);
        }
        finally
        {
            DeleteExecutablePath(executablePath);
        }
    }

    private static string CreateExecutablePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var executablePath = Path.Combine(directory, "GenshinImpact.exe");
        File.WriteAllText(executablePath, "test");
        return executablePath;
    }

    private static void DeleteExecutablePath(string executablePath)
    {
        var directory = Path.GetDirectoryName(executablePath);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class FakeGameLaunchPlatform : IGameLaunchPlatform
    {
        private readonly Queue<bool> _windowChecks = new();

        public bool ProcessRunning { get; set; }

        public bool ReturnNullOnStart { get; set; }

        public FakeLaunchedGameProcess? LaunchedProcess { get; init; }

        public Action<TimeSpan, int>? OnDelay { get; init; }

        public List<TimeSpan> Delays { get; } = [];

        public List<string> ProcessNameChecks { get; } = [];

        public List<ProcessStartInfo> StartRequests { get; } = [];

        public List<bool> WindowChecks
        {
            init
            {
                foreach (var result in value)
                {
                    _windowChecks.Enqueue(result);
                }
            }
        }

        public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UnixEpoch;

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Delays.Add(delay);
            UtcNow = UtcNow.Add(delay);
            OnDelay?.Invoke(delay, Delays.Count);
            return Task.CompletedTask;
        }

        public bool IsProcessRunning(string processName)
        {
            ProcessNameChecks.Add(processName);
            return ProcessRunning;
        }

        public ILaunchedGameProcess? Start(ProcessStartInfo startInfo)
        {
            StartRequests.Add(startInfo);
            if (ReturnNullOnStart)
            {
                return null;
            }

            return LaunchedProcess ?? new FakeLaunchedGameProcess();
        }

        public bool WindowExists(string windowTitle)
        {
            if (_windowChecks.Count == 0)
            {
                return false;
            }

            return _windowChecks.Dequeue();
        }
    }

    private sealed class FakeLaunchedGameProcess : ILaunchedGameProcess
    {
        public bool HasExitedValue { get; set; }

        public bool HasExited => HasExitedValue;
    }
}
