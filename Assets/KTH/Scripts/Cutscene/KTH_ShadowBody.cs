using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 그림자를 드리우는 사람의 자세. 각도는 도 단위이고 모두 0이면 앞(+z)을 보고 똑바로 선 자세이다.
/// 팔다리의 x는 앞으로 드는 각도, z는 바깥으로 벌리는 각도이다.
/// </summary>
public struct KTH_ShadowPose
{
    public Vector3 pelvis, spine, chest, neck;
    public Vector3 armL, armR, legL, legR;
    public float elbowL, elbowR, kneeL, kneeR;

    public static KTH_ShadowPose Lerp(in KTH_ShadowPose a, in KTH_ShadowPose b, float t) => new KTH_ShadowPose
    {
        pelvis = Vector3.LerpUnclamped(a.pelvis, b.pelvis, t),
        spine = Vector3.LerpUnclamped(a.spine, b.spine, t),
        chest = Vector3.LerpUnclamped(a.chest, b.chest, t),
        neck = Vector3.LerpUnclamped(a.neck, b.neck, t),
        armL = Vector3.LerpUnclamped(a.armL, b.armL, t),
        armR = Vector3.LerpUnclamped(a.armR, b.armR, t),
        legL = Vector3.LerpUnclamped(a.legL, b.legL, t),
        legR = Vector3.LerpUnclamped(a.legR, b.legR, t),
        elbowL = Mathf.LerpUnclamped(a.elbowL, b.elbowL, t),
        elbowR = Mathf.LerpUnclamped(a.elbowR, b.elbowR, t),
        kneeL = Mathf.LerpUnclamped(a.kneeL, b.kneeL, t),
        kneeR = Mathf.LerpUnclamped(a.kneeR, b.kneeR, t),
    };
}

/// <summary>사람마다 다른 체형과 머리 모양.</summary>
public struct KTH_ShadowShape
{
    public float width;  // 몸통과 팔다리의 굵기 배율
    public int hair;     // 0 짧은 머리, 1 단발, 2 묶은 머리, 3 올림머리
    public bool skirt;
    public bool noHands; // 손을 만들지 않는다. 음식을 뽑는 손이 그림자에 드러나지 않게 할 때 쓴다
}

/// <summary>자세와 체형으로 몸을 이루는 뼈대(양 끝의 굵기가 다른 캡슐)를 만든다. 단위는 미터이고 키는 약 1.75이다.</summary>
public static class KTH_ShadowBody
{
    public struct Bone
    {
        public Vector3 a, b;
        public float ra, rb;
        public bool head; // 머리는 몸과 따로 이어 붙여야 턱과 목이 뭉개지지 않는다
    }

    private const float HipHeight = 0.93f;

    /// <summary>골반이 (0, 0.93, 0)에 있는 몸. bones를 비우고 채운다.</summary>
    public static void Build(in KTH_ShadowPose pose, in KTH_ShadowShape shape, bool clothed, List<Bone> bones)
    {
        bones.Clear();
        float w = shape.width;
        float cloth = clothed ? 0.022f : 0f;

        var hip = new Vector3(0f, HipHeight, 0f);
        Quaternion pelvisRot = Quaternion.Euler(pose.pelvis);
        Quaternion spineRot = pelvisRot * Quaternion.Euler(pose.spine);
        Quaternion chestRot = spineRot * Quaternion.Euler(pose.chest);
        Quaternion neckRot = chestRot * Quaternion.Euler(pose.neck);

        Vector3 waist = hip + pelvisRot * new Vector3(0f, 0.13f, 0f);
        Vector3 chest = waist + spineRot * new Vector3(0f, 0.19f, 0f);
        Vector3 collar = chest + chestRot * new Vector3(0f, 0.20f, -0.01f);
        Vector3 skull = collar + neckRot * new Vector3(0f, 0.205f, 0.03f);

        // 몸통: 양옆을 따로 두어 앞에서는 넓고 옆에서는 납작하다.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 hipSide = hip + pelvisRot * new Vector3(0.085f * side * w, -0.01f, -0.01f);
            Vector3 waistSide = waist + spineRot * new Vector3(0.065f * side * w, 0f, 0f);
            Vector3 chestSide = chest + chestRot * new Vector3(0.088f * side * w, 0.03f, 0f);
            Vector3 shoulder = collar + chestRot * new Vector3(0.165f * side * w, -0.035f, 0f);
            Add(bones, hipSide, 0.098f * w + cloth, waistSide, 0.088f * w + cloth);
            Add(bones, waistSide, 0.088f * w + cloth, chestSide, 0.105f * w + cloth);
            Add(bones, chestSide, 0.105f * w + cloth, shoulder, 0.062f * w + cloth);
            Add(bones, collar + neckRot * new Vector3(0f, 0.035f, 0f), 0.05f * w + cloth * 0.5f, shoulder, 0.056f * w + cloth); // 승모근

            Vector3 armAngles = side < 0 ? pose.armL : pose.armR;
            Quaternion armRot = chestRot * Quaternion.Euler(-armAngles.x, armAngles.y * side, armAngles.z * side);
            Quaternion foreRot = armRot * Quaternion.Euler(-(side < 0 ? pose.elbowL : pose.elbowR), 0f, 0f);
            Vector3 elbow = shoulder + armRot * new Vector3(0f, -0.285f, 0f);
            Vector3 wrist = elbow + foreRot * new Vector3(0f, -0.25f, 0f);
            Add(bones, shoulder, 0.055f * w + cloth, elbow, 0.040f * w + cloth * 1.2f);
            Add(bones, elbow, 0.041f * w + cloth * 1.2f, wrist, 0.026f * w + cloth);
            if (!shape.noHands) Add(bones, wrist, 0.026f * w, wrist + foreRot * new Vector3(0f, -0.13f, 0.02f), 0.030f * w);

            Vector3 legAngles = side < 0 ? pose.legL : pose.legR;
            Quaternion legRot = pelvisRot * Quaternion.Euler(-legAngles.x, legAngles.y * side, legAngles.z * side);
            Quaternion shinRot = legRot * Quaternion.Euler(side < 0 ? pose.kneeL : pose.kneeR, 0f, 0f);
            Vector3 knee = hipSide + legRot * new Vector3(0f, -0.42f, 0f);
            Vector3 ankle = knee + shinRot * new Vector3(0f, -0.41f, 0f);
            Add(bones, hipSide, 0.088f * w, knee, 0.056f * w);
            Add(bones, knee, 0.056f * w, ankle, 0.036f * w);
            // 무릎을 꿇거나 엎드리면 발등이 펴진다.
            Quaternion footRot = shinRot * Quaternion.Euler(78f * Mathf.Max(Mathf.InverseLerp(70f, 130f, side < 0 ? pose.kneeL : pose.kneeR), Mathf.InverseLerp(60f, 90f, pose.pelvis.x)), 0f, 0f);
            Add(bones, ankle + footRot * new Vector3(0f, -0.045f, -0.03f), 0.036f, ankle + footRot * new Vector3(0.012f * side, -0.055f, 0.15f), 0.026f);
            if (shape.skirt)
            {
                Add(bones, hipSide, 0.096f * w, Vector3.Lerp(hipSide, knee, 0.95f) + pelvisRot * new Vector3(0.035f * side, 0f, 0f), 0.070f * w);
                Add(bones, hip, 0.12f * w, Vector3.Lerp(hip, knee, 0.90f), 0.080f * w);
            }
        }

