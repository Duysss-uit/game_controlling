using System;
using OpenCvSharp;

namespace GameController.Vision;

public class ColorAnalyzer
{
    // Hàm phân tích thanh máu/năng lượng bằng cách đếm số pixel màu theo dải HSV
    public static float GetBarFillRatio(Mat frame, Rect roi, Scalar lowerHsv, Scalar upperHsv)
    {
        if (frame.Empty() || frame.Width <= 0 || frame.Height <= 0)
        {
            return 0f;
        }

        var safeRoi = ClampToFrame(roi, frame.Width, frame.Height);
        if (safeRoi.Width <= 0 || safeRoi.Height <= 0)
        {
            return 0f;
        }

        // 1. Cắt vùng ROI ra từ frame to
        using Mat roiMat = new Mat(frame, safeRoi);
        
        // 2. Chuyển sang HSV để dễ bóc tách màu (H: Hue, S: Saturation, V: Value)
        using Mat hsvMat = new Mat();
        Cv2.CvtColor(roiMat, hsvMat, ColorConversionCodes.BGR2HSV);

        // 3. Tạo mask cho màu cần đếm
        using Mat mask = new Mat();
        Cv2.InRange(hsvMat, lowerHsv, upperHsv, mask);

        // 4. Tính toán tỷ lệ
        int totalPixels = safeRoi.Width * safeRoi.Height;
        int matchingPixels = Cv2.CountNonZero(mask);

        // Trả về phần trăm (0.0 đến 1.0)
        return (float)matchingPixels / totalPixels;
    }

    private static Rect ClampToFrame(Rect roi, int frameWidth, int frameHeight)
    {
        int x = Math.Max(0, roi.X);
        int y = Math.Max(0, roi.Y);
        int right = Math.Min(frameWidth, roi.X + roi.Width);
        int bottom = Math.Min(frameHeight, roi.Y + roi.Height);

        int width = Math.Max(0, right - x);
        int height = Math.Max(0, bottom - y);
        return new Rect(x, y, width, height);
    }

    // Các dải màu chuẩn (ví dụ thiết lập ban đầu)
    public static class GameColors
    {
        // Genshin HP Bar - Màu xanh lá cây (cần fine-tune tuỳ theo bright/gamma game)
        public static readonly Scalar HpLower = new Scalar(35, 100, 100);
        public static readonly Scalar HpUpper = new Scalar(85, 255, 255);

        // Ánh sáng vàng của Burst Energy
        public static readonly Scalar EnergyLower = new Scalar(20, 100, 100);
        public static readonly Scalar EnergyUpper = new Scalar(40, 255, 255);
        
        // Skill Cooldown (khi text CD hiện lên hoặc icon đang bị làm mờ)
        // Đây chỉ là dummy, sẽ tuỳ thuộc vào profile GenshinImpactProfile.cs sau này.
    }
}
