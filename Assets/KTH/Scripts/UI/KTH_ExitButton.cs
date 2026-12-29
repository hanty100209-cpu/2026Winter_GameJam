using UnityEngine;

/// <summary>누르면 게임을 끄는 버튼. 에디터에서는 플레이를 멈춘다.</summary>
public class KTH_ExitButton : KTH_ButtonBase
{
    protected override void OnClick()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
