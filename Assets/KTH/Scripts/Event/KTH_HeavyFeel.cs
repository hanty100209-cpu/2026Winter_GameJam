using HTY.Sound;
using JCY;
using UnityEngine;

/// <summary>
/// 강공(뿌리)과 바닥 뚫기의 손맛. 보이고 들리기만 하고 게임 규칙에는 영향이 없다.
/// - 모으는 동안: 시작점 둘레에 고리가 차오르고 소리가 커진다. 그만두면 바로 멎는다.
/// - 나가는 순간: 고리가 터지고 화면이 뒤로 밀린다. 불꽃은 JuiceFx_HTY가 그린다.
/// - 파는 동안: 화면이 잘게 떨리고, 칸이 닳을수록 소리가 급해진다.
/// - 뚫린 순간: 파편과 한기가 터지고 크게 흔들린다. 층 바닥이면 더 크고, 열린 층의 이름을 띄운다.
/// KTH_FridgeEvents가 균사에 자동으로 붙인다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(KTH_MyceliumNetwork))]
public class KTH_HeavyFeel : MonoBehaviour
{
    private const int RingPoints = 49;
    private const int SortingOrder = 21; // 조준 화살표(20)보다 위
    private const float ShowFrom = 0.12f; // 살짝 멈칫한 것만으로 고리가 깜빡이지 않게 한다
    private const float DigShakeInterval = 0.12f;

    private static readonly Color Cream = new Color(0.95f, 0.93f, 0.85f);
    private static readonly Color Fire = new Color(1f, 0.55f, 0.18f);
    private static readonly Color Chip = new Color32(0xb8, 0xc8, 0xc6, 0xff);
    private static readonly Color Cold = new Color(0.78f, 0.92f, 1f);

    private KTH_MyceliumNetwork network;
    private KTH_MyceliumShooter shooter;
    private BurstEffect_JCY effect;
    private LineRenderer track, ring;
    private Material material;
    private AudioSource chargeSource;
    private float nextShake;

    private void Start()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        shooter = FindFirstObjectByType<KTH_MyceliumShooter>();
        if (!TryGetComponent(out effect)) effect = gameObject.AddComponent<BurstEffect_JCY>();
        material = new Material(Shader.Find("Sprites/Default"));
        track = CreateRing("KTH_ChargeTrack", SortingOrder);
        ring = CreateRing("KTH_ChargeRing", SortingOrder + 1);
        chargeSource = gameObject.AddComponent<AudioSource>();
        chargeSource.playOnAwake = false;
        chargeSource.spatialBlend = 0f;
        chargeSource.clip = KTH_EventSound.Load(KTH_EventSound.Charge);

