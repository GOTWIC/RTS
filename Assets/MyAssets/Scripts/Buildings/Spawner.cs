using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using UnityEngine.EventSystems;
using TMPro;

public class Spawner : NetworkBehaviour//, IPointerClickHandler
{
    [SerializeField] private Transform unitSpawnPoint = null;
    [SerializeField] private GameObject baseUIParent = null;
    [SerializeField] private Transform[] turretLocations = null;
    [SerializeField] private Targetable targetable = null;

    [SerializeField] private GameObject[] spawnableUnits;
    [SerializeField] private GameObject[] spawnableTurrets;

    private GameObject[] turrets;

    private void Awake()
    {
        turrets = new GameObject[turretLocations.Length];
    }

    #region Server

    [Command]
    public void CmdSpawnUnit(int unitID)
    {
        // The ID comes from a client, so it can be anything
        if (unitID < 0 || unitID >= spawnableUnits.Length) { return; }

        Vector3 spawnPoint = new Vector3(unitSpawnPoint.position.x, 0, unitSpawnPoint.position.z);

        // Spawns on Server
        GameObject prefabInstance = Instantiate(spawnableUnits[unitID], spawnPoint, unitSpawnPoint.rotation);

        // Spawns on Network
        // "connectionToClient" makes sure that the spawned object belongs to me
        NetworkServer.Spawn(prefabInstance, connectionToClient);
    }

    [Command]
    public void CmdSpawnTurret(int turretID)
    {
        ServerSpawnTurret(turretID);
    }

    [Server]
    public void ServerSpawnTurret(int turretID)
    {
        if (turretID < 0 || turretID >= spawnableTurrets.Length) { return; }

        int index = getOpenTurretLocation();
        if (index < 0) { return; }

        Transform location = turretLocations[index];
        GameObject prefabInstance = Instantiate(spawnableTurrets[turretID], location.position, location.rotation);
        NetworkServer.Spawn(prefabInstance, connectionToClient);
        turrets[index] = prefabInstance;

        // Add the turret's target point to the building's targetable script
        targetable.addTargetPoint(prefabInstance.GetComponent<Turret>().getTargetPoint());
    }

    // Hands the base and its turrets to a player, or back to the server if newOwner is null
    [Server]
    public void ServerSetOwner(NetworkConnectionToClient newOwner)
    {
        setOwner(netIdentity, newOwner);

        foreach (GameObject turret in turrets)
        {
            if (turret != null) { setOwner(turret.GetComponent<NetworkIdentity>(), newOwner); }
        }
    }

    private static void setOwner(NetworkIdentity identity, NetworkConnectionToClient newOwner)
    {
        if (identity.connectionToClient == newOwner) { return; }
        if (identity.connectionToClient != null) { identity.RemoveClientAuthority(); }
        if (newOwner != null) { identity.AssignClientAuthority(newOwner); }
    }

    // First location whose turret was destroyed or never built, or -1
    private int getOpenTurretLocation()
    {
        for (int i = 0; i < turretLocations.Length; i++)
        {
            if (turrets[i] == null) { return i; }
        }
        return -1;
    }

    void Update()
    {
        baseUIParent.SetActive(hasAuthority);

        if (isServer) { ServerTurretUpdate(); }
    }

    // Keeps turrets attached to the base
    [Server]
    private void ServerTurretUpdate()
    {
        for (int i = 0; i < turretLocations.Length; i++)
        {
            if (turrets[i] == null) { continue; }
            turrets[i].transform.SetPositionAndRotation(turretLocations[i].position, turretLocations[i].rotation);
        }
    }

    // Called by unit to get the nearest turret when targeting a building
    public GameObject[] getTurrets()
    {
        return turrets;
    }
    

    #endregion

    #region Client

    #endregion
}
