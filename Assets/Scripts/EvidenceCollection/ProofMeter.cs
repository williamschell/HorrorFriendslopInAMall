using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mirror;


public class ProofMeter : MonoBehaviour
{
    [Header("Proof Meter References")]
    [SerializeField] private Slider proofSlider;
    [SerializeField] private TextMeshProUGUI proofText;

    private GameplayManager gameManager;

    void Start()
    {
        if (proofSlider !=null)
        {
            proofSlider.minValue = 0f;
        }
    }

    void Update()
    {
        // search for  GameplayManager if spawns after scene
        if (gameManager == null)
        {
            gameManager = Object.FindAnyObjectByType<GameplayManager>();
            return;
        }

        // read public variables from gameplaymanager
        if (proofSlider != null)
        {
            proofSlider.maxValue = gameManager.proofToWin;
            proofSlider.value = gameManager.proofMeter;
        }

        if (proofText != null)
        {
            proofText.SetText("{0} / {1}", gameManager.proofMeter, gameManager.proofToWin);
        }
    }
}
