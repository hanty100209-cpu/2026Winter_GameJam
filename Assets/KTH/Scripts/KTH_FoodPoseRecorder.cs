using UnityEngine;

/// <summary>모든 LateUpdate보다 먼저 음식의 원래 모습을 적는다. KTH_FoodPoseGuard와 실행 순서가 달라야 해서 따로 있다.</summary>
[DefaultExecutionOrder(-20000)]
public class KTH_FoodPoseRecorder : MonoBehaviour
{
    public KTH_FoodPoseGuard Guard { get; set; }

    private void LateUpdate()
    {
        if (Guard != null) Guard.Record();
    }
}
