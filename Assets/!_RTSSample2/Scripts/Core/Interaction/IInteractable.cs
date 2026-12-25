using UnityEngine;

public interface IInteractable
{
    void OnInteract(InteractionType interactionType);

    Vector3 GetInteractedPosition();

    InteractableType GetInteractableType();
}
