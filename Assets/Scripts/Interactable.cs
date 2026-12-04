/// <summary>Anything the player can use with the E key (shop, bed, shipping bin, NPCs...).</summary>
public interface IInteractable
{
    string Prompt { get; }
    void Interact(PlayerController player);
}
