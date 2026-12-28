using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>음식 하나가 주는 재화.</summary>
public struct KTH_FoodReward
{
    public float nutrition;          // 완전히 감염된 순간 주는 영양
    public float moisture;           // 완전히 감염된 순간 주는 수분
    public float nutritionPerSecond; // 그 뒤로 매초 주는 영양
    public float moisturePerSecond;  // 그 뒤로 매초 주는 수분
}

/// <summary>
/// 음식 보상 CSV를 읽는다. 첫 줄은 제목이라 건너뛰고, 열은 순서로 구분한다.
/// 음식ID, 영양, 수분, 초당영양, 초당수분, 메모(읽지 않음)
/// </summary>
public class KTH_FoodRewardTable
{
    private const int RequiredColumns = 5;

    private readonly Dictionary<string, KTH_FoodReward> rewards = new Dictionary<string, KTH_FoodReward>();

    public IEnumerable<string> Ids => rewards.Keys;
    public bool TryGet(string foodId, out KTH_FoodReward reward) => rewards.TryGetValue(foodId.Trim(), out reward);

    public KTH_FoodRewardTable(TextAsset csv)
    {
        string[] lines = csv.text.Split('\n');
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i].Replace(',', ' '))) continue;

            string[] cells = lines[i].Split(',').Select(cell => cell.Trim()).ToArray();
            if (!TryParse(cells, out KTH_FoodReward reward))
                Debug.LogError($"{csv.name}.csv {i + 1}번째 줄을 읽지 못했습니다: {lines[i].Trim()}", csv);
            else if (!rewards.TryAdd(cells[0], reward))
                Debug.LogError($"{csv.name}.csv {i + 1}번째 줄: '{cells[0]}'이(가) 이미 있어 건너뜁니다.", csv);
        }
    }

    private static bool TryParse(string[] cells, out KTH_FoodReward reward)
    {
        reward = default;
        return cells.Length >= RequiredColumns
            && cells[0].Length > 0
            && TryParseAmount(cells[1], out reward.nutrition)
            && TryParseAmount(cells[2], out reward.moisture)
            && TryParseAmount(cells[3], out reward.nutritionPerSecond)
            && TryParseAmount(cells[4], out reward.moisturePerSecond);
    }

    // 빈 칸은 0으로 본다. PC의 언어 설정과 상관없이 소수점은 항상 '.'이다.
    private static bool TryParseAmount(string cell, out float amount)
    {
        amount = 0f;
        if (cell.Length == 0) return true;
        return float.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out amount) && amount >= 0f;
    }
}
