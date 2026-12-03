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
    
    // [SyncVar(hook = nameof(OnEquippedPhone))]
    [SyncVar(hook = nameof(RefreshPhoneUI))] private bool isEquipped = false;

    [Header("Recording Settings")]
    [SerializeField] private float maxScanDistance = 30f;
    [SerializeField] private float scanInterval = 1.0f;

    [SyncVar(hook = nameof(RefreshPhoneUI))] private bool isRecording = false;
    

    [Header("Target Score Configurations")]
    public List<PhoneTargetConfig> targetConfigs;


    [Header("Visuals")]
    [SerializeField] private Renderer[] renderersToHideLocally; // arm and body renderers
    [SerializeField] private Renderer phoneModelRenderer; // phone mesh renderer (visible to remote players)
    [SerializeField] private Animator characterAnimator; 
    [SerializeField] private string equipBoolName = "IsHoldingPhone";
    [SerializeField] private GameObject phoneScreenUINotRecording;
    [SerializeField] private GameObject phoneScreenUIRecording;

    private float scanTimer = 0f;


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

        // scanning while equipped and recording
        if(isEquipped && isRecording)
        {
            scanTimer += Time.deltaTime;
            if (scanTimer >= scanInterval)
            {
                scanTimer = 0f;
                PerformTargetScan();
            }
        }

        if (isEquipped && Input.GetKeyDown(KeyCode.LeftShift))
        {
            CmdTogglePhone();
        }
    }

    [Command]
    void CmdTogglePhone()
    {
        isEquipped = !isEquipped;

        if (isEquipped)
        {
            Debug.Log("Phone Active! Ready to record video.");
        }
        else
        {
            isRecording = false; // Auto-stop recording if put away
            Debug.Log("Phone put away. Recording stopped.");
        }

        UpdatePhoneVisuals(isEquipped);
    }

    [Command]
    void CmdToggleRecording()
    {
        isRecording = !isRecording;
        Debug.Log($"[SERVER] Phone recording state toggled: {isRecording}");
    }

    void RefreshPhoneUI(bool oldValue, bool newValue)
    {
        if (!isLocalPlayer) return;

        if (phoneScreenUIRecording != null)
            phoneScreenUIRecording.SetActive(isEquipped && isRecording);

        if (phoneScreenUINotRecording != null)
            phoneScreenUINotRecording.SetActive(isEquipped && !isRecording);
    }


    private void PerformTargetScan()
    {
        // Shoot an invisible laser straight down the center of your screen
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        // half the size of the box collider for the raycast, to avoid hitting the player themselves
        Vector3 halfExtents = new Vector3(0.1f, 0.1f, 0.1f);

        if (Physics.BoxCast(ray.origin, halfExtents, ray.direction, out hit, playerCamera.transform.rotation, maxScanDistance))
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

    private void UpdatePhoneVisuals(bool equipped)
    {
        if (isLocalPlayer)
        {
            // 1. LOCAL PLAYER: Hide arms/body when holding the phone so they don't clip
            foreach (var rend in renderersToHideLocally)
            {
                if (rend != null) rend.enabled = !equipped;
            }
        }
        else
        {
            // 2. REMOTE PLAYERS: Show or hide the physical phone mesh for everyone else
            if (phoneModelRenderer != null)
            {
                phoneModelRenderer.enabled = equipped;
            }
        }

        // 3. Handle Character Animation State for everyone
        if (characterAnimator != null)
        {
            characterAnimator.SetBool(equipBoolName, equipped);
        }

        // 4. Handle Local Phone Screen UI (if you have one)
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