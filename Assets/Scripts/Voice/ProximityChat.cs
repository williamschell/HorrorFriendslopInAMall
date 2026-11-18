using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

// you -> server: a chunk of your voice
public struct VoiceChunkMessage : NetworkMessage
{
    public byte[] payload;
}

// server -> nearby players: a chunk of someone's voice
public struct VoiceRelayMessage : NetworkMessage
{
    public uint speakerNetId;
    public byte[] payload;
}

// proximity voice chat for every character (alien included).
//   your mic -> 16 kHz -> ADPCM (VoiceCodec) -> server -> only players in hearing range -> VoicePlayback on your body
// the server never plays anything, it just forwards. settings live on the NetworkManager (Proximity Chat section).
public class ProximityChat : MonoBehaviour
{
    // keep sending this long after you stop talking so word endings don't get clipped
    const float VoiceHangover = 0.35f;
    // relay a bit past max hearing distance so voices fade out instead of cutting off
    const float RelayExtraRange = 5f;
    const int MaxPayloadBytes = 1024;

    static ProximityChat instance;

    public static ProximityChatSettings Settings
    {
        get
        {
            LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
            return manager != null ? manager.proximityChat : null;
        }
    }

    // true while you're sending voice (handy for a "talking" icon later)
    public static bool IsTransmitting => instance != null && instance.transmitting;
    // your current mic level, 0..1
    public static float MicLevel => instance != null ? instance.micLevel : 0f;

    // ---------------- setup ----------------

    public static void StartClient()
    {
        NetworkClient.RegisterHandler<VoiceRelayMessage>(OnClientRelay, false);
        if (instance == null)
        {
            GameObject go = new GameObject("ProximityChat");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ProximityChat>();
        }
    }

