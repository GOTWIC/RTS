using UnityEngine;
using Mirror;

public class BaseState : NetworkBehaviour
{
    [SerializeField] private Targetable targetable = null;
    [SyncVar]
    [SerializeField] private string baseOwnershipState = "";

    [SerializeField] private Spawner spawner = null;
    [Tooltip("How close an APC has to get to capture this base once it is conquerable")]
    [SerializeField] private float captureRadius = 8f;

    private bool initialized = false;

    /* NOTES
     *
     * All bases on the map that will ever exist are spawned in when the server starts.
     * As a result, all bases are (at the beginning) owned by the server.
     * When a player joins, a random base is picked, and is assigned to the player (by assigning a client connection to it)
     * All of this happens in the Network Manager
     *
     * Base State simply represents the state of the base IRRESPECTIVE OF OWNER.
     * This means that it has NO RELATION to who owns the base, whether thats the server, the player, or an enemy
     * In technical terms, a base's connectionToClient status is not related to base's status
     *
     * All bases start off with a single turret, and they are all in the "owned state"
     * When a base's turrets are all gone, it switches to "conquerable"
     * When an APC enters the base, the base enters the "transition" state.
     * After transitioning (assigning authority to new owner, destroying APC, etc.), the base goes back to the "owned" state
     *
     */

    [ServerCallback]
    void Start()
    {
        // By default, all bases spawned should have one turret
        spawner.ServerSpawnTurret(0);
        initialized = true;
    }

    [ServerCallback]
    void Update()
    {
        if (!initialized) { return; }

        // If the base has turrets, the base is not conquerable
        if (targetable.hasTargetingPoints())
        {
            baseOwnershipState = "owned";
            return;
        }

        // The last turret just fell: the owner loses the base once, not every frame
        if (baseOwnershipState != "conquerable")
        {
            baseOwnershipState = "conquerable";
            spawner.ServerSetOwner(null);
        }

        foreach (Collider other in Physics.OverlapSphere(transform.position, captureRadius))
        {
            if (!other.TryGetComponent<UnitConquering>(out UnitConquering uc)) { continue; }

            transitionOwnership(uc);

            // Only one APC can capture the base
            return;
        }
    }

    [Server]
    public void transitionOwnership(UnitConquering uc)
    {
        baseOwnershipState = "transitioning";

        // Get the new owner client connection from the APC, before the APC is destroyed
        NetworkConnectionToClient newOwnerConnection = uc.connectionToClient;
        uc.selfDestruct();

        // Assign the base to the new owner, then give it a single turret
        spawner.ServerSetOwner(newOwnerConnection);
        spawner.ServerSpawnTurret(0);

        baseOwnershipState = "owned";
    }

    // Synced, so clients can read it too
    public string getBaseState()
    {
        return baseOwnershipState;
    }
}
