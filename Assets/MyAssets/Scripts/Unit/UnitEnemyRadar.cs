using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using UnityEngine.AI;
using System.Linq;

public class UnitEnemyRadar : NetworkBehaviour
{
    [SerializeField] private float detectionRange = 0f;
    [SerializeField] private NavMeshAgent agent = null;
    [SerializeField] Targeter targeter;
    [SerializeField] GameObject radarBounds = null;
    [SerializeField] private List<Targetable> enemiesInRange = new List<Targetable>();

    private float nextScanTime = 0f;

    #region Server

    [ServerCallback]
    private void Start()
    {
        radarBounds.transform.localScale = new Vector3(detectionRange * 2, detectionRange * 2, detectionRange * 2);

        // Spread the scans of many units over different frames
        nextScanTime = Time.time + Random.Range(0f, EnemyScanner.ScanInterval);
    }

    [ServerCallback]
    private void Update()
    {
        if (Time.time < nextScanTime) { return; }
        nextScanTime = Time.time + EnemyScanner.ScanInterval;

        EnemyScanner.FindEnemyUnits(transform.position, detectionRange, connectionToClient, enemiesInRange);

        // Check if there is a target
        if(targeter.getTarget() != null)
        {
            // Check if radar set the target
            if(targeter.getTargetSetter() != "radar") { return; }

            // Check if target is still in range, don't do anything if it is
            if (enemiesInRange.Contains(targeter.getTarget())) { return; }

            // If we get here, that means the unit has a target, which was set by the radar,
            // but is out of range. So, remove the target

            targeter.clearTarget();

            return; 
        }

        scanForEnemy(); 
    }

    [Server]
    private void scanForEnemy()
    {
        Targetable closest = EnemyScanner.Closest(transform.position, enemiesInRange);
        if (closest != null) { targeter.ServerSetTarget(closest.gameObject, "radar"); }
    }

    #endregion
}
