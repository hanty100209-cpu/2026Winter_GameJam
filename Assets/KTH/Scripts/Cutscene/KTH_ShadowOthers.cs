using UnityEngine;

/// <summary>
/// 가져간 음식을 함께 먹은 사람들. 음식을 집는 동안 양옆에서 걸어 들어와 뒤에 모이고,
/// 조금씩 어긋난 때에 왼쪽과 오른쪽으로 번갈아 비틀거리다 무너져 화면 아래로 사라진다.
/// </summary>
public static class KTH_ShadowOthers
{
    /// <summary>가져간 사람을 뺀 최대 인원.</summary>
    public const int Max = 4;
    private const float CollapseTime = 1.05f;
    private const float WalkTime = 1.35f; // 화면 밖에서 자리까지 걸어오는 시간
    private const float StepTime = 0.50f;
    private const float Outside = 1.42f;  // 화면 밖의 자리

    private struct Person
    {
        public float scale, yaw, delay, pace, strength;
        public float toward, bow; // 쓰러지는 쪽, 앞으로 숙이는 정도(음수면 뒤로 젖힌다)
        public KTH_ShadowShape shape;
        public KTH_ShadowPose stand;
    }

    // 인원마다 화면을 고르게 채우는 자리.
    private static readonly float[][] Places =
    {
        new[] { -0.30f },
        new[] { -0.58f, -0.08f },
        new[] { -0.64f, -0.27f, 0.09f },
        new[] { -0.68f, -0.40f, -0.10f, 0.19f },
    };

    // toward는 쓰러지는 쪽(-1 왼쪽, 1 오른쪽)이다. 좌우가 번갈아 나오게 둔다.
    private static readonly Person[] People =
    {
        // 음식을 입에 넣던 사람
        new Person { scale = 1.09f, yaw = 30f, toward = -1f, bow = 1f, delay = 0.10f, pace = 1.00f, strength = 0.975f, shape = new KTH_ShadowShape { width = 0.94f, hair = 1 }, stand = Pose(30f, 2f, 2f, 3f, 4f, 0f, 40f, 112f, 6f, 22f, 2f, 6f, -2f, 4f) },
        // 고개가 뒤로 젖혀지는 사람
        new Person { scale = 1.02f, yaw = 22f, toward = 1f, bow = -0.35f, delay = 0.00f, pace = 1.06f, strength = 0.935f, shape = new KTH_ShadowShape { width = 1.08f, hair = 0 }, stand = Pose(22f, 0f, 3f, 3f, 2f, 0f, 8f, 26f, 12f, 40f, 2f, 4f, -3f, 6f) },
        new Person { scale = 1.05f, yaw = -14f, toward = -1f, bow = 0.6f, delay = 0.24f, pace = 0.95f, strength = 0.96f, shape = new KTH_ShadowShape { width = 0.92f, hair = 3 }, stand = Pose(-14f, 0f, 2f, 2f, 6f, 2f, 6f, 24f, 4f, 18f, 0f, 3f, 0f, 5f) },
        new Person { scale = 0.97f, yaw = -30f, toward = 1f, bow = 0.8f, delay = 0.16f, pace = 1.03f, strength = 0.90f, shape = new KTH_ShadowShape { width = 1.0f, hair = 0 }, stand = Pose(-30f, 1f, 3f, 3f, 8f, 0f, 14f, 48f, 8f, 20f, 2f, 5f, -2f, 4f) },
    };

    /// <summary>index번째 사람이 바닥에 닿는 때. fallStart부터 센다.</summary>
    public static float LandTime(int index) => People[index].delay + People[index].pace * CollapseTime;

    /// <summary>가장 늦게 무너지는 사람이 가져간 사람보다 얼마나 늦는지.</summary>
    public static float LastDelay(int count)
    {
        float last = 0f;
        for (int i = 0; i < count; i++) last = Mathf.Max(last, LandTime(i) - KTH_ShadowTimeline.FallTime);
        return last;
    }

