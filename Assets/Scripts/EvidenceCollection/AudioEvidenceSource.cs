using Unity.VisualScripting;
//using UnityEditor.PackageManager.UI;
using UnityEngine;

// Attach this component to all noise-making GameObjects

public class AudioEvidenceSource : MonoBehaviour
{
    public enum EvidenceType {TargetEntity, PlayerVoice, EnviromentNoise, Decoy}

    [Header("Evidence Classification")]
    [SerializeField] private EvidenceType type = EvidenceType.EnviromentNoise;
    [SerializeField] private  string soundSourceName = "Unkown Ambient Noise";
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private  float minimumAmplitudeThreshold = 0.03f;

    public EvidenceType Type => type;
    public string SoundSourceName => soundSourceName;
    public bool IsTarget => type == EvidenceType.TargetEntity;

    private float[] sampleBuffer = new float[128];

    public bool IsEmittingAudibleNoise(out float currentAmplitude)
    {
        currentAmplitude = 0f;
        if (audioSource == null || !audioSource.isPlaying) return false;

        audioSource.GetOutputData(sampleBuffer, 0);
        float maxVol = 0f;
        for (int i = 0; i < sampleBuffer.Length; i++)
        {
            float absVal = Mathf.Abs(sampleBuffer[i]);
            if (absVal > maxVol) maxVol = absVal;
        }

        currentAmplitude = maxVol;
        return currentAmplitude >= minimumAmplitudeThreshold;
    }

    // Helper for feed connection to waveform UI
    public void GetRawOutputData(float[] buffer)
    {
        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.GetOutputData(buffer,0);
        }
    }
}
