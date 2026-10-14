using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GlobalUI : MonoBehaviour
{
    public Image progressBar;
    [Tooltip("optional")] public TMP_Text timerText;
    [Tooltip("optional")] public TMP_Text humansLeftText;

    [Header("win screen")]
    public GameObject winPanel;
    public TMP_Text winTitleText;
    public TMP_Text winDetailText;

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

        if (winPanel != null) winPanel.SetActive(gm.roundOver);

        if (gm.roundOver)
        {
            if (winTitleText != null)
                winTitleText.text = gm.humansWon ? "HUMANS WIN RAHHH" : "ALIEN WINS meh....";

            if (winDetailText != null)
            {
                string reason = gm.humansWon ? "alien GOT MF recorded" : "every human got knocked tf out";
                winDetailText.text = $"{reason}\nreturning to lobby... in.... {Mathf.CeilToInt(gm.SecondsUntilLobby)}...";
            }
        }
    }
}
