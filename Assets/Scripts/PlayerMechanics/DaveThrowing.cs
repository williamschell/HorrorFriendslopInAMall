using UnityEngine;
using Mirror;
using System.Runtime.InteropServices;



public class DaveThrowing : NetworkBehaviour
{
    [Header("Throw Settings")]
    [Tooltip("networked prefab of throwable object")]
    [SerializeField] private GameObject beerBottle;

    [Tooltip("Beer bottle spawn point")]
    [SerializeField] private Transform throwPoint;

    [Tooltip("Throw speed/force")]
    [SerializeField] private float throwForce = 7f;

    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (throwPoint == null) return;

            CmdThrowBeerBottle(throwPoint.position, throwPoint.rotation);
        }
    }

    [Command]
    void CmdThrowBeerBottle(Vector3 spawnPos, Quaternion spawnRot)
    {
        if(beerBottle == null) return;

        // Instantiate the beer bottle prefab on the server
        GameObject spawnOBJ = Instantiate(beerBottle, spawnPos, spawnRot);

        // Apply physics force
        if (spawnOBJ.TryGetComponent(out Rigidbody rb))
        {
            // Combine forward direction with an upward vector
            Vector3 tossDirection = (spawnRot * Vector3.forward + Vector3.up * 0.25f).normalized;

            // 2. Apply impulse force 
            rb.AddForce(tossDirection * throwForce, ForceMode.Impulse);

            // slight random spin so the bottle tumbles naturally through the air
            Vector3 randomSpin = new Vector3(Random.Range(-5f, 5f), Random.Range(-5f, 5f), Random.Range(-5f, 5f)) * 10f;
            rb.AddTorque(randomSpin, ForceMode.Impulse);
        }

        // Spawn across network and assign ownership to Dave
        NetworkServer.Spawn(spawnOBJ, connectionToClient);
    }
}
