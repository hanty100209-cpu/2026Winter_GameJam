using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 쥐 같은 NPC에 붙이면 균사에 닿았을 때 감염된다. 감염된 NPC는 돌아다니며 닿은 음식에 감염을 옮긴다.
/// NPC 감염 능력(KTH_MyceliumStat.NpcInfection)이 있어야 작동한다. 움직임은 다루지 않는다.
/// Collider2D가 없는 3D NPC는 닿은 음식을 스스로 찾지 못하므로, 음식을 물 때 SpreadTo를 불러 옮긴다.
/// </summary>
public class KTH_InfectableNpc : MonoBehaviour
{
    [Tooltip("균사가 이 거리 안에 있으면 닿은 것으로 본다")]
    [SerializeField, Min(0.01f)] private float touchRadius = 0.3f;
    [Tooltip("감염이 이어지는 시간 (초). 0이면 낫지 않는다")]
    [SerializeField, Min(0f)] private float duration = 10f;
    [Tooltip("닿아 있는 음식에 감염을 옮기는 간격 (초)")]
    [SerializeField, Min(0.1f)] private float spreadInterval = 1f;
    [Tooltip("감염됐을 때의 색. 3D NPC는 텍스처에 곱해지므로, 어두우면 Intensity를 올린다")]
    [SerializeField, ColorUsage(false, true)] private Color infectedColor = new Color(0.66f, 0.80f, 0.58f);

    [Header("이벤트")]
    [SerializeField] private UnityEvent onInfected = new UnityEvent();
    [SerializeField] private UnityEvent onCured = new UnityEvent();

    private const float CheckInterval = 0.2f;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<Collider2D> touching = new List<Collider2D>();
    private KTH_MyceliumNetwork network;
    private Collider2D body;
    private Renderer[] renderers;
    private Color[] healthyColors; // 스프라이트의 원래 색
    private MaterialPropertyBlock tint;
    private float nextCheck, nextSpread, cureTime;

    public bool IsInfected { get; private set; }
    public UnityEvent OnInfected => onInfected;
    public UnityEvent OnCured => onCured;

    private void Awake()
    {
        network = FindFirstObjectByType<KTH_MyceliumNetwork>();
        body = GetComponent<Collider2D>();
        renderers = GetComponentsInChildren<Renderer>();
        healthyColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is SpriteRenderer sprite) healthyColors[i] = sprite.color;
        }
        tint = new MaterialPropertyBlock();
        tint.SetColor(BaseColorId, infectedColor);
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
        ShowInfected(true);
        onInfected.Invoke();
    }

    public void Cure()
    {
        if (!IsInfected) return;
        IsInfected = false;
        ShowInfected(false);
        onCured.Invoke();
    }

    /// <summary>감염된 상태면 from에서 가장 가까운 곳부터 음식을 감염시킨다.</summary>
    public void SpreadTo(KTH_Food food, Vector2 from)
    {
        if (IsInfected) network.InfectFood(food, food.ClosestPoint(from));
    }

    private void ShowInfected(bool infected)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is SpriteRenderer sprite) sprite.color = infected ? infectedColor : healthyColors[i];
            else renderers[i].SetPropertyBlock(infected ? tint : null);
        }
    }

    private void SpreadToFood()
    {
        nextSpread = Time.time + spreadInterval;
        if (body == null) return;
        body.Overlap(ContactFilter2D.noFilter, touching);
        foreach (Collider2D other in touching)
        {
            KTH_Food food = other.GetComponentInParent<KTH_Food>();
            if (food != null) SpreadTo(food, transform.position);
        }
    }
}
