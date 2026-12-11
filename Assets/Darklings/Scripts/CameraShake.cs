using Cinemachine;
using UnityEngine;
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }
    private CinemachineVirtualCamera _cinemachineVirtualCamera;
    private CinemachineBasicMultiChannelPerlin _cinemachineBasicMultiChannelPerlin;
    // CyberNet: a shake fades out over this time. (It stopped dead, which threw the picture back into place in one frame.)
    private const float ShakeFadeSeconds = 0.1f;
    private float _shakeStrength;
    private float _shakeTimer;
    // CyberNet: a zoom goes in and out smoothly. (The camera keeps its distance to the fighters and took every step of the
    // old zoom back a frame later, so at a throw the picture jumped closer for 3 frames, and away for 3 at the slam.)
    /// <summary>How much of the zooms in the states is shown: as much as those jumps showed.</summary>
    private const float ZoomShare = 1f / 3f;
    private const float ShortestZoomSeconds = 0.2f;
    private float _zoomFrom, _zoomTo, _zoomTime, _zoomSeconds = ShortestZoomSeconds;

    /// <summary>How much closer to the fighters the camera is now (battle units). LaunchCamera moves it.</summary>
    public float ZoomNow => Mathf.Lerp(_zoomFrom, _zoomTo, Mathf.SmoothStep(0f, 1f, _zoomTime / _zoomSeconds));

    void Awake()
    {
        _cinemachineVirtualCamera = GetComponent<CinemachineVirtualCamera>();
        _cinemachineBasicMultiChannelPerlin = _cinemachineVirtualCamera.GetCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
        CheckInstance();
    }

    private void CheckInstance()
    {
        if (Instance != null && Instance != this)
            Destroy(gameObject);
        else
            Instance = this;
    }

    public void Shake(CameraShakerNetwork cameraShaker)
    {
        _shakeStrength = cameraShaker.intensity;
        _cinemachineBasicMultiChannelPerlin.m_AmplitudeGain = cameraShaker.intensity;
        _shakeTimer = cameraShaker.timer + ShakeFadeSeconds;
    }

    public void Zoom(int zoomValue, float time)
    {
        _zoomFrom = ZoomNow;
        _zoomTo = zoomValue * ZoomShare;
        _zoomTime = 0f;
        _zoomSeconds = Mathf.Max(time, ShortestZoomSeconds);
    }

    public void ZoomDefault(float time) => Zoom(0, time);

    private void Update()
    {
        if (_shakeTimer > 0)
        {
            _shakeTimer -= Time.unscaledDeltaTime;
            _cinemachineBasicMultiChannelPerlin.m_AmplitudeGain = _shakeStrength * Mathf.SmoothStep(0f, 1f, _shakeTimer / ShakeFadeSeconds);
        }
        _zoomTime += FightClock.Main.Seconds;
    }
}
