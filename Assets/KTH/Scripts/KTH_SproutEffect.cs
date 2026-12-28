using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>싹이 틀 때 글자를 띄우고, 싹이 자라는 부위에 도트 파티클을 뿌린다.</summary>
public class KTH_SproutEffect : MonoBehaviour
{
    [Header("글자")]
    [Tooltip("꺼 둔 견본. 싹이 틀 때마다 복제한다")]
    [SerializeField] private Text textTemplate;
    [SerializeField, Min(0.1f)] private float textDuration = 1f;
    [Tooltip("떠오르는 높이 (UI 단위)")]
    [SerializeField, Min(0f)] private float textRise = 60f;

    [Header("파티클")]
    [SerializeField] private Color particleColor = new Color(0.72f, 0.92f, 0.55f);
    [Tooltip("싹이 트는 순간 나오는 개수. 자라는 동안에는 한 개씩 나온다")]
    [SerializeField, Min(0)] private int burstCount = 10;
    [SerializeField, Min(0.01f)] private float particleSize = 0.09f;
    [SerializeField, Min(0f)] private float particleSpeed = 1f;
    [SerializeField, Min(0.05f)] private float particleLifetime = 0.5f;
    [SerializeField] private int sortingOrder = 15;

    private KTH_MyceliumNetwork network;
    private ParticleSystem particles;
    private Material material;
    private Canvas canvas;

    private void Awake()
    {
        canvas = GetComponentInParent<Canvas>();
        network = FindFirstObjectByType<KTH_MyceliumNetwork>();
        if (network == null)
        {
            Debug.LogWarning($"{name}: 씬에 KTH_MyceliumNetwork가 없어 싹틔움 효과를 보여 줄 수 없습니다.", this);
            return;
        }
        CreateParticles();
        network.Sprouted += OnSprouted;
        network.SproutGrew += OnSproutGrew;
    }

    private void OnDestroy()
    {
        if (network != null)
        {
            network.Sprouted -= OnSprouted;
            network.SproutGrew -= OnSproutGrew;
        }
        if (particles != null) Destroy(particles.gameObject);
        Destroy(material);
    }

    private void OnSprouted(Vector2 position)
    {
        Emit(position, burstCount);
        StartCoroutine(ShowText(position));
    }

    private void OnSproutGrew(Vector2 position) => Emit(position, 1);

    private void Emit(Vector2 position, int count)
    {
        for (int i = 0; i < count; i++)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, network.transform.position.z),
                velocity = Random.insideUnitCircle * particleSpeed,
                startColor = particleColor,
                startSize = particleSize * Random.Range(0.6f, 1f),
                startLifetime = particleLifetime * Random.Range(0.6f, 1f)
            }, 1);
        }
    }

    private IEnumerator ShowText(Vector2 worldPosition)
    {
        Camera viewCamera = Camera.main;
        if (viewCamera == null) yield break;

        Text text = Instantiate(textTemplate, textTemplate.transform.parent);
        text.gameObject.SetActive(true);
        Color color = text.color;
        var point = new Vector3(worldPosition.x, worldPosition.y, network.transform.position.z);
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        for (float time = 0f; time < textDuration; time += Time.deltaTime)
        {
            // 카메라가 움직여도 글자가 싹 위에 붙어 있도록 매번 위치를 다시 구한다.
            float progress = time / textDuration;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)text.transform.parent,
                viewCamera.WorldToScreenPoint(point), uiCamera, out Vector2 local);
            text.transform.localPosition = local + Vector2.up * (textRise * (1f - (1f - progress) * (1f - progress)));
            color.a = Mathf.Clamp01((1f - progress) * 2f); // 뒤쪽 절반에서 사라진다
            text.color = color;
            yield return null;
        }
        Destroy(text.gameObject);
    }

    private void CreateParticles()
    {
        var particleObject = new GameObject("KTH_SproutParticles");
        particles = particleObject.AddComponent<ParticleSystem>();
        particles.Stop();

        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false; // 필요할 때 Emit으로만 내보낸다.
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        // 텍스처가 없으면 네모난 점으로 그려져서 도트와 어울린다.
        material = new Material(Shader.Find("Sprites/Default"));
        var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = material;
        particleRenderer.sortingOrder = sortingOrder;
    }
}
