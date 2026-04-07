using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenAI;
using Microsoft.Extensions.AI;
using GameController.Agent.Tools;
using GameController.Vision;
using System.ClientModel;

namespace GameController.Agent;

public class GameAgent
{
    private readonly (IChatClient Client, string Model)[] _clients;
    private readonly ChatOptions _chatOptions;
    private readonly SharedFrameBuffer _frameBuffer;
    private readonly List<ChatMessage> _conversationHistory = new();

    // Giới hạn history để tránh tràn context window (mỗi message có thể chứa ảnh rất nặng)
    private const int MaxHistoryMessages = 20;

    public GameAgent(string openRouterKey, GameToolsPlugin toolsPlugin, SharedFrameBuffer frameBuffer, string[]? fallbackModels = null)
    {
        _frameBuffer = frameBuffer;

        // Khởi tạo client kết nối OpenRouter sử dụng giao thức tương thích OpenAI
        var openAiOptions = new OpenAIClientOptions { Endpoint = new Uri("https://openrouter.ai/api/v1") };
        var openAiClient = new OpenAIClient(new ApiKeyCredential(openRouterKey), openAiOptions);

        // Đăng ký tools vào Microsoft.Extensions.AI
        List<AITool> aiTools = new()
        {
            AIFunctionFactory.Create(toolsPlugin.GetGameState),
            AIFunctionFactory.Create(toolsPlugin.PressKeyAsync),
            AIFunctionFactory.Create(toolsPlugin.HoldKeyAsync),
            AIFunctionFactory.Create(toolsPlugin.ReleaseAllKeys),
            AIFunctionFactory.Create(toolsPlugin.ClickMouse),
            AIFunctionFactory.Create(toolsPlugin.WaitAsync)
        };

        _chatOptions = new ChatOptions { Tools = aiTools };

        // Model mặc định phải hỗ trợ vision + tool calling
        var models = fallbackModels != null && fallbackModels.Length > 0 ? fallbackModels : new[]
        {
            "google/gemini-2.5-flash",
            "openai/gpt-4o-mini",
            "google/gemini-2.0-flash-001"
        };

        // Tạo IChatClient cho từng model, có auto function invocation
        _clients = models.Select(m =>
        {
            IChatClient client = openAiClient.GetChatClient(m).AsIChatClient()
                .AsBuilder()
                .UseFunctionInvocation() // Tự động gọi tools khi LLM yêu cầu
                .Build();
            return (Client: client, Model: m);
        }).ToArray();

        // Khởi tạo system prompt
        _conversationHistory.Add(new ChatMessage(ChatRole.System, GamePrompts.SystemPrompt));
    }

    public async Task RunControlLoopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[GameAgent] Agent Vision Loop Started (5Hz). Gửi ảnh trực tiếp cho LLM...");

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Lấy frame mới nhất từ SharedFrameBuffer (đã resize 720p + JPEG 95%)
                byte[]? frameJpeg = _frameBuffer.GetLatestFrameAsJpegBytes();

                // Tạo message multimodal (text + ảnh chụp màn hình)
                var contents = new List<AIContent>
                {
                    new TextContent("Đây là ảnh chụp màn hình game hiện tại. Quan sát và thực hiện hành động phù hợp. Gọi GetGameState() nếu cần dữ liệu số chi tiết (HP, vị trí địch).")
                };

                if (frameJpeg != null)
                {
                    contents.Add(new DataContent(frameJpeg, "image/jpeg"));
                    Console.WriteLine($"[GameAgent] Gửi frame ({frameJpeg.Length / 1024}KB) cho LLM...");
                }
                else
                {
                    Console.WriteLine("[GameAgent] Chưa có frame từ CV layer, chỉ gửi text.");
                }

                var userMessage = new ChatMessage(ChatRole.User, contents);
                _conversationHistory.Add(userMessage);

                // Trim history trước khi gửi (xóa ảnh cũ, giới hạn số message)
                TrimHistory();

                bool success = false;
                Exception? lastEx = null;

                foreach (var (client, model) in _clients)
                {
                    try
                    {
                        // Gửi multimodal request. UseFunctionInvocation() tự động gọi tools
                        // và thêm intermediate messages (tool calls + results) vào _conversationHistory
                        var response = await client.GetResponseAsync(
                            _conversationHistory,
                            _chatOptions,
                            cancellationToken);

                        // Thêm phản hồi cuối cùng của assistant vào history
                        if (response.Messages != null)
                        {
                            foreach (var msg in response.Messages)
                            {
                                _conversationHistory.Add(msg);
                            }
                        }

                        // Log phản hồi text cuối (nếu có)
                        var lastText = response.Messages?.LastOrDefault()?.Text;
                        if (!string.IsNullOrWhiteSpace(lastText))
                        {
                            Console.WriteLine($"[Agent - {model}] {lastText}");
                        }

                        success = true;
                        break; // Model này thành công, bỏ qua fallback
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[GameAgent - {model}] Error: {ex.Message}. Thử model tiếp theo...");
                        lastEx = ex;
                    }
                }

                if (!success)
                {
                    Console.WriteLine($"[GameAgent] Tất cả model đều lỗi: {lastEx?.Message}");
                }

                // 5Hz target = 200ms giữa các lần gọi (thực tế sẽ chậm hơn vì LLM latency)
                await Task.Delay(200, cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GameAgent] Lỗi nghiêm trọng vòng lặp: {ex.Message}");
                await Task.Delay(2000, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Dọn dẹp history: xóa image content cũ và giới hạn số message.
    /// Chỉ giữ ảnh ở message user MỚI NHẤT để tiết kiệm token.
    /// </summary>
    private void TrimHistory()
    {
        // Tìm vị trí user message cuối cùng (chứa ảnh mới nhất)
        int lastUserIdx = -1;
        for (int i = _conversationHistory.Count - 1; i >= 0; i--)
        {
            if (_conversationHistory[i].Role == ChatRole.User)
            {
                lastUserIdx = i;
                break;
            }
        }

        // Xóa ImageContent khỏi mọi user message CŨ (chỉ giữ text)
        for (int i = 1; i < _conversationHistory.Count; i++)
        {
            if (i == lastUserIdx) continue; // Giữ ảnh ở message mới nhất

            var msg = _conversationHistory[i];
            if (msg.Role == ChatRole.User && msg.Contents != null)
            {
                bool hasImage = msg.Contents.Any(c => c is DataContent dc && dc.HasTopLevelMediaType("image"));
                if (hasImage)
                {
                    var textOnly = msg.Contents.Where(c => c is not DataContent dc2 || !dc2.HasTopLevelMediaType("image")).ToList();
                    _conversationHistory[i] = new ChatMessage(ChatRole.User, textOnly);
                }
            }
        }

        // Giới hạn tổng số message (giữ system prompt + N message cuối)
        while (_conversationHistory.Count > MaxHistoryMessages + 1)
        {
            _conversationHistory.RemoveAt(1); // Xóa message cũ nhất (sau system prompt)
        }
    }
}
