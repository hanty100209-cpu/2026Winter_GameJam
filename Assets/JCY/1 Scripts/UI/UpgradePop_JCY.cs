using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JCY
{
    /// <summary>
    /// 강화 노드를 누를 때마다 제자리에서 터지는 연출. 노드가 하얗게 번쩍이며 튀고 포자가 흩어진다(JunSporeBurst).
    /// 단계가 오를수록 세지고 소리가 한 음씩 높아지며, 마지막 단계에서 크게 터진다.
    /// 화면은 움직이지 않고, 게임이 멈춰 있어도 움직인다. 증강 창(KTH_AugmentPanel)이 만들어 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class UpgradePop_JCY : MaskableGraphic
    {
        private const float FlashDuration = 0.16f;
        private const float BounceDuration = 0.35f;

        private static readonly Vector2 Swell = new Vector2(0.16f, 0.3f);   // 첫 단계, 마지막 바로 전 단계
        private static readonly Vector2 Reach = new Vector2(110f, 210f);     // 포자가 날아가는 거리
        private static readonly Vector2Int SporeCount = new Vector2Int(26, 64);
        private const float LastSwell = 0.5f;
        private const float LastReach = 340f;
        private const int LastSporeCount = 170;

        private static readonly Color[] SporeColors =
        {
            new Color(0.55f, 1f, 0.42f), new Color(0.32f, 0.85f, 0.45f), new Color(0.92f, 1f, 0.70f)
        };
        private static readonly Color[] LastColors =
        {
            new Color(0.40f, 0.90f, 0.95f), new Color(1f, 0.82f, 0.35f), new Color(0.55f, 1f, 0.42f), new Color(1f, 0.50f, 0.65f), Color.white
        };

        private JunSporeBurst burst;
        private readonly List<(Vector2 offset, float noise)> flash = new List<(Vector2, float)>(); // 노드를 덮는 도트
        private RectTransform node;
        private float pixelSize = 6f;
        private float time;
        private float swell;

        /// <summary>model과 같은 좌표를 쓰는 연출을 model 바로 위에 만든다.</summary>
        public static UpgradePop_JCY Create(RectTransform model, JunSporeBurst burst)
        {
            var pop = new GameObject("UpgradePop_JCY", typeof(RectTransform)) { layer = model.gameObject.layer }.AddComponent<UpgradePop_JCY>();
            pop.raycastTarget = false;
            pop.burst = burst;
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
            burst.Burst(target.anchoredPosition, target.sizeDelta.x * 0.5f,
                isLast ? LastReach : Mathf.Lerp(Reach.x, Reach.y, power),
                isLast ? LastSporeCount : Mathf.RoundToInt(Mathf.Lerp(SporeCount.x, SporeCount.y, power)),
                isLast ? 1f : Mathf.Lerp(0.45f, 0.75f, power),
                isLast ? LastColors : SporeColors, dotSize);
            PlaySound(level, isLast);
            SetVerticesDirty();
        }

        /// <summary>남은 연출을 지우고 노드를 원래 크기로 돌린다.</summary>
        public void Finish()
        {
            ResetNode();
            flash.Clear();
            burst.Clear();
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
                    if (!KTH_PixelDisc.IsInside(x, y, diameter)) continue;
                    flash.Add((new Vector2(x - diameter * 0.5f, y - diameter * 0.5f) * pixelSize, Random.value));
                }
            }
        }

        private void Update()
        {
            if (node == null) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += delta;

            if (time >= FlashDuration) flash.Clear();
            if (node != null)
            {
                float left = 1f - time / BounceDuration;
                if (left > 0f) node.localScale = Vector3.one * (1f + swell * left * left * Mathf.Cos(time * 26f));
                else ResetNode();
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
