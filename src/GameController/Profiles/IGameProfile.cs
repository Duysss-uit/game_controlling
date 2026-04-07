using OpenCvSharp;

namespace GameController.Profiles;

public interface IGameProfile
{
    string GameTitle { get; }
    
    // UI Regions (1080p resolution)
    Rect HpBarRegion { get; }
    Rect EnergyBarRegion { get; }
    
    // Keybinds (Default PC scheme)
    string KeyForward { get; }
    string KeyBackward { get; }
    string KeyLeft { get; }
    string KeyRight { get; }
    string KeyDash { get; }
    string KeyNormalAttack { get; } // Có thể là chuột trái
    string KeySkill { get; }
    string KeyBurst { get; }
}

public class GenshinImpactProfile : IGameProfile
{
    public string GameTitle => "Genshin Impact";

    // Màn hình 1920x1080
    // Thanh HP ở dưới cùng giữa màn hình
    public Rect HpBarRegion => new Rect(800, 1000, 320, 10);
    
    // Thanh Energy (Burst) - góc dưới bên phải gần icon character
    public Rect EnergyBarRegion => new Rect(1750, 950, 60, 60);

    public string KeyForward => "w";
    public string KeyBackward => "s";
    public string KeyLeft => "a";
    public string KeyRight => "d";
    public string KeyDash => "space"; // Ở PC Genshin space là nhảy, chuột phải / LShift là dash. Ta có thể map LShift
    public string KeyNormalAttack => "lbutton"; // Left Mouse Button
    public string KeySkill => "e";
    public string KeyBurst => "q";
}
