using UnityEngine;

/// <summary>
/// 냉장고 앞에 선 사람의 연기. 옆모습으로 걸어 들어와 냉장고를 향해 돌아서고,
/// 음식을 고를 때마다 고개와 어깨가 움직인 뒤 다시 돌아서서 걸어 나간다.
/// 감염된 음식을 가져갔다면 나가다가 화면 끝에서 무너져 화면 아래로 사라진다.
/// 몸이 z+를 보면 냉장고를 보는 것이고, 오른쪽(x+)으로 걸어간다.
/// </summary>
public static class KTH_ShadowGiant
{
    public struct Shot
    {
        public KTH_ShadowPose pose;
        public Vector2 offset;   // 몸의 자리 (화면 높이가 1)
        public float softness;   // 벽에서 멀수록 가장자리가 번진다
        public float strength;   // 뒤에 선 사람일수록 옅다
        public KTH_ShadowShape shape;
        public float scale;
        public float ground;     // 1이면 발이 바닥에 붙어, 무릎이 접히는 만큼 몸이 내려간다
    }

    /// <summary>1미터가 화면 높이의 몇 배인지. 머리부터 허리까지 화면을 채운다.</summary>
    public const float Scale = 1.18f;
    private const float StepTime = 0.52f;
    private const float Side = 1.42f; // 화면 밖의 자리


    /// <param name="looks">뽑을 음식이 있는 쪽. x는 왼쪽 -1부터 오른쪽 1, y는 아래 -1부터 위 1.</param>
    public static Shot Evaluate(float t, KTH_ShadowTimeline line, Vector2[] looks)
    {
        if (line.dies && t >= line.fallStart) return Fall(Evaluate(line.fallStart - 0.001f, line, looks), t - line.fallStart);
        float leave = line.leaveStart;
        float enter = Mathf.InverseLerp(KTH_ShadowTimeline.EnterStart, KTH_ShadowTimeline.EnterEnd, t);
        enter = 1f - Mathf.Pow(1f - enter, 1.7f); // 걷다가 멈춰 선다
        float exitTime = Mathf.Max(0f, t - leave - 0.12f);
        float exit = Mathf.InverseLerp(0f, KTH_ShadowTimeline.LeaveTime - 0.12f, exitTime);
        exit = Mathf.Pow(exit, 1.45f); // 천천히 첫걸음을 떼고 빨라진다

        // 돌아서는 동작은 머리, 가슴, 골반 순서로 이어진다.
        float turnIn = KTH_ShadowTimeline.TurnStart;
        float headYaw = Yaw(t, turnIn - 0.10f, turnIn + 0.34f, leave - 0.02f, leave + 0.26f);
        float chestYaw = Yaw(t, turnIn, turnIn + 0.46f, leave + 0.05f, leave + 0.40f);
        float hipYaw = Yaw(t, turnIn + 0.06f, turnIn + 0.55f, leave + 0.10f, leave + 0.48f);

        // 걷기. 멈추면 흔들림도 잦아든다.
        float walkIn = 1f - KTH_ShadowEase.Smooth(t, turnIn - 0.05f, KTH_ShadowTimeline.EnterEnd);
        float walkOut = KTH_ShadowEase.Smooth(t, leave + 0.12f, leave + 0.45f);
        float walk = Mathf.Max(walkIn, walkOut);
        float phase = (t < leave ? t : t - leave) * Mathf.PI / StepTime;
        float swing = Mathf.Sin(phase) * walk;

        // 음식 쪽을 훑어보다가 하나씩 집는다.
        Vector2 look = Vector2.zero;
        float reach = 0f;
        for (int i = 0; i < line.pulls; i++)
        {
            float start = line.PullStart(i);
            float weight = KTH_ShadowEase.Smooth(t, start - 0.26f, start + 0.04f);
            look = Vector2.Lerp(look, looks[i], weight);
            // 팔을 뻗었다가 음식과 함께 거둔다.
            reach = Mathf.Max(reach, KTH_ShadowEase.Smooth(t, start - 0.24f, start) * (1f - KTH_ShadowEase.Smooth(t, start + 0.12f, start + KTH_ShadowTimeline.TakeTime)));
        }
        float done = KTH_ShadowEase.Smooth(t, leave - 0.12f, leave + 0.1f);
        look *= 0.6f * (1f - done);
        float lean = KTH_ShadowEase.Smooth(t, KTH_ShadowTimeline.DoorTime + 1.35f, KTH_ShadowTimeline.DoorTime + 1.85f) * (1f - done);
        float breath = Mathf.Sin(t * 2.3f);

        var pose = new KTH_ShadowPose
        {
            pelvis = new Vector3(2f * walk, hipYaw, 1.5f * swing),
            spine = new Vector3(4f + 3f * lean + 0.6f * breath + 5f * walk * 0.5f, 0f, -1.5f * look.x * lean),
            chest = new Vector3(5f + 5f * lean + 3f * reach, chestYaw - hipYaw - 7f * swing + 4f * look.x * lean, -2.6f * look.x * lean),
            neck = new Vector3(-6f - 9f * look.y * lean + 7f * lean, headYaw - chestYaw + 20f * look.x * lean, -4f * look.x * lean),
            legL = new Vector3(26f * swing, 0f, 3f), legR = new Vector3(-26f * swing, 0f, 3f),
            kneeL = 12f * walk + 22f * Mathf.Max(0f, -Mathf.Cos(phase)) * walk,
            kneeR = 12f * walk + 22f * Mathf.Max(0f, Mathf.Cos(phase)) * walk,
        };
        // 팔은 냉장고 쪽으로 뻗으므로 몸에 가려 손이 보이지 않는다. 팔꿈치만 옆으로 조금 드러난다.
        float right = look.x >= 0f ? 1f : 0.35f, left = look.x >= 0f ? 0.35f : 1f;
        pose.armR = new Vector3(-24f * swing + 34f * reach * right + 10f * lean, 0f, 6f + 2f * lean + (3f * reach) * right);
        pose.armL = new Vector3(24f * swing + 34f * reach * left + 10f * lean, 0f, 6f + 2f * lean + (3f * reach) * left);
        pose.elbowR = 18f + 24f * walk + 14f * reach * right;
        pose.elbowL = 18f + 24f * walk + 14f * reach * left;

        float x = Mathf.Lerp(-Side, 0f, enter) + Side * exit;
        x += 0.018f * Mathf.Sin(t * 1.1f) + 0.03f * look.x * lean;
        float y = -0.024f * Mathf.Abs(Mathf.Cos(phase)) * walk * Scale + 0.004f * breath - 0.028f * lean - 0.010f * reach;

        // 불빛 가까이에서 들어와 냉장고에 다가설수록 또렷해진다.
        float near = KTH_ShadowEase.Smooth(t, KTH_ShadowTimeline.DoorTime + 0.5f, KTH_ShadowTimeline.DoorTime + 1.6f) * (1f - KTH_ShadowEase.Smooth(t, leave + 0.2f, leave + 1.1f));
        return new Shot
        {
            pose = pose,
            offset = new Vector2(x, y),
            softness = Mathf.Lerp(0.020f, 0.0050f, near),
            scale = Scale,
            shape = new KTH_ShadowShape { width = 1.06f, hair = 0, noHands = true },
            strength = 1f * KTH_ShadowEase.Smooth(t, KTH_ShadowTimeline.DoorTime + 0.2f, KTH_ShadowTimeline.DoorTime + 0.5f),
        };
    }

