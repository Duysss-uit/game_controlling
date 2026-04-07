using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Vanara.PInvoke;

namespace GameController.Input;

public class InputController
{
    // Ánh xạ phím đơn giản sang Virtual-Key Code
    private readonly Dictionary<string, ushort> _keyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "w", 0x57 },
        { "a", 0x41 },
        { "s", 0x53 },
        { "d", 0x44 },
        { "e", 0x45 },
        { "q", 0x51 },
        { "space", 0x20 },
        { "shift", 0x10 },
        { "esc", 0x1B }
    };

    public async Task PressKeyAsync(string key, int durationMs = 50)
    {
        if (!_keyMap.TryGetValue(key, out var vkCode)) return;

        SendKeyboardInput(vkCode, keyDown: true);
        await Task.Delay(durationMs);
        SendKeyboardInput(vkCode, keyDown: false);
    }

    public async Task HoldKeyAsync(string key, int durationMs)
    {
        if (!_keyMap.TryGetValue(key, out var vkCode)) return;

        SendKeyboardInput(vkCode, keyDown: true);
        await Task.Delay(durationMs);
        SendKeyboardInput(vkCode, keyDown: false);
    }

    public void ReleaseAllKeys()
    {
        // Chống kẹt phím
        foreach (var vkCode in _keyMap.Values)
        {
            SendKeyboardInput(vkCode, keyDown: false);
        }
    }

    public void ClickMouse(string button = "left")
    {
        uint flags = button.ToLower() == "right"
            ? (uint)(User32.MOUSEEVENTF.MOUSEEVENTF_RIGHTDOWN | User32.MOUSEEVENTF.MOUSEEVENTF_RIGHTUP)
            : (uint)(User32.MOUSEEVENTF.MOUSEEVENTF_LEFTDOWN | User32.MOUSEEVENTF.MOUSEEVENTF_LEFTUP);

        var input = new User32.INPUT
        {
            type = User32.INPUTTYPE.INPUT_MOUSE,
            mi = new User32.MOUSEINPUT { dwFlags = (User32.MOUSEEVENTF)flags }
        };

        User32.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(User32.INPUT)));
    }

    public void MoveMouseRelative(int dx, int dy)
    {
        var input = new User32.INPUT
        {
            type = User32.INPUTTYPE.INPUT_MOUSE,
            mi = new User32.MOUSEINPUT
            {
                dx = dx,
                dy = dy,
                dwFlags = User32.MOUSEEVENTF.MOUSEEVENTF_MOVE
            }
        };

        User32.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(User32.INPUT)));
    }

    public async Task MoveMouseHumanLikeAsync(int dx, int dy, int durationMs = 300)
    {
        var random = new Random();
        int steps = random.Next(15, 30); // Chia thành 15-30 bước ngẫu nhiên
        int totalDx = 0;
        int totalDy = 0;

        for (int i = 1; i <= steps; i++)
        {
            // Tính toán tiến trình t từ 0.0 đến 1.0
            double t = (double)i / steps;
            
            // Hàm Ease-out Cubic: Chuyển động nhanh lúc đầu, chậm dần khi tới đích (giống người)
            double easeT = 1 - Math.Pow(1 - t, 3);

            // Jitter: Rung lắc nhẹ bàn tay (không bao giờ đi thẳng đơ)
            int jitterX = (i < steps) ? random.Next(-2, 3) : 0;
            int jitterY = (i < steps) ? random.Next(-2, 3) : 0;

            int targetX = (int)(dx * easeT) + jitterX;
            int targetY = (int)(dy * easeT) + jitterY;

            int stepDx = targetX - totalDx;
            int stepDy = targetY - totalDy;

            if (stepDx != 0 || stepDy != 0)
            {
                MoveMouseRelative(stepDx, stepDy);
                totalDx += stepDx;
                totalDy += stepDy;
            }

            // Thời gian chờ ngẫu nhiên nhẹ giữa các bước để đánh lừa anti-cheat
            int delay = (durationMs / steps) + random.Next(-3, 4);
            if (delay < 1) delay = 1;
            
            await Task.Delay(delay);
        }

        // Bù trừ nốt pixel nếu chưa tới đích hoàn toàn chính xác
        int remainDx = dx - totalDx;
        int remainDy = dy - totalDy;
        if (remainDx != 0 || remainDy != 0)
        {
            MoveMouseRelative(remainDx, remainDy);
        }
    }

    private void SendKeyboardInput(ushort vkCode, bool keyDown)
    {
        // Lưu ý: Nhiều game sử dụng DirectInput nên cần gửi Hardware ScanCode thay vì Virtual Key.
        // Đây là dạng simplied sử dụng wVk. Ở level nâng cao ta phải map sang MapVirtualKey.
        uint flags = keyDown ? 0 : (uint)User32.KEYEVENTF.KEYEVENTF_KEYUP;
        
        // Convert VK to ScanCode
        ushort scanCode = (ushort)User32.MapVirtualKey(vkCode, User32.MAPVK.MAPVK_VK_TO_VSC);
        
        // Thêm cờ SCANCODE để bypass DirectInput
        flags |= (uint)User32.KEYEVENTF.KEYEVENTF_SCANCODE;

        var input = new User32.INPUT
        {
            type = User32.INPUTTYPE.INPUT_KEYBOARD,
            ki = new User32.KEYBDINPUT
            {
                wVk = 0, // Set 0 khi dùng scancode
                wScan = scanCode,
                dwFlags = (User32.KEYEVENTF)flags
            }
        };

        User32.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(User32.INPUT)));
    }
}
