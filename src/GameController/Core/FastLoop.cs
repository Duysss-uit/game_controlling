using System;
using System.Threading;
using System.Threading.Tasks;
using GameController.Agent.Tools;
using GameController.Profiles;
using GameController.State;
using GameController.Vision;

namespace GameController.Core;

public class FastLoop
{
    private readonly ScreenCapture _capture;
    private readonly YoloDetector _yolo;
    private readonly StateBuilder _stateBuilder;
    private readonly IGameProfile _profile;
    private readonly SharedFrameBuffer _frameBuffer;

    public FastLoop(ScreenCapture capture, YoloDetector yolo, StateBuilder stateBuilder, IGameProfile profile, SharedFrameBuffer frameBuffer)
    {
        _capture = capture;
        _yolo = yolo;
        _stateBuilder = stateBuilder;
        _profile = profile;
        _frameBuffer = frameBuffer;
    }

    public void Start(CancellationToken cancellationToken)
    {
        Console.WriteLine("[FastLoop] Bắt đầu layer nhận diện liên tục (Vision CV) @ 30Hz.");

        // Chạy trên thread riêng để không block AgentLoop
        Task.Run(async () =>
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    // 1. Chụp màn hình (~5ms)
                    using var frame = _capture.CaptureFrame();
                    if (frame.Empty())
                    {
                        await Task.Delay(100, cancellationToken);
                        continue;
                    }

                    // 1.5. Chia sẻ frame cho LLM layer (5Hz sẽ đọc frame mới nhất)
                    _frameBuffer.UpdateFrame(frame);

                    // 2. Chạy ColorMasking cho HP và Energy (~1ms)
                    float hp = ColorAnalyzer.GetBarFillRatio(frame, _profile.HpBarRegion, ColorAnalyzer.GameColors.HpLower, ColorAnalyzer.GameColors.HpUpper);
                    float energy = ColorAnalyzer.GetBarFillRatio(frame, _profile.EnergyBarRegion, ColorAnalyzer.GameColors.EnergyLower, ColorAnalyzer.GameColors.EnergyUpper);

                    // 3. Chạy YoloDetect (~10ms với GPU)
                    var detections = _yolo.Detect(frame);

                    // 4. Update GameState
                    var newState = _stateBuilder.BuildState(detections, hp, energy);
                    
                    // Cập nhật State cho Agent Tools dùng chung
                    GameToolsPlugin.CurrentSharedState = newState;

                    // Giữ tốc độ ~30fps (Delay 33ms)
                    await Task.Delay(33, cancellationToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[FastLoop] Lỗi: {ex.Message}");
                    await Task.Delay(500, cancellationToken);
                }
            }
        }, cancellationToken);
    }
}
