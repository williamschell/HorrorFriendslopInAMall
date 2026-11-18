using UnityEngine;
using UnityEngine.InputSystem;

// all the proximity chat knobs. lives on the NetworkManager (Lobby Network Manager > Proximity Chat).
// everything here can be changed live in play mode and you'll hear it right away.
[System.Serializable]
public class ProximityChatSettings
{
    public enum TransmitMode { VoiceActivated, PushToTalk }

    [Header("Talking")]
    public bool enabled = true;
    public TransmitMode transmitMode = TransmitMode.VoiceActivated;
    [Tooltip("hold this to talk (Push To Talk mode only)")]
    public Key pushToTalkKey = Key.V;
    [Tooltip("leave empty for the default microphone")]
    public string microphoneDevice = "";
    [Tooltip("boost (or cut) your mic before it's sent")]
    [Range(0f, 5f)] public float micGain = 1.5f;
    [Tooltip("voice activated: how loud you have to be to start sending (0-1). raise it if background noise keeps you 'talking'")]
    [Range(0f, 0.2f)] public float voiceActivationLevel = 0.015f;
    [Tooltip("how loud counts as 'talking too loud' and pings the alien with a noise alert (0-1)")]
    [Range(0f, 1f)] public float loudVoiceAlertLevel = 0.18f;

    [Header("Hearing")]
    [Tooltip("closer than this you hear someone at full volume (meters)")]
    public float fullVolumeDistance = 2f;

    // how far each side carries and how it SOUNDS to everyone else. edit the values in Human() / Alien() below.
    // deliberately NOT saved in the scene: scene copies (especially Multiplayer Play Mode clones) kept
    // holding on to old values, so changes here never reached them. code values always win now.
    [System.NonSerialized] public VoiceEffects humanVoice = VoiceEffects.Human();
    [System.NonSerialized] public VoiceEffects alienVoice = VoiceEffects.Alien();
}

// a distortion profile. all of these stack together
[System.Serializable]
public class VoiceEffects
{
    [Tooltip("overall loudness")]
    [Range(0f, 3f)] public float volume = 1f;
    [Tooltip("how far this voice carries (meters). goes through walls and fades out gradually, practically silent by this distance")]
    public float hearingDistance = 30f;
    [Tooltip("echo around the building. 0 = none, 1 = huge. the louder they talk, the more of it you hear")]
    [Range(0f, 1f)] public float reverb = 0f;
    [Tooltip("crunchy overdrive distortion. 0 = clean, 1 = completely blown out")]
    [Range(0f, 1f)] public float distortion = 0f;
    [Tooltip("extra overdrive on top of the distortion: boosts the voice into hard clipping. 1 = off, 10 = wrecked")]
    [Range(1f, 20f)] public float overdrive = 1f;
    [Tooltip("voice pitch without changing speed. 1 = normal, 0.6 = deep and demonic, 1.5 = chipmunk")]
    [Range(0.4f, 2f)] public float pitch = 1f;
    [Tooltip("lo-fi / robotic: lowers the bit depth and sample rate. 0 = clean, 1 = very crushed")]
    [Range(0f, 1f)] public float bitCrush = 0f;
    [Tooltip("radio static mixed in while they talk. 0 = none")]
    [Range(0f, 1f)] public float staticNoise = 0f;
    [Tooltip("cuts off high frequencies (muffled / through-a-wall). 22000 = off")]
    [Range(500f, 22000f)] public float lowPassCutoff = 22000f;
    [Tooltip("cuts off low frequencies (thin / walkie-talkie). 10 = off")]
    [Range(10f, 3000f)] public float highPassCutoff = 10f;

    public static VoiceEffects Human() => new VoiceEffects
    {
        volume = 1f, hearingDistance = 30f, reverb = 0.5f, distortion = 0.12f, bitCrush = 0f, staticNoise = 0.04f, lowPassCutoff = 9000f, highPassCutoff = 120f,
    };

    public static VoiceEffects Alien() => new VoiceEffects
    {
        volume = 0.04f, hearingDistance = 40f, reverb = 0.8f, distortion = 1f, overdrive = 10f, pitch = 0.6f, bitCrush = 0.35f, staticNoise = 0.15f, lowPassCutoff = 5000f, highPassCutoff = 250f,
    };
}
