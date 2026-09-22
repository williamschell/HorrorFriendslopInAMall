using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LobbyUI : MonoBehaviour
{
    [Header("Dave, Investigator, Alien, Influencer, Security Guard")]
    [SerializeField] Button[] characterButtons;

    [Header("player list")]
    [SerializeField] TMP_Text[] playerSlots;

    [Header("other UI")]
    [SerializeField] Button deselectButton;
    [SerializeField] Button startGameButton;
    [SerializeField] TMP_Text statusText;

    [Header("button colors")]
    [SerializeField] Color freeColor = Color.white;
    [SerializeField] Color mineColor = new Color(0.45f, 0.9f, 0.45f);
    [SerializeField] Color takenColor = new Color(0.9f, 0.45f, 0.45f);

    void Start()
    {
        for (int i = 0; i < characterButtons.Length; i++)
        {
            int index = i;
            characterButtons[i].onClick.AddListener(() => { if (Me() != null) Me().CmdSelectCharacter(index); });
        }

        deselectButton.onClick.AddListener(() => { if (Me() != null) Me().CmdDeselect(); });
        startGameButton.onClick.AddListener(() => { if (Me() != null) Me().CmdStartGame(); });

        startGameButton.gameObject.SetActive(NetworkServer.active);
    }

    LobbyPlayer Me()
    {
        if (NetworkClient.localPlayer == null) return null;
        return NetworkClient.localPlayer.GetComponent<LobbyPlayer>();
    }

    void Update()
    {
        LobbyPlayer.All.RemoveAll(p => p == null);
        LobbyPlayer me = Me();

        for (int i = 0; i < characterButtons.Length; i++)
        {
            LobbyPlayer owner = LobbyPlayer.FindOwnerOf(i);
            string label = LobbyPlayer.CharacterNames[i];

            if (owner == null)
            {
                label += "\n<size=70%>available</size>";
                characterButtons[i].image.color = freeColor;
                characterButtons[i].interactable = true;
            }
            else if (owner == me)
            {
                label += "\n<size=70%>you</size>";
                characterButtons[i].image.color = mineColor;
                characterButtons[i].interactable = false;
            }
            else
            {
                label += $"\n<size=70%>player {owner.playerNumber}</size>";
                characterButtons[i].image.color = takenColor;
                characterButtons[i].interactable = false;
            }

            characterButtons[i].GetComponentInChildren<TMP_Text>().text = label;
        }

        List<LobbyPlayer> players = new List<LobbyPlayer>(LobbyPlayer.All);
        players.Sort((a, b) => a.playerNumber.CompareTo(b.playerNumber));

        for (int s = 0; s < playerSlots.Length; s++)
        {
            if (s < players.Count)
            {
                LobbyPlayer p = players[s];
                string name = $"Player {p.playerNumber}";
                if (p.isHostPlayer) name += " (Host)";
                if (p == me) name += " (You)";
                string pick = p.HasCharacter ? LobbyPlayer.CharacterNames[p.selectedCharacter] : "choosing...";
                playerSlots[s].text = $"{name}: {pick}";
            }
            else
            {
                playerSlots[s].text = "empty";
            }
        }

        deselectButton.interactable = me != null && me.HasCharacter;

        bool allPicked = LobbyPlayer.EveryoneHasPicked();
        startGameButton.interactable = allPicked;

        if (statusText != null)
        {
            if (NetworkServer.active)
                statusText.text = allPicked ? "START GAME MF" : "pick characters mfs";
            else
                statusText.text = "host needs to start this mf";
        }
    }
}