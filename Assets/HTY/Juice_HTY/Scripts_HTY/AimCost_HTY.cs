using TMPro;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>조준 화살표 위에 이번에 쓸 수분을 보여 준다. 쏘면 그 숫자가 위로 떠오르며 사라진다. JuiceFx_HTY 프리팹 안에 있다.</summary>
    [DefaultExecutionOrder(100)] // KTH가 이번 프레임의 조준을 정한 뒤에 읽는다
    public class AimCost_HTY : MonoBehaviour
    {
        [SerializeField] SpriteRenderer icon;
        [SerializeField] TextMeshPro label;
        [SerializeField] Color color = new Color(0.68f, 0.9f, 1f);
        [Tooltip("화살표에서 떨어진 거리")]
        [SerializeField, Min(0f)] float distance = 0.42f;
        [Tooltip("쏜 뒤 숫자가 떠오르며 사라지는 시간(초)")]
        [SerializeField, Min(0.01f)] float leaveTime = 0.6f;
        [Tooltip("떠오르는 높이")]
        [SerializeField, Min(0f)] float leaveHeight = 0.7f;

        ShooterAim_HTY aim;
        KTH_MyceliumNetwork network;
        int shownCost = -1;
        float popTime, leftTime;
        Vector3 place; // 화살표 위의 자리

        void Start()
        {
            aim = new ShooterAim_HTY();
            network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            network.Shot += OnShot;
            Show(0f);
        }

        void OnDestroy()
        {
            if (network != null) network.Shot -= OnShot;
        }

        // 스스로 이어 자라거나 포자가 터질 때도 불릴 수 있으므로, 직접 조준해서 보이던 숫자만 띄운다.
        void OnShot(Vector2 position)
        {
            if (shownCost >= 0) leftTime = leaveTime;
        }

        void LateUpdate()
        {
            if (aim.HasArrow)
            {
                leftTime = 0f;
                Follow();
                return;
            }
            shownCost = -1;
            leftTime = Mathf.Max(0f, leftTime - Time.deltaTime);
            float progress = 1f - leftTime / leaveTime;
            transform.position = place + Vector3.up * (leaveHeight * (1f - (1f - progress) * (1f - progress)));
            Show(leftTime > 0f ? Mathf.Clamp01(leftTime / leaveTime * 2f) : 0f);
        }

        void Follow()
        {
            int cost = aim.MoistureCost;
            if (cost != shownCost)
            {
                shownCost = cost;
                label.text = cost > 0 ? "-" + cost : "0";
                popTime = 0.12f;
            }
            label.color = aim.CanPay ? color : aim.Settings.BlockedColor;

            // 화살표의 위쪽에 둔다. 똑바로 위나 아래로 쏠 때는 오른쪽이 된다.
            Vector2 side = Vector2.Perpendicular(aim.Direction);
            if (side.y < 0f || (side.y < 0.05f && side.x < 0f)) side = -side;
            float gap = distance + 0.3f * Mathf.Abs(side.x); // 글자는 가로로 길어서 옆에 둘 때는 더 띄운다
            Vector2 middle = aim.Origin + aim.Direction * (aim.Length * 0.5f) + side * gap;
            place = new Vector3(middle.x, middle.y, network.transform.position.z);
            transform.position = place;

            popTime = Mathf.Max(0f, popTime - Time.deltaTime);
            transform.localScale = Vector3.one * (1f + popTime * 1.6f);
            Show(1f);
        }

        void Show(float alpha)
        {
            icon.enabled = label.enabled = alpha > 0f;
            icon.color = new Color(1f, 1f, 1f, alpha);
            label.alpha = alpha;
        }
    }
}
