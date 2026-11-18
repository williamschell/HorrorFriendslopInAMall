using Mirror;
using UnityEngine;

// plays one remote player's voice from their mouth, in 3D.
// added automatically (on a "Voice" child) the first time we hear that player.
//
// how the 3D works: the AudioSource plays a silent "all ones" clip, so Unity bakes the distance falloff and
// left/right panning into the signal. OnAudioFilterRead then multiplies the real voice into it.
// filters added AFTER this component (distortion, low/high pass) run after the voice is in, so they shape it.
[RequireComponent(typeof(AudioSource))]
public class VoicePlayback : MonoBehaviour
{
    // jitter buffer: wait for this much audio before starting, never let it lag more than the max
    const float StartBufferSeconds = 0.08f;
    const float MaxLatencySeconds = 0.35f;

    public NetworkIdentity Speaker { get; private set; }
    public bool IsSpeaking => Time.unscaledTime - lastReceived < 0.25f;

    AudioSource source;
    AudioDistortionFilter distortionFilter;
    AudioLowPassFilter lowPass;
    AudioHighPassFilter highPass;

    // ring buffer of 16 kHz samples, shared with the audio thread (always under lock)
    readonly object bufferLock = new object();
    readonly float[] ring = new float[VoiceCodec.SampleRate * 2];
    int readPos;
    int writePos;
    int buffered;
    bool started;
    double fraction;
    float lastReceived = -10f;

    // effect values copied from the settings every frame (the audio thread can't touch Unity objects)
    volatile float volume = 1f;
    volatile float bitCrush;
    volatile float staticNoise;
    double resampleStep = VoiceCodec.SampleRate / 48000.0;

    // audio-thread-only state
    readonly System.Random random = new System.Random();
    float heldSample;
    int holdCounter;
    float envelope;

    public static VoicePlayback Create(NetworkIdentity speaker)
    {
        GameObject voice = new GameObject("Voice");
        voice.transform.SetParent(speaker.transform, false);
        voice.transform.position = MouthPosition(speaker.transform);

        // order matters: our voice first, then the effects that shape it
        AudioSource src = voice.AddComponent<AudioSource>();
        VoicePlayback playback = voice.AddComponent<VoicePlayback>();
        playback.highPass = voice.AddComponent<AudioHighPassFilter>();
        playback.lowPass = voice.AddComponent<AudioLowPassFilter>();
        playback.distortionFilter = voice.AddComponent<AudioDistortionFilter>();

        playback.Speaker = speaker;
        playback.source = src;
        playback.Setup();
        return playback;
    }

    // where the voice comes from: the character's Mouth if it has one, otherwise its view, otherwise head height
    static Vector3 MouthPosition(Transform player)
    {
        foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
            if (t.name == "Mouth") return t.position;
        Camera cam = player.GetComponentInChildren<Camera>(true);
        if (cam != null) return cam.transform.position;
        return player.position + Vector3.up * 1.6f;
    }

    void Setup()
    {
        int outputRate = AudioSettings.outputSampleRate;
        resampleStep = VoiceCodec.SampleRate / (double)Mathf.Max(1, outputRate);

        AudioClip ones = AudioClip.Create("VoiceCarrier", outputRate, 1, outputRate, false);
        float[] data = new float[outputRate];
        for (int i = 0; i < data.Length; i++) data[i] = 1f;
        ones.SetData(data, 0);

        source.clip = ones;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.spread = 0f;
        source.priority = 32; // voices matter more than ambient sounds
        ApplySettings();
        source.Play();
    }

    void Update()
    {
        ApplySettings();
    }

    void ApplySettings()
    {
        ProximityChatSettings settings = ProximityChat.Settings;
        if (settings == null || source == null) return;

        VoiceEffects fx = NoiseAlerts.IsAlien(Speaker) ? settings.alienVoice : settings.humanVoice;

        source.rolloffMode = settings.rolloff;
        source.minDistance = Mathf.Max(0.1f, settings.fullVolumeDistance);
        source.maxDistance = Mathf.Max(source.minDistance + 0.1f, settings.maxHearingDistance);

        volume = fx.volume;
        bitCrush = fx.bitCrush;
        staticNoise = fx.staticNoise;

        distortionFilter.enabled = fx.distortion > 0.001f;
        distortionFilter.distortionLevel = fx.distortion;
        lowPass.enabled = fx.lowPassCutoff < 21999f;
        lowPass.cutoffFrequency = fx.lowPassCutoff;
        highPass.enabled = fx.highPassCutoff > 10.5f;
        highPass.cutoffFrequency = fx.highPassCutoff;
    }

    // main thread: new decoded voice arrived
    public void Push(float[] samples, int count)
    {
        lastReceived = Time.unscaledTime;
        lock (bufferLock)
        {
            int maxBuffered = (int)(MaxLatencySeconds * VoiceCodec.SampleRate);
            for (int i = 0; i < count; i++)
            {
                if (buffered >= ring.Length) { readPos = (readPos + 1) % ring.Length; buffered--; }
                ring[writePos] = samples[i];
                writePos = (writePos + 1) % ring.Length;
                buffered++;
            }
            // fallen too far behind (lag spike)? skip ahead so the voice stays in sync with the player
            if (buffered > maxBuffered)
            {
                int skip = buffered - maxBuffered / 2;
                readPos = (readPos + skip) % ring.Length;
                buffered -= skip;
            }
        }
    }

    // audio thread
    void OnAudioFilterRead(float[] data, int channels)
    {
        float vol = volume;
        float crush = bitCrush;
        float noise = staticNoise;
        int holdLength = 1 + Mathf.RoundToInt(crush * 7f);              // sample-rate reduction
        float levels = Mathf.Pow(2f, Mathf.Lerp(15f, 3f, crush));         // bit-depth reduction

        lock (bufferLock)
        {
            int startBuffer = (int)(StartBufferSeconds * VoiceCodec.SampleRate);
            for (int i = 0; i < data.Length; i += channels)
            {
                float sample = 0f;

                if (!started && buffered >= startBuffer) started = true;
                if (started && buffered >= 2)
                {
                    // linear resample 16 kHz -> output rate
                    float a = ring[readPos];
                    float b = ring[(readPos + 1) % ring.Length];
                    sample = a + (b - a) * (float)fraction;

                    fraction += resampleStep;
                    while (fraction >= 1.0 && buffered > 1)
                    {
                        fraction -= 1.0;
                        readPos = (readPos + 1) % ring.Length;
                        buffered--;
                    }
                }
                else if (started)
                {
                    started = false; // ran dry: wait to refill instead of crackling
                }

                // bit crush
                if (crush > 0.001f)
                {
                    if (holdCounter <= 0) { heldSample = Mathf.Round(sample * levels) / levels; holdCounter = holdLength; }
                    holdCounter--;
                    sample = heldSample;
                }

                // static that only hisses while they're actually talking
                envelope = Mathf.Max(Mathf.Abs(sample), envelope * 0.9995f);
                if (noise > 0.001f)
                    sample += ((float)random.NextDouble() * 2f - 1f) * noise * 0.25f * Mathf.Min(1f, envelope * 6f);

                sample *= vol;
                for (int c = 0; c < channels; c++) data[i + c] *= sample;
            }
        }
    }
}
