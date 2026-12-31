using System.Collections;
using System.Collections.Generic;
using HTY.Hud;
using JCY;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

/// <summary>
/// 냉장고에서 일어나는 특별한 일. 수치는 JunBalance의 '이벤트'에 있다. 균사가 있는 씬이면 자동으로 붙는다.
/// - 전체 감염: 음식을 모두 썩히면 화면이 뒤집히고, 그날 번 영양을 더 준다.
/// - 가득 채우기: 뚫린 층을 균사로 덮으면, 감염된 음식이 한꺼번에 썩고 영양과 수분을 준다. 하루에 한 번.
/// - 돌발 이벤트: 며칠 지나면 하루에 한 번쯤 정전, 문 열림, 포자 바람 가운데 하나가 온다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(KTH_MyceliumNetwork))]
public class KTH_FridgeEvents : MonoBehaviour
{
    private enum Surprise { None, Dark, Door, Wind }

    private const float FullTime = 3f;          // 전체 감염 이벤트의 길이 (초)
    private const float CoverageInterval = 0.5f;
    private const int CoverageCell = 4;         // 균사가 덮은 비율을 잴 때 쓰는 칸 (0.5유닛의 배수)
    private const float WallX = 21.9f;          // 냉장고 가운데에서 옆벽까지
    private const float RotGap = 0.05f;         // 가득 채웠을 때 음식이 차례로 썩는 간격
    private const float WindSpread = 7f;

    private static readonly Color Mold = new Color32(0xbd, 0xf2, 0x75, 0xff);
    private static readonly Color Gold = new Color(1f, 0.84f, 0.2f);
    private static readonly Color Warm = new Color(1f, 0.88f, 0.62f);
    private static readonly Color Pale = new Color(0.95f, 0.93f, 0.85f);

    private KTH_MyceliumNetwork network;
    private BurstEffect_JCY effect;
    private DishOrder_HTY order;
    private JunShelfSystem shelves;
    private KTH_FoodFloors floors;
    private Camera view;
    private bool isFilled;       // 오늘 가득 채웠는지
    private float nextCoverage;
    private Surprise planned, playing;
    private float surpriseAt, surpriseEnd;
    private float lastElapsed = float.PositiveInfinity;

