using System;
using HTY.Hud;
using UnityEngine;

/// <summary>
/// 하루의 흐름. 시작하면 수분이 계속 마르고, 0이 되거나 음식이 다 썩으면 잠깐 연쇄가 이어진 뒤 끝난다.
/// 음식이 다 썩었을 때의 영양과 수분도 여기서 준다. KTH_MyceliumNetwork가 자동으로 붙인다.
/// 주문(DishOrder_HTY)이 있는 씬은 주문이 정해지면 Play를 부르고, 없는 씬은 바로 시작해 끝나지 않는다.
/// </summary>
[DisallowMultipleComponent]
public class JunDay : MonoBehaviour
{
    private enum Phase { Ready, Play, Chain, Over }

    private KTH_MyceliumNetwork network;
    private KTH_FoodManager foods;
    private JunWither wither;
    private Phase phase = Phase.Ready;
    private bool isEndless;
    private float chainTime, quietTime, lastRatio;

    private static JunBalance.DayRules Rules => JunBalance.Current.day;

    /// <summary>오늘 지난 시간 (초).</summary>
    public float Elapsed { get; private set; }
    /// <summary>오늘 다 썩힌 음식 수.</summary>
    public int Rotten { get; private set; }
    /// <summary>오늘 얻은 영양.</summary>
    public float Earned { get; private set; }

    /// <summary>균사와 감염이 움직이는 동안.</summary>
    public bool IsRunning => phase == Phase.Play || phase == Phase.Chain;
    /// <summary>쏠 수 있는 동안.</summary>
    public bool CanShoot => phase == Phase.Play && !IsShootingBlocked;
    /// <summary>하루가 끝났는지.</summary>
    public bool IsOver => phase == Phase.Over;
    /// <summary>수분이 떨어진 뒤의 마지막 순간.</summary>
    public bool IsEnding => phase == Phase.Chain;

    /// <summary>하루를 시작할 때의 수분.</summary>
    public float StartMoisture => Mathf.Min(Rules.maxMoisture, network.Stats.Get(KTH_MyceliumStat.StartMoisture, Rules.startMoisture));

    /// <summary>지금 1초에 마르는 수분.</summary>
    public float Drain
    {
        get
        {
            float drain = network.Stats.Get(KTH_MyceliumStat.MoistureCost, JunBalance.Current.DrainAt(Elapsed));
            if (network.IsRooting) // 뿌리는 오래 누를수록 많이 든다
                drain += network.Stats.Get(KTH_MyceliumStat.RootCost, JunBalance.Current.root.cost) * (0.75f + Mathf.Min(1f, network.RootTime * 0.25f));
            return drain;
        }
    }

    /// <summary>켜 두면 수분이 마르지 않고 하루도 끝나지 않는다. 튜토리얼이 쓴다.</summary>
    public bool IsHeld { get; set; }

    /// <summary>켜 두면 하루가 다 끝나지 않고 마지막 순간에 머문다. 전체 감염 이벤트가 보이는 동안 쓴다.</summary>
    public bool IsEventPlaying { get; set; }

    /// <summary>냉장고의 음식을 모두 썩혀서 하루가 끝날 때.</summary>
    public event System.Action AllRotten;

    /// <summary>켜 두면 균사를 쏠 수 없다. 당기던 것도 취소된다. 튜토리얼의 마지막 말에서 쓴다.</summary>
    public bool IsShootingBlocked { get; set; }

