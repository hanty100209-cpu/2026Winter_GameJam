using System;
using System.Collections.Generic;
using System.Linq;
using HTY.Food;
using UnityEngine;
using UnityEngine.Rendering;

namespace HTY.Hud
{
    /// <summary>
    /// 주문된 요리의 재료를 냉장고 안에서 테두리로 빛나게 한다.
    /// 요리에 들어가는 재료는 모두 빛나고, 변이(완전 감염)된 것은 다른 색으로 바뀐다.
    /// 음식이 놓인 각도와 원근에 맞도록, 카메라가 보는 그대로 모델의 모양을 떠서 그 둘레를 빛낸다.
    /// 레시피 북에 아직 없어서 물음표로 보이는 재료는 빛나지 않는다.
    /// </summary>
    [DefaultExecutionOrder(10500)] // KTH_FoodModel(10000)이 모델의 보임을 정한 뒤에 따라간다
    public class IngredientGlow_HTY : MonoBehaviour
    {
        static readonly int MaskId = Shader.PropertyToID("_GlowMask");
        static readonly int ViewProjectionId = Shader.PropertyToID("_GlowViewProjection");
        static readonly int ProjectionScaleId = Shader.PropertyToID("_GlowProjectionScale");
        static readonly int FoodNumberId = Shader.PropertyToID("_FoodNumber");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

        const float Margin = 0.6f; // 빛이 잘리지 않게 두는 여백. 셰이더의 Line Width + Glow Width보다 커야 한다.
        const int MaskPass = 1;
        const int MaxNumber = 255; // 모양을 8비트에 번호로 적는다

        [SerializeField] Material material;
        [Tooltip("감염시켜야 하는 재료의 색")]
        [SerializeField] Color targetColor = new Color(1f, 0.84f, 0.3f);
        [Tooltip("이미 변이시킨 재료의 색")]
        [SerializeField] Color doneColor = new Color(0.55f, 1f, 0.5f);
        [Tooltip("한 번 깜박이는 시간 (초)")]
        [SerializeField, Min(0.1f)] float pulseTime = 1.4f;
        [Tooltip("깜박일 때 가장 어두운 정도")]
        [SerializeField, Range(0f, 1f)] float pulseMin = 0.45f;

        class Glow
        {
            public KTH_Food food;
            public MeshRenderer model, renderer;
            public MeshFilter shape; // 달걀이 깨지면 모양이 바뀌므로 매번 읽는다
            public int number;       // 0이면 이번 프레임에 보이지 않는다
        }

        readonly List<Glow> glows = new List<Glow>();
        FoodBook_HTY book;
        MaterialPropertyBlock block;
        Mesh quad;
        Camera view;
        CommandBuffer command;
        RenderTexture mask;

        void Awake()
        {
            view = Camera.main;
            command = new CommandBuffer { name = "IngredientGlow_HTY" };
            block = new MaterialPropertyBlock();
            quad = new Mesh
            {
                name = "IngredientGlow_HTY",
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += DrawMask;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= DrawMask;

        void OnDestroy()
        {
            Destroy(quad);
            Destroy(mask);
            command.Release();
        }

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
            MeshRenderer model = FoodView_HTY.GetModel(food);
            return new Glow { food = food, model = model, shape = model != null ? model.GetComponent<MeshFilter>() : null, renderer = renderer };
        }

        void LateUpdate()
        {
            float wave = 0.5f + 0.5f * Mathf.Cos(Time.time * 2f * Mathf.PI / pulseTime);
            float pulse = Mathf.Lerp(pulseMin, 1f, wave);
            int count = 0;
            foreach (Glow glow in glows)
            {
                // 쥐가 다 먹으면 없어지고, 주문 중에 레시피 북에 오르면 그때부터 빛난다. 화면 밖에서는 모델이 꺼져 있다.
                bool isShown = glow.food != null && glow.model != null && glow.model.enabled && count < MaxNumber && book.IsInfected(glow.food.FoodId);
                glow.renderer.enabled = isShown;
                glow.number = isShown ? ++count : 0;
                if (!isShown) continue;
                bool done = glow.food.IsFullyInfected;
                Draw(glow, done ? doneColor : targetColor, done ? 1f : pulse);
            }
        }

        // 화면에 보이는 모델을 모두 덮는 사각형을 음식이 있는 평면에 놓는다.
        void Draw(Glow glow, Color color, float alpha)
        {
            Vector3 eye = view.transform.position;
            float planeZ = glow.food.transform.position.z;
            Bounds bounds = glow.model.bounds;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var side = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, side);
                Vector2 point = Vector2.LerpUnclamped(eye, corner, (planeZ - eye.z) / (corner.z - eye.z));
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            Vector2 center = (min + max) * 0.5f, size = max - min + Vector2.one * (Margin * 2f);
            Transform target = glow.renderer.transform;
            target.SetPositionAndRotation(new Vector3(center.x, center.y, planeZ), Quaternion.identity);
            target.localScale = new Vector3(size.x, size.y, 1f);

            color.a *= alpha;
            block.Clear();
            block.SetFloat(FoodNumberId, glow.number);
            block.SetColor(GlowColorId, color);
            glow.renderer.SetPropertyBlock(block);
        }

        // 카메라가 그리기 직전에, 같은 눈으로 본 모델의 모양을 음식마다 다른 번호로 칠해 둔다.
        void DrawMask(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != view || !glows.Exists(g => g.number > 0)) return;
            if (mask == null || mask.width != view.pixelWidth || mask.height != view.pixelHeight)
            {
                Destroy(mask);
                mask = new RenderTexture(view.pixelWidth, view.pixelHeight, 16, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
                    { name = "GlowMask_HTY", filterMode = FilterMode.Point };
            }

            Matrix4x4 projection = view.projectionMatrix;
            command.Clear();
            command.SetRenderTarget(mask);
            command.ClearRenderTarget(true, true, Color.clear);
            command.SetViewProjectionMatrices(view.worldToCameraMatrix, projection);
            foreach (Glow glow in glows)
            {
                if (glow.number == 0 || glow.model == null || glow.shape.sharedMesh == null) continue;
                block.Clear();
                block.SetFloat(FoodNumberId, glow.number);
                Mesh mesh = glow.shape.sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++) command.DrawMesh(mesh, glow.model.localToWorldMatrix, material, i, MaskPass, block);
            }
            command.SetGlobalTexture(MaskId, mask);
            command.SetGlobalMatrix(ViewProjectionId, projection * view.worldToCameraMatrix);
            command.SetGlobalVector(ProjectionScaleId, new Vector4(projection.m00, projection.m11));
            context.ExecuteCommandBuffer(command);
        }
    }
}
