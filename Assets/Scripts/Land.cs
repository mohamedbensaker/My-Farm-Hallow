using UnityEngine;

[System.Serializable]
public class LandSave
{
    public string key;
    public int status;
    public string cropId;
    public int growth;
}

public class Land : MonoBehaviour
{
    public enum LandStatus
    {
        Soil, Farmland, Watered
    }

    public LandStatus landStatus;

    public Material soilMat, farmlandMat, wateredMat;
    Renderer rend;

    //The selection gameobject to enable when the player is selecting the land
    public GameObject select;

    // Crop growing on this tile (null = empty)
    public CropDef crop;
    public int growth;

    GameObject cropVisual;
    static Transform cropRoot;
    bool started;

    Renderer Rend
    {
        get
        {
            if (rend == null) rend = GetComponent<Renderer>();
            return rend;
        }
    }

    /// <summary>Stable id used by the save system (based on world position).</summary>
    public string Key
    {
        get
        {
            return Mathf.RoundToInt(transform.position.x * 100f) + "_" + Mathf.RoundToInt(transform.position.z * 100f);
        }
    }

    void Start()
    {
        SinkToGround();

        //Set the land to soil by default (unless a save was already restored)
        if (!started)
        {
            started = true;
            SwitchLandStatus(LandStatus.Soil);
        }

        //Deselect the land by default
        Select(false);

        GameClock.OnNewDay += HandleNewDay;
    }

