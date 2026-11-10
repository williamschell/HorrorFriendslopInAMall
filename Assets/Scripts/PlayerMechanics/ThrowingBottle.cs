using UnityEngine;
using Mirror;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkIdentity))]

public class ThrowingBottle : NetworkBehaviour
{
  private Rigidbody rb;

  void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        // If this client is NOT the server, let NetworkTransform handle movement
        // and disable local physics calculations to prevent jitter.
        if (!isServer)
        {
            if (rb !=null)
            {
                rb.isKinematic = true;
            }
        }
    }
}
