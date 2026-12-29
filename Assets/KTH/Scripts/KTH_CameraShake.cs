using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Cinemachine 임펄스로 만드는 화면 흔들림. 지금 켜져 있는 Cinemachine 카메라가 임펄스를 받아 흔들린다.
/// 화면에 바로 그리는 UI(Overlay)는 카메라가 움직여도 그대로이므로, UiOffset으로 같은 임펄스를 읽어 직접 옮긴다.
/// 게임이 멈춰 있어도(timeScale 0) 흔들린다.
/// </summary>
public class KTH_CameraShake : ISignalSource6D
{
    private const int Channel = 1;                // Cinemachine 임펄스의 기본 채널
    private const float PerspectiveDistance = 3f; // 원근 카메라에서 흔들림의 크기를 맞출 거리

    private CinemachineImpulseManager.ImpulseEvent impulse;
    private Vector3 signal;
    private float viewHeight = 1f; // 화면 높이가 월드에서 몇인지

    float ISignalSource6D.SignalDuration => 0f; // 끝이 정해지지 않은 신호

    void ISignalSource6D.GetSignal(float timeSinceSignalStart, out Vector3 pos, out Quaternion rot)
    {
        pos = signal;
        rot = Quaternion.identity;
    }

    /// <summary>화면에 보이는 것들이 밀려날 거리를 정한다. 1이 화면 높이만큼이다. 다 쓰면 꼭 Stop을 부른다.</summary>
    public void Set(Vector2 screenOffset)
    {
        PrepareCamera();
        signal = -screenOffset * viewHeight; // 카메라가 움직이는 반대쪽으로 화면이 밀린다
        if (impulse != null) return;

        CinemachineImpulseManager manager = CinemachineImpulseManager.Instance;
        impulse = manager.NewImpulseEvent();
        impulse.Envelope = new CinemachineImpulseManager.EnvelopeDefinition { HoldForever = true };
        impulse.SignalSource = this;
        impulse.Channel = Channel;
        impulse.Position = Vector3.zero;
        impulse.Radius = float.MaxValue; // 어디에 있는 카메라든 똑같이 흔들린다
        impulse.DissipationDistance = 0f;
        impulse.DirectionMode = CinemachineImpulseManager.ImpulseEvent.DirectionModes.Fixed;
        // 시간이 멈춰 있으면 조금이라도 늦게 퍼지는 임펄스는 영영 닿지 않으므로 바로 닿게 한다.
        impulse.PropagationSpeed = float.PositiveInfinity;
        manager.AddImpulseEvent(impulse);
    }

    /// <summary>지금의 임펄스로 UI가 밀려날 거리. 1이 화면 높이만큼이다.</summary>
    public Vector2 UiOffset
    {
        get
        {
            CinemachineImpulseManager.Instance.GetImpulseAt(Vector3.zero, false, Channel, out Vector3 pos, out _);
            return -pos / viewHeight;
        }
    }

    public void Stop()
    {
        if (impulse == null) return;
        signal = Vector3.zero;
        // 길이가 0이면 목록에서 지워지지 않으므로, 이미 끝난 짧은 임펄스로 바꿔 둔다. 다음에 읽을 때 지워진다.
        impulse.Envelope = new CinemachineImpulseManager.EnvelopeDefinition { SustainTime = 0.001f };
        impulse.StartTime = -1f;
        impulse = null;
    }

    /// <summary>켜져 있는 Cinemachine 카메라가 임펄스를 받게 하고 화면의 크기를 잰다.</summary>
    private void PrepareCamera()
    {
        if (CinemachineBrain.ActiveBrainCount == 0) return;
        if (CinemachineBrain.GetActiveBrain(0).ActiveVirtualCamera is not CinemachineCamera view) return;

        LensSettings lens = view.State.Lens;
        viewHeight = lens.Orthographic
            ? lens.OrthographicSize * 2f
            : 2f * PerspectiveDistance * Mathf.Tan(lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        viewHeight = Mathf.Max(viewHeight, 0.0001f);

        // 카메라에 직접 붙여 둔 것이 있으면 그 설정을 그대로 쓴다.
        if (view.TryGetComponent(out CinemachineImpulseListener _)) return;
        var listener = view.gameObject.AddComponent<CinemachineImpulseListener>();
        listener.ApplyAfter = CinemachineCore.Stage.Noise;
        listener.ChannelMask = Channel;
        listener.Gain = 1f;
        listener.UseCameraSpace = true;
    }
}
