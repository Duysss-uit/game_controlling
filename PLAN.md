# 🎮 AI Game Controller — Project Plan

> **Trạng thái:** Đã duyệt  
> **Ngôn ngữ:** C# (.NET 10)  
> **Cập nhật lần cuối:** 2026-04-04

---

## 🎯 Mục Tiêu

Xây dựng một AI Agent tự động điều khiển nhân vật trong game action
(bắt đầu với Genshin Impact, thiết kế để mở rộng cho nhiều game khác)
bằng Computer Vision **chạy local** + LLM **trên cloud (OpenRouter)**.

**Không truy cập RAM / game memory** — chỉ dùng hình ảnh màn hình.
**Thuần túy LLM điều khiển** — thử nghiệm khả năng tự quyết định 100% của LLM, không dùng hardcoded rules để can thiệp.

---

## ✅ Quyết Định Đã Chốt

| Vấn đề | Quyết định | Lý do |
|--------|-----------|-------|
| Môi trường | **1080p, NVIDIA GPU, .NET 10** | Môi trường mục tiêu đã xác nhận |
| Ngôn ngữ | **C# (.NET 10)** | ONNX Runtime official, Windows input native, MS Agent Framework |
| CV Framework | **ONNX Runtime (GPU) + OpenCV** | Nhẹ, tận dụng CUDA cho YOLO, không cần PyTorch |
| YOLO Model | **YOLOv8 Nano (.onnx)** | Chỉ 6MB weights, cực kỳ nhanh |
| Agent Framework | **Microsoft Agent Framework** | Hỗ trợ C# native, tool calling native |
| LLM Provider | **OpenRouter** | Linh hoạt chọn model, OpenAI-compatible |
| Agent Pattern | **Pure Tool Calling** | LLM tự gọi tools, 100% tự chủ quyết định |
| Game đầu tiên | **Genshin Impact** | Profile đầu tiên, universal sau |
| HP/Skill đọc | **Color Masking (OpenCV)** | Không cần OCR model, cực nhẹ |

---

## 🧠 Kiến Trúc Tổng Thể

```
┌─────────────────────────────────────────────────────────────────┐
│                    GAME (Genshin Impact)                        │
│                  Chạy bình thường trên máy                      │
└───────────────────────────┬─────────────────────────────────────┘
                            │ Screen pixel data
                            ▼
╔═════════════════════════════════════════════════════════════════╗
║           AI GAME CONTROLLER (C# .NET 10, ~150MB RAM)          ║
║                                                                 ║
║  ┌──────────────────────────────────────────────────────────┐  ║
║  │  TẦNG 1: CV LAYER (Fast Loop, 10-20 fps)                │  ║
║  │                                                          │  ║
║  │  ScreenCapture → ONNX GPU → ColorMasking                │  ║
║  │                        ↓                                │  ║
║  │              GameState (lưu trong bộ nhớ)               │  ║
║  └──────────────┬───────────────────────────────────────────┘  ║
║                 │                                               ║
║  ┌──────────────▼───────────────────────────────────────────┐  ║
║  │  TẦNG 2: AGENT LAYER (Tool Calling, liên tục)           │  ║
║  │                                                          │  ║
║  │  Microsoft Agent Framework                               │  ║
║  │  LLM nhận state → tự quyết định & gọi tools:            │  ║
║  │                                                          │  ║
║  │    GetGameState()     → "nhìn" màn hình hiện tại        │  ║
║  │    HoldKey("w", 400)  → đi tới                          │  ║
║  │    PressKey("space")  → né đòn khi HP thấp              │  ║
║  │    ...                → toàn quyền xử lý                │  ║
║  └──────────────────────────────────────────────────────────┘  ║
╚═════════════════════════════════════════════════════════════════╝
                            │ HTTPS (JSON text only, NO images)
                            ▼
┌─────────────────────────────────────────────────────────────────┐
│            OpenRouter API (Cloud)                               │
│   Model: google/gemini-2.0-flash-001 hoặc openai/gpt-4o-mini   │
│   Input:  GameState JSON + danh sách tools có sẵn              │
│   Output: Tool calls (LLM tự quyết định gọi gì)                │
└─────────────────────────────────────────────────────────────────┘
```

---

## 🤖 Tool Calling — Cách LLM Điều Khiển Game

**LLM tự gọi các tools** theo chuỗi. Không có hardcoded bảo vệ, phụ thuộc 100% vào AI:

