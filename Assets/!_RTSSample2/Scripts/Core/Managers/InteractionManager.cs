using System.Collections;
using LgTyLib.Core;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
public class InteractionManager : BaseSingleton<InteractionManager>
{
    [SerializeField] private CameraController cameraController;

    private bool inProcess = false;

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    private void OnEnable()
    {
        InputManager.Instance.OnMouseLeftClick += Instance_OnMouseLeftClick;
        InputManager.Instance.OnMouseRightClick += Instance_OnMouseRightClick;
    }

    private void OnDisable()
    {
        if(InputManager.TryGetInstance(out var im))
        {
            im.OnMouseLeftClick -= Instance_OnMouseLeftClick;
            im.OnMouseRightClick -= Instance_OnMouseRightClick;
        }
    }

    private void Instance_OnMouseLeftClick(Vector2 clickPosition)
    {
        StartCoroutine(HandleClickNextFrame(clickPosition));
    }

    private void Instance_OnMouseRightClick(Vector2 clickPosition)
    {
        if (PlayerController.Instance.TryOrderToArmyAt(clickPosition)) return;
        if (TryGetMapPoint(clickPosition, out Vector3 spot) && !PlayerController.Instance.TryClickIslands(spot))
            PlayerController.Instance.OrderTo((int)MapContainer.Instance.GetProvinceIndex(spot));
    }

    /// <summary>
    /// The place on the map under a screen position. Close to the ground the hills count. From higher up
    /// the detailed ground is switched off, and the flat map is used instead.
    /// </summary>
    private bool TryGetMapPoint(Vector2 screen, out Vector3 spot)
    {
        Ray ray = cameraController.mainCamera.ScreenPointToRay(screen);
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, LayerMask.GetMask("Map"))) { spot = hit.point; return true; }
        bool found = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance);
        spot = found ? ray.GetPoint(distance) : default;
        return found;
    }

    private void BeginProcess()
    {
        inProcess = true;
    }

    private void EndProcess()
    {
        inProcess = false;
    }

    private IEnumerator HandleClickNextFrame(Vector2 clickPosition)
    {
        yield return null;

        if (cameraController?.mainCamera == null)
        {
            Debug.LogError("Camera isn't available for interaction.");
            yield break;
        }

        // Armies stand on top of the map, so they are checked first.
        if (PlayerController.Instance.TrySelectArmyAt(clickPosition)) yield break;

        // Anything else that can be clicked and stands in front of the map.
        Ray ray = cameraController.mainCamera.ScreenPointToRay(clickPosition);
        if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.gameObject.layer != LayerMask.NameToLayer("Map"))
        {
            var obj = hit.collider.GetComponent<IInteractable>();
            if (obj != null) { HandleInteraction(obj, hit.point); yield break; }
        }
        if (TryGetMapPoint(clickPosition, out Vector3 spot) && !PlayerController.Instance.TryClickIslands(spot))
            HandleMapInteraction(spot);
    }

    public void HandleMapInteraction(Vector3 interactingPos)
    {
        MapContainer.Instance.OnInteract(InteractionType.ShowProvinceInfo, interactingPos);
    }


    private void HandleInteraction(IInteractable interactedObject, Vector3 hitPoint)
    {
        if (interactedObject.GetInteractableType() == InteractableType.Map)
        {
            MapContainer map = interactedObject as MapContainer;
            map.OnInteract(InteractionType.ShowProvinceInfo, hitPoint);
        }
        else
        {
            Debug.Log("Interacted with " + interactedObject.GetInteractableType());
        }
    }

}