using UnityEngine;
using UnityEngine.UI;
using Mirror;
public class GlobalUI : NetworkBehaviour
{
    public GameplayManager gameplayManager;
    public Image progressBar;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }


    
    void Update()
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm != null) { return; }

        if (progressBar != null)
        {
            progressBar.fillAmount = gm.proofMeter / gm.proofToWin;
        }
    }
}
