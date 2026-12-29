using System;
using System.Collections.Generic;
using System.Linq;
using HTY.Food;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>
    /// 주문된 요리의 재료를 냉장고 안에서 테두리로 빛나게 한다.
    /// 요리에 들어가는 재료는 모두 빛나고, 변이(완전 감염)된 것과 푸른 곰팡이가 핀 것은 다른 색으로 바뀐다.
    /// 레시피 북에 아직 없어서 물음표로 보이는 재료는 빛나지 않는다.
    /// </summary>
    public class IngredientGlow_HTY : MonoBehaviour
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int SpriteUVId = Shader.PropertyToID("_SpriteUV");
        static readonly int SizeId = Shader.PropertyToID("_Size");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

        const float Margin = 0.6f; // 빛이 잘리지 않게 두는 여백. 셰이더의 Line Width + Glow Width보다 커야 한다.

        [SerializeField] Material material;
        [Tooltip("감염시켜야 하는 재료의 색")]
        [SerializeField] Color targetColor = new Color(1f, 0.84f, 0.3f);
        [Tooltip("이미 변이시킨 재료의 색")]
        [SerializeField] Color doneColor = new Color(0.55f, 1f, 0.5f);
        [Tooltip("푸른 곰팡이가 핀 재료의 색")]
        [SerializeField] Color blueColor = new Color(0.35f, 0.65f, 1f);
        [Tooltip("한 번 깜박이는 시간 (초)")]
        [SerializeField, Min(0.1f)] float pulseTime = 1.4f;
        [Tooltip("깜박일 때 가장 어두운 정도")]
        [SerializeField, Range(0f, 1f)] float pulseMin = 0.45f;

        class Glow
        {
            public KTH_Food food;
            public SpriteRenderer source;
            public MeshRenderer renderer;
        }

        readonly List<Glow> glows = new List<Glow>();
        FoodBook_HTY book;
        MaterialPropertyBlock block;
        Mesh quad;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            quad = new Mesh
            {
                name = "IngredientGlow_HTY",
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
        }

        void OnDestroy() => Destroy(quad);

        /// <summary>냉장고에서 이 요리의 재료를 모두 찾아 빛나게 한다.</summary>
        public void Show(DishSO_HTY dish, FoodBook_HTY foodBook)
        {
            Hide();
            book = foodBook;
            foreach (KTH_Food food in FindObjectsByType<KTH_Food>(FindObjectsSortMode.None))
            {
                if (dish.Ingredients.Any(i => i != null && string.Equals(i.Id, food.FoodId, StringComparison.OrdinalIgnoreCase)))
                    glows.Add(Create(food));
            }
        }

        public void Hide()
        {
            foreach (Glow glow in glows) Destroy(glow.renderer.gameObject);
            glows.Clear();
        }

        // 음식의 자식으로 두면 음식을 복제해 다시 채울 때 함께 복제되므로 따로 둔다.
        Glow Create(KTH_Food food)
        {
            var glowObject = new GameObject("Glow_HTY");
            glowObject.transform.SetParent(transform, false);
            glowObject.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = glowObject.AddComponent<MeshRenderer>();
            var source = food.GetComponent<SpriteRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder - 1;
            return new Glow { food = food, source = source, renderer = renderer };
        }

        void LateUpdate()
        {
            float wave = 0.5f + 0.5f * Mathf.Cos(Time.time * 2f * Mathf.PI / pulseTime);
            float pulse = Mathf.Lerp(pulseMin, 1f, wave);
            foreach (Glow glow in glows)
            {
                // 쥐가 다 먹으면 없어지고, 주문 중에 레시피 북에 오르면 그때부터 빛난다.
                glow.renderer.enabled = glow.food != null && book.IsInfected(glow.food.FoodId);
                if (!glow.renderer.enabled) continue;
                bool done = glow.food.IsFullyInfected;
                Color color = !done ? targetColor : BlueMold_HTY.IsOn(glow.food) ? blueColor : doneColor;
                Draw(glow, color, done ? 1f : pulse);
            }
        }

        void Draw(Glow glow, Color color, float alpha)
        {
            Sprite sprite = glow.source.sprite;
            Transform food = glow.source.transform;
            Vector2 localSize = sprite.rect.size / sprite.pixelsPerUnit;
            Vector2 localCenter = localSize * 0.5f - sprite.pivot / sprite.pixelsPerUnit;
            Vector2 size = Vector2.Scale(localSize, food.lossyScale);
            Vector2 quadSize = size + Vector2.one * (Margin * 2f);

            Transform target = glow.renderer.transform;
            target.SetPositionAndRotation(food.TransformPoint(localCenter), food.rotation);
            target.localScale = new Vector3(quadSize.x, quadSize.y, 1f);

            Texture texture = sprite.texture;
            Rect rect = sprite.rect;
            color.a *= alpha;
            block.SetTexture(MainTexId, texture);
            block.SetVector(SpriteUVId, new Vector4(rect.x / texture.width, rect.y / texture.height, rect.width / texture.width, rect.height / texture.height));
            block.SetVector(SizeId, new Vector4(size.x, size.y, quadSize.x, quadSize.y));
            block.SetColor(GlowColorId, color);
            glow.renderer.SetPropertyBlock(block);
        }
    }
}
