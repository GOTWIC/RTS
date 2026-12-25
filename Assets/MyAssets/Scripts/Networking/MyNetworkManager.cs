using UnityEngine;
using Mirror;
using System.Collections.Generic;

public class MyNetworkManager : NetworkManager
{

    [SerializeField] private GameObject unitSpawnerInstance = null;
    [SerializeField] private int numBasesToSpawn = 10;
    [SerializeField] private int maxSpawnRetries = 5;
    [SerializeField] private float minSpawnDistance = 100f;
    [SerializeField] private int[] xSpawnRange = new int[] {-2400, 2400};
    [SerializeField] private int[] zSpawnRange = new int[] { -2400, 2400 };
    private List<GameObject> baseList = new List<GameObject>();

    [SerializeField] private GameObject cube = null;

    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        base.OnServerAddPlayer(conn);

        Spawner homeBase = pickHomeBase();
        if (homeBase == null)
        {
            Debug.LogError("No free base left for the new player");
            return;
        }

        homeBase.ServerSetOwner(conn);

        // The camera belongs to the new player, which is usually not on this machine
        conn.identity.GetComponent<PlayerScript>().TargetFocusCamera(homeBase.transform.position);
    }

    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        // Mirror destroys everything a leaving player owns. Bases have to stay on the map,
        // so hand them back to the server first
        foreach (GameObject baseObject in baseList)
        {
            if (baseObject == null) { continue; }
            Spawner spawner = baseObject.GetComponent<Spawner>();
            if (spawner.connectionToClient == conn) { spawner.ServerSetOwner(null); }
        }

        base.OnServerDisconnect(conn);
    }

    // A random base that no player owns, or null if there is none
    private Spawner pickHomeBase()
    {
        List<Spawner> freeBases = new List<Spawner>();
        foreach (GameObject baseObject in baseList)
        {
            if (baseObject == null) { continue; }
            Spawner spawner = baseObject.GetComponent<Spawner>();
            if (spawner.connectionToClient == null) { freeBases.Add(spawner); }
        }

        return freeBases.Count == 0 ? null : freeBases[Random.Range(0, freeBases.Count)];
    }

    public void Update()
    {
        // Decoration in the menu scene
        if (cube != null) { cube.transform.position += Vector3.right * (0.6f * Time.deltaTime); }
    }

    [Server]
    private void LoadBases()
    {
        int basesSpawned = 0;
        baseList.Clear();

        for(int i = 0; i < numBasesToSpawn; i++)
        {
            int retries = 0;

            Vector3 spawnPos = new Vector3(-1,-1,-1);

            while (retries < maxSpawnRetries)
            {
                Vector3 randPos = new Vector3(Random.Range(xSpawnRange[0], xSpawnRange[1]), 1, Random.Range(zSpawnRange[0], zSpawnRange[1]));
                Collider[] hitColliders = Physics.OverlapSphere(randPos, minSpawnDistance);

                // Normally we would use layer mask to disregard the floor but it does not seem to work. 
                // As a work around, we check if there is 1 or less colliders. 
                // Normally, this value will always be atleast one because the floor will be counted

                //Debug.Log(hitColliders.Length);

                if (hitColliders.Length > 1){
                    retries += 1;
                    continue;
                }
                else{
                    spawnPos = randPos;
                    break;
                }
            }

            if(spawnPos != new Vector3(-1, -1, -1)){
                GameObject spawnerInstance = Instantiate(unitSpawnerInstance, spawnPos, Quaternion.identity);
                NetworkServer.Spawn(spawnerInstance);
                basesSpawned += 1;
                baseList.Add(spawnerInstance);
            }
        }

        Debug.Log($"Spawned {basesSpawned} bases");
    }

    public override void OnServerSceneChanged(string sceneName)
    {
        base.OnServerSceneChanged(sceneName);

        if (sceneName != onlineScene) { return; }
        LoadBases();
    }




}

