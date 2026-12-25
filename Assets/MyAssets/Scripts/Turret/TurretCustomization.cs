using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class TurretCustomization : NetworkBehaviour
{
    [SerializeField] private Color albedoColorPlayer;
    [SerializeField] private Color emissionColorPlayer;
    [SerializeField] private Color albedoColorEnemy;
    [SerializeField] private Color emissionColorEnemy;

    [SerializeField] private GameObject gunBase = null;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private readonly List<Material> turretAccents = new List<Material>();
    private bool? shownAsMine = null;

    void Start()
    {
        // Parts with two materials use the second one as their accent colour
        foreach (Renderer rend in gunBase.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = rend.materials;
            if (materials.Length == 2) { turretAccents.Add(materials[1]); }
        }
    }

    void Update()
    {
        // Only touch materials when ownership changes
        if (shownAsMine == hasAuthority) { return; }
        shownAsMine = hasAuthority;

        foreach (Material turretAccent in turretAccents)
        {
            turretAccent.color = hasAuthority ? albedoColorPlayer : albedoColorEnemy;
            turretAccent.SetColor(EmissionColor, hasAuthority ? emissionColorPlayer : emissionColorEnemy);
        }
    }
}
