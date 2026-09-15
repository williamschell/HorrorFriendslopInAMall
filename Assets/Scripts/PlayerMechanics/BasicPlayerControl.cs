using UnityEngine;
using Mirror;

public class BasicPlayerControl : NetworkBehaviour
{
    CharacterController controller;
    GameObject camera;
    GameObject characterModel;

    public float cameraSensitivity = 5.0f;
    public float movementSpeed = 7f;
    public float sprintSpeed = 9f;

    private bool isPaused = false;

    float yRot;
    float xRot;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        controller = GetComponent<CharacterController>();
        camera = transform.GetChild(0).gameObject;
        characterModel = transform.GetChild(1).gameObject;

        if (!isLocalPlayer) camera.SetActive(false);
    }

    // Update is called once per frame
    void Update()
    {
        if (!isLocalPlayer) return;
        
        // Make character model invisible for local player
        characterModel.SetActive(false);

        // Lock mouse when clicked inside the screen and not paused
        if (Input.GetMouseButton(0) && isPaused == false)
        {
            Cursor.lockState = CursorLockMode.Locked;
        }

        // Unlock Mouse when Escape pressed
        if (Input.GetKey(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            isPaused = true;
        }

        if (!isPaused)
        {
            // Cam movement
            float mouseX = Input.GetAxisRaw("Mouse X");
            float mouseY = Input.GetAxisRaw("Mouse Y");
            xRot += mouseX * cameraSensitivity;
            yRot += -mouseY * cameraSensitivity;
            yRot = Mathf.Clamp(yRot, -60f, 90f);

            transform.eulerAngles = new Vector3(0f, xRot, 0f);
            camera.transform.eulerAngles = new Vector3(yRot, xRot, 0f);


            // Recording Alien

            if (Input.GetMouseButton(1))
            {
            CmdAlienRecorded();
            }
            if (Input.GetMouseButtonUp(1))
            // don't delete this super important trust me bro <------------
            {
            CmdStopRecording();
            }

            // Player movement
            float horizontal = Input.GetAxis("Horizontal");
            float vertical = Input.GetAxis("Vertical");

            // Forward input
            Vector3 forwardInput = vertical * transform.forward;
            Vector3 rightInput = horizontal * transform.right;

            Vector3 direction = forwardInput + rightInput;

            // Sprint if shift held down
            if (Input.GetKey(KeyCode.LeftShift))
            {
                controller.Move(direction.normalized * sprintSpeed * Time.deltaTime);
            }
            else
            {
                controller.Move(direction.normalized * movementSpeed * Time.deltaTime);
            }

            //transform.Translate(direction.normalized * movementSpeed * Time.deltaTime, Space.World);
            
        }
        
    }

    [Command]
    void CmdAlienRecorded()
    {
        RaycastHit hit;
        if (Physics.Raycast(camera.transform.position, camera.transform.forward, out hit, 50f))
        {
            if (hit.transform.tag == "Alien")
            {
                hit.transform.GetComponent<Alien>().isBeingRecorded = true;
            }
        }
        else
        {
            GameObject.FindGameObjectWithTag("Alien").transform.GetComponent<Alien>().isBeingRecorded = false;
        }
    }


    // needed to add this function, since isBeingRecorded never gets set false if right click never happens...
    [Command]
    void CmdStopRecording()
    {
       GameObject alien = GameObject.FindGameObjectWithTag("Alien");
       if (alien != null)
           alien.GetComponent<Alien>().isBeingRecorded = false;
    }
}
