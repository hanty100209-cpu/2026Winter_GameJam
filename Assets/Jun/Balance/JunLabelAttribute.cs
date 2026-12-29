using UnityEngine;

/// <summary>인스펙터에 보일 한글 이름. 마우스를 올리면 hint가 뜬다.</summary>
public class JunLabelAttribute : PropertyAttribute
{
    public readonly string label, hint;

    public JunLabelAttribute(string label, string hint = "")
    {
        this.label = label;
        this.hint = hint;
    }
}
