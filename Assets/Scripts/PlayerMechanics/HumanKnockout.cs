using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class HumanKnockout : NetworkBehaviour
{
    public static readonly List<HumanKnockout> All = new List<HumanKnockout>();

    [SyncVar(hook = nameof(OnKnockedOutChanged))]
    public bool isKnockedOut;

    [SyncVar] double wakeUpTime;

    [Header("knocked out like an mf")]
    public Behaviour[] disableWhileKnockedOut;

    [Header("body")]
    public Transform model;
    public Animator animator;

    public float SecondsLeft => isKnockedOut ? Mathf.Max(0f, (float)(wakeUpTime - NetworkTime.time)) : 0f;

    CharacterController controller;
    Rigidbody[] bones = new Rigidbody[0];
    Collider[] boneColliders = new Collider[0];
    Vector3[] bonePositions;
    Quaternion[] boneRotations;
    Vector3 modelPosition;
    Quaternion modelRotation;
    bool[] wasEnabled;

    bool HasRagdoll => bones.Length > 0;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (model == null) return;

        modelPosition = model.localPosition;
        modelRotation = model.localRotation;

        bones = model.GetComponentsInChildren<Rigidbody>(true);
        if (HasRagdoll) boneColliders = model.GetComponentsInChildren<Collider>(true);
        bonePositions = new Vector3[bones.Length];
        boneRotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            bonePositions[i] = bones[i].transform.localPosition;
            boneRotations[i] = bones[i].transform.localRotation;
        }

        SetRagdoll(false);
    }

    public override void OnStartServer() { All.Add(this); }
    public override void OnStopServer() { All.Remove(this); }


    [Server]
    public void KnockOut(float seconds)
    {
        if (isKnockedOut) return;
        wakeUpTime = NetworkTime.time + seconds;
        isKnockedOut = true;
    }

    void Update()
    {
        if (isServer && isKnockedOut && NetworkTime.time >= wakeUpTime)
            isKnockedOut = false;
    }


    void OnKnockedOutChanged(bool wasKnockedOut, bool nowKnockedOut)
    {
        if (nowKnockedOut) GoLimp();
        else GetUp();
    }

    void GoLimp()
    {
        wasEnabled = new bool[disableWhileKnockedOut.Length];
        for (int i = 0; i < disableWhileKnockedOut.Length; i++)
        {
            Behaviour script = disableWhileKnockedOut[i];
            if (script == null) continue;
            wasEnabled[i] = script.enabled;
            script.enabled = false;
        }

        if (controller != null) controller.enabled = false;
        if (animator != null) animator.enabled = false;

        if (HasRagdoll) SetRagdoll(true);
        else if (model != null) model.RotateAround(transform.position, transform.right, -90f);

        if (isLocalPlayer) Debug.Log("you got knocked out mf");
    }

    void GetUp()
    {
        if (HasRagdoll)
        {
            SetRagdoll(false);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].transform.localPosition = bonePositions[i];
                bones[i].transform.localRotation = boneRotations[i];
            }
        }

        if (model != null)
        {
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
        }

        if (animator != null) animator.enabled = true;
        if (controller != null) controller.enabled = true;

        if (wasEnabled != null)
            for (int i = 0; i < disableWhileKnockedOut.Length; i++)
                if (disableWhileKnockedOut[i] != null) disableWhileKnockedOut[i].enabled = wasEnabled[i];

        if (isLocalPlayer) Debug.Log("get up mf");
    }

    void SetRagdoll(bool limp)
    {
        foreach (Rigidbody bone in bones) bone.isKinematic = !limp;
        foreach (Collider col in boneColliders) col.enabled = limp;
    }
}