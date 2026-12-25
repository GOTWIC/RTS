using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// Finds hostile units around a point. Shared by unit and base radars so the
/// physics query reuses one buffer instead of allocating an array per call.
/// </summary>
public static class EnemyScanner
{
    // Seconds between scans. Scanning every frame is wasted work: units barely move in that time
    public const float ScanInterval = 0.2f;

    private static Collider[] buffer = new Collider[256];

    /// <summary>Fills results with units not owned by owner (null means the server).</summary>
    public static void FindEnemyUnits(Vector3 position, float range, NetworkConnectionToClient owner, List<Targetable> results)
    {
        results.Clear();

        int count = Physics.OverlapSphereNonAlloc(position, range, buffer);

        // A full buffer may have dropped colliders, so grow it and look again
        while (count == buffer.Length)
        {
            buffer = new Collider[buffer.Length * 2];
            count = Physics.OverlapSphereNonAlloc(position, range, buffer);
        }

        for (int i = 0; i < count; i++)
        {
            // For now, only units are targeted automatically
            if (!buffer[i].TryGetComponent<Unit>(out Unit unit)) { continue; }
            if (unit.connectionToClient == owner) { continue; }
            if (!buffer[i].TryGetComponent<Targetable>(out Targetable target)) { continue; }

            results.Add(target);
        }
    }

    /// <summary>Closest living target, or null.</summary>
    public static Targetable Closest(Vector3 position, List<Targetable> targets)
    {
        Targetable closest = null;
        float minSqrDist = Mathf.Infinity;

        foreach (Targetable target in targets)
        {
            if (target == null) { continue; }
            float sqrDist = (target.transform.position - position).sqrMagnitude;
            if (sqrDist >= minSqrDist) { continue; }
            closest = target;
            minSqrDist = sqrDist;
        }

        return closest;
    }
}
