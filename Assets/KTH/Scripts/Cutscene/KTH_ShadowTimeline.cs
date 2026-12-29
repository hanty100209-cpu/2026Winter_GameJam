using UnityEngine;

/// <summary>컷신의 시간표. 가져가는 음식 수에 맞춰 길이가 정해진다. 단위는 초.</summary>
public class KTH_ShadowTimeline
{
    public const float ZoomTime = 0.62f;
    public const float DoorTime = 0.50f;  // 문이 열리느라 그림자가 늦게 들어오는 시간
    public const float DoorShown = 0.20f, DoorOpened = 1.12f; // 어두워진 사이에 닫힌 문이 놓이고, 다 열리는 때
    public const float EnterStart = DoorTime + 0.24f, TurnStart = DoorTime + 0.92f, EnterEnd = DoorTime + 1.42f;
    public const float TakeTime = 0.74f;  // 음식 하나를 집어 몸 앞으로 가져갈 때까지
    public const float LeaveTime = 1.05f;
    public const float ReturnTime = 0.6f;

    // 걸어 나가던 사람이 쓰러지는 때. leaveStart부터 센다.
    private const float FallDelay = 0.53f;
    public const float FallTime = 0.90f;  // 걸음이 멎고 화면 아래로 사라질 때까지
    private const float DeadHold = 0.50f; // 아무도 없는 냉장고에 불이 켜져 있는 시간
    private const float DarkHold = 0.34f;

    private const float FirstTake = DoorTime + 1.75f;

    public readonly int pulls;
    public readonly int falls; // 쓰러지는 사람 수. 첫 번째는 음식을 가져간 사람이다
    public bool dies => falls > 0;
    public readonly float leaveStart, fallStart, landed, lightsOut, returnStart, end;
    private readonly float gap;

    public KTH_ShadowTimeline(int pulls, int falls)
    {
        this.pulls = pulls;
        this.falls = Mathf.Clamp(falls, 0, KTH_ShadowOthers.Max + 1);
        // 음식이 많아도 전체가 늘어지지 않게 간격을 좁힌다.
        gap = pulls > 1 ? Mathf.Min(0.46f, 1.4f / (pulls - 1)) : 0f;
        leaveStart = PullStart(pulls - 1) + TakeTime;
        fallStart = leaveStart + FallDelay;
        landed = fallStart + FallTime + KTH_ShadowOthers.LastDelay(this.falls - 1);
        lightsOut = landed + DeadHold;
        returnStart = dies ? lightsOut + DarkHold : leaveStart + LeaveTime - 0.25f;
        end = returnStart + ReturnTime;
    }

    /// <summary>음식을 집어 드는 때.</summary>
    public float PullStart(int index) => FirstTake + index * gap;

    /// <summary>빛의 세기. 한 번 깜빡인 뒤 꺼진다.</summary>
    public float Light(float t)
    {
        if (!dies) return 1f;
        if (t >= lightsOut) return Mathf.Exp(-(t - lightsOut) / 0.028f);
        float dip = t - (lightsOut - 0.20f);
        return dip < 0f || dip > 0.13f ? 1f : dip < 0.06f ? 0.30f : 0.80f;
    }
}

/// <summary>0~1로 바꿔 주는 시간 곡선들.</summary>
public static class KTH_ShadowEase
{
    public static float Smooth(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    public static float Out(float t, float from, float to)
    {
        float left = 1f - Mathf.InverseLerp(from, to, t);
        return 1f - left * left * left;
    }
}
