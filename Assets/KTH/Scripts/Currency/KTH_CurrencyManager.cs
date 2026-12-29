using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>플레이어가 가지는 재화 종류.</summary>
public enum KTH_Currency
{
    [InspectorName("영양")] Nutrition = 0,
    [InspectorName("수분")] Moisture = 1
}

/// <summary>플레이어의 영양과 수분을 가지고 있는 곳. 씬에 하나만 둔다.</summary>
[DisallowMultipleComponent]
public class KTH_CurrencyManager : MonoBehaviour
{
    [Tooltip("처음에 가지고 시작하는 영양. 수분은 JunBalance에 있다")]
    [SerializeField, Min(0)] private int startNutrition;

    [Header("값이 바뀔 때 (HUD 연결용)")]
    [SerializeField] private UnityEvent<int> onNutritionChanged = new UnityEvent<int>();
    [SerializeField] private UnityEvent<int> onMoistureChanged = new UnityEvent<int>();

    private static KTH_CurrencyManager instance;

    // 초당 조금씩 들어오는 양을 잃지 않도록 소수까지 모아 둔다. 밖에는 정수로만 보여 준다.
    private readonly double[] amounts = new double[Enum.GetValues(typeof(KTH_Currency)).Length];

    /// <summary>보이는 값(정수)이 바뀌었을 때 (종류, 새 값).</summary>
    public event Action<KTH_Currency, int> Changed;

    /// <summary>씬에 있는 매니저. 없으면 null.</summary>
    public static KTH_CurrencyManager Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<KTH_CurrencyManager>();
            return instance;
        }
    }

    private void Awake()
    {
        amounts[(int)KTH_Currency.Nutrition] = startNutrition;
    }

    private void Start()
    {
        // 연결된 UI가 시작 값을 보여 주도록 한 번 알린다.
        Notify(KTH_Currency.Nutrition);
        Notify(KTH_Currency.Moisture);
    }

    // 수분은 조금이라도 남아 있으면 1로 보여 준다. 0이면 하루가 끝난 것이다.
    public int Get(KTH_Currency currency) =>
        currency == KTH_Currency.Moisture ? (int)Math.Ceiling(amounts[(int)currency]) : (int)amounts[(int)currency];

    /// <summary>소수까지 담은 양. 막대처럼 부드럽게 움직이는 표시에 쓴다.</summary>
    public float GetExact(KTH_Currency currency) => (float)amounts[(int)currency];

    public bool IsEmpty(KTH_Currency currency) => amounts[(int)currency] <= 0;

    /// <summary>조금씩 줄인다. 0보다 적어지지는 않는다.</summary>
    public void Spend(KTH_Currency currency, float amount) => Change(currency, -amount);

    /// <summary>가진 양을 정해진 값으로 바꾼다. 저장한 게임을 불러올 때 쓴다.</summary>
    public void Set(KTH_Currency currency, float amount)
    {
        amounts[(int)currency] = Mathf.Max(0, amount);
        Notify(currency);
    }

    public void Add(KTH_Currency currency, float amount)
    {
        if (amount > 0f) Change(currency, amount);
    }

    /// <summary>가진 양이 충분하면 쓰고 true, 모자라면 그대로 두고 false.</summary>
    public bool TrySpend(KTH_Currency currency, int amount)
    {
        if (amount < 0 || Get(currency) < amount) return false;
        Change(currency, -amount);
        return true;
    }

    private void Change(KTH_Currency currency, float amount)
    {
        int before = Get(currency);
        double most = currency == KTH_Currency.Moisture ? JunBalance.Current.day.maxMoisture : double.MaxValue;
        amounts[(int)currency] = Math.Min(most, Math.Max(0, amounts[(int)currency] + amount));
        if (Get(currency) != before) Notify(currency);
    }

    private void Notify(KTH_Currency currency)
    {
        int value = Get(currency);
        (currency == KTH_Currency.Nutrition ? onNutritionChanged : onMoistureChanged).Invoke(value);
        Changed?.Invoke(currency, value);
    }
}
