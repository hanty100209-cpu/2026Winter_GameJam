using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 음식이 화면을 덮을 만큼 커지는 것을 막는다.
/// 맞은 음식의 출렁임(FoodJelly_HTY)과 터지는 연출(FoodPop_JCY)은 LateUpdate에서 음식을 늘였다가 다음 Update에서 각자 되돌린다.
/// 둘이 겹치면 되돌리는 순서가 어긋나 매 프레임 조금씩 크기가 쌓이므로, 둘이 되돌린 뒤 늘이기 전의 자리와 크기로 한 번 더 맞춘다.
/// 그래서 LateUpdate에서 바꾼 음식의 자리와 크기는 그 프레임에만 보인다. 계속 남길 것은 Update나 코루틴에서 바꾼다.
/// KTH_FoodManager가 만들므로 씬에 놓을 필요가 없다.
/// </summary>
[DefaultExecutionOrder(-999)] // FoodPop_JCY(-1000)가 되돌린 바로 뒤
public class KTH_FoodPoseGuard : MonoBehaviour
{
    private struct Pose
    {
        public KTH_Food food;
        public Vector3 position, scale;
        public Quaternion rotation;
    }

    private readonly List<Pose> poses = new List<Pose>();

    private void Awake() => gameObject.AddComponent<KTH_FoodPoseRecorder>().Guard = this;

    private void OnDisable() => poses.Clear();

    private void Update()
    {
        foreach (Pose pose in poses)
        {
            if (pose.food == null) continue;
            Transform target = pose.food.transform;
            if (target.localScale != pose.scale) target.localScale = pose.scale;
            if (target.localPosition != pose.position || target.localRotation != pose.rotation)
                target.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }
        poses.Clear();
    }

    /// <summary>연출이 음식을 늘이기 전의 모습을 적어 둔다.</summary>
    public void Record()
    {
        poses.Clear();
        if (!isActiveAndEnabled || KTH_FoodManager.Instance == null) return;
        foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
        {
            Transform target = food.transform;
            poses.Add(new Pose { food = food, position = target.localPosition, rotation = target.localRotation, scale = target.localScale });
        }
    }
}
