using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace YIS
{
    /// <summary>
    /// 위에서 비치는 씬의 조명(Directional Light)을 음식이 가려 뒤쪽 벽과 선반에 그림자가 지게 한다.
    /// 음식 모델과 똑같은 모양을 그림자로만 한 번 더 그리므로 음식의 프리팹과 셰이더는 바꾸지 않는다. 이 컴포넌트가 놓인 씬에만 적용된다.
    /// </summary>
    [DefaultExecutionOrder(11000)] // KTH_FoodModel(10000)이 모델의 위치와 보임을 정한 뒤에 따라 그린다
    public class FoodShadow_YIS : MonoBehaviour
    {
        const float SearchInterval = 0.25f; // 새로 채워진 음식을 찾는 간격 (초)

        [Tooltip("그림자만 만드는 셰이더. 빌드에 들어가도록 여기서 연결한다")]
        [SerializeField] Shader shader;
        [Tooltip("그림자의 짙기. 낮출수록 옅다"), Range(0f, 1f)]
        [SerializeField] float density = 0.7f;

        static readonly int DensityId = Shader.PropertyToID("_Density");

        struct Caster
        {
            public MeshRenderer renderer;
            public MeshFilter filter;
        }

        readonly List<Caster> casters = new List<Caster>();
        Material material;
        float nextSearch;

        void OnEnable()
        {
            if (shader != null) material = new Material(shader);
            nextSearch = 0f;
        }

        void OnDisable()
        {
            if (material != null) Destroy(material);
            casters.Clear();
        }

        void LateUpdate()
        {
            if (material == null || density <= 0f) return;
            if (Time.unscaledTime >= nextSearch) FindFoods();
            material.SetFloat(DensityId, density);

            var parameters = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.ShadowsOnly, receiveShadows = false };
            foreach (Caster caster in casters)
            {
                // 화면 밖에서 쉬거나 숨은 음식은 모델도 꺼져 있다.
                if (caster.renderer == null || !caster.renderer.enabled || !caster.renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh = caster.filter.sharedMesh; // 달걀이 깨지면 모델이 바뀐다
                if (mesh == null) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(parameters, mesh, i, caster.renderer.localToWorldMatrix);
            }
        }

        void FindFoods()
        {
            nextSearch = Time.unscaledTime + SearchInterval;
            casters.Clear();
            foreach (KTH_FoodModel food in FindObjectsByType<KTH_FoodModel>(FindObjectsSortMode.None))
            {
                var renderer = food.GetComponentInChildren<MeshRenderer>(true);
                if (renderer != null && renderer.TryGetComponent(out MeshFilter filter)) casters.Add(new Caster { renderer = renderer, filter = filter });
            }
        }
    }
}
