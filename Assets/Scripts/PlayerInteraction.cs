using UnityEngine;

public class PlayerInteraction : MonoBehaviour
{
    //The land the player is currently selecting
    Land selectedLand = null;
    //The closest IInteractable (shop, bed, bin...)
    IInteractable nearby = null;

    public Land SelectedLand { get { return selectedLand; } }
    public IInteractable Nearby { get { return nearby; } }

    void Awake()
    {
        // The Player prefab already contains an Interactor. If the scene also has its own copy,
        // keep only the first one so the raycast doesn't run twice.
        if (transform.parent != null)
        {
            var all = transform.parent.GetComponentsInChildren<PlayerInteraction>(true);
            if (all.Length > 1 && all[0] != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }
    }

    void Update()
    {
        UpdateLandSelection();
        UpdateNearby();
    }

    void UpdateLandSelection()
    {
        Land found = null;
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            found = hit.collider.GetComponentInParent<Land>();
        }

        if (found == selectedLand) return;

        if (selectedLand != null) selectedLand.Select(false);
        selectedLand = found;
        if (selectedLand != null) selectedLand.Select(true);
    }

    void UpdateNearby()
    {
        IInteractable best = null;
        float bestDist = float.MaxValue;
        Vector3 p = transform.position;

        foreach (var c in Physics.OverlapSphere(p, 1.4f, ~0, QueryTriggerInteraction.Collide))
        {
            var it = c.GetComponentInParent<IInteractable>();
            if (it == null) continue;
            float d = (c.bounds.ClosestPoint(p) - p).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = it; }
        }
        nearby = best;
    }

    //Triggered when the player presses the tool button
    public void UseSelected()
    {
        if (selectedLand == null) return;
        var land = selectedLand;
        var item = Inventory.I.SelectedDef;
        bool ripe = land.crop != null && land.growth >= land.crop.growDays;

        if (!land.Use(item)) return;

        // Matching body animation (Mixamo clips, see Farm > Setup Animations)
        var pc = PlayerController.Local;
        if (pc == null) return;
        if (ripe) pc.PlayAction("Plant", 1.2f);                       // bend down to pick it
        else if (item != null && item.id == "hoe") pc.PlayAction("Dig", 1.6f);
        else if (item != null && item.id == "can") pc.PlayAction("Water", 1.8f);
        else if (item != null && item.type == ItemType.Seed) pc.PlayAction("Plant", 2.2f);
    }

    //Triggered when the player presses E
    public void Interact(PlayerController player)
    {
        if (nearby != null) nearby.Interact(player);
    }
}