    /// <summary>index번째 사람의 모습. 화면 밖에서 걸어 들어와 냉장고 쪽으로 돌아선 뒤 무너진다.</summary>
    public static KTH_ShadowGiant.Shot Evaluate(float t, KTH_ShadowTimeline line, int index)
    {
        Person person = People[index];
        float place = Places[line.falls - 2][index];
        float side = place < -0.2f ? -1f : 1f; // 들어오는 쪽
        float arrive = line.leaveStart + 0.12f + person.delay;
        float along = Mathf.InverseLerp(arrive - WalkTime, arrive, t);
        float walk = 1f - KTH_ShadowEase.Smooth(t, arrive - 0.42f, arrive);
        float settle = KTH_ShadowEase.Smooth(t, arrive - 0.46f, arrive + 0.10f);

        KTH_ShadowPose stand = person.stand;
        stand.chest.x += Mathf.Sin(t * 2.1f + index * 1.7f);
        stand.neck.x += 1.2f * Mathf.Sin(t * 1.3f + index);

        var shot = new KTH_ShadowGiant.Shot
        {
            pose = KTH_ShadowPose.Lerp(Walk((t - arrive) * Mathf.PI / StepTime + index, walk, -90f * side), stand, settle),
            shape = person.shape, scale = person.scale, ground = 1f,
            // 고른 걸음으로 오다가 마지막에 멈춰 선다.
            offset = new Vector2(Mathf.Lerp(side * Outside, place, 1f - Mathf.Pow(1f - along, 1.5f)), 0f),
            // 불빛에서 냉장고 쪽으로 다가올수록 또렷해진다.
            softness = Mathf.Lerp(0.026f, 0.011f, along),
            strength = along > 0f ? person.strength : 0f,
        };
        float u = (t - line.fallStart - person.delay) / person.pace;
        if (u > 0f) KTH_ShadowGiant.Collapse(ref shot, Stagger(person), u, 1f);
        return shot;
    }

    // 옆모습으로 걷는 자세. walk가 0이면 멈춰 선 자세이다.
    private static KTH_ShadowPose Walk(float phase, float walk, float yaw)
    {
        float swing = Mathf.Sin(phase) * walk, lift = Mathf.Cos(phase);
        KTH_ShadowPose pose = Pose(yaw, 2f * walk, 5f, 5f, 2f, 0f,
            -22f * swing + 4f, 16f + 18f * walk, 22f * swing + 4f, 16f + 18f * walk,
            -25f * swing, (8f + 24f * Mathf.Max(0f, lift)) * walk, 25f * swing, (8f + 24f * Mathf.Max(0f, -lift)) * walk);
        pose.chest.y = -6f * swing;
        return pose;
    }

    // 한쪽으로 휘청했다가 반대쪽으로 크게 기울고, 그대로 무릎이 풀려 옆으로 쓰러진다.
    private static KTH_ShadowGiant.Key[] Stagger(in Person person)
    {
        float yaw = person.yaw, d = person.toward, b = person.bow;
        return new[]
        {
            Step(0.26f, 0.8f, -0.045f * d, Pose(yaw, 1f, 5f * b, 5f * b, 10f * b, 6f * d, 16f, 60f, 14f, 56f, 8f, 14f, 4f, 12f), -d, 26f),
            Step(0.58f, 1.1f, 0.07f * d, Pose(yaw, 2f, 8f * b, 7f * b, 16f * b, -13f * d, 18f, 48f, 16f, 44f, 20f, 34f, 12f, 28f), d, 52f),
            Step(0.82f, 1.5f, 0.15f * d, Pose(yaw, 0f, 12f * b, 10f * b, 20f * b, -20f * d, 16f, 40f, 14f, 36f, 60f, 98f, 50f, 90f), d, 60f),
            Step(CollapseTime, 1.2f, 0.22f * d, Pose(yaw, -8f, 22f, 16f, 24f * b, -27f * d, 12f, 30f, 10f, 28f, 110f, 102f, 102f, 98f), d, 46f),
            Step(CollapseTime + 0.26f, 1.4f, 0.25f * d, Pose(yaw, 0f, 44f, 34f, 34f, -14f * d, 14f, 20f, 12f, 20f, 95f, 12f, 91f, 6f), d, 20f),
        };
    }

    // 균형을 잡으려고 기우는 쪽의 팔을 옆으로 벌린다.
    private static KTH_ShadowGiant.Key Step(float time, float power, float hip, KTH_ShadowPose pose, float lean, float spread)
    {
        pose.armR.z = lean > 0f ? spread : spread * 0.35f;
        pose.armL.z = lean > 0f ? spread * 0.35f : spread;
        pose.pelvis.z = pose.spine.z * 0.4f;
        return new KTH_ShadowGiant.Key { time = time, power = power, hip = hip, pose = pose };
    }

    // roll은 옆으로 기우는 각도이다.
    private static KTH_ShadowPose Pose(float yaw, float pelvis, float spine, float chest, float neck, float roll, float armR, float elbowR, float armL, float elbowL, float legR, float kneeR, float legL, float kneeL)
    {
        KTH_ShadowPose pose = KTH_ShadowGiant.Pose(yaw, pelvis, spine, chest, neck, armR, elbowR, armL, elbowL, legR, kneeR, legL, kneeL);
        pose.spine.z = pose.chest.z = roll;
        pose.neck.z = roll * 1.2f;
        return pose;
    }
}