        // 몸 가운데가 비지 않게 채운다.
        Add(bones, waist, 0.085f * w + cloth, collar + chestRot * new Vector3(0f, -0.055f, 0f), 0.090f * w + cloth);

        // 머리: 옆을 보면 코와 턱이 윤곽에 드러난다.
        Add(bones, collar, 0.056f * w, collar + neckRot * new Vector3(0f, 0.10f, 0.012f), 0.052f * w);
        AddHead(bones, skull, neckRot, new Vector3(0f, 0.035f, -0.022f), 0.094f, new Vector3(0f, 0.030f, 0.022f), 0.088f);
        AddHead(bones, skull, neckRot, new Vector3(0f, 0.005f, 0.012f), 0.076f, new Vector3(0f, -0.078f, 0.050f), 0.040f);
        AddHead(bones, skull, neckRot, new Vector3(0f, 0.014f, 0.070f), 0.030f, new Vector3(0f, -0.016f, 0.111f), 0.012f); // 코
        AddHead(bones, skull, neckRot, new Vector3(0f, -0.018f, 0.064f), 0.036f, new Vector3(0f, -0.052f, 0.082f), 0.019f); // 볼과 입술
        AddHead(bones, skull, neckRot, new Vector3(0f, -0.060f, 0.068f), 0.022f, new Vector3(0f, -0.088f, 0.072f), 0.023f); // 턱끝
        AddHead(bones, skull, neckRot, new Vector3(-0.088f, 0.012f, -0.012f), 0.017f, new Vector3(-0.084f, -0.018f, -0.006f), 0.011f);
        AddHead(bones, skull, neckRot, new Vector3(0.088f, 0.012f, -0.012f), 0.017f, new Vector3(0.084f, -0.018f, -0.006f), 0.011f);
        switch (shape.hair)
        {
            case 0:
                AddHead(bones, skull, neckRot, new Vector3(0.012f, 0.066f, 0.028f), 0.062f, new Vector3(-0.006f, 0.056f, -0.040f), 0.088f);
                break;
            case 1:
                AddHead(bones, skull, neckRot, new Vector3(-0.034f, 0.035f, -0.03f), 0.076f, new Vector3(-0.060f, -0.085f, -0.035f), 0.030f);
                AddHead(bones, skull, neckRot, new Vector3(0.034f, 0.035f, -0.03f), 0.076f, new Vector3(0.060f, -0.085f, -0.035f), 0.030f);
                break;
            case 2:
                AddHead(bones, skull, neckRot, new Vector3(0f, 0.05f, -0.10f), 0.035f, new Vector3(0.03f, -0.14f, -0.15f), 0.022f);
                break;
            case 3:
                AddHead(bones, skull, neckRot, new Vector3(0f, 0.12f, -0.05f), 0.046f, new Vector3(0f, 0.135f, -0.055f), 0.046f);
                break;
        }
    }

    private static void Add(List<Bone> bones, Vector3 a, float ra, Vector3 b, float rb) =>
        bones.Add(new Bone { a = a, ra = ra, b = b, rb = rb });

    private static void AddHead(List<Bone> bones, Vector3 skull, Quaternion rotation, Vector3 a, float ra, Vector3 b, float rb) =>
        bones.Add(new Bone { a = skull + rotation * a, ra = ra, b = skull + rotation * b, rb = rb, head = true });

    /// <summary>몸에서 가장 낮은 곳의 높이. 이만큼 내리면 어떤 자세든 바닥에 닿는다.</summary>
    public static float LowestPoint(List<Bone> bones)
    {
        float lowest = float.MaxValue;
        foreach (Bone bone in bones) lowest = Mathf.Min(lowest, bone.a.y - bone.ra, bone.b.y - bone.rb);
        return lowest;
    }
}
