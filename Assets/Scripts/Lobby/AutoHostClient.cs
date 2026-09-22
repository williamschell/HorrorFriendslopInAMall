using System.Collections;
using Mirror;
using Mirror.Discovery;
using TMPro;
using UnityEngine;

namespace MirrorBasics
{
    public class AutoHostClient : MonoBehaviour
    {

        [SerializeField] TMP_Text statusText;

        NetworkDiscovery discovery;
        bool searching;

        void Start()
        {
            discovery = NetworkManager.singleton.GetComponent<NetworkDiscovery>();
            discovery.OnServerFound.AddListener(OnServerFound);
        }

        void OnDestroy()
        {
            if (discovery != null) discovery.OnServerFound.RemoveListener(OnServerFound);
        }

        public void HostGame()
        {
            discovery.StopDiscovery();
            NetworkManager.singleton.StartHost();
            discovery.AdvertiseServer();
        }

        public void JoinGame()
        {
            if (searching) return;
            searching = true;
            SetStatus("looking for a lobby... or somethin..");
            discovery.StartDiscovery();
            StartCoroutine(SearchTimeout());
        }

        // for local testing....
        public void JoinLocal()
        {
            NetworkManager.singleton.networkAddress = "localhost";
            NetworkManager.singleton.StartClient();
        }

        void OnServerFound(ServerResponse info)
        {
            if (!searching) return;
            searching = false;
            discovery.StopDiscovery();
            SetStatus("JOINING IT WORKED HOLY SHIZ...");
            NetworkManager.singleton.StartClient(info.uri);
        }

        IEnumerator SearchTimeout()
        {
            yield return new WaitForSeconds(10f);
            if (searching)
            {
                searching = false;
                discovery.StopDiscovery();
                SetStatus("no lobbies found....");
            }
        }

        void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }
    }
}