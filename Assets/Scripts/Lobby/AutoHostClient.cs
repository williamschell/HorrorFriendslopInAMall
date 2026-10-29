using Mirror;
using TMPro;
using UnityEngine;

namespace MirrorBasics
{
    public class AutoHostClient : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] TMP_Text statusText;

        [Header("local testing check both for local trust bro")]
        [SerializeField] bool triggerLocalHost;
        [SerializeField] bool triggerLocalJoin;

        Transport kcpTransport;
        Transport steamTransport;

        void Start()
        {
            foreach (Transport t in NetworkManager.singleton.GetComponents<Transport>())
            {
                if (t is kcp2k.KcpTransport) kcpTransport = t;
                else steamTransport = t;
            }
        }

        public void HostGame()
        {
            if (triggerLocalHost)
            {
                HostLocal();
                return;
            }

            if (!UseTransport(steamTransport, "steam")) return;
            SteamLobby.Instance.HostGame();
        }

        public void JoinGame()
        {
            if (triggerLocalJoin)
            {
                JoinLocal();
                return;
            }

            if (!UseTransport(steamTransport, "steam")) return;
            SteamLobby.Instance.JoinFirstLobby(SetStatus);
        }

        public void HostLocal()
        {
            if (!UseTransport(kcpTransport, "KCP")) return;
            SetStatus("hosting local server or somethin...");
            NetworkManager.singleton.StartHost();
        }

        public void JoinLocal()
        {
            if (!UseTransport(kcpTransport, "KCP")) return;
            SetStatus("connecting to localhost...");
            NetworkManager.singleton.networkAddress = "localhost";
            NetworkManager.singleton.StartClient();
        }

        bool UseTransport(Transport transport, string label)
        {
            if (transport == null)
            {
                SetStatus($"no {label} transport on the NetworkManager....");
                return false;
            }

            NetworkManager.singleton.transport = transport;
            Transport.active = transport;
            return true;
        }

        void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }
    }
}