        network.RootStarted += OnRootStarted;
        JunShelf.Dug += OnDug;
        JunShelf.Opened += OnOpened;
    }

    private void OnDestroy()
    {
        if (network != null) network.RootStarted -= OnRootStarted;
        JunShelf.Dug -= OnDug;
        JunShelf.Opened -= OnOpened;
        Destroy(material);
    }

    private void LateUpdate()
    {
        float charge = shooter != null && shooter.isActiveAndEnabled ? Mathf.InverseLerp(ShowFrom, 1f, shooter.Charge) : 0f;
        ShowCharge(charge);
        if (network.IsRooting && Time.time >= nextShake)
        {
            nextShake = Time.time + DigShakeInterval;
            ScreenShake_JCY.Shake(0.0022f, DigShakeInterval * 1.6f);
        }
    }

    // ---------- 모으기 ----------

    private void ShowCharge(float charge)
    {
        bool isCharging = charge > 0f && Time.timeScale > 0f;
        track.enabled = ring.enabled = isCharging;
        if (!isCharging)
        {
            if (chargeSource.isPlaying) chargeSource.Stop();
            return;
        }

        if (!chargeSource.isPlaying && chargeSource.clip != null) chargeSource.Play();
        // 소리의 길이가 달라도, 다 모였을 때 소리도 가장 커지도록 자리를 맞춘다.
        if (SoundManager_HTY.Instance != null) chargeSource.volume = SoundManager_HTY.Instance.SfxVolume * 0.7f;
        chargeSource.pitch = Mathf.Lerp(0.8f, 1.35f, charge);

        // 고리는 바깥에서 조여들며 위에서부터 시계 방향으로 찬다.
        Color color = Color.Lerp(Cream, Fire, charge);
        float radius = Mathf.Lerp(1.7f, 1.05f, 1f - (1f - charge) * (1f - charge)); // 팡팡이보다 커야 가려지지 않는다
        Vector2 jitter = Random.insideUnitCircle * (0.035f * charge * charge);
        DrawArc(track, shooter.Origin + jitter, radius, 1f, 0.03f, new Color(Cream.r, Cream.g, Cream.b, 0.25f));
        DrawArc(ring, shooter.Origin + jitter, radius, charge, Mathf.Lerp(0.09f, 0.22f, charge), color);
    }

    private void DrawArc(LineRenderer line, Vector2 center, float radius, float amount, float width, Color color)
    {
        for (int i = 0; i < RingPoints; i++)
        {
            float angle = Mathf.PI * (0.5f - 2f * amount * i / (RingPoints - 1));
            line.SetPosition(i, effect.ToWorld(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius));
        }
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
    }

    private LineRenderer CreateRing(string ringName, int order)
    {
        var ringObject = new GameObject(ringName);
        ringObject.transform.SetParent(transform, false);
        var line = ringObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = RingPoints;
        line.sortingOrder = order;
        line.enabled = false;
        return line;
    }

    // ---------- 나가기와 뚫기 ----------

    private void OnRootStarted(Vector2 position, Vector2 direction)
    {
        bool isPlus = network.Stats.Has(KTH_MyceliumStat.RootBlast);
        effect.Ring(position, isPlus ? JunBalance.Current.root.blastRadius * 1.3f : 1.7f, 0.35f, Fire);
        effect.Ring(position, 1.1f, 0.2f, Color.white);
        effect.Spray(position, -direction, 60f, 22, 5f, Fire);
        ScreenShake_JCY.Kick(-direction, isPlus ? 0.02f : 0.014f, 0.25f);
        KTH_EventSound.Play(KTH_EventSound.Heavy, 0.9f, isPlus ? 0.85f : 1f);
    }

    private void OnDug(Vector2 position, float worn)
    {
        effect.Spray(position, Vector2.up, 70f, Mathf.RoundToInt(Mathf.Lerp(4f, 12f, worn)), Mathf.Lerp(1.8f, 3.5f, worn), Chip);
        KTH_EventSound.Dig(worn);
    }

    private void OnOpened(JunShelf shelf, Vector2 position, bool isFirst)
    {
        bool isBig = shelf.IsFloor && isFirst;
        effect.Ring(position, isBig ? 4.5f : 1.8f, isBig ? 0.6f : 0.35f, Color.white);
        effect.Puff(position, isBig ? 60 : 22, isBig ? 7f : 4f, 0.4f, Chip);
        effect.Spray(position, Vector2.down, 55f, isBig ? 30 : 10, isBig ? 6f : 3f, Chip);
        ScreenShake_JCY.Shake(isBig ? 0.028f : 0.012f, isBig ? 0.6f : 0.25f);
        KTH_EventSound.Play(KTH_EventSound.Break, isBig ? 1f : 0.7f, isBig ? 0.8f : 1.1f);
        if (!isBig) return;

        // 뚫린 구멍으로 아래층의 한기가 솟는다.
        effect.Ring(position, 2.6f, 0.9f, Cold);
        effect.Spray(position, Vector2.up, 35f, 45, 5f, Cold);
        JunBalance.Zone zone = JunZones.At(shelf.transform.position.y - 1f);
        KTH_EventBanner.Show("바닥이 뚫렸다!", string.IsNullOrEmpty(zone.name) ? "" : zone.name + " 열림", Cold);
    }
}
