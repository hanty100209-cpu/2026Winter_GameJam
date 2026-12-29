using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JCY
{
    /// <summary>
    /// 강화 노드를 누를 때마다 제자리에서 터지는 연출. 노드가 하얗게 번쩍이며 튀고 포자가 흩어진다.
    /// 단계가 오를수록 세지고 소리가 한 음씩 높아지며, 마지막 단계에서 크게 터진다.
    /// 화면은 움직이지 않고, 게임이 멈춰 있어도 움직인다. 증강 창(KTH_AugmentPanel)이 만들어 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class UpgradePop_JCY : MaskableGraphic
    {
        private struct Spore
        {
            public Vector2 position;
            public Vector2 velocity;
            public float life;
            public Color32 color;
        }

        private const float FlashDuration = 0.16f;
        private const float BounceDuration = 0.35f;
        private const float SporeDrag = 6f;

        private static readonly Vector2 Swell = new Vector2(0.16f, 0.3f);   // 첫 단계, 마지막 바로 전 단계
        private static readonly Vector2 Reach = new Vector2(90f, 170f);     // 포자가 날아가는 거리
        private static readonly Vector2Int SporeCount = new Vector2Int(14, 36);
        private const float LastSwell = 0.5f;
        private const float LastReach = 320f;
        private const int LastSporeCount = 110;

        private static readonly Color32[] SporeColors =
        {
            new Color32(0xa8, 0xd9, 0x8a, 0xff), new Color32(0x73, 0x87, 0x61, 0xff), new Color32(0xf2, 0xed, 0xd9, 0xff)
        };
        private static readonly Color32[] LastColors =
        {
            new Color32(0xff, 0xcc, 0x59, 0xff), new Color32(0x66, 0xd1, 0xeb, 0xff), new Color32(0xa8, 0xd9, 0x8a, 0xff),
            new Color32(0xe8, 0x7a, 0x9a, 0xff), new Color32(0xff, 0xff, 0xff, 0xff)
        };

        private readonly List<Spore> spores = new List<Spore>();
        private readonly List<(Vector2 offset, float noise)> flash = new List<(Vector2, float)>(); // 노드를 덮는 도트
        private RectTransform node;
        private float pixelSize = 6f;
        private float time;
        private float swell;

        /// <summary>model과 같은 좌표를 쓰는 연출을 model 바로 위에 만든다.</summary>
        public static UpgradePop_JCY Create(RectTransform model)
        {
            var pop = new GameObject("UpgradePop_JCY", typeof(RectTransform)) { layer = model.gameObject.layer }.AddComponent<UpgradePop_JCY>();
            pop.raycastTarget = false;
            RectTransform rect = pop.rectTransform;
            rect.SetParent(model.parent, false);
            rect.anchorMin = model.anchorMin;
            rect.anchorMax = model.anchorMax;
            rect.pivot = model.pivot;
            rect.sizeDelta = model.sizeDelta;
            rect.anchoredPosition = model.anchoredPosition;
            rect.SetSiblingIndex(model.GetSiblingIndex() + 1);
            return pop;
        }

        /// <summary>target에서 터뜨린다. level은 방금 오른 단계이다. 앞선 연출이 남아 있어도 이어서 부를 수 있다.</summary>
        public void Play(RectTransform target, int level, int maxLevel, float dotSize)
        {
            if (node != target) ResetNode();
            node = target;
            pixelSize = dotSize;
            time = 0f;

            bool isLast = level >= maxLevel;
            float power = maxLevel > 2 ? Mathf.Clamp01((level - 1f) / (maxLevel - 2f)) : 0f;
            swell = isLast ? LastSwell : Mathf.Lerp(Swell.x, Swell.y, power);

            CreateFlash();
            CreateSpores(
                isLast ? LastSporeCount : Mathf.RoundToInt(Mathf.Lerp(SporeCount.x, SporeCount.y, power)),
                isLast ? LastReach : Mathf.Lerp(Reach.x, Reach.y, power),
                isLast ? LastColors : SporeColors);
            PlaySound(level, isLast);
            SetVerticesDirty();
        }

        /// <summary>남은 연출을 지우고 노드를 원래 크기로 돌린다.</summary>
        public void Finish()
        {
            ResetNode();
            flash.Clear();
            spores.Clear();
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            Finish();
            base.OnDisable();
        }

        private void ResetNode()
        {
            if (node != null) node.localScale = Vector3.one;
            node = null;
        }

        private static void PlaySound(int level, bool isLast)
        {
            float pitch = MyceliumSound_JCY.ToPitch(Mathf.Max(0, level - 1));
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.SporePop, pitch);
            MyceliumSound_JCY.Play(ClickSound_JCY.Collect, 0.5f, pitch);
            if (isLast) MyceliumSound_JCY.Play(MyceliumSfx_JCY.FoodBurst);
        }

        private void CreateFlash()
        {
            flash.Clear();
            int diameter = Mathf.RoundToInt(node.sizeDelta.x / pixelSize);
            for (int y = 0; y < diameter; y++)
            {
                for (int x = 0; x < diameter; x++)
                {
                    if (!KTH_PixelDisc.IsInside(x, y, diameter, true)) continue;
                    flash.Add((new Vector2(x - diameter * 0.5f, y - diameter * 0.5f) * pixelSize, Random.value));
                }
            }
        }

        /// <summary>노드 가장자리에서 바깥으로 흩뿌린다.</summary>
        private void CreateSpores(int count, float reach, Color32[] colors)
        {
            float radius = node.sizeDelta.x * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value) * Mathf.PI * 2f / count;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                spores.Add(new Spore
                {
                    position = node.anchoredPosition + direction * (radius * Random.Range(0.7f, 1f)),
                    velocity = direction * (reach * SporeDrag * Random.Range(0.35f, 1f)),
                    life = Random.Range(0.25f, 0.6f),
                    color = colors[Random.Range(0, colors.Length)]
                });
            }
        }

        private void Update()
        {
            if (node == null && spores.Count == 0) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += delta;

            if (time >= FlashDuration) flash.Clear();
            if (node != null)
            {
                float left = 1f - time / BounceDuration;
                if (left > 0f) node.localScale = Vector3.one * (1f + swell * left * left * Mathf.Cos(time * 26f));
                else ResetNode();
            }

            for (int i = spores.Count - 1; i >= 0; i--)
            {
                Spore spore = spores[i];
                spore.life -= delta;
                if (spore.life <= 0f)
                {
                    spores.RemoveAt(i);
                    continue;
                }
                spore.position += spore.velocity * delta;
                spore.velocity *= Mathf.Exp(-SporeDrag * delta);
                spores[i] = spore;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (node != null)
            {
                // 하얗게 번쩍인 뒤 도트가 흩어지듯 사라진다.
                float gone = Mathf.InverseLerp(FlashDuration * 0.35f, FlashDuration, time);
                float scale = node.localScale.x;
                foreach ((Vector2 offset, float noise) in flash)
                {
                    if (noise >= gone) AddQuad(helper, node.anchoredPosition + offset * scale, pixelSize * scale, Color.white);
                }
            }
            foreach (Spore spore in spores)
            {
                AddQuad(helper, (Vector2)Vector2Int.FloorToInt(spore.position / pixelSize) * pixelSize, pixelSize, spore.color);
            }
        }

        private static void AddQuad(VertexHelper helper, Vector2 min, float size, Color32 quadColor)
        {
            Vector2 max = min + Vector2.one * size;
            int first = helper.currentVertCount;
            helper.AddVert(min, quadColor, Vector4.zero);
            helper.AddVert(new Vector3(min.x, max.y), quadColor, Vector4.zero);
            helper.AddVert(max, quadColor, Vector4.zero);
            helper.AddVert(new Vector3(max.x, min.y), quadColor, Vector4.zero);
            helper.AddTriangle(first, first + 1, first + 2);
            helper.AddTriangle(first + 2, first + 3, first);
        }
    }
}
