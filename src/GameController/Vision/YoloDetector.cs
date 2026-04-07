using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace GameController.Vision;

public class DetectedObject
{
    public int ClassId { get; set; }
    public float Confidence { get; set; }
    public Rect BoundingBox { get; set; }
    // Vị trí định tính cho LLM dễ hiểu ("front_center", "front_left")
    public string ScreenPosition { get; set; } = string.Empty; 
}

public class YoloDetector : IDisposable
{
    private readonly InferenceSession _session;
    private readonly int _inputWidth = 640;
    private readonly int _inputHeight = 640;
    private readonly float _confidenceThreshold;

    public YoloDetector(string modelPath, float confThreshold = 0.5f)
    {
        _confidenceThreshold = confThreshold;

        // Cấu hình GPU (CUDA) cho ONNX Runtime
        var sessionOptions = new SessionOptions();
        try
        {
            sessionOptions.AppendExecutionProvider_CUDA(); // Gắn GPU NVIDIA
            Console.WriteLine("[Info] YoloDetector chạy bằng CUDA Acceleration.");
        }
        catch (Exception)
        {
            Console.WriteLine("[Warning] CUDA không khả dụng, YoloDetector sẽ fallback sang CPU.");
        }

        _session = new InferenceSession(modelPath, sessionOptions);
    }

    public List<DetectedObject> Detect(Mat frame)
    {
        // 1. Preprocess: Resize hình ảnh theo format của YOLO (thường là 640x640)
        using var resized = new Mat();
        Cv2.Resize(frame, resized, new OpenCvSharp.Size(_inputWidth, _inputHeight));
        using var rgb = new Mat();
        Cv2.CvtColor(resized, rgb, ColorConversionCodes.BGR2RGB);

        // Chuyển sang tensor float [1, 3, 640, 640]
        var tensor = ExtractPixels(rgb);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("images", tensor)
        };

        // 2. Inference
        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = _session.Run(inputs);
        var output = results.First().AsTensor<float>();

        // 3. Postprocess
        return ParseYoloV8Output(output, frame.Width, frame.Height);
    }

    private DenseTensor<float> ExtractPixels(Mat image)
    {
        var tensor = new DenseTensor<float>(new[] { 1, 3, _inputHeight, _inputWidth });
        unsafe
        {
            byte* pData = (byte*)image.DataPointer;
            int step = (int)image.Step();

            for (int y = 0; y < _inputHeight; y++)
            {
                for (int x = 0; x < _inputWidth; x++)
                {
                    int offset = y * step + x * 3;
                    tensor[0, 0, y, x] = pData[offset] / 255f;     // R
                    tensor[0, 1, y, x] = pData[offset + 1] / 255f; // G
                    tensor[0, 2, y, x] = pData[offset + 2] / 255f; // B
                }
            }
        }
        return tensor;
    }

    private List<DetectedObject> ParseYoloV8Output(Tensor<float> output, int originalWidth, int originalHeight)
    {
        var result = new List<DetectedObject>();
        
        // Output YOLOv8 dạng [1, 84, 8400] (nếu 80 classes) 
        // Trong game, nếu ta chỉ train class 0 = player, 1 = enemy thì số kênh ít hơn 84.
        // Ta parse một cách linh hoạt.
        int dimensions = output.Dimensions[1]; // Sẽ là 4 (boxes) + N (số classes)
        int elements = output.Dimensions[2];   // Thường là 8400 anchors

        float xRatio = (float)originalWidth / _inputWidth;
        float yRatio = (float)originalHeight / _inputHeight;

        for (int i = 0; i < elements; i++)
        {
            float maxConf = 0f;
            int classId = -1;

            // Bỏ qua 4 index đầu (là bounding box cx, cy, w, h)
            for (int j = 4; j < dimensions; j++)
            {
                float conf = output[0, j, i];
                if (conf > maxConf)
                {
                    maxConf = conf;
                    classId = j - 4;
                }
            }

            if (maxConf >= _confidenceThreshold)
            {
                float cx = output[0, 0, i] * xRatio;
                float cy = output[0, 1, i] * yRatio;
                float w = output[0, 2, i] * xRatio;
                float h = output[0, 3, i] * yRatio;

                int left = (int)(cx - w / 2);
                int top = (int)(cy - h / 2);

                result.Add(new DetectedObject
                {
                    ClassId = classId,
                    Confidence = maxConf,
                    BoundingBox = new Rect(left, top, (int)w, (int)h)
                    // (Sẽ map thêm thông tin vị trí ở tầng StateBuilder)
                });
            }
        }

        // TODO: Chạy thuật toán Non-Maximum Suppression (NMS) để lọc hộp chồng lấp
        return ApplyNMS(result);
    }

    private List<DetectedObject> ApplyNMS(List<DetectedObject> boxes)
    {
        // Thuật toán NMS đơn giản
        var result = new List<DetectedObject>();
        foreach (var group in boxes.GroupBy(b => b.ClassId))
        {
            var ordered = group.OrderByDescending(b => b.Confidence).ToList();
            while (ordered.Count > 0)
            {
                var best = ordered[0];
                result.Add(best);
                ordered.RemoveAt(0);

                ordered.RemoveAll(b => CalculateIoU(best.BoundingBox, b.BoundingBox) > 0.45f);
            }
        }
        return result;
    }

    private float CalculateIoU(Rect rect1, Rect rect2)
    {
        int xTopLeft = Math.Max(rect1.Left, rect2.Left);
        int yTopLeft = Math.Max(rect1.Top, rect2.Top);
        int xBottomRight = Math.Min(rect1.Right, rect2.Right);
        int yBottomRight = Math.Min(rect1.Bottom, rect2.Bottom);

        if (xBottomRight < xTopLeft || yBottomRight < yTopLeft) return 0.0f;

        float intersectionArea = (xBottomRight - xTopLeft) * (yBottomRight - yTopLeft);
        float unionArea = rect1.Width * rect1.Height + rect2.Width * rect2.Height - intersectionArea;

        return intersectionArea / unionArea;
    }

    public void Dispose()
    {
        _session?.Dispose();
    }
}
