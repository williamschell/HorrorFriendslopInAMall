using System.Collections;
using UnityEngine;
using Mirror;


[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class BottleImpact : NetworkBehaviour
{
    private bool hasCollided = false;

    private Rigidbody rb;
    private Collider col;
    private AudioSource audioSource;

    [Header("Visual Swap Settings")]
    [Tooltip("BeerBottle")]
    [SerializeField] private GameObject unbrokenBottle;

    [Tooltip("Broken Bottle")]
    [SerializeField] private GameObject brokenBottle;

    [Header("Cleanup Settings")]
    [Tooltip("Time bottle lays broken")]
    [SerializeField] private float destroyDelay = 3f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
    }
    
    private void Start()
    {
        // Ensures unbroken bottle on spawn
        if (unbrokenBottle != null) unbrokenBottle.SetActive(true);
        if (brokenBottle != null) brokenBottle.SetActive(false);
    }

    private void OnCollisionEnter(Collision collision)
    {
        // process physics + collision on server
        if (!isServer) return;
        if (hasCollided) return;

        hasCollided = true;

        // stop movement on collision
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // disable collider on collision
        if (col != null)
        {
            col.enabled = false;
        }

        // tells clients to switch to broken bottle and play sound
        RpcHandleImpact();

        // the alien hears where it smashed
        NoiseAlerts.ServerAlert(transform.position, NoiseKind.BottleSmash);

        // start network clean up timer
        StartCoroutine(ServerCleanUpRoutine());
    }

    [ClientRpc]
    private void RpcHandleImpact()
    {
        // swap all visuals
        // if (unbrokenBottle != null) unbrokenBottle.SetActive(false);
        // if (brokenBottle != null) brokenBottle. SetActive(true);

        // // AudioSource
        // if (audioSource != null) audioSource.Play();
    }

    private IEnumerator ServerCleanUpRoutine()
    {
        // wait before destroying mess
        yield return new WaitForSeconds(destroyDelay);

        // destroy mess on server and de-spawn for players
        NetworkServer.Destroy(gameObject);
    }
}
