using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class PlayerScript : NetworkBehaviour 
{
    [SerializeField] private List<Unit> myUnits = new List<Unit>();

    public List<Unit> getUnits()
    {
        return myUnits;
    }

    #region Server
    public override void OnStartServer()
    {
        Unit.ServerOnUnitSpawned += ServerHandleUnitSpawned;
        Unit.ServerOnUnitDespawned += ServerHandleUnitDespawned;
    }

    public override void OnStopServer()
    {
        Unit.ServerOnUnitSpawned -= ServerHandleUnitSpawned;
        Unit.ServerOnUnitDespawned -= ServerHandleUnitDespawned;
    }

    private void ServerHandleUnitSpawned(Unit unit)
    {
        // Units that no player owns have no connection
        if (unit.connectionToClient == null || unit.connectionToClient != connectionToClient) { return; }
        myUnits.Add(unit);
    }

    private void ServerHandleUnitDespawned(Unit unit)
    {
        // Remove is a no-op for units that aren't ours
        myUnits.Remove(unit);
    }

    #endregion

    #region Client

    // Moves this player's own camera over a position on the map
    [TargetRpc]
    public void TargetFocusCamera(Vector3 position)
    {
        Transform cameraTransform = Camera.main.transform;
        cameraTransform.position = new Vector3(position.x, cameraTransform.position.y, position.z + 100);
    }

    public override void OnStartClient()
    {
        //Prevent Duplicated event listening
        if (!isClientOnly) { return; }

        Unit.AuthorityOnUnitSpawned += AuthorityHandleUnitSpawned;
        Unit.AuthorityOnUnitDespawned += AuthorityHandleUnitDespawned;
    }


    public override void OnStopClient()
    {
        //Prevent Duplicated event listening for the host
        if (!isClientOnly) { return; }

        Unit.AuthorityOnUnitSpawned -= AuthorityHandleUnitSpawned;
        Unit.AuthorityOnUnitDespawned -= AuthorityHandleUnitDespawned;
    }

    private void AuthorityHandleUnitSpawned(Unit unit)
    {
        // Check that we own the player
        if (!hasAuthority) { return; }
        myUnits.Add(unit);
    }

    private void AuthorityHandleUnitDespawned(Unit unit)
    {
        // Check that we own the player
        if (!hasAuthority) { return; }
        myUnits.Remove(unit);
    }

    #endregion
}
