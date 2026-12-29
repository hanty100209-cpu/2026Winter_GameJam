using UnityEngine;
using UnityEngine.Rendering;

/// <summary>냉장고 안에 작은 먼지를 띄운다. 천천히 떠다니며 조명을 지나갈 때 반짝인다.</summary>
public class KTH_Dust : MonoBehaviour
{
    private const string ShaderName = "KTH_Dust";

    [Tooltip("먼지를 띄울 냉장고 안쪽 범위 (월드 단위)")]
    [SerializeField] private Rect area = new Rect(-23f, -50f, 46f, 100f);
    [Tooltip("냉장고 전체에 떠 있는 먼지의 수")]
    [SerializeField, Range(0, 3000)] private int count = 900;
    [Tooltip("먼지 한 알의 크기 (월드 단위). x와 y 사이에서 고른다")]
    [SerializeField] private Vector2 size = new Vector2(0.07f, 0.18f);
    [Tooltip("떠다니는 속도 (월드 단위/초)")]
    [SerializeField, Range(0f, 2f)] private float speed = 0.25f;
    [SerializeField, ColorUsage(false)] private Color color = new Color(0.8f, 0.9f, 1f);

    [Header("보이는 정도")]
    [Tooltip("빛이 없는 곳에서 보이는 정도")]
    [SerializeField, Range(0f, 1f)] private float normal = 0.4f;
    [Tooltip("빛을 지나갈 때 보이는 정도")]
    [SerializeField, Range(0f, 2f)] private float inLight = 1.5f;

    private const float Lifetime = 12f;

    private ParticleSystem particles;
    private Material material;

    private void Start()
    {
        material = new Material(Resources.Load<Shader>(ShaderName));
        var dust = new GameObject("Dust");
        dust.SetActive(false); // 값을 다 정한 뒤에 켜야 처음부터 가득 떠 있다
        dust.transform.SetParent(transform, false);
        particles = dust.AddComponent<ParticleSystem>();
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        Apply();
        dust.SetActive(true);
    }

    private void OnDestroy() => Destroy(material);

    private void OnValidate()
    {
        if (Application.isPlaying && particles != null) Apply();
    }

    private void Apply()
    {
        material.SetFloat("_Base", normal);
        material.SetFloat("_Lit", inLight);
        particles.transform.position = new Vector3(area.center.x, area.center.y, -0.75f);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        main.startLifetime = new ParticleSystem.MinMaxCurve(Lifetime * 0.6f, Lifetime * 1.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = count / Lifetime;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(area.width, area.height, 4f); // 음식 앞뒤로 섞여 떠다닌다

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = speed;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.1f;

        ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var dustRenderer = particles.GetComponent<ParticleSystemRenderer>();
        dustRenderer.shadowCastingMode = ShadowCastingMode.Off;
        dustRenderer.receiveShadows = false;
        dustRenderer.maxParticleSize = 0.05f;
    }
}