    private static JunBalance.EventRules Rules => JunBalance.Current.events;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AttachToEveryScene()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        var target = FindFirstObjectByType<KTH_MyceliumNetwork>();
        if (target == null) return;
        if (!target.TryGetComponent(out KTH_HeavyFeel _)) target.gameObject.AddComponent<KTH_HeavyFeel>();
        if (!target.TryGetComponent(out KTH_FridgeEvents _)) target.gameObject.AddComponent<KTH_FridgeEvents>();
    }

    private void Start()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        if (!TryGetComponent(out effect)) effect = gameObject.AddComponent<BurstEffect_JCY>();
        order = FindFirstObjectByType<DishOrder_HTY>();
        shelves = FindFirstObjectByType<JunShelfSystem>();
        floors = KTH_FoodFloors.Load();
        view = Camera.main;
        network.Day.AllRotten += OnAllRotten;
    }

    private void OnDestroy()
    {
        if (network != null && network.Day != null) network.Day.AllRotten -= OnAllRotten;
    }

    private void Update()
    {
        JunDay day = network.Day;
        if (order == null || day.IsHeld) return; // 주문이 없는 씬이나 튜토리얼에서는 일어나지 않는다
        if (day.Elapsed < lastElapsed) StartDay();
        lastElapsed = day.Elapsed;

        bool isPlaying = day.IsRunning && !day.IsEnding;
        if (playing != Surprise.None && (!isPlaying || day.Elapsed >= surpriseEnd)) EndSurprise();
        if (!isPlaying) return;
        if (planned != Surprise.None && day.Elapsed >= surpriseAt) BeginSurprise();
        if (!isFilled && Time.time >= nextCoverage)
        {
            nextCoverage = Time.time + CoverageInterval;
            if (MeasureCoverage() >= Rules.fillRatio) StartCoroutine(PlayFilled());
        }
    }

    private void StartDay()
    {
        isFilled = false;
        planned = Surprise.None;
        if (order.Day < Rules.firstDay || Random.value >= Rules.chance) return;
        planned = (Surprise)Random.Range((int)Surprise.Dark, (int)Surprise.Wind + 1);
        surpriseAt = Random.Range(Rules.wait.x, Rules.wait.y);
    }

    // ---------- 전체 감염 ----------

    private void OnAllRotten() => StartCoroutine(PlayAllRotten());

    private IEnumerator PlayAllRotten()
    {
        network.Day.IsEventPlaying = true;
        float bonus = network.Day.GiveNutrition(network.Day.Earned * Rules.fullBonus);
        KTH_EventBanner.Show("냉장고 전체 감염!!", $"오늘 번 영양을 더 얻었다  +{Mathf.RoundToInt(bonus)}", Mold, 1.35f);
        KTH_EventBanner.Flash(new Color(Mold.r, Mold.g, Mold.b, 0.75f), 1.1f);
        KTH_EventSound.Play(KTH_EventSound.Big);
        ScreenShake_JCY.Shake(0.035f, 1.6f);

        // 화면 가운데에서 물결이 퍼지고, 썩은 음식마다 포자가 솟는다.
        List<KTH_Food> foods = FindShownFoods();
        const int Waves = 6;
        for (int i = 0; i < Waves; i++)
        {
            effect.Ring(ViewCenter, 5f + i * 2.5f, 0.9f, i % 2 == 0 ? Mold : Gold);
            for (int k = i; k < foods.Count; k += Waves)
            {
                if (foods[k] == null) continue;
                Vector2 center = foods[k].Bounds.center;
                effect.Puff(center, 14, 5f, 0.3f, Mold);
                effect.Spray(center, Vector2.up, 25f, 8, 6f, Pale);
            }
            yield return new WaitForSeconds(0.28f);
        }
        yield return new WaitForSeconds(Mathf.Max(0f, FullTime - Waves * 0.28f));
        network.Day.IsEventPlaying = false;
    }

    // ---------- 가득 채우기 ----------

    /// <summary>뚫린 층에서 균사가 덮은 비율 (0~1).</summary>
    private float MeasureCoverage()
    {
        if (shelves == null || floors == null || floors.Count == 0) return 0f;
        float middle = shelves.transform.position.x;
        float bottom = shelves.transform.TransformPoint(new Vector3(0f, floors.BottomOf(shelves.OpenFloor))).y;
        return network.GetCoverage(new Vector2(middle - WallX, bottom), new Vector2(middle + WallX, network.transform.position.y), CoverageCell);
    }

    private IEnumerator PlayFilled()
    {
        isFilled = true;
        float bonus = network.Day.GiveNutrition(network.Day.Earned * Rules.fillBonus);
        network.Day.GiveMoisture(Rules.fillWater);
        KTH_EventBanner.Show("냉장고를 균사로 뒤덮었다!", $"감염된 음식이 한꺼번에 썩는다!  영양 +{Mathf.RoundToInt(bonus)}", Gold, 1.15f);
        KTH_EventBanner.Flash(new Color(1f, 0.95f, 0.7f, 0.6f), 0.9f);
        KTH_EventSound.Play(KTH_EventSound.Big, 0.8f, 1.25f);
        ScreenShake_JCY.Shake(0.02f, 0.9f);
        for (int i = 0; i < 4; i++) effect.Ring(ViewCenter, 4f + i * 3f, 0.5f + i * 0.2f, Gold);

        var foods = new List<KTH_Food>(KTH_FoodManager.Instance.Foods);
        foreach (KTH_Food food in foods)
        {
            if (food == null || !food.IsInfected || food.IsFullyInfected) continue;
            if (!network.Day.IsRunning) yield break;
            food.FinishInfection();
            yield return new WaitForSeconds(RotGap);
        }
    }

    // ---------- 돌발 이벤트 ----------

    private void BeginSurprise()
    {
        playing = planned;
        planned = Surprise.None;
        surpriseEnd = network.Day.Elapsed + Rules.time;
        switch (playing)
        {
            case Surprise.Dark:
                network.Stats.SetBoost(KTH_MyceliumStat.GrowSpeed, Rules.darkGrow);
                KTH_EventBanner.Show("정전!", "어둠 속에서 균사가 더 빨리 자란다", Pale);
                KTH_EventSound.Play(KTH_EventSound.PowerDown, 0.9f);
                StartCoroutine(Flicker());
                break;
            case Surprise.Door:
                network.Stats.SetBoost(KTH_MyceliumStat.MoistureCost, -Rules.doorSave);
                KTH_EventBanner.Show("누가 문을 열었다!", "따뜻하고 습한 공기에 수분이 덜 마른다", Warm);
                AudioClip door = Resources.Load<AudioClip>("Fridge/Fridge_Open");
                if (door != null) MyceliumSound_JCY.Play(door, 0.9f);
                KTH_EventBanner.Tint(new Color(Warm.r, Warm.g, Warm.b, 0.2f), 0.6f);
                break;
            case Surprise.Wind:
                network.Spores.Sprinkle(ViewCenter, Rules.windSpores, WindSpread);
                KTH_EventBanner.Show("포자 바람!", "균사로 포자를 건드리면 수분을 얻는다", Mold);
                KTH_EventSound.Play(KTH_EventSound.Wind, 0.9f);
                break;
        }
    }

    // 불이 두 번 깜빡이다가 꺼진다.
    private IEnumerator Flicker()
    {
        foreach (float dark in new[] { 0.6f, 0.1f, 0.65f, 0.25f, 0.55f })
        {
            if (playing != Surprise.Dark) yield break;
            KTH_EventBanner.Tint(new Color(0f, 0.01f, 0.04f, dark), 0.05f);
            yield return new WaitForSeconds(0.09f);
        }
    }

    private void EndSurprise()
    {
        if (playing == Surprise.Dark) network.Stats.SetBoost(KTH_MyceliumStat.GrowSpeed, 0f);
        if (playing == Surprise.Door) network.Stats.SetBoost(KTH_MyceliumStat.MoistureCost, 0f);
        if (playing != Surprise.Wind) KTH_EventBanner.Tint(Color.clear, 0.5f);
        playing = Surprise.None;
    }

    // ---------- 도움 ----------

    private Vector2 ViewCenter => view != null ? (Vector2)view.transform.position : (Vector2)transform.position;

    private List<KTH_Food> FindShownFoods()
    {
        var shown = new List<KTH_Food>();
        if (view == null || KTH_FoodManager.Instance == null) return shown;
        foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
        {
            Vector3 point = view.WorldToViewportPoint(food.Bounds.center);
            if (point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f) shown.Add(food);
        }
        return shown;
    }
}
