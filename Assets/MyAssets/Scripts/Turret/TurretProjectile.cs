using Mirror;
using UnityEngine;

public class TurretProjectile : NetworkBehaviour
{
    [SerializeField] private float t;
    [SerializeField] public float height;
    [SerializeField] public float timeToTarget;
    [SerializeField] public int damage;
    [SerializeField] private GameObject contactExplosion = null;
    [SerializeField] private Rigidbody rb = null;

    [SerializeField] private GameObject fireTrail = null;
    [SerializeField] private GameObject smokeTrail = null;

    // Missiles that never hit anything explode after this long
    private const float MaxFlightTime = 2f;
    // The smoke trail lingers after the explosion
    private const float LingerTime = 8f;

    // Sent with the spawn message, so the server and every client fly the same path
    [SyncVar] private Vector3 targetPosition;
    [SyncVar] private bool hasTarget = false;

    private bool hasExploded = false;
    private Vector3 startPosition;
    private Vector3 previousPosition;
    private float initializationTime;

    // Call before NetworkServer.Spawn
    public void setTargetPosition(Vector3 loc)
    {
        targetPosition = loc;
        hasTarget = true;
    }

    public override void OnStartServer()
    {
        Invoke(nameof(ServerExplodeInAir), MaxFlightTime);
    }

    private void Start()
    {
        startPosition = transform.position;
        previousPosition = startPosition;
        initializationTime = Time.timeSinceLevelLoad;
    }

    void Update()
    {
        if (!hasTarget || hasExploded) { return; }

        t = (Time.timeSinceLevelLoad - initializationTime) / timeToTarget;
        Vector3 currentPosition = SampleParabola(startPosition, targetPosition, height, t);
        transform.position = currentPosition;

        if (currentPosition != previousPosition) { transform.LookAt(previousPosition); }
        previousPosition = currentPosition;

        if (isServer && currentPosition.y < -5) { ServerExplode(true); }
    }

    public static Vector3 SampleParabola(Vector3 start, Vector3 end, float height, float t)
    {
        float parabolicT = t * 2 - 1;
        Vector3 travelDirection = end - start;
        Vector3 result = start + t * travelDirection;
        float lift = (-parabolicT * parabolicT + 1) * height;

        if (Mathf.Abs(start.y - end.y) < 0.1f)
        {
            //start and end are roughly level, pretend they are - simpler solution with less steps
            result.y += lift;
            return result;
        }

        //start and end are not level, gets more complicated
        Vector3 levelDirection = end - new Vector3(start.x, end.y, start.z);
        Vector3 right = Vector3.Cross(travelDirection, levelDirection);
        Vector3 up = Vector3.Cross(right, travelDirection);
        if (end.y > start.y) up = -up;
        return result + lift * up.normalized;
    }

    [ServerCallback]
    private void OnTriggerEnter(Collider other)
    {
        if (hasExploded) { return; }

        // If object we hit is owned by us, return
        if (other.TryGetComponent<NetworkIdentity>(out NetworkIdentity networkIdentity))
        {
            if (networkIdentity.connectionToClient == connectionToClient) { return; }
        }

        // If object has a health, deal damage
        if (other.TryGetComponent<Health>(out Health health)) { health.dealDamage(damage); }

        ServerExplode(false);
    }

    [Server]
    private void ServerExplodeInAir()
    {
        ServerExplode(true);
    }

    [Server]
    private void ServerExplode(bool hitAir)
    {
        if (hasExploded) { return; }
        hasExploded = true;

        RpcExplode(transform.position, hitAir);
        HideMissile();
        Invoke(nameof(ServerDestroySelf), LingerTime);
    }

    [Server]
    private void ServerDestroySelf()
    {
        NetworkServer.Destroy(gameObject);
    }

    [ClientRpc]
    private void RpcExplode(Vector3 position, bool hitAir)
    {
        hasExploded = true;
        transform.position = position;

        GameObject explosion = Instantiate(contactExplosion, position, transform.rotation);
        if (hitAir) { explosion.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f); }
        Destroy(explosion, LingerTime);

        HideMissile();
    }

    // Runs twice on a host, so everything here has to be safe to repeat
    private void HideMissile()
    {
        if (fireTrail != null) { Destroy(fireTrail); }
        smokeTrail.GetComponent<ParticleSystem>().Stop();

        foreach (Transform child in transform)
        {
            if (child.gameObject.name == "Missle") { child.gameObject.SetActive(false); }
        }
    }
}
