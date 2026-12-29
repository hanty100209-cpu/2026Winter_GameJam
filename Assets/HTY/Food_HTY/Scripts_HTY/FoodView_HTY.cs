using UnityEngine;

namespace HTY.Food
{
    /// <summary>
    /// 음식이 화면에서 보이는 자리. 음식 모델은 콜라이더가 있는 평면보다 뒤에 놓여서, 원근 때문에 콜라이더와 어긋나 보인다.
    /// 콜라이더로 구한 점을 여기에 넣으면 눈에 보이는 음식 위로 옮겨 준다.
    /// </summary>
    public readonly struct FoodView_HTY
    {
        readonly Vector2 eye;
        readonly float scale;

        public FoodView_HTY(KTH_Food food)
        {
            eye = Vector2.zero;
            scale = 1f;
            MeshRenderer model = GetModel(food);
            Camera view = Camera.main;
            if (model == null || view == null || view.orthographic) return;
            Vector3 position = view.transform.position;
            eye = position;
            scale = (food.transform.position.z - position.z) / (model.bounds.center.z - position.z);
        }

        public Vector2 ToVisible(Vector2 point) => eye + (point - eye) * scale;

        /// <summary>음식을 그리는 3D 모델. 없으면 null.</summary>
        public static MeshRenderer GetModel(KTH_Food food) =>
            food.TryGetComponent(out KTH_FoodModel _) ? food.GetComponentInChildren<MeshRenderer>(true) : null;
    }
}
