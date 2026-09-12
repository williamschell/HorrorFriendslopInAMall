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
        if (!isServer) return;
        RpcUpdateProgressBar();
    }

    [ClientRpc]
    void RpcUpdateProgressBar()
    {
        progressBar.fillAmount = gameplayManager.score / 10f;
    }
}
