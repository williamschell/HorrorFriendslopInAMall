using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GlobalUI : MonoBehaviour
{
    public Image progressBar;
    [Tooltip("optional")] public TMP_Text timerText;
    [Tooltip("optional")] public TMP_Text humansLeftText;

    [Header("win screen")]
    [Tooltip("old text win panel, kept hidden now that WinScreen replaces it")]
    public GameObject winPanel;
    public Texture alienWinImage;
    public Texture humansWinImage;
    public AudioClip alienWinMusic;
    public AudioClip humansWinMusic;
    [Range(0f, 1f)] public float winMusicVolume = 0.5f;

    void Update()
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm == null)
        {
            if (winPanel != null) winPanel.SetActive(false);
            return;
        }

        if (progressBar != null)
            progressBar.fillAmount = gm.proofMeter / gm.proofToWin;

        if (timerText != null)
        {
            int seconds = Mathf.FloorToInt(gm.RoundTime);
            timerText.text = $"{seconds / 60}:{seconds % 60:00}";
        }

        if (humansLeftText != null)
            humansLeftText.text = $"humans standing: {gm.aliveHumans}";

        if (winPanel != null) winPanel.SetActive(false);

        if (gm.roundOver && !WinScreen.IsShowing)
            WinScreen.Show(gm.humansWon,
                gm.humansWon ? humansWinImage : alienWinImage,
                gm.humansWon ? humansWinMusic : alienWinMusic,
                winMusicVolume);
    }
}
