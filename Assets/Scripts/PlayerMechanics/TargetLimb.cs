// will need to be added to each limb:
using UnityEngine;

public class TargetLimb : MonoBehaviour
{
    [SerializeField] private string limbName = "Torso"; // "Head", "Torso", "LeftArm", etc.
    [SerializeField] private int pointValue = 50;

    public string LimbName => limbName;
    public int PointValue => pointValue;
}