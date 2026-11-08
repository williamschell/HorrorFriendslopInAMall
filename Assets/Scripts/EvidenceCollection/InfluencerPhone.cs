using Mirror;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[System.Serializable]
public struct PhoneTargetConfig
    {
        [Tooltip("Target object")]
        public string targetName;

        [Tooltip("Value of object per scan tick while recording")]
        public float proofAmountValue;
    }

public class InfluencerPhone : NetworkBehaviour
{
    [Header("Phone Settings")]
    [SerializeField] public Camera playerCamera;
    
    [SyncVar(hook = nameof(OnEquippedPhone))]
    private bool isEquipped = false;

    [Header("Recording Settings")]
    [SerializeField] private float maxScanDistance = 30f;
    [SerializeField] private float scanInterval = 1.0f;

    private bool isRecording = false;
    private Coroutine recordingCoroutine;

    [Header("Target Score Configurations")]
    public List<PhoneTargetConfig> targetConfigs;


    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdTogglePhone();
            Debug.Log("Phone toggle");
        }

        // Click Left Mouse Button to record (ONLY if equipped and off cooldown)
        if (isEquipped && Input.GetMouseButtonDown(0))
        {
            CmdToggleRecording();
        }
    }

    [Command]
    void CmdTogglePhone()
    {
        isEquipped = !isEquipped;
        
        if (!isEquipped && isRecording)
        {
            isRecording = false;
        }

        OnEquippedPhone(!isEquipped, isEquipped);
    }

    [Command]
    void CmdToggleRecording()
    {
        isRecording = !isRecording;
        Debug.Log($"[SERVER] Phone recording state toggled: {isRecording}");
    }

    void OnEquippedPhone(bool oldState, bool newState)
    {
        // phoneModel.SetActive(newState);

        if (isLocalPlayer)
        {
            // playerCamera.enabled = newState;

            if (newState)
            {
            Debug.Log("Phone Active! Ready to record video.");            }

            else
            {
            Debug.Log("Phone put away. Recording stopped.");            }
        }
    }

    void OnRecordingChanged(bool oldState, bool newState)
    {
        if (newState)
        {
            if (isLocalPlayer)
            {
                recordingCoroutine = StartCoroutine(VideoRecordingLoop());
            }
            Debug.Log("[CLIENT] Phone recording started! Red indicator ON.");
        }
        else
        {
            if (recordingCoroutine !=null)
            {
                StopCoroutine(recordingCoroutine);
                recordingCoroutine = null;
            }
            Debug.Log("[CLIENT] Phone recording stopped.");
        }
    }

    IEnumerator VideoRecordingLoop()
    {
        while (isRecording && isEquipped)
        {
            PerformTargetScan();
            yield return new WaitForSeconds(scanInterval);
        }
    }

    // Raycast Track and score system
    private void PerformTargetScan()
    {
        // Shoot an invisible laser straight down the center of your screen
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, maxScanDistance))
        {
            string hitObjectName = hit.collider.gameObject.name;
            Debug.Log($"[CLIENT] Phone scanner hit target: {hitObjectName}");

            // pass the string name up to the server authority method
            CmdAddScore(hitObjectName);
        }
        else
        {
            Debug.Log("[CLIENT] Phone scan missed! No target in sight."); 
        }               
    }

    // Server-side processing linked to gameplay manager
    [Command]
    private void CmdAddScore(string hitObjectName)
    {
        // cocooned players can still look around, so don't let them farm proof from in there
        HumanKnockout knockout = GetComponent<HumanKnockout>();
        if (knockout != null && knockout.IsIncapacitated) return;

        float proofAmountToGive = 0f;
        bool isValidTargetFound = false;

        // Loop through your inspector-created list to check for a matching target name
        foreach (var config in targetConfigs)
        {
            if (config.targetName !=null)
            {
                if (hitObjectName.Contains(config.targetName))
                {
                    proofAmountToGive = config.proofAmountValue;
                    isValidTargetFound = true;
                    break; // Exit loop at end of match
                }
            }
        }

        // Find Gamplay Manager in scene hierarchy
        if (isValidTargetFound)
        {    
            GameplayManager gameManager = Object.FindAnyObjectByType<GameplayManager>();

            if (gameManager != null)
            {
                // call function directly on server isntance
                gameManager.AddProof(proofAmountToGive);
                Debug.Log($"[SERVER] Valid target matched: {hitObjectName}. Added {proofAmountToGive} proof!");
            }
            else
            {
                Debug.LogError("[SERVER] Could not find GameplayManager script in the scene! Ensure it is attached to an object.");
            }
        }
        else
        {
            Debug.Log($"[SERVER] Raycast blocked by non-target object: '{hitObjectName}'. 0 points awarded.");
        }
    }
}
