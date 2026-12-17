namespace Game.Levels;

using Godot;
using System.Collections.Generic;

/// <summary>
/// Tự động tìm và khởi tạo màn chơi tương ứng với số ngày hiện tại theo quy ước:
/// res://Levels/Day{N}/Day{N}Level.tscn
/// Khi thêm Day 3, Day 4... chỉ cần tạo thư mục Levels/Day3/ đúng quy ước mà không cần sửa GameManager.
/// </summary>
public static class LevelRegistry
{
    private const string LevelsRoot = "res://Levels";

    public static string GetLevelScenePath(int dayNumber)
    {
        return $"{LevelsRoot}/Day{dayNumber}/Day{dayNumber}Level.tscn";
    }

    /// <summary>
    /// Quét danh sách các ngày chơi đang tồn tại trong res://Levels/Day{N}/Day{N}Level.tscn.
    /// </summary>
    public static int[] GetAvailableDays(int maxScanDay = 20)
    {
        var days = new List<int>();
        for (int day = 1; day <= maxScanDay; day++)
        {
            if (ResourceLoader.Exists(GetLevelScenePath(day)))
            {
                days.Add(day);
            }
        }

        if (days.Count == 0)
        {
            days.Add(1);
        }

        return days.ToArray();
    }

    /// <summary>
    /// Nạp BaseDayLevel cho ngày chỉ định. Nếu chưa có Day{N}, tự động lùi về ngày lớn nhất hiện có.
    /// </summary>
    public static BaseDayLevel LoadLevelForDay(int dayNumber)
    {
        int resolvedDay = dayNumber < 1 ? 1 : dayNumber;
        string scenePath = GetLevelScenePath(resolvedDay);

        if (!ResourceLoader.Exists(scenePath))
        {
            // Fallback về ngày gần nhất đã được định nghĩa (ví dụ đang ở Day 3 nhưng mới có tới Day 2)
            for (int candidate = resolvedDay - 1; candidate >= 1; candidate--)
            {
                string candidatePath = GetLevelScenePath(candidate);
                if (ResourceLoader.Exists(candidatePath))
                {
                    GD.Print($"[LevelRegistry]: Chưa có '{scenePath}', dùng tạm cấu hình Day {candidate} ('{candidatePath}').");
                    scenePath = candidatePath;
                    break;
                }
            }
        }

        if (!ResourceLoader.Exists(scenePath))
        {
            GD.PrintErr($"[LevelRegistry]: Không tìm thấy scene màn chơi nào cho Day {dayNumber} trong '{LevelsRoot}'!");
            return null;
        }

        var packedScene = GD.Load<PackedScene>(scenePath);
        if (packedScene == null)
        {
            GD.PrintErr($"[LevelRegistry]: Không thể load PackedScene tại '{scenePath}'.");
            return null;
        }

        var levelInstance = packedScene.Instantiate<BaseDayLevel>();
        if (levelInstance == null)
        {
            GD.PrintErr($"[LevelRegistry]: Root node của '{scenePath}' không kế thừa BaseDayLevel!");
            return null;
        }

        levelInstance.LoadConfig();
        return levelInstance;
    }
}
