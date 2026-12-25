using TMPro;
using UnityEngine;
using Mirror;

public class BaseCustomization : NetworkBehaviour
{
    private enum Relation { Unknown, Mine, Neutral, Enemy }

    [SerializeField] private TMP_Text baseName = null;
    [SerializeField] private GameObject haloRing = null;
    [SerializeField] private GameObject mapIconOBJ = null;
    [SerializeField] private BaseState baseState = null;

    [SerializeField] private Color albedoColorPlayer;
    [SerializeField] private Color emissionColorPlayer;
    [SerializeField] private Color mapIconColorPlayer;

    [SerializeField] private Color albedoColorEnemy;
    [SerializeField] private Color emissionColorEnemy;
    [SerializeField] private Color mapIconColorEnemy;

    [SerializeField] private Color albedoColorUnoccupied;
    [SerializeField] private Color emissionColorUnoccupied;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private Material ringLight = null;
    private Material ringDots = null;
    private Material mapIcon = null;

    private Relation shown = Relation.Unknown;

    private void Start()
    {
        if (haloRing != null)
        {
            Material[] ringMaterials = haloRing.GetComponent<Renderer>().materials;
            ringDots = ringMaterials[2];
            ringLight = ringMaterials[3];
        }

        if (mapIconOBJ != null) { mapIcon = mapIconOBJ.GetComponent<Renderer>().material; }
    }

    void Update()
    {
        Relation current = getRelation();

        // Only touch materials when the relation to this base changes
        if (current == shown) { return; }
        shown = current;

        switch (current)
        {
            case Relation.Mine:
                show("Home", new Color32(0, 150, 250, 255), albedoColorPlayer, emissionColorPlayer, mapIconColorPlayer);
                break;
            case Relation.Neutral:
                show("Neutral", new Color32(150, 150, 150, 255), albedoColorUnoccupied, emissionColorUnoccupied, albedoColorUnoccupied);
                break;
            default:
                show("Enemy", new Color32(255, 0, 0, 255), albedoColorEnemy, emissionColorEnemy, mapIconColorEnemy);
                break;
        }
    }

    private Relation getRelation()
    {
        if (hasAuthority) { return Relation.Mine; }
        return baseState.getBaseState() == "conquerable" ? Relation.Neutral : Relation.Enemy;
    }

    private void show(string label, Color labelColor, Color albedo, Color emission, Color mapColor)
    {
        if (baseName != null)
        {
            baseName.text = label;
            baseName.color = labelColor;
        }

        setColors(ringLight, albedo, emission);
        setColors(ringDots, albedo, emission);

        if (mapIcon != null) { mapIcon.color = mapColor; }
    }

    private static void setColors(Material material, Color albedo, Color emission)
    {
        if (material == null) { return; }
        material.color = albedo;
        material.SetColor(EmissionColor, emission);
    }
}
