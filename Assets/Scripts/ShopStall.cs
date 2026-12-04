using UnityEngine;

/// <summary>Buy seeds.</summary>
public class ShopStall : MonoBehaviour, IInteractable
{
    public string Prompt { get { return "E: Open shop"; } }

    public void Interact(PlayerController player)
    {
        if (GameUI.I != null) GameUI.I.OpenShop();
    }
}
