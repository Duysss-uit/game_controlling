using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GameController.State;

public class PlayerState
{
    [JsonPropertyName("hp_ratio")]
    public float HpRatio { get; set; }
    
    [JsonPropertyName("energy_ratio")]
    public float EnergyRatio { get; set; }

    [JsonPropertyName("is_hp_critical")]
    public bool IsHpCritical => HpRatio < 0.2f;
}

public class EnemyState
{
    [JsonPropertyName("screen_position")]
    public string ScreenPosition { get; set; } = string.Empty; // "left", "center", "right"
    
    [JsonPropertyName("screen_x")]
    public int ScreenX { get; set; } // Pixel X (center của bounding box)

    [JsonPropertyName("screen_y")]
    public int ScreenY { get; set; } // Pixel Y (center của bounding box)
}

public class SkillState
{
    [JsonPropertyName("is_ready")]
    public bool IsReady { get; set; }
}

public class GameState
{
    [JsonPropertyName("player")]
    public PlayerState Player { get; set; } = new();

    [JsonPropertyName("enemies")]
    public List<EnemyState> Enemies { get; set; } = new();

    [JsonPropertyName("environment")]
    public Dictionary<string, string> Environment { get; set; } = new();
}
