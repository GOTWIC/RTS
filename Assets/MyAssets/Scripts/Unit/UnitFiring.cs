using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;
using UnityEngine.AI;

public class UnitFiring : NetworkBehaviour
{
    [SerializeField] private Targeter targeter = null;
    [SerializeField] private GameObject projectilePrefab = null;
    [SerializeField] private Transform projectileSpawnPoint = null;
    [SerializeField] private NavMeshAgent agent = null;
    [SerializeField] private UnitMovement unitMovement = null;
    [SerializeField] private float firingRange = 60f;
    [SerializeField] private float fireRate = 1f;
    [SerializeField] private float rotationSpeed = 20f;

    [SerializeField] Transform firingPoint;

    private float lastFireTime = 0f;

    [ServerCallback]
    private void Update()
    {
        Targetable target = targeter.getTarget();

        if(target == null){
            // If we don't have a target, set the agent's angular speed to normal
            agent.angularSpeed = unitMovement.getAgentRotationSpeed();
            return;
        }

        // Check if we can fire
        if (!canFireAtTarget()) { return; }

        // Disable agent rotation
        agent.angularSpeed = 0;

        // Get the target's transform (could be a turret)
        Transform targetTransform;

        if (target.getTargetType() == "unit")
            targetTransform = target.getTargetPoint();

        // If the target is a turret, we want to get the turret closest to the unit
        else if (target.getTargetType() == "base"){
            targetTransform = target.getTargetPoint(transform.position);
            // Target does not exist
            if(targetTransform == null)
            {
                // If we don't have a target, set the agent's angular speed to normal
                agent.angularSpeed = unitMovement.getAgentRotationSpeed();
                // This also means that the target building has no targetting points (turrets) left
                // So we clear the target variable under the unit's targetter script as well
                targeter.clearTarget();
                return;
            }
        }
        else
        {
            Debug.Log("Target type is unknown. Cannot fire.");
            return;
        }

        // Rotate to target
        // (only around the vertical axis, so units don't tip over towards high or low targets)
        Vector3 toTarget = targetTransform.position - transform.position;
        toTarget.y = 0;
        if (toTarget != Vector3.zero)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(toTarget), rotationSpeed * Time.deltaTime);
        }
        
        
        if (Time.time > (1 / fireRate) + lastFireTime)
        {
            Quaternion projectileRotation = Quaternion.LookRotation(
                targetTransform.position - projectileSpawnPoint.position);
            //projectileRotation = transform.rotation;
            GameObject projectileInstance = Instantiate(
                projectilePrefab, projectileSpawnPoint.position, projectileRotation);

            NetworkServer.Spawn(projectileInstance, connectionToClient);

            lastFireTime = Time.time;
        }
    }

    [Server]
    private bool canFireAtTarget()
    {
        return ((targeter.getTarget().transform.position - transform.position).sqrMagnitude < firingRange * firingRange);
    }
}
