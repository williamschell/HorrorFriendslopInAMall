using UnityEngine;
using Mirror;

// Dave's audio recorder: while it's out and listening, any alien within range counts as recorded proof
public class AudioBubble : NetworkBehaviour
{
    [Header("Settings")]
    [SerializeField] private float detectionRadius = 15f;
    [SerializeField] private float scanInterval = 1.0f;

    [Tooltip("proof added each scan tick while an alien is in range")]
    [SerializeField] private float proofPerScan = 1f;

    [SyncVar] private bool isEquipped = false;
    [SyncVar] private bool isListening = false;

    private float scanTimer = 0f;
    private HumanKnockout knockout;

    void Awake()
    {
        knockout = GetComponent<HumanKnockout>();
    }

    void Update()
    {
        if (isLocalPlayer) LocalInput();
        if (isServer) ServerScan();
    }

    void LocalInput()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleAudioScanner();
        }

        if (isEquipped && Input.GetMouseButtonDown(0))
        {
            CmdToggleListening();
        }

        if (isEquipped && Input.GetKeyDown(KeyCode.LeftShift))
        {
            CmdToggleAudioScanner();
        }
    }

    [Command]
    void CmdToggleAudioScanner()
    {
        isEquipped = !isEquipped;
        if (!isEquipped) isListening = false; // auto-stop listening if put away
        Debug.Log(isEquipped ? "[SERVER] Audio scanner out." : "[SERVER] Audio scanner put away.");
    }

    [Command]
    void CmdToggleListening()
    {
        isListening = !isListening;
        scanTimer = 0f;
        Debug.Log(isListening ? "[SERVER] Audio scanner listening." : "[SERVER] Audio scanner stopped.");
    }

    // the server does the range check itself, so clients can't fake proof
    [Server]
    void ServerScan()
    {
        if (!isEquipped || !isListening) return;
        if (knockout != null && knockout.IsIncapacitated) return;

        scanTimer += Time.deltaTime;
        if (scanTimer < scanInterval) return;
        scanTimer = 0f;

        if (!AlienInRange()) return;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null)
        {
            gm.AddProof(proofPerScan);
            Debug.Log($"[SERVER] Audio bubble picked up the alien. +{proofPerScan} proof");
        }
    }

    bool AlienInRange()
    {
        float rangeSqr = detectionRadius * detectionRadius;
        foreach (Alien alien in FindObjectsByType<Alien>(FindObjectsSortMode.None))
        {
            if ((alien.transform.position - transform.position).sqrMagnitude <= rangeSqr) return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
