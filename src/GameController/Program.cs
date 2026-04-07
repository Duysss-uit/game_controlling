using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using GameController.Agent;
using GameController.Agent.Tools;
using GameController.Core;
using GameController.Input;
using GameController.Profiles;
using GameController.State;
using GameController.Vision;

namespace GameController;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=================================");
        Console.WriteLine("  AI Game Controller (Net 10)  ");
        Console.WriteLine("    Pure Tool-Calling LLM Mode   ");
        Console.WriteLine("=================================");

        var configBuilder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
        var configuration = configBuilder.Build();

        string openRouterKey = configuration["LLM:ApiKey"] ?? "sk-or-v1-testkey...";
        var fallbackModels = configuration.GetSection("LLM:FallbackModels")
            .GetChildren()
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Where(v => v.IndexOf("lyria", StringComparison.OrdinalIgnoreCase) < 0)
            .ToArray();
        string yoloModelPath = configuration["Vision:YoloModelPath"] ?? "models/yolov8n.onnx";
        string executablePath = configuration["Game:ExecutablePath"] ?? @"C:\Program Files\HoYoPlay\games\Genshin Impact game\GenshinImpact.exe";
        string windowTitle = configuration["Game:WindowTitle"] ?? "Genshin Impact";
        int launchTimeoutSeconds = configuration.GetValue<int?>("Game:LaunchTimeoutSeconds") ?? 90;
        int postLaunchDelayMs = configuration.GetValue<int?>("Game:PostLaunchDelayMs") ?? 3000;

        var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (s, e) =>
        {
            Console.WriteLine("\n[System] Đang tắt hệ thống...");
            e.Cancel = true;
            cts.Cancel();
        };

        var gameLauncher = new GameLauncher();

        try
        {
            await gameLauncher.EnsureGameReadyAsync(
                executablePath,
                windowTitle,
                TimeSpan.FromSeconds(launchTimeoutSeconds),
                TimeSpan.FromMilliseconds(postLaunchDelayMs),
                cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            Console.WriteLine("[System] Đã hủy khởi động.");
            return;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[System] Không thể chuẩn bị game: {ex.Message}");
            return;
        }

        var profile = new GenshinImpactProfile();
        var stateBuilder = new StateBuilder();
        var inputController = new InputController();
        var toolsPlugin = new GameToolsPlugin(inputController);

        using var screenCapture = new ScreenCapture(windowTitle);

        YoloDetector? yoloDetector = null;
        if (File.Exists(yoloModelPath))
        {
            yoloDetector = new YoloDetector(yoloModelPath);
        }
        else
        {
            Console.WriteLine($"[Cảnh báo] Không tìm thấy file mô hình YOLO tại {yoloModelPath}. Bỏ qua nhận diện vật thể.");
        }

        using var frameBuffer = new SharedFrameBuffer(llmWidth: 1280, llmHeight: 720, jpegQuality: 95);

        var fastLoop = new FastLoop(screenCapture, yoloDetector!, stateBuilder, profile, frameBuffer);
        var gameAgent = new GameAgent(openRouterKey, toolsPlugin, frameBuffer, fallbackModels: fallbackModels);

        fastLoop.Start(cts.Token);

        try
        {
            await gameAgent.RunControlLoopAsync(cts.Token);
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine("[System] Đã thoát an toàn.");
        }

        yoloDetector?.Dispose();
    }
}
