using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

/// <summary>설정, 도감처럼 UI Toolkit으로 만든 창 위에 노드 창과 같은 CRT 가로줄을 덮는다. 창이 보일 때만 그 자리에 뜬다.</summary>
public class JunPanelCrt : MonoBehaviour
{
    [SerializeField] private RawImage screen;

    private const string PrefabName = "JunPanelCrt";
    private VisualElement target;

    /// <summary>target 창에 CRT 화면을 씌운다. owner가 사라지면 같이 사라진다.</summary>
    public static void Cover(VisualElement target, Transform owner)
    {
        if (target == null) return;
        JunPanelCrt cover = Instantiate(Resources.Load<JunPanelCrt>(PrefabName), owner);
        cover.target = target;
        cover.screen.enabled = false;
    }

    private void LateUpdate()
    {
        bool isShown = target?.panel != null && target.worldBound.width > 1f && target.resolvedStyle.opacity > 0.01f && IsDisplayed();
        screen.enabled = isShown;
        if (!isShown) return;

        Rect whole = target.panel.visualTree.worldBound, bound = target.worldBound;
        RectTransform rect = screen.rectTransform;
        rect.anchorMin = new Vector2(bound.xMin / whole.width, 1f - bound.yMax / whole.height);
        rect.anchorMax = new Vector2(bound.xMax / whole.width, 1f - bound.yMin / whole.height);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private bool IsDisplayed()
    {
        for (VisualElement element = target; element != null; element = element.parent)
        {
            if (element.resolvedStyle.display == DisplayStyle.None) return false;
        }
        return true;
    }
}
