using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Keeps the fight smooth on phones and tablets. Darklings draws it with four times as many pixels as the screen has, and
/// each of them eight times: nothing to a computer, but far too much for a phone, whose screen has more pixels than one can
/// see anyway. There it is drawn once, with the screen's own pixels, and with fewer of them while it is still too slow.
/// A computer keeps the picture it has.
/// </summary>
public class PhoneQuality : MonoBehaviour
{
    /// <summary>More milliseconds than this for a frame is too slow (the fight runs at 60 frames a second: 16.7).</summary>
    private const float SlowFrame = 20f;
    private const float Step = 0.15f, Lowest = 0.55f;
    /// <summary>How long it watches before it changes anything (seconds). Hitches, like loading something, do not count.</summary>
    private const float Watch = 1.5f, Hitch = 0.25f;

    private UniversalRenderPipelineAsset _pipeline;
    private float _time, _slowBefore, _scaleBefore;
    private int _frames;

    /// <summary>The settings the fight is drawn with on this device: a lighter copy of them on a phone or tablet.</summary>
    public static RenderPipelineAsset For(RenderPipelineAsset battle, GameObject watcher)
    {
        if (!TouchPage.Read().handheld || !(battle is UniversalRenderPipelineAsset full)) return battle;
        UniversalRenderPipelineAsset light = Instantiate(full);
        light.name = full.name + " (phone)";
        light.msaaSampleCount = 1;
        light.renderScale = 1f;
        light.upscalingFilter = UpscalingFilterSelection.Linear;
        watcher.AddComponent<PhoneQuality>()._pipeline = light;
        return light;
    }

    private void Update()
    {
        float frame = Time.unscaledDeltaTime;
        if (frame > Hitch) _time = _frames = 0;
        else
        {
            _time += frame;
            _frames++;
        }
        if (_time < Watch) return;
        float average = 1000f * _time / _frames;
        _time = _frames = 0;
        if (average <= SlowFrame) return;

        // Fewer pixels did not help the last time, so they are not what is slow (or the phone saves its battery): back to what it was.
        bool helped = _slowBefore <= 0f || average < _slowBefore * 0.92f;
        if (!helped) _pipeline.renderScale = _scaleBefore;
        if (!helped || _pipeline.renderScale <= Lowest)
        {
            enabled = false;
            return;
        }
        _slowBefore = average;
        _scaleBefore = _pipeline.renderScale;
        _pipeline.renderScale = Mathf.Max(Lowest, _scaleBefore - Step);
    }

    private void OnDestroy()
    {
        if (_pipeline != null) Destroy(_pipeline);
    }
}