```
┌─────────────────────────────────────────────────────────┐
│  [Tool] GetGameState()                                  │
│  → Trả về GameState JSON hiện tại từ CV layer           │
│                                                         │
│  [Tool] PressKey(string key)                            │
│  → Nhấn và thả một phím (e, q, space, ...)             │
│                                                         │
│  [Tool] HoldKey(string key, int milliseconds)           │
│  → Giữ phím trong N ms ("w", "a", "s", "d")            │
│                                                         │
│  [Tool] ReleaseAllKeys()                                │
│  → Thả toàn bộ phím đang giữ                           │
│                                                         │
│  [Tool] ClickMouse(string button, int x, int y)        │
│  → Click chuột (đánh thường)                           │
│                                                         │
│  [Tool] MoveMouseRelative(int dx, int dy)               │
│  → Di chuyển chuột để aim                              │
└─────────────────────────────────────────────────────────┘
```

### Chuẩn hoá output CV cho enemy

Từ bản plan này, output cho mỗi enemy trong `GameState` sẽ ưu tiên **vị trí trên màn hình** thay vì distance level:

- `screen_position`: nhãn định tính (`left`, `center`, `right`)
- `screen_x`: toạ độ X tâm bounding box (pixel)
- `screen_y`: toạ độ Y tâm bounding box (pixel)

Mục tiêu: cho LLM dữ liệu vị trí trực tiếp để căn hướng/camera và quyết định di chuyển chính xác hơn.

---

## 🛠️ Tech Stack Chi Tiết

| Lớp | Package | Mục đích |
|-----|---------|----------|
| **Core** | `.NET 10` | Runtime chính (~50MB) |
| **Agent** | `Microsoft.Agents.AI.OpenAI` | Agent Framework + Tool Calling |
| **Vision** | `Microsoft.ML.OnnxRuntime.Gpu` | Chạy YOLO Nano model bằng GPU (CUDA) |
| **Vision** | `OpenCvSharp4` & `OpenCvSharp4.runtime.win` | Image processing, Color masking |
| **Input** | `Vanara.PInvoke.User32` | Win32 API SendInput, FindWindow |

---

## 📁 Cấu Trúc Thư Mục

```
game_controlling/
│
├── PLAN.md                              
├── GameController.sln                   
│
├── src/
│   └── GameController/
│       ├── GameController.csproj
│       ├── Program.cs                   
│       │
│       ├── Config/
│       │   ├── AppSettings.cs           
│       │   └── appsettings.json         
│       │
│       ├── Profiles/                    ← UNIVERSAL (1080p default)
│       │   ├── IGameProfile.cs          
│       │   ├── GenshinImpactProfile.cs  
│       │   └── GenericTemplate.cs       
│       │
│       ├── Vision/                      
│       │   ├── ScreenCapture.cs         
│       │   ├── YoloDetector.cs          
│       │   ├── ColorAnalyzer.cs         
│       │   └── VisionPerception.cs      
│       │
│       ├── State/
│       │   ├── RawDetection.cs          
│       │   ├── GameState.cs             
│       │   └── StateBuilder.cs          
│       │
│       ├── Agent/                       
│       │   ├── GameAgent.cs             
│       │   ├── GamePrompts.cs           
│       │   └── Tools/                   
│       │       ├── GetGameStateTool.cs  
│       │       ├── PressKeyTool.cs      
│       │       ├── HoldKeyTool.cs       
│       │       ├── ReleaseAllKeysTool.cs
│       │       ├── ClickMouseTool.cs    
│       │       └── MoveMouseRelativeTool.cs
│       │
│       ├── Input/
│       │   └── InputController.cs       
│       │
│       └── Core/
│           ├── GameControllerApp.cs     
│           ├── FastLoop.cs              
│           └── AgentLoop.cs             
```

---

## 🗺️ Các Bước Thực Hiện

- [ ] **Bước 1** — Setup solution C# + NuGet packages
- [ ] **Bước 2** — `ScreenCapture.cs`: chụp cửa sổ game Win32 GDI
- [ ] **Bước 3** — `ColorAnalyzer.cs`: đọc HP / Energy / Skill icon
- [ ] **Bước 4** — `YoloDetector.cs`: ONNX Runtime GPU + YOLOv8 Nano
- [ ] **Bước 5** — `GenshinImpactProfile.cs`: tọa độ UI Genshin (1080p chuẩn)
- [ ] **Bước 6** — `StateBuilder.cs`: RawDetection → GameState JSON
- [ ] **Bước 7** — `InputController.cs`: SendInput Win32
- [ ] **Bước 8** — `Tools/`: 6 tools cho LLM điều khiển máy tính
- [ ] **Bước 9** — `GameAgent.cs`: MS Agent Framework + OpenRouter
- [ ] **Bước 10** — Cập nhật `FastLoop`, `AgentLoop` và `Program.cs` để test
