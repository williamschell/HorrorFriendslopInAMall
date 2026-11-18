using UnityEngine;

// the very last step of a voice's audio chain: volume + distance fade.
// it has to come AFTER the effects, because distortion re-boosts a quiet signal back to full loudness,
// which used to cancel out both the volume setting and the fade with distance.
// VoicePlayback sets Target every frame; this ramps to it smoothly so there's no zipper noise.
public class VoiceOutputGain : MonoBehaviour
{
    public volatile float Target;
    float current;

    // audio thread
    void OnAudioFilterRead(float[] data, int channels)
    {
        int frames = data.Length / channels;
        if (frames == 0) return;
        float target = Target;
        float step = (target - current) / frames;
        for (int i = 0; i < data.Length; i += channels)
        {
            current += step;
            for (int c = 0; c < channels; c++) data[i + c] *= current;
        }
        current = target;
    }
}
