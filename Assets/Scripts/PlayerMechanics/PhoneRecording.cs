// using System.Collections.Generic;
// using UnityEngine;
// using Mirror;


// public class PhoneRecording : NetworkRecordingDevice
// {
//   [Header("video settings")]
//   [SerializeField] private Camera smartPhone;
//   [SerializeField] private float recordingFOV = 60f;
//   [SerializeField] private float requiredRecordTime = 2.0f;

//   private float currentTrackTime = 0f;
//   private uint currentTrackedNetId = 0;
//   private bool isRecordingHeld = false;

//   private void Start()
//   {
//     if (!isLocalPlayer) return;
//     if (smartPhone != null) smartPhone. fieldOfView = recordingFOV;
//   }

//   protected override void HandleDeviceAimInput(DeviceInputPhase phase)
//   {
  
//   }
//   protected override void HandleDeviceUseInput(DeviceInputPhase phase)
//   {
//     if (phase == DeviceInputPhase.Started || phase == DeviceInputPhase.Performed)
//     {
//       isRecordingHeld = true;
//     }
//     else if (phase == DeviceInputPhase.Canceled)
//     {
//       isRecordingHeld = false;
//       currentTrackTime= 0f;
//     }
//   }

//   private void Update()
//   {
//     if (!isLocalPlayer || !isRecordingHeld) return;

//     TrackVideoFrame();
//   }

//   private void TrackVideoFrame()
//   {
//     Collider[] targets = Physics.OverlapSphere(InteractionPoint.position, MaxRange, TargetLayer);

//     bool foundTargetThisFrame = false;

//     foreach (var target in targets)
//     {
//       if (target.gameObject == this.gameObject) continue;

//       Vector3 direction = (target.transform.position - InteractionPoint.position).normalized;
//       float angle = Vector3.Angle(InteractionPoint.forward, direction);

//       if (angle <= requiredRecordTime)
//       {
//         if (target.TryGetComponent(out NetworkIdentity targetIdentity))
//         {
//         SendCaptureToServer(targetIdentity, "Video");
//         currentTrackTime = 0f;
//         }
//       }

//       break;
//     } 
//     if(foundTargetThisFrame)
//     {
//     currentTrackTime = 0f;
//     }
//   }
// }

