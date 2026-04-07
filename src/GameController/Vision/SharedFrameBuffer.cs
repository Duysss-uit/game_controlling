using System;
using OpenCvSharp;

namespace GameController.Vision;

/// <summary>
/// Thread-safe buffer chia sẻ frame mới nhất giữa FastLoop (30Hz) và GameAgent (5Hz).
/// FastLoop ghi frame liên tục, GameAgent đọc frame mới nhất để gửi cho LLM.
/// </summary>
public class SharedFrameBuffer : IDisposable
{
    private Mat? _latestFrame;
    private readonly object _lock = new();
    private readonly int _llmWidth;
    private readonly int _llmHeight;
    private readonly int _jpegQuality;

    /// <summary>
    /// Khởi tạo SharedFrameBuffer.
    /// </summary>
    /// <param name="llmWidth">Chiều rộng ảnh resize cho LLM (mặc định 1280 = 720p)</param>
    /// <param name="llmHeight">Chiều cao ảnh resize cho LLM (mặc định 720 = 720p)</param>
    /// <param name="jpegQuality">Chất lượng JPEG 0-100 (mặc định 95 để đọc chữ chính xác)</param>
    public SharedFrameBuffer(int llmWidth = 1280, int llmHeight = 720, int jpegQuality = 95)
    {
        _llmWidth = llmWidth;
        _llmHeight = llmHeight;
        _jpegQuality = jpegQuality;
    }

    /// <summary>
    /// Cập nhật frame mới nhất (gọi bởi FastLoop ở 30Hz).
    /// Clone frame để tránh race condition với caller dispose.
    /// </summary>
    public void UpdateFrame(Mat frame)
    {
        lock (_lock)
        {
            _latestFrame?.Dispose();
            _latestFrame = frame.Clone();
        }
    }

    /// <summary>
    /// Lấy bản copy frame mới nhất (an toàn qua thread).
    /// </summary>
    public Mat? GetLatestFrame()
    {
        lock (_lock)
        {
            return _latestFrame?.Clone();
        }
    }

    /// <summary>
    /// Lấy frame mới nhất dưới dạng JPEG bytes (đã resize cho LLM).
    /// Resize xuống 720p + encode JPEG quality 95% để giữ chất lượng chữ.
    /// </summary>
    /// <returns>JPEG byte array, hoặc null nếu chưa có frame</returns>
    public byte[]? GetLatestFrameAsJpegBytes()
    {
        lock (_lock)
        {
            if (_latestFrame == null || _latestFrame.Empty())
                return null;

            using var resized = new Mat();
            Cv2.Resize(_latestFrame, resized, new OpenCvSharp.Size(_llmWidth, _llmHeight));

            Cv2.ImEncode(".jpg", resized, out byte[] buf,
                new ImageEncodingParam(ImwriteFlags.JpegQuality, _jpegQuality));

            return buf;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _latestFrame?.Dispose();
            _latestFrame = null;
        }
    }
}
