using System;
using System.ComponentModel;
using System.Text.Json;
using System.Threading.Tasks;
using GameController.Input;
using GameController.State;

namespace GameController.Agent.Tools;

public class GameToolsPlugin
{
    private readonly InputController _input;
    
    // Lưu GameState mới nhất được update liên tục bởi FastLoop (Vision Layer)
    public static GameState CurrentSharedState { get; set; } = new();

    public GameToolsPlugin(InputController input)
    {
        _input = input;
    }

    [Description("Trả về trạng thái hiện tại của màn hình game chứa máu, vị trí địch và cooldown. Phải gọi hàm này để nhìn trước khi hành động.")]
    public string GetGameState()
    {
        return JsonSerializer.Serialize(CurrentSharedState, new JsonSerializerOptions { WriteIndented = true });
    }

    [Description("Nhấn và thả ngay lập tức một phím (e, q, space, w, a, s, d).")]
    public async Task<string> PressKeyAsync([Description("Tên phím cần nhấn (ví dụ: w, a, s, d, e, q, space)")] string key)
    {
        await _input.PressKeyAsync(key, 50);
        return $"[Executed] Đã nhấn phím {key}.";
    }

    [Description("Giữ một phím trong N milliseconds để chạy / di chuyển liên tục.")]
    public async Task<string> HoldKeyAsync(
        [Description("Tên phím (w, a, s, d)")] string key, 
        [Description("Thời gian giữ phím (mili giây)")] int milliseconds)
    {
        await _input.HoldKeyAsync(key, milliseconds);
        return $"[Executed] Đã giữ phím {key} trong {milliseconds}ms.";
    }

    [Description("Ngưng giữ toàn bộ các phím.")]
    public string ReleaseAllKeys()
    {
        _input.ReleaseAllKeys();
        return "[Executed] Đã thả tất cả các phím đang nhấn.";
    }

    [Description("Click chuột tại màn hình.")]
    public string ClickMouse([Description("Nút chuột (left, right)")] string button)
    {
        _input.ClickMouse(button);
        return $"[Executed] Đã click chuột {button}.";
    }

    [Description("Di chuyển chuột một khoảng dx, dy (pixel) theo cách giống con người để nhắm mục tiêu hoặc xoay góc nhìn.")]
    public async Task<string> MoveMouseAsync(
        [Description("Khoảng cách cần di chuyển theo trục X (ngang, âm qua trái, dương qua phải)")] int dx,
        [Description("Khoảng cách cần di chuyển theo trục Y (dọc, âm lên trên, dương xuống dưới)")] int dy)
    {
        await _input.MoveMouseHumanLikeAsync(dx, dy);
        return $"[Executed] Đã di chuyển chuột theo dx={dx}, dy={dy} pixel một cách tự nhiên.";
    }

    [Description("Chờ game xử lý animation (N milliseconds) trước khi đánh tiếp.")]
    public async Task<string> WaitAsync([Description("Số mili giây cần chờ")] int milliseconds)
    {
        await Task.Delay(milliseconds);
        return $"[Executed] Đã chờ {milliseconds}ms.";
    }
}