    // 무너지는 동작의 큰 자세들. hip은 골반의 가로 자리, power는 이 자세로 올 때 얼마나 빨라지는지이다.
    public struct Key
    {
        public float time, hip, power;
        public KTH_ShadowPose pose;
    }

    private static readonly Key[] FallKeys =
    {
        // 걸음이 멎고 가슴을 움켜쥐며 웅크린다
        new Key { time = 0.34f, hip = 0.43f, power = 0.75f, pose = Pose(90f, 5f, 12f, 12f, 16f, 58f, 112f, 44f, 100f, 14f, 24f, 4f, 18f) },
        // 무릎이 풀린다
        new Key { time = 0.68f, hip = 0.36f, power = 1.7f, pose = Pose(90f, 0f, 16f, 15f, 26f, 44f, 86f, 34f, 74f, 62f, 98f, 50f, 90f) },
        // 바닥에 주저앉는다. 이때 머리가 화면 아래로 사라진다
        new Key { time = KTH_ShadowTimeline.FallTime, hip = 0.32f, power = 1.2f, pose = Pose(90f, -12f, 26f, 22f, 36f, 24f, 40f, 20f, 36f, 113f, 102f, 106f, 98f) },
        // 보이지 않는 곳에서 앞으로 고꾸라진다
        new Key { time = KTH_ShadowTimeline.FallTime + 0.30f, hip = 0.32f, power = 1.4f, pose = Pose(90f, 0f, 46f, 34f, 34f, 20f, 30f, 16f, 30f, 95f, 12f, 91f, 6f) },
    };

    public static KTH_ShadowPose Pose(float yaw, float pelvis, float spine, float chest, float neck, float armR, float elbowR, float armL, float elbowL, float legR, float kneeR, float legL, float kneeL) => new KTH_ShadowPose
    {
        pelvis = new Vector3(pelvis, yaw, 0f), spine = new Vector3(spine, 0f, 0f), chest = new Vector3(chest, 0f, 0f), neck = new Vector3(neck, 0f, 0f),
        armR = new Vector3(armR, 0f, 8f), armL = new Vector3(armL, 0f, 8f), elbowR = elbowR, elbowL = elbowL,
        legR = new Vector3(legR, 0f, 4f), legL = new Vector3(legL, 0f, 4f), kneeR = kneeR, kneeL = kneeL,
    };

    // 걸어 나가던 몸이 화면 끝에서 그대로 무너져 화면 아래로 꺼진다. from은 걸음이 멎는 순간의 모습이다.
    private static Shot Fall(Shot from, float u)
    {
        Shot shot = from;
        Collapse(ref shot, FallKeys, u, 0f);
        shot.shape.noHands = false;
        shot.ground = KTH_ShadowEase.Smooth(u, 0f, 0.34f);
        shot.softness = Mathf.Lerp(from.softness, 0.007f, shot.ground);
        return shot;
    }

    /// <summary>지금 모습에서 keys의 자세들로 차례로 이어 간다. side가 0이면 hip은 화면의 자리이고, 아니면 지금 자리에서 그쪽으로 움직인 거리이다.</summary>
    public static void Collapse(ref Shot shot, Key[] keys, float u, float side)
    {
        float start = 0f, home = shot.offset.x;
        foreach (Key key in keys)
        {
            float along = Mathf.Pow(Mathf.InverseLerp(start, key.time, u), key.power);
            shot.pose = KTH_ShadowPose.Lerp(shot.pose, key.pose, along);
            shot.offset.x = Mathf.Lerp(shot.offset.x, side == 0f ? key.hip : home + key.hip * side, along);
            if (u < key.time) break;
            start = key.time;
        }
    }

    // 걸을 때 90도(옆모습), 냉장고 앞에 서면 0도.
    private static float Yaw(float t, float inFrom, float inTo, float outFrom, float outTo) =>
        90f * (1f - KTH_ShadowEase.Smooth(t, inFrom, inTo) + KTH_ShadowEase.Smooth(t, outFrom, outTo));
}
