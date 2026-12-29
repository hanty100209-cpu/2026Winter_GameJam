using DG.Tweening;
using HTY.Sound;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 모든 버튼이 공통으로 가지는 것. 호버 시작, 호버 종료, 눌림의 반응과 소리를 맡는다.
/// 버튼마다 다른 동작은 상속받아 OnClick에 쓴다. 반응을 바꾸고 싶은 버튼은 OnHoverEnter, OnHoverExit, OnPressed를 덮어쓴다.
/// 버튼의 On Click에는 따로 연결하지 않아도 된다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public abstract class KTH_ButtonBase : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("공통 반응")]
    [Tooltip("호버 중일 때의 크기. 1이면 그대로")]
    [SerializeField, Range(0.5f, 2f)] private float hoverScale = 1.08f;
    [Tooltip("눌렀을 때 순간적으로 줄어드는 크기. 1이면 그대로")]
    [SerializeField, Range(0.5f, 2f)] private float pressScale = 0.94f;
    [Tooltip("크기가 바뀌는 시간(초)")]
    [SerializeField, Range(0.01f, 1f)] private float scaleDuration = 0.12f;

    private Button button;
    private Vector3 baseScale;

    /// <summary>마우스가 올라와 있는지.</summary>
    protected bool IsHovered { get; private set; }

    protected virtual void Awake()
    {
        button = GetComponent<Button>();
        baseScale = transform.localScale;
    }

    protected virtual void OnEnable() => button.onClick.AddListener(Press);

    protected virtual void OnDisable()
    {
        button.onClick.RemoveListener(Press);
        // 호버한 채로 꺼졌다가 다시 켜져도 원래 모습이게 한다.
        IsHovered = false;
        transform.DOKill();
        transform.localScale = baseScale;
    }

    void IPointerEnterHandler.OnPointerEnter(PointerEventData eventData)
    {
        if (IsHovered || !button.IsInteractable()) return;
        IsHovered = true;
        OnHoverEnter();
    }

    void IPointerExitHandler.OnPointerExit(PointerEventData eventData)
    {
        if (!IsHovered) return;
        IsHovered = false;
        OnHoverExit();
    }

    private void Press()
    {
        OnPressed();
        OnClick();
    }

    /// <summary>호버가 시작될 때. 커진 모습은 호버가 끝날 때까지 이어진다.</summary>
    protected virtual void OnHoverEnter()
    {
        ScaleTo(hoverScale);
        KTH_ButtonSound sound = KTH_ButtonSound.Load();
        if (sound != null) PlaySound(sound.Hover);
    }

    /// <summary>호버가 끝날 때.</summary>
    protected virtual void OnHoverExit() => ScaleTo(1f);

    /// <summary>눌렀을 때의 반응. 버튼의 동작은 OnClick에 쓴다.</summary>
    protected virtual void OnPressed()
    {
        transform.localScale = baseScale * pressScale;
        ScaleTo(IsHovered ? hoverScale : 1f);
        KTH_ButtonSound sound = KTH_ButtonSound.Load();
        if (sound != null) PlaySound(sound.Press);
    }

    /// <summary>눌렀을 때 이 버튼만 하는 일.</summary>
    protected abstract void OnClick();

    private void ScaleTo(float scale)
    {
        transform.DOKill();
        // 게임이 멈춰 있어도 움직인다.
        transform.DOScale(baseScale * scale, scaleDuration).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }

    private static void PlaySound(KTH_ButtonSound.Sound sound)
    {
        SoundManager_HTY manager = SoundManager_HTY.Instance;
        if (manager != null) manager.PlaySfx(sound.clip, sound.volume);
    }
}
