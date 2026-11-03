using Mirror;
using UnityEngine;
using System.Collections;
using UnityEngine.Networking; 


public class EquipCamera : NetworkBehaviour
{
[Header("Camera Settings")]
[SerializeField] public Camera playerCamera;
public RenderTexture renderTexture;
public string serverUr1l = "http://localhost:5000/upload";

[SyncVar(hook = nameof(OnEquipChanged))]
private bool isEquipped = false;

[Header("Lens Settings")]
[SerializeField] public float photoFov = 35f;
public float photoCooldown = 1.5f;

private float nextPhotoTime = 0f;

void Start()
    {
    // cameraModel.SetActive(false);
    }

    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleCamera();
            Debug.Log("Camera toggle");
        }

        if (isEquipped && Input.GetMouseButtonDown(0))
        {
            if (Time.time >= nextPhotoTime)
            {
                nextPhotoTime = Time.time + photoCooldown;

                // Trigger the capture workflow and give it a target name string
                StartCoroutine(CaptureSequence("Intended_Target"));
            }
        }
    }

    [Command]
    void CmdToggleCamera()
    {
        isEquipped = !isEquipped;
        // Note: In newer versions of Mirror, the Hook fires automatically on the host, 
        // but leaving your manual call safe here ensures it syncs across older versions.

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
    }

    // PHOTO TRANSMISSION PIPELINE
    private IEnumerator CaptureSequence(string targetName)
    {
        // Wait until the camera finishes drawing the current frame to the screen
        yield return new WaitForEndOfFrame();

        // Save original view properties
        float originalFOV = playerCamera.fieldOfView;

        playerCamera.fieldOfView = photoFov; // zoom in FOV
        playerCamera.targetTexture = renderTexture; // use canvas asset
        playerCamera.Render(); // render 1 frame

        // Pull the freshly rendered pixels straight out of GPU canvas memory
        RenderTexture.active = renderTexture;
        Texture2D snapshot = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGB24, false);
        snapshot.ReadPixels(new Rect(0,0, renderTexture.width, renderTexture.height), 0, 0);
        snapshot.Apply();

        // IMMEDIATELY restore the player camera so the monitor view doesn't break or glitch
        RenderTexture.active = null;
        playerCamera.targetTexture = null;
        playerCamera.fieldOfView = originalFOV;

        // Package into light compressed JPEG data and delete raw texture from laptop RAM
        byte[] imageBytes = snapshot.EncodeToJPG(75);
        Destroy(snapshot);

        // Dispatched directly to your class Python server manager outside Mirror channel
        WWWForm form = new WWWForm();
        form.AddBinaryData("photo", imageBytes, "target.jpg", "image/jpeg");
        form.AddField("targetName", targetName);

        using (UnityWebRequest www = UnityWebRequest.Post(serverUr1l, form))
        {
            yield return www.SendWebRequest();
            if (www.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"Snapshot of '{targetName}' successfull");
            }
            else
            {
                Debug.LogError($"Web request failed: {www.error}");
            }
        }
    }
}
