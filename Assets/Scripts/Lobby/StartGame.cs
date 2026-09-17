using UnityEngine;

public class StartGame : MonoBehaviour
{
    // [SerializeField] private GameObject Player;

    [SerializeField] private GameObject[] Players;


    [SerializeField] private Transform spawnPoint;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    
    }
            // make dup of player prefab
            // variable that is array 

    public void SpawnCharacter()
    {
        int randomIndex = Random.Range(0,2);
        GameObject playerInstance = Instantiate(Players[randomIndex], spawnPoint.position, spawnPoint.rotation);
               // GameObject playerInstance = Instantiate(Player, spawnPoint.position, spawnPoint.rotation);
        Debug.Log("spwan");
    }

}
