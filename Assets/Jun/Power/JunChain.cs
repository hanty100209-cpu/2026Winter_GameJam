using System;
using UnityEngine;

/// <summary>
/// 연쇄. 음식이 썩거나 포자가 터지는 일이 잇달아 일어나면 쌓이고, 잠깐 끊기면 0이 된다.
/// 연쇄 보너스, 연쇄 수분이 여기에 달려 있다. KTH_MyceliumNetwork가 자동으로 붙인다.
/// </summary>
[DisallowMultipleComponent]
public class JunChain : MonoBehaviour
{
    private KTH_MyceliumNetwork network;
    private KTH_FoodManager foods;
    private int count;
    private float lastTime = float.NegativeInfinity;

    private static JunBalance.ChainRules Rules => JunBalance.Current.chain;

    /// <summary>연쇄가 하나 쌓였을 때 (위치, 연쇄 수).</summary>
    public event Action<Vector2, int> Bumped;

    /// <summary>지금 이어지고 있는 연쇄. 끊겼으면 0.</summary>
    public int Count => Time.time - lastTime < Window ? count : 0;

    /// <summary>다음 연쇄까지 기다려 주는 시간 (초). 연쇄가 쌓일수록 짧아져서, 저절로 썩는 것만으로는 끝없이 이어지지 않는다.</summary>
    private float Window
    {
        get
        {
            float time = network.Stats.Get(KTH_MyceliumStat.ComboTime, Rules.time);
            return Mathf.Max(Mathf.Min(time, Rules.timeMin), time / (1f + Rules.tighten * count));
        }
    }

    /// <summary>연쇄가 이어지는 동안 줄기가 빨라지는 배수.</summary>
    public float Speed
    {
        get
        {
            float bonus = network.Stats.Get(KTH_MyceliumStat.ComboSpeed, 0f);
            return bonus > 0f ? Mathf.Min(Rules.speedMax, 1f + bonus * (Count / Rules.every)) : 1f;
        }
    }

    private void Awake()
    {
        network = GetComponent<KTH_MyceliumNetwork>();
        foods = KTH_FoodManager.Instance;
        if (foods != null) foods.FullyInfected += OnRotten;
    }

    private void OnDestroy()
    {
        if (foods != null) foods.FullyInfected -= OnRotten;
    }

    public void Clear()
    {
        count = 0;
        lastTime = float.NegativeInfinity;
    }

    public void Bump(Vector2 position)
    {
        count = Count + 1;
        lastTime = Time.time;
        Bumped?.Invoke(position, count);

        if (count % Rules.waterEvery == 0 && network.Stats.Has(KTH_MyceliumStat.ComboWater)) network.Day.GiveMoisture(Rules.water);
    }

    private void OnRotten(KTH_Food food)
    {
        network.Day.Reward(food); // 이 음식이 쌓는 연쇄는 다음 음식부터 보너스가 된다
        Bump(food.Bounds.center);
    }
}
