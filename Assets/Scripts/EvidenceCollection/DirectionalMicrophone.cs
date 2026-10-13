// using System.Collections.Generic;
// using UnityEngine;
// using Mirror;
// using Unity.VisualScripting;

// // handles cone scanning, prox calc, line-of-sight raycasting, UI waveform feeding and report to NetworkRecordingDevice

// public class DirectionalMicrophone : NetworkRecordingDevice
// {
//     [Header("Microphone Scan Cone")]
//     [SerializeField] private float pickupAngle = 35f;
//     [SerializeField] private float sendTickInterval = 0.5f;

//     [Header("UI Visualizer Hook")]
//     [SerializeField] private GameObject listeningUIOverlay;
//     [SerializeField] private AudioWaveformUI waveformDisplay;

//     // internal state variables
//     private bool isListening = false;
//     private bool isRecording = false;
//     private float tickTimer = 0f;

//     // prevent repeat reporting for same audio during one tick
//     private HashSet<string> reportedSoundSourcesThisTick = new HashSet<string>();

//     // buffer array used to collect raw PCM -  Pulse Code Modulation (raw, uncompressed audio data) - sampledata for UI rendering
//     private float[] liveBuffer = new float[256];

//     // aim input; toggle mic listening overlay
//     protected override void HandleDeviceAimInput(DeviceInputPhase phase)
//     {
//         if (phase == DeviceInputPhase.Started || phase == DeviceInputPhase.Performed)
//         {
//             if (listeningUIOverlay != null) listeningUIOverlay.SetActive(true);
//         }
//         else if (phase == DeviceInputPhase.Canceled)
//         {
//             isListening = false;
//             isRecording = false; //stop record if aim released
//             if (listeningUIOverlay != null) listeningUIOverlay.SetActive(true);
//         }
//     }

//     // processes use input; toggles active audio recording
//     protected override void HandleDeviceUseInput(DeviceInputPhase phase)
//     {
//         if (!isListening) return;

//         if (phase == DeviceInputPhase.Started)
//         {
//             isRecording = !isRecording;
//         }
//     }


//     // frame update loop. handles tick interval timing for local player recording
//     private void Update()
//     {
//         // only run scan processing on local player actively aiming & recording
//         if (!isLocalPlayer || !isListening) return;

//         if (isRecording)
//         {
//             tickTimer += Time.captureDeltaTime;
//             if
//         }
//     }
// }
