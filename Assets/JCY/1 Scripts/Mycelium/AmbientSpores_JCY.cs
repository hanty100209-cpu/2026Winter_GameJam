using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 자란 균사 주위에 아주 작은 포자 가루가 은은하게 떠다닌다. 균사가 많이 자랄수록 많아진다.
    /// 보이기만 하고 감염에는 영향이 없다. 포자 노드의 포자(MyceliumGrowth_JCY)와는 상관없다.
    /// 균사가 있는 씬이면 자동으로 붙으므로 씬에 없어도 된다. 수치를 바꾸고 싶을 때만 균사 오브젝트에 미리 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class AmbientSpores_JCY : MonoBehaviour
    {
        [Tooltip("마디 하나마다 1초에 나오는 가루 수.")]
        [SerializeField, Min(0f)] private float ratePerNode = 1.5f;
        [Tooltip("균사가 아무리 많아도 1초에 이보다 많이 나오지 않는다.")]
        [SerializeField, Min(0f)] private float maxRate = 30f;
        [Tooltip("균사에서 찾은 자리 하나에서 나오는 가루 수. 자리를 찾는 일이 무거우므로, 가루를 늘릴 때는 위의 두 값보다 이 값을 올린다.")]
        [SerializeField, Min(1f)] private float dustPerPoint = 1.6f;
        [Tooltip("가루의 크기(유닛). 최소, 최대.")]
        [SerializeField] private Vector2 size = new Vector2(0.03f, 0.065f);
        [Tooltip("가루가 떠 있는 시간(초). 최소, 최대.")]
        [SerializeField] private Vector2 lifetime = new Vector2(2.5f, 5f);
        [Tooltip("떠다니는 속도.")]
        [SerializeField, Min(0f)] private float driftSpeed = 0.12f;
        [SerializeField] private Color colorA = new Color32(0xf6, 0xe0, 0xa0, 0xd0);
        [SerializeField] private Color colorB = new Color32(0xc8, 0xe6, 0xb0, 0xd0);

        private const int SortingOrder = 12;       // 균사(10)보다 위, 터지는 가루(16)보다 아래.
        private const int FindTries = 4;
        private const float SearchDistance = 2.5f; // 마디에서 이만큼 떨어진 가지까지 가루가 나온다
        private const float SearchRadius = 0.5f;
        private const float Scatter = 0.25f;       // 균사에서 벗어나 생기는 거리

        private KTH_MyceliumNetwork network;
        private ParticleSystem particles;
        private Material particleMaterial;
        private float pending;
        private Vector2 point;
        private float pointLeft; // 지금 자리에서 더 내보낼 가루 수

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (KTH_MyceliumNetwork target in FindObjectsByType<KTH_MyceliumNetwork>(FindObjectsSortMode.None))
            {
                if (!target.TryGetComponent(out AmbientSpores_JCY _)) target.gameObject.AddComponent<AmbientSpores_JCY>();
            }
        }

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            CreateParticles();
        }

        private void OnDestroy()
        {
            if (particles != null) Destroy(particles.gameObject);
            Destroy(particleMaterial);
        }

        private void Update()
        {
            IReadOnlyList<KTH_MyceliumNode> nodes = network.Nodes;
            if (nodes.Count == 0) return;

            pending += Mathf.Min(maxRate, nodes.Count * ratePerNode) * dustPerPoint * Mathf.Min(Time.deltaTime, 0.1f);
            while (pending >= 1f)
            {
                pending -= 1f;
                if (pointLeft <= 0f)
                {
                    point = FindPoint(nodes[Random.Range(0, nodes.Count)].Position);
                    pointLeft += dustPerPoint;
                }
                pointLeft -= 1f;
                Emit(point + Random.insideUnitCircle * Scatter);
            }
        }

        // 마디에만 몰리지 않도록 둘레의 가지 위를 고른다. 못 찾으면 마디에서 나온다.
        private Vector2 FindPoint(Vector2 node)
        {
            for (int i = 0; i < FindTries; i++)
            {
                Vector2 near = node + Random.insideUnitCircle * SearchDistance;
                if (network.TryFindGrabPoint(near, SearchRadius, out Vector2 found)) return found;
            }
            return node;
        }

        private void Emit(Vector2 position)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, transform.position.z),
                // 바람에 실린 것처럼 조금씩 위로 떠오른다.
                velocity = Random.insideUnitCircle * driftSpeed + Vector2.up * (driftSpeed * 0.6f),
                startSize = Random.Range(size.x, size.y),
                startLifetime = Random.Range(lifetime.x, lifetime.y),
                startColor = Color.Lerp(colorA, colorB, Random.value)
            }, 1);
        }

        private void CreateParticles()
        {
            var particleObject = new GameObject("AmbientSpores_JCY") { layer = gameObject.layer };
            particles = particleObject.AddComponent<ParticleSystem>();
            particles.Stop();

            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false; // 필요할 때 Emit으로만 내보낸다.
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.5f;
            noise.scrollSpeed = 0.2f;

            // 스르르 나타났다가 스르르 사라진다.
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            particleMaterial = RoundParticle_JCY.CreateMaterial();
            var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleMaterial;
            particleRenderer.sortingOrder = SortingOrder;
        }
    }
}
