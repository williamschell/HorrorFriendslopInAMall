using Mirror;
using UnityEngine;

// plays one remote player's voice from their mouth, in 3D.
// added automatically (on a "Voice" child) the first time we hear that player.
//
// how the 3D works: the AudioSource plays an "all ones" clip, so Unity bakes left/right panning into the signal.
// OnAudioFilterRead then multiplies the real voice into it, and the filters added after this component shape it.
// Unity's own distance falloff is switched off: VoiceOutputGain (the very last component) applies the volume and
// the distance fade AFTER the effects. otherwise distortion re-boosts a quiet/far voice right back to full loudness.
[RequireComponent(typeof(AudioSource))]
public class VoicePlayback : MonoBehaviour
{
    // jitter buffer: wait for this much audio before starting, never let it lag more than the max.
    // packets arrive in bursts (they're sent once per frame on the talker's side), so this needs some slack
    // or the voice keeps running dry mid-sentence and cutting in and out
    const float StartBufferSeconds = 0.15f;
    const float MaxLatencySeconds = 0.5f;
    const float RampSeconds = 0.01f; // tiny fade at start/stop of a buffer run so dropouts don't click

    public NetworkIdentity Speaker { get; private set; }
    public bool IsSpeaking => Time.unscaledTime - lastReceived < 0.25f;

    AudioSource source;
    AudioDistortionFilter distortionFilter;
    AudioLowPassFilter lowPass;
    AudioHighPassFilter highPass;
    AudioReverbFilter reverbFilter;
    VoiceOutputGain outputGain;

    // reverb follows how loud they're talking: whispers stay dry, shouting echoes around the building
    const float ReverbFullLoudness = 0.2f;   // voice level (0-1) that gets the full reverb amount
    const float ReverbAttackSeconds = 0.15f; // how quickly the echo builds when they get louder
    const float ReverbReleaseSeconds = 1.2f; // how slowly the echo amount drops after they get quieter
    float reverbLoudness;

    // every voice gets scaled by this on top of its own volume. lower = all proximity chat quieter
    const float MasterVoiceVolume = 0.6f;
    // distance fade shape. 1 = straight line (still loud near the edge, then suddenly gone),
    // 2 = fades steadily and is practically silent (1% volume) by 90% of the hearing distance
    const float FadePower = 2f;
    bool loggedSettings;

    static AudioListener listener;
    static float nextListenerSearch;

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
    volatile float bitCrush;
    volatile float staticNoise;
    volatile float overdrive = 1f;
    volatile float pitch = 1f;
    volatile float voiceLevel; // written by the audio thread: how loud the incoming voice is right now
    double resampleStep = VoiceCodec.SampleRate / 48000.0;

    // audio-thread-only state
    readonly System.Random random = new System.Random();
    float heldSample;
    int holdCounter;
    float envelope;
    float bufferRamp;
    float lastSample;
    int rampSamples = 480;

    // pitch shifter: two read heads slide through a short delay line at a different speed than it's written,
    // crossfading so the jumps back don't click. changes pitch without changing how fast they talk
    const float PitchWindowSeconds = 0.06f;
    readonly float[] pitchLine = new float[8192];
    int pitchWrite;
    double pitchPhase;
    float pitchWindow = 2880f; // set from the output rate in Setup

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
        playback.reverbFilter = voice.AddComponent<AudioReverbFilter>(); // echoes the finished voice
        playback.outputGain = voice.AddComponent<VoiceOutputGain>();      // volume + distance fade, always last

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
        pitchWindow = Mathf.Min(outputRate * PitchWindowSeconds, pitchLine.Length - 2);
        rampSamples = Mathf.Max(1, Mathf.RoundToInt(outputRate * RampSeconds));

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
        // flat curve = Unity does no distance falloff of its own (VoiceOutputGain does it), just the panning
        source.rolloffMode = AudioRolloffMode.Custom;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        source.maxDistance = 1000f;

        // a big hard space (mall / warehouse). the wet level is driven by loudness in ApplySettings
        reverbFilter.reverbPreset = AudioReverbPreset.User;
        reverbFilter.dryLevel = 0f;
        reverbFilter.room = -600f;
        reverbFilter.roomHF = -800f;
        reverbFilter.decayTime = 2.4f;
        reverbFilter.decayHFRatio = 0.6f;
        reverbFilter.reflectionsLevel = -1200f;
        reverbFilter.reflectionsDelay = 0.03f;
        reverbFilter.reverbDelay = 0.04f;
        reverbFilter.diffusion = 100f;
        reverbFilter.density = 100f;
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

        float fullDistance = Mathf.Max(0.1f, settings.fullVolumeDistance);
        float maxDistance = Mathf.Max(fullDistance + 0.1f, fx.hearingDistance);