    public static void StopClient()
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = null;
        playbacks.Clear();
    }

    public static void StartServer()
    {
        NetworkServer.RegisterHandler<VoiceChunkMessage>(OnServerChunk, false);
    }

    // ---------------- capture (your mic) ----------------

    string device;
    AudioClip micClip;
    int micFrequency;
    int lastMicPos;
    bool micFailed;
    double resamplePos;
    readonly List<float> pending = new List<float>(VoiceCodec.FrameSamples * 4);
    readonly float[] frame = new float[VoiceCodec.FrameSamples];
    readonly VoiceCodec.Encoder encoder = new VoiceCodec.Encoder();
    float hangoverUntil;
    bool transmitting;
    float micLevel;

    void Update()
    {
        ProximityChatSettings settings = Settings;
        if (settings == null || !settings.enabled || !CanTalk())
        {
            StopMic();
            transmitting = false;
            return;
        }

        if (micClip == null && !micFailed) StartMic(settings);
        if (micClip == null) return;

        ReadMic();

        while (pending.Count >= VoiceCodec.FrameSamples)
        {
            pending.CopyTo(0, frame, 0, VoiceCodec.FrameSamples);
            pending.RemoveRange(0, VoiceCodec.FrameSamples);
            ProcessFrame(settings);
        }
    }

    // only once you're actually in the game as a character (not in the lobby)
    static bool CanTalk()
    {
        NetworkIdentity local = NetworkClient.localPlayer;
        return NetworkClient.ready && local != null && local.GetComponent<LobbyPlayer>() == null;
    }

    void StartMic(ProximityChatSettings settings)
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogWarning("ProximityChat: no microphone found, you can hear others but they can't hear you");
            micFailed = true;
            return;
        }

        device = string.IsNullOrEmpty(settings.microphoneDevice) ? null : settings.microphoneDevice;
        Microphone.GetDeviceCaps(device, out int minFreq, out int maxFreq);
        micFrequency = (minFreq == 0 && maxFreq == 0) ? VoiceCodec.SampleRate : Mathf.Clamp(VoiceCodec.SampleRate, minFreq, maxFreq);

        micClip = Microphone.Start(device, true, 1, micFrequency);
        if (micClip == null)
        {
            Debug.LogWarning($"ProximityChat: couldn't start microphone '{device ?? "default"}'");
            micFailed = true;
            return;
        }
        lastMicPos = 0;
        resamplePos = 0;
        pending.Clear();
    }

    void StopMic()
    {
        if (micClip == null) return;
        Microphone.End(device);
        Destroy(micClip);
        micClip = null;
    }

    void ReadMic()
    {
        int pos = Microphone.GetPosition(device);
        if (pos < 0) return;
        int clipSamples = micClip.samples;
        int available = (pos - lastMicPos + clipSamples) % clipSamples;
        if (available == 0) return;

        float[] raw = new float[available];
        if (lastMicPos + available <= clipSamples)
        {
            micClip.GetData(raw, lastMicPos);
        }
        else
        {
            int firstPart = clipSamples - lastMicPos;
            float[] a = new float[firstPart];
            float[] b = new float[available - firstPart];
            micClip.GetData(a, lastMicPos);
            micClip.GetData(b, 0);
            a.CopyTo(raw, 0);
            b.CopyTo(raw, firstPart);
        }
        lastMicPos = pos;

        // convert the mic's rate to 16 kHz
        if (micFrequency == VoiceCodec.SampleRate)
        {
            pending.AddRange(raw);
            return;
        }
        double step = micFrequency / (double)VoiceCodec.SampleRate;
        while (resamplePos < raw.Length - 1)
        {
            int i = (int)resamplePos;
            float t = (float)(resamplePos - i);
            pending.Add(raw[i] + (raw[i + 1] - raw[i]) * t);
            resamplePos += step;
        }
        resamplePos -= raw.Length - 1;
    }

    void ProcessFrame(ProximityChatSettings settings)
    {
        // gain + loudness
        float sum = 0f;
        for (int i = 0; i < frame.Length; i++)
        {
            frame[i] = Mathf.Clamp(frame[i] * settings.micGain, -1f, 1f);
            sum += frame[i] * frame[i];
        }
        float rms = Mathf.Sqrt(sum / frame.Length);
        micLevel = rms;

        bool talk;
        if (settings.transmitMode == ProximityChatSettings.TransmitMode.PushToTalk)
        {
            talk = Keyboard.current != null && Keyboard.current[settings.pushToTalkKey].isPressed;
        }
        else
        {
            if (rms >= settings.voiceActivationLevel) hangoverUntil = Time.unscaledTime + VoiceHangover;
            talk = Time.unscaledTime < hangoverUntil;
        }

        if (!talk)
        {
            if (transmitting) encoder.predictor = encoder.index = 0; // fresh start next time
            transmitting = false;
            return;
        }
        transmitting = true;

        NetworkClient.Send(new VoiceChunkMessage { payload = VoiceCodec.Encode(encoder, frame, frame.Length) }, Channels.Unreliable);

        // shouting gives you away to the alien
        if (rms >= settings.loudVoiceAlertLevel) NoiseAlerts.Report(NoiseKind.Voice);
    }

    void OnDestroy()
    {
        StopMic();
    }

    // ---------------- server: forward to whoever's close enough ----------------

    static void OnServerChunk(NetworkConnectionToClient conn, VoiceChunkMessage msg)
    {
        NetworkIdentity speaker = conn.identity;
        if (speaker == null || msg.payload == null || msg.payload.Length == 0 || msg.payload.Length > MaxPayloadBytes) return;
        if (speaker.GetComponent<LobbyPlayer>() != null) return;

        ProximityChatSettings settings = Settings;
        VoiceEffects fx = settings == null ? null : NoiseAlerts.IsAlien(speaker) ? settings.alienVoice : settings.humanVoice;
        float range = (fx != null ? fx.hearingDistance : 30f) + RelayExtraRange;
        float rangeSqr = range * range;
        Vector3 from = speaker.transform.position;

        VoiceRelayMessage relay = new VoiceRelayMessage { speakerNetId = speaker.netId, payload = msg.payload };
        foreach (NetworkConnectionToClient listener in NetworkServer.connections.Values)
        {
            if (listener == null || listener == conn || !listener.isReady || listener.identity == null) continue;
            if ((listener.identity.transform.position - from).sqrMagnitude > rangeSqr) continue;
            listener.Send(relay, Channels.Unreliable);
        }
    }

    // ---------------- client: play it from the speaker's body ----------------

    static readonly Dictionary<uint, VoicePlayback> playbacks = new Dictionary<uint, VoicePlayback>();
    static readonly float[] decodeBuffer = new float[4096];

    static void OnClientRelay(VoiceRelayMessage msg)
    {
        if (!NetworkClient.spawned.TryGetValue(msg.speakerNetId, out NetworkIdentity speaker) || speaker == null) return;
        if (speaker.isLocalPlayer) return;

        ProximityChatSettings settings = Settings;
        if (settings != null && !settings.enabled) return;

        if (!playbacks.TryGetValue(msg.speakerNetId, out VoicePlayback playback) || playback == null)
        {
            playback = VoicePlayback.Create(speaker);
            playbacks[msg.speakerNetId] = playback;
        }

        int count = VoiceCodec.Decode(msg.payload, decodeBuffer);
        if (count > 0) playback.Push(decodeBuffer, count);
    }
}
