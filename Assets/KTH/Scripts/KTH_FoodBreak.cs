using System.Collections;
using UnityEngine;

/// <summary>
/// 껍데기가 갈라지며 속이 나오는 음식 (달걀). 모양을 차례로 바꿔 갈라지는 모습을 보여 준다.
/// 언제 갈라지는지는 음식의 규칙(EggTrait_JCY)이 정한다.
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(KTH_FoodPose))]
public class KTH_FoodBreak : MonoBehaviour
{
    [Tooltip("갈라지는 순서대로 놓은 모델")]
    [SerializeField] private Mesh[] meshes;
    [Tooltip("위의 모델마다 놓이는 자세")]
    [SerializeField] private KTH_FoodPose.Pose[] poses;
    [Tooltip("모양 하나를 보여 주는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float frameTime = 0.08f;

    private const int KeyOffset = 100; // KTH_FoodPose의 자세 번호와 겹치지 않게 한다.

    private bool isBroken;

    /// <summary>껍데기를 가른다. 한 번만 할 수 있다.</summary>
    public void Break()
    {
        if (isBroken) return;
        isBroken = true;
        StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        var pose = GetComponent<KTH_FoodPose>();
        var model = GetComponent<KTH_FoodModel>();
        for (int i = 0; i < meshes.Length; i++)
        {
            model.SetMesh(meshes[i]);
            pose.Apply(poses[i], KeyOffset + i);
            yield return new WaitForSeconds(frameTime);
        }
    }
}
