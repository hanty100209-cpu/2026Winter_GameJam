using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>노드가 지금 어떤 상태인지. 겉모습은 이것으로 정한다.</summary>
public enum JunNodeState { Locked, CannotBuy, CanBuy, Complete }

/// <summary>
/// 노드를 포자처럼 보이게 하는 겉껍질. 테두리에서 번지는 빛, 돋아난 솜털, 떠오르는 포자, 고른 노드의 네 귀퉁이 표시를 그린다.
/// 게임이 멈춰 있어도 움직인다.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JunSporeSkin : MaskableGraphic
{
    private struct Hair
    {
        public Vector2 direction;
        public int length;
        public float phase;
        public bool hasBud; // 끝에 큰 포자가 달린다
    }

    [Tooltip("살 수 있는 노드에서 떠오르는 포자 수")]
    [SerializeField, Range(0, 20)] private int risingSpores = 6;
    [Tooltip("살 수 있는 노드가 한 번 숨 쉬는 시간(초)")]
    [SerializeField, Range(0.3f, 5f)] private float breathTime = 1.6f;
    [Tooltip("고른 노드의 네 귀퉁이 표시 색")]
    [SerializeField] private Color cursorColor = Color.white;

    private const float FrameTime = 1f / 24f; // 도트가 뚝뚝 끊겨 움직이는 맛을 낸다
    private readonly List<Hair> hairs = new List<Hair>();
    private JunNodeState state;
    private Color rimColor = Color.white;
    private bool isSelected;
    private bool isSpecial;
    private bool isUpgrade;
    private float dot = 4f;
    private float seed;
    private float grown; // 솜털이 자란 정도 (0~1)
    private float nextFrame;

    private float Radius => rectTransform.rect.width * 0.5f;

    /// <summary>노드마다 다른 솜털을 심는다. special은 가장 비싼 스킬처럼 화려하게 보일 노드.</summary>
    public void Setup(int newSeed, float dotSize, int diameter, bool upgrade, bool special)
    {
        dot = dotSize;
        isUpgrade = upgrade;
        isSpecial = special;
        var random = new System.Random(newSeed);
        seed = (float)random.NextDouble() * 10f;
        int count = Mathf.RoundToInt(diameter * (upgrade ? 0.55f : 0.7f));
        int longest = upgrade ? 3 : special ? 6 : 5;
        for (int i = 0; i < count; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.7f) * Mathf.PI * 2f / count;
            int length = 1 + random.Next(longest);
            hairs.Add(new Hair
            {
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                length = length,
                phase = (float)random.NextDouble() * Mathf.PI * 2f,
                hasBud = length >= longest - 1 && i % 2 == 0 && !upgrade
            });
        }
        SetVerticesDirty();
    }

    public void Show(JunNodeState newState, Color newRimColor, bool selected)
    {
        state = newState;
        rimColor = newRimColor;
        isSelected = selected;
        SetVerticesDirty();
    }

    private float WantedHair => state switch
    {
        JunNodeState.Complete => 1f,
        JunNodeState.CanBuy => 0.75f + 0.25f * Mathf.Sin((Time.unscaledTime + seed) * Mathf.PI * 2f / breathTime),
        JunNodeState.CannotBuy => 0.2f,
        _ => 0f
    };

    private void Update()
    {
        if (Time.unscaledTime < nextFrame) return;
        nextFrame = Time.unscaledTime + FrameTime;
        grown = Mathf.MoveTowards(grown, WantedHair, FrameTime * 2.5f);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        float time = Time.unscaledTime + seed;
        float breath = 0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2f / breathTime);
        float light = state switch
        {
            JunNodeState.CanBuy => Mathf.Lerp(0.3f, 0.75f, breath),
            JunNodeState.Complete => 0.32f,
            _ => 0.12f
        };
        if (isSpecial) light += 0.15f;
        JunDots.Rim(helper, Vector2.zero, Radius - dot, Radius * (state == JunNodeState.CanBuy ? 0.6f : 0.4f), JunDots.Fade(rimColor, light));

        AddHairs(helper, time);
        if (state == JunNodeState.CanBuy) AddRising(helper, time);
        if (isSpecial && state != JunNodeState.CannotBuy) AddOrbit(helper, time);
        if (isSelected) AddCursor(helper, time);
    }

    private void AddHairs(VertexHelper helper, float time)
    {
        Color stalk = Color.Lerp(Color.black, rimColor, 0.75f);
        Color tip = Color.Lerp(rimColor, Color.white, 0.35f);
        foreach (Hair hair in hairs)
        {
            float sway = Mathf.Sin(time * 1.7f + hair.phase) * 0.6f;
            int length = Mathf.RoundToInt(hair.length * grown + sway * Mathf.Min(1f, grown * 1.5f));
            if (length <= 0) continue;
            for (int i = 0; i < length; i++)
            {
                Vector2 place = JunDots.Snap(hair.direction * (Radius + (i - 0.5f) * dot) - Vector2.one * (dot * 0.5f), dot);
                JunDots.Box(helper, place, place + Vector2.one * dot, i == length - 1 && !hair.hasBud ? tip : stalk);
            }
            if (!hair.hasBud || length < 2) continue;
            JunDots.Spore(helper, hair.direction * (Radius + (length + 1f) * dot), 4, dot, tip);
        }
    }

    /// <summary>눌러 달라는 듯 테두리에서 포자가 하나씩 떠오른다.</summary>
    private void AddRising(VertexHelper helper, float time)
    {
        for (int i = 0; i < risingSpores; i++)
        {
            float life = time * 0.45f + (float)i / risingSpores;
            float t = Mathf.Repeat(life, 1f);
            float angle = Mathf.Repeat((Mathf.Floor(life) * 0.618f + i * 0.37f + seed) * 6.283f, 6.283f);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 place = direction * (Radius * (1f + t * 0.45f)) + new Vector2(Mathf.Sin(t * 7f + i) * 6f, t * t * Radius * 0.7f);
            float fade = Mathf.Sin(t * Mathf.PI);
            Color glow = Color.Lerp(rimColor, Color.white, 0.4f);
            JunDots.Light(helper, place, dot * 5f, JunDots.Fade(glow, fade * 0.5f));
            JunDots.Spore(helper, place, t < 0.6f ? 2 : 1, dot, JunDots.Fade(glow, fade));
        }
    }

    /// <summary>가장 비싼 스킬 둘레를 도는 포자.</summary>
    private void AddOrbit(VertexHelper helper, float time)
    {
        const int count = 5;
        for (int i = 0; i < count; i++)
        {
            float angle = time * 0.8f + i * Mathf.PI * 2f / count;
            var place = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Radius * 1.38f);
            Color color = Color.HSVToRGB(Mathf.Repeat(time * 0.08f + (float)i / count, 1f), 0.45f, 1f);
            JunDots.Light(helper, place, dot * 6f, JunDots.Fade(color, 0.5f));
            JunDots.Spore(helper, place, 3, dot, color);
        }
    }

    private void AddCursor(VertexHelper helper, float time)
    {
        float half = Mathf.Round((Radius * (isUpgrade ? 1.3f : 1.36f) + (Mathf.Sin(time * 6f) > 0f ? dot : 0f)) / dot) * dot;
        float arm = dot * 5f, thick = dot * 1.5f;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                var corner = new Vector2(x, y) * half;
                AddBar(helper, corner, corner - new Vector2(x * arm, y * thick));
                AddBar(helper, corner, corner - new Vector2(x * thick, y * arm));
            }
        }
    }

    private void AddBar(VertexHelper helper, Vector2 a, Vector2 b) => JunDots.Box(helper, Vector2.Min(a, b), Vector2.Max(a, b), cursorColor);
}
