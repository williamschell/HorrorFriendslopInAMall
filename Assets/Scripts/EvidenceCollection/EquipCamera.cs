using Mirror;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[System.Serializable]
public struct TargetScoreConfig
    {
        [Tooltip("Target object")]
        public string targetName;

        [Tooltip("Value of object")]
        public float proofAmountValue;
    }

[RequireComponent(typeof(HumanKnockout))]
public class EquipCamera : NetworkBehaviour
{
    [Header("Camera Settings")]
    [SerializeField] public Camera playerCamera;
    [SerializeField] private GameObject polaroidUIOverlay;
    [SerializeField] private float defaultFOV = 60f;
    [SerializeField] private float zoomedFOV = 30f;


    [SyncVar(hook = nameof(OnEquipChanged))]
    private bool isEquipped = false;

    [Header("Scanner Settings")]
    [SerializeField] public float maxScanDistance = 30f;
    [SerializeField] public float photoCooldown = 1.0f;
    [SerializeField] private float nextPhotoTime = 1.5f;

    [Header("Local Hiding (Arms & Equipment)")]
    [SerializeField] private Renderer[] renderersToHideLocally; // Drag arm meshes, body meshes
    [SerializeField] private Renderer cameraModelRenderer;      // Drag the camera mesh renderer here (visible to remote players)

    [Header("Animation")]
    [SerializeField] private Animator characterAnimator; 
    [SerializeField] private string equipBoolName = "IsHoldingCamera";

    [Header("Flash")]
    [SerializeField] private GameObject flashEffect; //point light on camera
    [SerializeField] private GameObject flashUI; // flash UI 
    [SerializeField] private float flashDuration = 0.1f; 

    [Header("Target Score Configurations")]
    [Tooltip("Target Prefab")]
        public List<TargetScoreConfig> targetConfigs;

    void Start()
    {
        // cameraModel.SetActive(false);
    }

    public override void OnStartLocalPlayer()
{
    base.OnStartLocalPlayer();

    // Ensure local UI elements start completely hidden when you spawn
    if (polaroidUIOverlay != null)
    {
        polaroidUIOverlay.SetActive(false);
    }
}

    private void Awake()
    {
        UpdateVisuals(false);
    }


    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleCamera();
            Debug.Log("Camera toggle");
        }

        // Click Left Mouse Button to take a photo (ONLY if equipped and off cooldown)
        if (isEquipped && Input.GetMouseButtonDown(0))
        {
            if (Time.time >= nextPhotoTime)
            {
                nextPhotoTime = Time.time + photoCooldown;
                PerformTargetScan();
                CmdTriggerFlash();
            }
        }

            if (isEquipped && Input.GetKeyDown(KeyCode.LeftShift))
        {
            CmdToggleCamera();
        }
    }

    [Command]
    void CmdToggleCamera()
    {
        isEquipped = !isEquipped;
        OnEquipChanged(!isEquipped, isEquipped);
    }

    void OnEquipChanged(bool oldState, bool newState)
    {
        // cameraModel.SetActive(newState);

        if (isLocalPlayer)
        {
            // playerCamera.enabled = newState;

            if (newState)
            {
                Debug.Log("Viewfinder Active! Ready to take a picture.");
            }

            else
            {
                Debug.Log ("Camera away");
            }
        }

        if (isLocalPlayer && playerCamera != null)
        {
            playerCamera.fieldOfView = newState ? zoomedFOV : defaultFOV;
            Debug.Log(newState ? "Viewfinder Active! Ready to take a picture." : "Camera away");
        }

        UpdateVisuals(newState);
    }

    // Raycast Track and score system
    private void PerformTargetScan()
    {
        // Shoot an invisible laser straight down the center of your screen
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));

        // half the size of the box collider for the raycast, to avoid hitting the player themselves
        Vector3 halfExtents = new Vector3(0.1f, 0.1f, 0.1f);
        
        if (Physics.BoxCast(ray.origin, halfExtents, ray.direction, out RaycastHit hit, playerCamera.transform.rotation, maxScanDistance))
        {
            string hitObjectName = hit.collider.gameObject.name;
            Debug.Log($"[CLIENT] Scanner hit target: {hitObjectName}");

            // pass the string name up to the server authority method
            CmdAddScore(hitObjectName);
        }
        else
        {
            Debug.Log("[CLIENT] Scan missed! No target in sight.");
        }               
    }

    private void UpdateVisuals(bool equipped)
    {
        // animation visibility
        if (isLocalPlayer)
        {
            // Local player perspective
            foreach (var rend in renderersToHideLocally)
            {
                if (rend != null) rend.enabled = !equipped;
            }
        }    
        else
        {
            // other players' view
            if (cameraModelRenderer != null)
            {
                characterAnimator.SetBool(equipBoolName, equipped);
            }
        }
        

        // Animation and UI viewfinder Overlay visualization
        if (characterAnimator != null)
        {
            characterAnimator.SetBool(equipBoolName, equipped);
        }
        if (isLocalPlayer && polaroidUIOverlay != null)
        {
            polaroidUIOverlay.SetActive(equipped);
        }
    }

    [Command]
    private void CmdTriggerFlash()
    {
        RpcDoFlash();

        // the shutter + flash is loud: the alien hears where the photo was taken
        NoiseAlerts.ServerAlert(transform.position, NoiseKind.PhotoFlash);
    }

    [ClientRpc]
    private void RpcDoFlash()
    {
        StartCoroutine(QuickFlash());
    }

    private IEnumerator QuickFlash()
    {
        // World flash
        if (flashEffect != null)
        {
            flashEffect.SetActive(true);
        } 

        // UI Flash on
        if (isLocalPlayer && flashUI != null)
        {
            flashUI.SetActive(true);
        }

        // flash duration
        yield return new WaitForSeconds(0.1f);

        // world flash off
        if (flashEffect != null)
        {
            flashEffect.SetActive(false);
        }

        // UI flash off
        if (isLocalPlayer && flashUI != null)
        {
            flashUI.SetActive(false);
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
            GameplayManager gameManager = FindAnyObjectByType<GameplayManager>();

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