    private void Awake()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        foods = KTH_FoodManager.Instance;
        wither = gameObject.AddComponent<JunWither>();
        isEndless = FindFirstObjectByType<DishOrder_HTY>() == null;
    }

    private void Start()
    {
        if (phase != Phase.Ready) return;
        Prepare();
        if (isEndless) Play();
    }

    /// <summary>새 하루를 준비한다. 수분을 채우고 기록을 비운다.</summary>
    public void Prepare()
    {
        phase = Phase.Ready;
        IsEventPlaying = false;
        Elapsed = Earned = 0f;
        Rotten = 0;
        SetChainBoost(0f, 0f);
        wither.Clear();
        KTH_CurrencyManager.Instance.Set(KTH_Currency.Moisture, StartMoisture);
    }

    public void Play() => phase = Phase.Play;

    /// <summary>남은 수분을 버리고 하루를 끝낸다.</summary>
    public void Finish()
    {
        if (phase == Phase.Play) StartChain();
    }

    private void Update()
    {
        if (phase == Phase.Play) TickPlay();
        else if (phase == Phase.Chain) TickChain();
    }

    private void TickPlay()
    {
        if (IsHeld) return;
        KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
        Elapsed += Time.deltaTime;
        currency.Spend(KTH_Currency.Moisture, Drain * Time.deltaTime);
        if (isEndless)
        {
            if (currency.IsEmpty(KTH_Currency.Moisture)) Prepare();
            phase = Phase.Play;
            return;
        }
        bool isDry = currency.IsEmpty(KTH_Currency.Moisture);
        if (isDry) wither.Play(); // 음식을 다 썩혀서 끝난 날은 죽은 것이 아니다
        bool isAllRotten = IsAllRotten();
        if (isDry || isAllRotten) StartChain();
        if (isAllRotten) AllRotten?.Invoke();
    }

    private bool IsAllRotten()
    {
        if (foods == null || foods.Foods.Count == 0) return false;
        foreach (KTH_Food food in foods.Foods)
        {
            if (!food.IsFullyInfected) return false;
        }
        return true;
    }

    private void StartChain()
    {
        network.EndRoot();
        KTH_CurrencyManager.Instance.Set(KTH_Currency.Moisture, 0f);
        phase = Phase.Chain;
        chainTime = quietTime = 0f;
        lastRatio = SumRatio();
        SetChainBoost(Rules.chainBoost, Rules.chainCreep);
    }

    private void TickChain()
    {
        chainTime += Time.deltaTime;
        float ratio = SumRatio();
        bool isBusy = network.IsGrowing || network.Spores.IsBusy || ratio - lastRatio > 0.04f * Time.deltaTime;
        lastRatio = ratio;
        quietTime = isBusy ? 0f : quietTime + Time.deltaTime;
        if (IsEventPlaying) return;
        if (quietTime < Rules.chainQuiet && chainTime < Rules.chainMax) return;
        phase = Phase.Over;
        SetChainBoost(0f, 0f);
    }

    private void SetChainBoost(float infection, float creep)
    {
        network.Stats.SetBoost(KTH_MyceliumStat.InfectionSpeed, infection);
        network.Stats.SetBoost(KTH_MyceliumStat.CreepSpeed, creep);
    }

    private float SumRatio()
    {
        float sum = 0f;
        if (foods != null)
        {
            foreach (KTH_Food food in foods.Foods) sum += food.InfectionRatio;
        }
        return sum;
    }

    // ---------- 얻는 것 ----------

    /// <summary>다 썩은 음식의 영양과 수분을 준다. 연쇄 중이면 영양이 늘어난다.</summary>
    public void Reward(KTH_Food food)
    {
        Rotten++;
        JunBalance.Food row = food.Row;
        if (row == null) return;
        float combo = network.Stats.Get(KTH_MyceliumStat.ComboBonus, 0f) * Mathf.Min(JunBalance.Current.chain.bonusMax, network.Chain.Count);
        float nutrition = GiveNutrition(row.nutrition * food.Zone.reward * (1f + combo));
        float moisture = GiveMoisture(row.moisture * network.Stats.Get(KTH_MyceliumStat.MoistureGain, 0f));
        food.SetGiven(nutrition, moisture);
    }

    /// <summary>영양 증가 능력을 곱해서 준다. 실제로 준 양을 돌려준다.</summary>
    public float GiveNutrition(float amount)
    {
        amount *= network.Stats.Get(KTH_MyceliumStat.NutritionGain, 1f);
        Earned += amount;
        KTH_CurrencyManager.Instance.Add(KTH_Currency.Nutrition, amount);
        return amount;
    }

    /// <summary>수분을 준다. 수분이 떨어진 뒤에는 주지 않는다. 실제로 준 양을 돌려준다.</summary>
    public float GiveMoisture(float amount)
    {
        if (phase != Phase.Play) return 0f;
        KTH_CurrencyManager.Instance.Add(KTH_Currency.Moisture, amount);
        return amount;
    }
}
