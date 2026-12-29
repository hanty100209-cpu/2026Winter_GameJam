using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 연쇄. 음식이 썩거나 포자가 터지는 일이 잇달아 일어나면 쌓이고, 잠깐 끊기면 0이 된다.
/// 연쇄 보너스, 연쇄 수분, 포자 폭풍, 대감염이 여기에 달려 있다. KTH_MyceliumNetwork가 자동으로 붙인다.
/// </summary>
[DisallowMultipleComponent]
public class JunChain : MonoBehaviour
{
    private readonly HashSet<KTH_Food> swept = new HashSet<KTH_Food>(); // 대감염으로 썩은 음식. 다음 대감염에 세지 않는다
    private KTH_MyceliumNetwork network;
    private KTH_FoodManager foods;
    private int count, stormCount, rottenCount;
    private float lastTime = float.NegativeInfinity;
    private float stormTime = float.NegativeInfinity;

    private static JunBalance.ChainRules Rules => JunBalance.Current.chain;

    /// <summary>연쇄가 하나 쌓였을 때 (위치, 연쇄 수).</summary>
    public event Action<Vector2, int> Bumped;

    /// <summary>지금 이어지고 있는 연쇄. 끊겼으면 0.</summary>
    public int Count => Time.time - lastTime < network.Stats.Get(KTH_MyceliumStat.ComboTime, Rules.time) ? count : 0;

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
        count = stormCount = rottenCount = 0;
        lastTime = stormTime = float.NegativeInfinity;
        swept.Clear();
    }

    public void Bump(Vector2 position)
    {
        bool isLinked = Count > 0;
        count = isLinked ? count + 1 : 1;
        lastTime = Time.time;
        // 폭풍으로 터진 것은 다음 폭풍에 세지 않는다.
        if (Time.time - stormTime > JunBalance.Current.spore.stormRest) stormCount = isLinked ? stormCount + 1 : 1;
        Bumped?.Invoke(position, count);

        if (count % Rules.waterEvery == 0 && network.Stats.Has(KTH_MyceliumStat.ComboWater)) network.Day.GiveMoisture(Rules.water);
        if (stormCount < JunBalance.Current.spore.stormCombo || !network.Stats.Has(KTH_MyceliumStat.Storm)) return;
        stormTime = Time.time;
        stormCount = 0;
        network.Spores.Storm(position);
    }

    private void OnRotten(KTH_Food food)
    {
        Vector2 center = food.Bounds.center;
        network.Day.Reward(food); // 이 음식이 쌓는 연쇄는 다음 음식부터 보너스가 된다
        Bump(center);
        if (!swept.Contains(food)) CountSweep(center);
    }

    /// <summary>대감염: 음식을 몇 개 썩힐 때마다, 썩던 음식이 전부 썩는다.</summary>
    private void CountSweep(Vector2 center)
    {
        if (!network.Stats.Has(KTH_MyceliumStat.Sweep) || ++rottenCount < Rules.sweepEvery) return;
        rottenCount = 0;
        foreach (KTH_Food food in foods.Foods)
        {
            if (!food.IsInfected || food.IsFullyInfected) continue;
            swept.Add(food);
            network.Spores.After(0.15f + Vector2.Distance(food.Bounds.center, center) * 0.04f, () =>
            {
                if (food != null) food.FinishInfection();
            });
        }
    }
}
