using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class BuildingEnemyRadar : NetworkBehaviour
{
    [SerializeField] Spawner spawner = null;
    [SerializeField] GameObject radarBounds = null;
    [SerializeField] private float detectionRange = 0f;
    [SerializeField] private List<Targetable> enemiesInRange = new List<Targetable>();

    private float nextScanTime = 0f;

    public override void OnStartServer()
    {
        // Spread the scans of many bases over different frames
        nextScanTime = Time.time + Random.Range(0f, EnemyScanner.ScanInterval);
    }

    [ServerCallback]
    void Update()
    {
        if (Time.time < nextScanTime) { return; }
        nextScanTime = Time.time + EnemyScanner.ScanInterval;

        EnemyScanner.FindEnemyUnits(transform.position, detectionRange, connectionToClient, enemiesInRange);
        manageTarget();
    }

    [Server]
    private void manageTarget()
    {
        foreach (GameObject turretObj in spawner.getTurrets())
        {
            // First check if the turret even exists
            if (turretObj == null) { continue; }

            // Get the turret script, this is the base's interface to control the turret
            if (!turretObj.TryGetComponent<Turret>(out Turret turret)) { continue; }

            // Keep the current target for as long as it stays in range
            Targetable current = turret.getTarget();
            if (current != null && enemiesInRange.Contains(current)) { continue; }

            Targetable next = EnemyScanner.Closest(turretObj.transform.position, enemiesInRange);

            if (next != null) { turret.ServerSetTarget(next.gameObject, "base"); }
            else if (current != null) { turret.ServerClearTarget(); }
        }
    }
}
