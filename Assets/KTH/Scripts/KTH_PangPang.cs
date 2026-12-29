using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 주인공 팡팡이. 균사가 처음 시작되는 자리에 앉아 있고, 균사를 쏘면 쏘는 쪽으로 통통 튄다.
/// 보이기만 하고 조작과 감염에는 영향이 없다. 균사가 있고 JunVirus가 없는 씬이면 자동으로 붙는다.
/// 그림은 Resources/KTH_PangPang.png이고, 크기는 그 그림의 Pixels Per Unit으로 바꾼다.
/// </summary>
[RequireComponent(typeof(KTH_MyceliumNetwork))]
public class KTH_PangPang : MonoBehaviour
{
    private const string SpriteName = "KTH_PangPang";
    private const int SortingOrder = 11;       // 균사(10)보다 위, 떠다니는 가루(12)보다 아래
    private const float BreathSpeed = 2.5f;
    private const float BreathAmount = 0.03f;
    private const float HopTime = 0.45f;
    private const float HopStretch = 0.22f;
    private const float HopLean = 14f;         // 쏘는 쪽으로 기우는 각도

    private KTH_MyceliumNetwork network;
    private KTH_MyceliumShooter shooter;
    private Transform body;
    private float hopLeft;
    private float lean;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AttachToEveryScene()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        if (FindFirstObjectByType<JunVirus>() != null) return; // 시작점에 이미 캐릭터(JunVirus)가 있으면 두 마리가 겹쳐 보인다
        foreach (KTH_MyceliumNetwork target in FindObjectsByType<KTH_MyceliumNetwork>(FindObjectsSortMode.None))
        {
            if (!target.TryGetComponent(out KTH_PangPang _)) target.gameObject.AddComponent<KTH_PangPang>();
        }
    }

    private void Awake()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        shooter = FindFirstObjectByType<KTH_MyceliumShooter>();

        var picture = new GameObject(SpriteName).AddComponent<SpriteRenderer>();
        picture.sprite = Resources.Load<Sprite>(SpriteName);
        picture.sortingOrder = SortingOrder;
        picture.gameObject.layer = gameObject.layer;
        body = picture.transform;
        body.SetParent(transform, false);
        body.gameObject.SetActive(false); // 시작점이 생기면 나타난다

        network.NodeCreated += OnNodeCreated;
        network.Shot += OnShot;
        if (network.Nodes.Count > 0) SitOn(network.Nodes[0]);
    }

    private void OnDestroy()
    {
        network.NodeCreated -= OnNodeCreated;
        network.Shot -= OnShot;
    }

    private void Update()
    {
        hopLeft = Mathf.Max(0f, hopLeft - Time.deltaTime);
        float hop = hopLeft / HopTime;
        float stretch = Mathf.Sin(Time.time * BreathSpeed) * BreathAmount + Mathf.Sin((1f - hop) * Mathf.PI * 3f) * hop * HopStretch;
        body.localScale = new Vector3(1f - stretch, 1f + stretch, 1f);
        body.localRotation = Quaternion.Euler(0f, 0f, lean * hop);
    }

    // 균사를 모두 지우고 다시 시작하면 첫 마디가 새로 생긴다.
    private void OnNodeCreated(KTH_MyceliumNode node)
    {
        if (network.Nodes.Count == 1) SitOn(node);
    }

    private void SitOn(KTH_MyceliumNode node)
    {
        body.position = new Vector3(node.Position.x, node.Position.y, transform.position.z);
        body.gameObject.SetActive(true);
    }

    private void OnShot(Vector2 origin)
    {
        hopLeft = HopTime;
        lean = shooter != null ? -Mathf.Clamp(shooter.Direction.x, -1f, 1f) * HopLean : 0f;
    }
}
