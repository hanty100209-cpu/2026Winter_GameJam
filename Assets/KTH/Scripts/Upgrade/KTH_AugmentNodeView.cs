using System;
using JCY;
using UnityEngine;
using UnityEngine.UI;

/// <summary>증강 창에 보이는 노드 버튼 하나.</summary>
public class KTH_AugmentNodeView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image ring;
    [SerializeField] private Image fill;
    [SerializeField] private Image icon;
    [SerializeField] private Text nameText;

    public KTH_AugmentNode Node { get; private set; }
    public Text NameText => nameText;
    /// <summary>꾹 누르기. 되풀이할 일은 증강 창이 정한다.</summary>
    public HoldButton_JCY Hold { get; private set; }
    /// <summary>도트 칸에 맞춘 제자리.</summary>
    public Vector2 Home { get; private set; }

    public void Setup(KTH_AugmentNode node, Action<KTH_AugmentNode> onClick, float pixelSize)
    {
        Node = node;
        var rect = (RectTransform)transform;

        // 크기와 위치를 도트 칸에 맞춘다.
        int diameter = Mathf.Max(5, Mathf.RoundToInt(node.size / pixelSize));
        float snappedSize = diameter * pixelSize;
        Vector2 corner = node.position - Vector2.one * (snappedSize * 0.5f);
        corner = new Vector2(Mathf.Round(corner.x / pixelSize), Mathf.Round(corner.y / pixelSize)) * pixelSize;
        Home = corner + Vector2.one * (snappedSize * 0.5f);
        rect.anchoredPosition = Home;
        rect.sizeDelta = Vector2.one * snappedSize;
        ring.sprite = KTH_PixelDisc.GetRing(diameter, node.IsUpgrade);
        fill.sprite = KTH_PixelDisc.GetFill(diameter, node.IsUpgrade);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

        icon.sprite = node.icon;
        icon.enabled = node.icon != null && !node.IsEmpty;
        Hold = button.gameObject.AddComponent<HoldButton_JCY>();
        button.onClick.AddListener(() =>
        {
            if (!Hold.WasHeld) onClick(node); // 꾹 눌러 강화한 뒤 손을 떼는 것은 클릭이 아니다
        });
    }

    public void Show(int level, Color ringColor, Color fillColor, Color textColor)
    {
        nameText.text = Node.IsUpgrade ? $"{Node.displayName}\nLv.{level}/{Node.MaxLevel}" : Node.displayName;
        ring.color = ringColor;
        fill.color = fillColor;
        nameText.color = textColor;
    }
}
