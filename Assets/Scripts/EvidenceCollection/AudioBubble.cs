using System.Collections.Generic;
using UnityEngine;
using Mirror;

[System.Serializable]
public struct AudioBubbleConfig
{
    [Tooltip("Target object or sound source identifier")]
    public string targetName;

    [Tooltip("Value of object per scan tick while listening")]
    public float proofAmountValue;
}

public class AudioBubble : NetworkBehaviour
{
   [Header("Settings")]
    [SerializeField] private float detectionRadius = 15f;
    [SerializeField] private float scanInterval = 1.0f;

    [Header("Audio Score Configurations")]
    [SerializeField] private List<AudioBubbleConfig> targetConfigs;

    [SyncVar] private bool isEquipped = false;
    [SyncVar] private bool isListening = false;

    private float scanTimer = 0f;

    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleAudioScanner();
            Debug.Log("Audio scanner toggle");
        }

        // Click Left Mouse Button to record (ONLY if equipped and off cooldown)
        if (isEquipped && Input.GetMouseButtonDown(0))
        {
            CmdToggleListening();
        }

        // scanning while equipped and listening
        if(isEquipped && isListening)
        {
            scanTimer += Time.deltaTime;
            if (scanTimer >= scanInterval)
            {
                scanTimer = 0f;
                PerformProximityAudioScan();
            }
        }
    }

    [Command]
    void CmdToggleAudioScanner()
    {
        isEquipped = !isEquipped;
        if (!isEquipped)
        {
            isListening = false; // Auto-stop listening if put away
            Debug.Log("[SERVER] Audio scanner put away. Listening stopped.");
        }
        else
        {
            Debug.Log("[SERVER] Audio scanner active! Ready to listen.");
        }
    }

    [Command]
    void CmdToggleListening()
    {
        isListening = !isListening;
        scanTimer = 0f; // Reset scan timer when toggling listening

        if (isListening)
        {
            Debug.Log("[SERVER] Audio scanner listening started!");
        }
        else
        {
            Debug.Log("[SERVER] Audio scanner listening stopped.");    
        }
    }

    void PerformProximityAudioScan()
    {
        Collider[]hits = Physics.OverlapSphere(transform.position, detectionRadius);
        bool foundActiveAudio = false;

        foreach (var hit in hits)
        {
            AudioSource audioSource = hit.GetComponentInChildren<AudioSource>();

            if (audioSource != null && audioSource.isPlaying)
            {
                string hitName = hit.gameObject.name;
                Debug.Log($"[CLIENT] Detected active audio source: '{hitName}'. Sending to server for validation.");

                // pass the string name up to the server authority method
                CmdAddScore(hitName);

                foundActiveAudio = true; 
            }
        }

        if (!foundActiveAudio)
        {
            Debug.Log("[CLIENT] Audio scan: No active audio sources in range.");
        }
    }

    [Command]
    private void CmdAddScore(string hitObjectName)
    {
        float proofAmountToGive = 0f;
        bool isValidTargetFound = false;

        // Loop through inspector-created list to check for a matching target name on the server
        foreach (var config in targetConfigs)
        {
            if (config.targetName != null)
            {
                if (hitObjectName.Contains(config.targetName))
                {
                    proofAmountToGive = config.proofAmountValue;
                    isValidTargetFound = true;
                    break; // Exit loop at end of match
                }
            }
        }

        if (isValidTargetFound)
        {    
            GameplayManager gameManager = Object.FindAnyObjectByType<GameplayManager>();

            if (gameManager != null)
            {
                gameManager.AddProof(proofAmountToGive);
                Debug.Log($"[SERVER] Valid target matched: '{hitObjectName}'. Added {proofAmountToGive} proof!");
            }
            else
            {
                Debug.LogError("[SERVER] Could not find GameplayManager script in the scene! Ensure it is attached to an object.");
            }
        }
        else
        {
            Debug.Log($"[SERVER] Audio target name '{hitObjectName}' did not match any config entries. 0 points awarded.");
        }
    }
}
