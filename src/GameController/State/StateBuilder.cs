using System;
using System.Collections.Generic;
using GameController.Vision;
using OpenCvSharp;

namespace GameController.State;

public class StateBuilder
{
    private readonly int _screenWidth = 1920;
    private static readonly HashSet<int> _enemyClassIds = new() { 0, 1, 2 };

    public GameState BuildState(List<DetectedObject> detections, float hpRatio, float energyRatio)
    {
        var state = new GameState();
        state.Player.HpRatio = hpRatio;
        state.Player.EnergyRatio = energyRatio;

        foreach (var obj in detections)
        {
            // Model hiện tại có nhiều class, chỉ 3 class đầu là enemy thật.
            if (_enemyClassIds.Contains(obj.ClassId))
            {
                int centerX = obj.BoundingBox.X + obj.BoundingBox.Width / 2;
                int centerY = obj.BoundingBox.Y + obj.BoundingBox.Height / 2;
                var enemyState = new EnemyState
                {
                    ScreenPosition = DeterminePosition(obj.BoundingBox),
                    ScreenX = centerX,
                    ScreenY = centerY
                };
                state.Enemies.Add(enemyState);
            }
        }

        if (state.Enemies.Count > 0)
        {
            state.Environment["combat_status"] = "engaged";
            state.Environment["enemy_count"] = state.Enemies.Count.ToString();
        }
        else
        {
            state.Environment["combat_status"] = "clear";
        }

        return state;
    }

    private string DeterminePosition(Rect box)
    {
        // Phân tích vị trí địch trên màn hình
        int centerX = box.X + box.Width / 2;
        int thirdX = _screenWidth / 3;

        if (centerX < thirdX) return "left";
        if (centerX > thirdX * 2) return "right";
        return "center";
    }

}