    /// <summary>
    /// The soil tiles stuck out ~0.4m above the grass while the player walks at grass level, so the feet
    /// (and kneeling/digging poses) looked buried in the tile. Lower each tile so it only peeks a few cm above the ground.
    /// </summary>
    void SinkToGround()
    {
        var col = GetComponent<Collider>();
        if (col == null) return;
        Bounds b = col.bounds;
        float ground = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 5f, b.center.z), Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<Land>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<Npc>() != null) continue;
            if (h.point.y > b.max.y + 0.01f) continue;   // something above the tile (a roof, a tree)
            if (h.point.y > ground) ground = h.point.y;
        }
        if (float.IsNegativeInfinity(ground)) return;
        // 0.12 m: clearly above the dirt paths and the field-soil patch (up to ~0.05 m) but low enough for the feet
        float drop = b.max.y - (ground + 0.12f);
        if (drop <= 0.02f || drop > 2f) return;
        transform.position -= Vector3.up * drop;
        Physics.SyncTransforms();
        RefreshVisual();
    }

    void OnDestroy()
    {
        GameClock.OnNewDay -= HandleNewDay;
        if (cropVisual != null) Destroy(cropVisual);
    }

    public void SwitchLandStatus(LandStatus statusToSwitch)
    {
        //Set land status accordingly
        landStatus = statusToSwitch;

        Material materialToSwitch = soilMat;

        //Decide what material to switch to
        switch (statusToSwitch)
        {
            case LandStatus.Soil:
                materialToSwitch = soilMat;
                break;
            case LandStatus.Farmland:
                materialToSwitch = farmlandMat;
                break;
            case LandStatus.Watered:
                materialToSwitch = wateredMat;
                break;
        }

        //Apply (sharedMaterial: no per-tile material copies)
        if (materialToSwitch != null) Rend.sharedMaterial = materialToSwitch;
    }

    public void Select(bool toggle)
    {
        if (select != null) select.SetActive(toggle);
    }

    /// <summary>
    /// Player pressed the tool button on this tile with the given item (may be null).
    /// Returns true if something happened.
    /// </summary>
    public bool Use(ItemDef item)
    {
        // A ripe crop is harvested with anything (even empty hands)
        if (crop != null && growth >= crop.growDays)
        {
            Harvest();
            return true;
        }

        if (item == null) return false;
        var inv = Inventory.I;

        switch (item.type)
        {
            case ItemType.Tool:
                if (item.id == "hoe")
                {
                    if (landStatus == LandStatus.Soil && inv.UseEnergy(3))
                    {
                        SoundManager.Play("till");
                        SwitchLandStatus(LandStatus.Farmland);
                        return true;
                    }
                }
                else if (item.id == "can")
                {
                    if (landStatus == LandStatus.Farmland && inv.UseEnergy(2))
                    {
                        SoundManager.Play("water");
                        SwitchLandStatus(LandStatus.Watered);
                        return true;
                    }
                }
                break;

            case ItemType.Seed:
                return TryPlant(item);
        }
        return false;
    }

    bool TryPlant(ItemDef seed)
    {
        if (crop != null) return false;
        if (landStatus == LandStatus.Soil)
        {
            GameUI.Toast("Till the soil with the hoe first.");
            return false;
        }

        var def = ItemDB.Crop(seed.cropId);
        if (def == null) return false;

        if (!def.GrowsIn(GameClock.I.Season))
        {
            GameUI.Toast(def.displayName + " only grows in " + def.SeasonText() + ".");
            return false;
        }

        crop = def;
        growth = 0;
        Inventory.I.Remove(seed.id, 1);
        SoundManager.Play("plant");
        RefreshVisual();
        return true;
    }

    void Harvest()
    {
        var produce = ItemDB.Get(crop.produceId);
        if (Inventory.I.Add(crop.produceId, 1) > 0)
        {
            GameUI.Toast("Inventory full!");
            return;
        }

        GameUI.Toast("Harvested " + produce.displayName);
        SoundManager.Play("harvest");

        if (crop.regrowDays > 0)
        {
            growth = crop.growDays - crop.regrowDays;
        }
        else
        {
            crop = null;
            growth = 0;
        }
        RefreshVisual();
    }

    void HandleNewDay()
    {
        var clock = GameClock.I;

        if (crop != null)
        {
            if (!crop.GrowsIn(clock.Season))
            {
                // Season changed: the crop withers
                crop = null;
                growth = 0;
            }
            else if (landStatus == LandStatus.Watered && growth < crop.growDays)
            {
                growth++;
            }
        }

        // Tiles dry out overnight; rain waters everything
        if (landStatus == LandStatus.Watered) SwitchLandStatus(LandStatus.Farmland);
        if (clock.raining && landStatus == LandStatus.Farmland) SwitchLandStatus(LandStatus.Watered);

        RefreshVisual();
    }

    // ----- Crop visuals -----

    Bounds GetTopBounds()
    {
        var col = GetComponent<Collider>();
        return col != null ? col.bounds : Rend.bounds;
    }

    void RefreshVisual()
    {
        if (cropVisual != null)
        {
            Destroy(cropVisual);
            cropVisual = null;
        }
        if (crop == null) return;

        int stage = crop.StageFor(growth);
        Bounds b = GetTopBounds();
        Vector3 basePos = new Vector3(b.center.x, b.max.y, b.center.z);

        if (cropRoot == null) cropRoot = new GameObject("Crops").transform;

        // 3D crop model from the POLYGON Farm pack (stages 1-3 = small, medium, large); stage 0 stays a seedling sprite
        string modelName = Synty.CropModel(crop.id, stage);
        if (modelName != null)
        {
            float fit = Mathf.Max(0.3f, Mathf.Min(b.size.x, b.size.z) * 0.95f);
            var model = Synty.SpawnFit(modelName, cropRoot, basePos, fit, (Mathf.Abs(Key.GetHashCode()) % 4) * 90f, 1.5f);
            if (model != null)
            {
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c); // must not block the land-selection raycast
                cropVisual = model;
                return;
            }
        }

        Sprite sp = Art.Load("Crops/" + crop.id + "_" + stage);
        if (sp != null)
        {
            cropVisual = new GameObject("Crop_" + crop.id);
            cropVisual.transform.SetParent(cropRoot, true);
            cropVisual.transform.position = basePos + Vector3.up * sp.bounds.extents.y;
            var sr = cropVisual.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            cropVisual.AddComponent<Billboard>();
        }
        else
        {
            // Placeholder: a growing green block, and a colored ball when ripe
            cropVisual = GameObject.CreatePrimitive(stage == 3 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(cropVisual.GetComponent<Collider>());
            cropVisual.name = "Crop_" + crop.id;
            cropVisual.transform.SetParent(cropRoot, true);

            float h = stage == 0 ? 0.12f : (stage == 1 ? 0.3f : (stage == 2 ? 0.5f : 0.35f));
            float w = stage == 3 ? 0.4f : 0.18f;
            cropVisual.transform.localScale = new Vector3(w, h, w);
            cropVisual.transform.position = basePos + Vector3.up * (h * 0.5f);

            Color c = stage == 3 ? crop.color : new Color(0.3f, 0.7f, 0.25f);
            Util.Tint(cropVisual, c);
        }
    }

    // ----- Saving -----

    public LandSave Capture()
    {
        return new LandSave
        {
            key = Key,
            status = (int)landStatus,
            cropId = crop != null ? crop.id : "",
            growth = growth
        };
    }

    public void Restore(LandSave s)
    {
        started = true;
        SwitchLandStatus((LandStatus)s.status);
        crop = ItemDB.Crop(s.cropId);
        growth = crop != null ? s.growth : 0;
        RefreshVisual();
    }
}
