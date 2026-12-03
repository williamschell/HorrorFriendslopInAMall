using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

// loops the lobby song (LobbyNetworkManager > Lobby Music) whenever the lobby scene is open.
// fades out when the role intro starts (it has its own song) or the scene changes, and back in when you return.
// creates itself on startup and survives scene loads, so nothing needs setting up in a scene.
public class LobbyMusic : MonoBehaviour
{
    const float FadeSeconds = 1.5f;

    AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject root = new GameObject("LobbyMusic");
        DontDestroyOnLoad(root);
        root.AddComponent<LobbyMusic>();
    }

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // same for everyone, not from a spot in the world
        source.ignoreListenerPause = true;
        source.volume = 0f;
    }

    void Update()
    {
        LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
        AudioClip clip = manager != null ? manager.lobbyMusic : null;

        bool inLobby = manager != null
                       && SceneManager.GetActiveScene().name == manager.lobbySceneName
                       && !RoleIntroScreen.IsShowing;
        bool wanted = inLobby && clip != null;
        float targetVolume = wanted ? manager.lobbyMusicVolume : 0f;

        if (wanted && (!source.isPlaying || source.clip != clip))
        {
            source.clip = clip;
            source.volume = 0f;
            source.Play();
        }

        // fade toward the target. full volume to silent takes FadeSeconds
        float step = Time.unscaledDeltaTime / FadeSeconds * Mathf.Max(0.01f, manager != null ? manager.lobbyMusicVolume : 1f);
        source.volume = Mathf.MoveTowards(source.volume, targetVolume, step);

        // faded all the way out: stop, so it starts from the top next time you're back in the lobby
        if (!wanted && source.isPlaying && source.volume <= 0f) source.Stop();
    }
}
