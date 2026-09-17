using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    public Canvas hostjoin;

    public Button playButton;

    void Start()
    {
        playButton.onClick.AddListener(PlayButtonClicked);
    }


    public void PlayButtonClicked()
    {
        transform.gameObject.SetActive(false);
        hostjoin.transform.gameObject.SetActive(true);
    }
}
