using Mirror;
using Mirror.Discovery;
using UnityEngine;

namespace MirrorBasics
{
    public class AutoHostClient : MonoBehaviour
    {

        [SerializeField] NetworkManager networkManager;
        [SerializeField] NetworkDiscovery networkDiscovery;

        bool joining;

        void Start()
        {
            networkDiscovery.OnServerFound.AddListener(OnServerFound);
        }

        // HOST BUTTON GETS HOOKED INTO HERE EVERYONE VVVVVV (probably future me...)
        public void HostGame()
        {
            networkDiscovery.StopDiscovery();
            networkManager.StartHost();
            networkDiscovery.AdvertiseServer();
        }

        // JOIN BUTTON GOES HERE
        public void JoinGame()
        {
            joining = true;
            networkDiscovery.StartDiscovery();
        }

        // for local testing :P
        public void JoinLocal()
        {
            networkManager.networkAddress = "localhost";
            networkManager.StartClient();
        }

        // server found?! this is for joining
        void OnServerFound(ServerResponse info)
        {
            if (!joining) return;
            joining = false;
            networkDiscovery.StopDiscovery();
            networkManager.StartClient(info.uri);
        }
    }
}