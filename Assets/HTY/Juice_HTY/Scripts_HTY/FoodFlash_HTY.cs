using System.Collections.Generic;
using HTY.Food;
using JCY;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// FoodPop_JCY가 음식을 하얗게 번쩍일 때, 평평한 그림 대신 화면에 보이는 모델의 모양 그대로 번쩍이게 한다.
    /// 번쩍이는 때와 색은 FoodPop_JCY가 정한 그대로 따른다. 그쪽의 오브젝트 이름이 바뀌면 원래의 평평한 그림이 나온다.
    /// </summary>
    [DefaultExecutionOrder(10500)] // FoodPop_JCY가 번쩍임을 켜고 음식의 자세가 다 정해진 뒤에 따라간다
    public class FoodFlash_HTY : MonoBehaviour
    {
        const string FlashName = "FoodFlash_JCY";
        const string ShaderName = "FoodFlash_HTY";
        const float SearchTime = 0.3f; // 새 번쩍임은 음식에 닿거나 터진 직후에만 생긴다

        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        class Flash
        {
            public SpriteRenderer source;
            public MeshRenderer model, copy;
            public MeshFilter modelShape, copyShape;
            public Transform body; // 음식 자리에 놓이는 부모. 음식이 찌그러질 때 기울어진 모델도 똑같이 눌리게 한다
        }

        readonly List<Flash> flashes = new List<Flash>();
        readonly HashSet<SpriteRenderer> known = new HashSet<SpriteRenderer>();
        KTH_MyceliumNetwork network;
        Material material;
        MaterialPropertyBlock block;
        float searchUntil;

        void Start()
        {
            block = new MaterialPropertyBlock();
            material = new Material(Resources.Load<Shader>(ShaderName));
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            network.FoodTouched += OnTouched;
            FoodPop_JCY.Popped += OnPopped;
        }

        void OnDestroy()
        {
            if (network != null) network.FoodTouched -= OnTouched;
            FoodPop_JCY.Popped -= OnPopped;
            Destroy(material);
        }

        void OnTouched(KTH_Food food, Vector2 point) => searchUntil = Time.unscaledTime + SearchTime;
        void OnPopped(KTH_Food food, float power) => searchUntil = Time.unscaledTime + SearchTime;

        void LateUpdate()
        {
            if (Time.unscaledTime < searchUntil) Search();
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                Flash flash = flashes[i];
                if (flash.source == null || flash.model == null)
                {
                    known.Remove(flash.source);
                    Destroy(flash.body.gameObject);
                    flashes.RemoveAt(i);
                    continue;
                }
                flash.copy.enabled = flash.source.enabled && flash.model.enabled;
                if (flash.copy.enabled) Follow(flash);
            }
        }

        void Search()
        {
            foreach (SpriteRenderer source in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (!source.enabled || source.name != FlashName || known.Contains(source)) continue;
                // 번쩍임은 자기 음식과 똑같은 자리에 놓인다.
                foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
                {
                    if (food.transform.position != source.transform.position) continue;
                    MeshRenderer model = FoodView_HTY.GetModel(food);
                    if (model != null) Add(source, model);
                    break;
                }
            }
        }

        void Add(SpriteRenderer source, MeshRenderer model)
        {
            Transform body = new GameObject("FoodFlash_HTY").transform;
            var copyObject = new GameObject("Model");
            copyObject.transform.SetParent(body, false);
            var flash = new Flash
            {
                source = source,
                model = model,
                body = body,
                modelShape = model.GetComponent<MeshFilter>(),
                copyShape = copyObject.AddComponent<MeshFilter>(),
                copy = copyObject.AddComponent<MeshRenderer>()
            };
            flash.copy.sharedMaterial = material;
            source.forceRenderingOff = true;
            known.Add(source);
            flashes.Add(flash);
        }

        void Follow(Flash flash)
        {
            Transform model = flash.model.transform;
            Transform food = model.parent;
            flash.body.SetPositionAndRotation(food.position, food.rotation);
            flash.body.localScale = food.lossyScale;
            flash.copy.transform.SetLocalPositionAndRotation(model.localPosition, model.localRotation);
            flash.copy.transform.localScale = model.localScale;
            flash.copyShape.sharedMesh = flash.modelShape.sharedMesh;
            flash.copy.sortingLayerID = flash.source.sortingLayerID;
            flash.copy.sortingOrder = flash.source.sortingOrder;
            block.SetColor(FlashColorId, flash.source.color);
            flash.copy.SetPropertyBlock(block);
        }
    }
}
