using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 쥐 같은 NPC에 붙이면 균사에 닿았을 때 감염된다. 감염된 NPC는 돌아다니며 닿은 음식에 감염을 옮긴다.
/// NPC 감염 능력(KTH_MyceliumStat.NpcInfection)이 있어야 작동한다. 움직임은 다루지 않는다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class KTH_InfectableNpc : MonoBehaviour
{
    [Tooltip("균사가 이 거리 안에 있으면 닿은 것으로 본다")]
    [SerializeField, Min(0.01f)] private float touchRadius = 0.3f;
    [Tooltip("감염이 이어지는 시간 (초). 0이면 낫지 않는다")]
    [SerializeField, Min(0f)] private float duration = 10f;
    [Tooltip("닿아 있는 음식에 감염을 옮기는 간격 (초)")]
    [SerializeField, Min(0.1f)] private float spreadInterval = 1f;
    [Tooltip("감염됐을 때의 색")]
    [SerializeField] private Color infectedColor = new Color(0.66f, 0.80f, 0.58f);

    [Header("이벤트")]
    [SerializeField] private UnityEvent onInfected = new UnityEvent();
    [SerializeField] private UnityEvent onCured = new UnityEvent();

    private const float CheckInterval = 0.2f;

    private readonly List<Collider2D> touching = new List<Collider2D>();
    private KTH_MyceliumNetwork network;
    private Collider2D body;
    private SpriteRenderer spriteRenderer;
    private Color healthyColor;
    private float nextCheck, nextSpread, cureTime;

    public bool IsInfected { get; private set; }
    public UnityEvent OnInfected => onInfected;
    public UnityEvent OnCured => onCured;

    private void Awake()
    {
        network = FindFirstObjectByType<KTH_MyceliumNetwork>();
        body = GetComponent<Collider2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) healthyColor = spriteRenderer.color;
        if (network != null) return;
        Debug.LogWarning($"{name}: 씬에 KTH_MyceliumNetwork가 없어 감염될 수 없습니다.", this);
        enabled = false;
    }

    private void Update()
    {
        if (!IsInfected)
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            if (network.TryFindGrabPoint(transform.position, touchRadius, out _)) Infect();
            return;
        }

        if (duration > 0f && Time.time >= cureTime) Cure();
        else if (Time.time >= nextSpread) SpreadToFood();
    }

    /// <summary>감염시킨다. NPC 감염 능력이 없으면 아무 일도 없다.</summary>
    public void Infect()
    {
        if (IsInfected || network.Stats.Get(KTH_MyceliumStat.NpcInfection, 0f) <= 0f) return;
        IsInfected = true;
        cureTime = Time.time + duration;
        if (spriteRenderer != null) spriteRenderer.color = infectedColor;
        onInfected.Invoke();
    }

    public void Cure()
    {
        if (!IsInfected) return;
        IsInfected = false;
        if (spriteRenderer != null) spriteRenderer.color = healthyColor;
        onCured.Invoke();
    }

    private void SpreadToFood()
    {
        nextSpread = Time.time + spreadInterval;
        body.Overlap(ContactFilter2D.noFilter, touching);
        foreach (Collider2D other in touching)
        {
            KTH_Food food = other.GetComponentInParent<KTH_Food>();
            if (food != null) food.Infect(food.ClosestPoint(transform.position), network.Stats.Get(KTH_MyceliumStat.InfectionRange, 1f));
        }
    }
}