        // full volume up close, then a smooth fade that's practically silent before maxDistance (no sudden cutoff).
        // the server keeps relaying a bit past maxDistance, so the voice is long gone before packets stop
        float fade = 0f;
        AudioListener ears = FindListener();
        if (ears != null)
        {
            float distance = Vector3.Distance(ears.transform.position, transform.position);
            float t = Mathf.Clamp01((distance - fullDistance) / (maxDistance - fullDistance));
            fade = Mathf.Pow(1f - t, FadePower);
        }
        outputGain.Target = fx.volume * MasterVoiceVolume * fade;

        if (!loggedSettings)
        {
            loggedSettings = true;
            Debug.Log($"VoicePlayback: {(NoiseAlerts.IsAlien(Speaker) ? "alien" : "human")} voice, volume {fx.volume} x master {MasterVoiceVolume}, " +
                      $"heard out to {maxDistance}m, overdrive {fx.overdrive}, pitch {fx.pitch}, reverb {fx.reverb}");
        }
        bitCrush = fx.bitCrush;
        staticNoise = fx.staticNoise;
        overdrive = fx.overdrive;
        pitch = fx.pitch;

        distortionFilter.enabled = fx.distortion > 0.001f;
        distortionFilter.distortionLevel = fx.distortion;
        lowPass.enabled = fx.lowPassCutoff < 21999f;
        lowPass.cutoffFrequency = fx.lowPassCutoff;
        highPass.enabled = fx.highPassCutoff > 10.5f;
        highPass.cutoffFrequency = fx.highPassCutoff;

        // build up fairly quickly when they get loud, let go slowly so the echo tail doesn't cut off
        float level = Mathf.Clamp01(voiceLevel / ReverbFullLoudness);
        float speed = level > reverbLoudness ? 1f / ReverbAttackSeconds : 1f / ReverbReleaseSeconds;
        reverbLoudness = Mathf.MoveTowards(reverbLoudness, level, Time.unscaledDeltaTime * speed);
        float wet = fx.reverb * reverbLoudness;
        reverbFilter.enabled = fx.reverb > 0.001f;
        // millibels: 0 = full strength, -10000 = silent. never fully off while enabled, so it doesn't pump in and out
        reverbFilter.reverbLevel = Mathf.Clamp(2000f * Mathf.Log10(Mathf.Max(wet, 0.05f)) - 300f, -10000f, 0f);
    }

    // the active AudioListener (the local player's camera). re-searched only when it goes away
    static AudioListener FindListener()
    {
        if (listener != null && listener.isActiveAndEnabled) return listener;
        if (Time.unscaledTime < nextListenerSearch) return null;
        nextListenerSearch = Time.unscaledTime + 0.5f;
        listener = null;
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (l.isActiveAndEnabled) { listener = l; break; }
        return listener;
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
        float crush = bitCrush;
        float noise = staticNoise;
        float drive = overdrive;
        float shift = pitch;
        float level = voiceLevel;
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
                    if (bufferRamp < 1f) bufferRamp = Mathf.Min(1f, bufferRamp + 1f / rampSamples);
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
                    lastSample = sample;
                    sample *= bufferRamp;
                }
                else
                {
                    // ran dry: fade the last sample out instead of chopping, then wait to refill
                    started = false;
                    bufferRamp = Mathf.Max(0f, bufferRamp - 1f / rampSamples);
                    sample = lastSample * bufferRamp;
                }

                level = Mathf.Max(Mathf.Abs(sample), level * 0.9997f);

                if (Mathf.Abs(shift - 1f) > 0.001f) sample = PitchShift(sample, shift);

                // overdrive: crank the gain and soft-clip, normalized so it doesn't just get louder
                if (drive > 1.001f)
                    sample = (float)System.Math.Tanh(sample * drive) / (float)System.Math.Tanh(drive) * 0.6f;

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

                for (int c = 0; c < channels; c++) data[i + c] *= sample;
            }
        }
        voiceLevel = level;
    }

    // audio thread. ratio < 1 = lower: the delay grows, so the heads read slower than we write
    float PitchShift(float input, float ratio)
    {
        int length = pitchLine.Length;
        pitchLine[pitchWrite] = input;

        pitchPhase += (1.0 - ratio) / pitchWindow;
        pitchPhase -= System.Math.Floor(pitchPhase); // keep in 0..1

        float output = 0f;
        for (int head = 0; head < 2; head++)
        {
            double phase = pitchPhase + head * 0.5;
            if (phase >= 1.0) phase -= 1.0;

            double readPos = pitchWrite - phase * pitchWindow;
            if (readPos < 0) readPos += length;
            int i0 = (int)readPos;
            float frac = (float)(readPos - i0);
            float a = pitchLine[i0 % length];
            float b = pitchLine[(i0 + 1) % length];

            // sine window: quiet at the jump, and the two heads' power adds back up to 1
            float gain = Mathf.Sin((float)phase * Mathf.PI);
            output += (a + (b - a) * frac) * gain;
        }

        pitchWrite = (pitchWrite + 1) % length;
        return output;
    }
}
