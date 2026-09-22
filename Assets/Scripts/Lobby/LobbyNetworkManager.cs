using Mirror;
using UnityEngine.SceneManagement;

public class LobbyNetworkManager : NetworkManager
{
    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (SceneManager.GetActiveScene().name == "Lobby Screen") return;

        base.OnServerAddPlayer(conn);
    }
}