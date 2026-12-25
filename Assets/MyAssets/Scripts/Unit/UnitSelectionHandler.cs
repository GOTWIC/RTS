using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using Mirror;

public class UnitSelectionHandler : MonoBehaviour
{
    [SerializeField] private LayerMask layerMask = new LayerMask();
    [SerializeField] private RectTransform unitSelectionArea = null;

    // A drag shorter than this many pixels counts as a click
    private const float ClickThreshold = 5f;

    private Vector2 startPos;
    private bool isSelecting = false;
    
    private Camera mainCamera;
    private PlayerScript player;
    
    private List<Unit> selectedUnits = new List<Unit>();

    private void Start()
    {
        mainCamera = Camera.main;
    }

    private void Update()
    {
        if (Mouse.current == null || Keyboard.current == null) { return; }

        if(player == null)
        {
            // The local player does not exist until the server has spawned it
            if (NetworkClient.connection == null || NetworkClient.connection.identity == null) { return; }
            player = NetworkClient.connection.identity.GetComponent<PlayerScript>();
        }

        // Forget units that died while selected
        selectedUnits.RemoveAll(unit => unit == null);

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            // Clicks on the interface don't change the selection
            if (!isPointerOverUI()) { startSelectionArea(); }
        }
        else if (!isSelecting) { return; }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            clearSelectionArea();
        }
        else if (Mouse.current.leftButton.isPressed)
        {
            updateSelectionArea();
        }
    }

    public static bool isPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void startSelectionArea()
    {
        //Deselect all units unless shift is pressed

        if(!Keyboard.current.leftShiftKey.isPressed)
            removeSelections();

        isSelecting = true;
        unitSelectionArea.gameObject.SetActive(true);

        startPos = Mouse.current.position.ReadValue();

        updateSelectionArea();

    }

    private void updateSelectionArea()
    {
        // The mouse is in screen pixels, the box is in canvas units
        float scale = unitSelectionArea.GetComponentInParent<Canvas>().scaleFactor;
        Vector2 size = Mouse.current.position.ReadValue() - startPos;

        unitSelectionArea.sizeDelta = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) / scale;
        unitSelectionArea.anchoredPosition = (startPos + size / 2) / scale;
    }

    private void clearSelectionArea()
    {
        isSelecting = false;
        unitSelectionArea.gameObject.SetActive(false);

        Vector2 endPos = Mouse.current.position.ReadValue();

        // Single Select
        if((endPos - startPos).magnitude < ClickThreshold)
        {
            Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());

            if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, layerMask)) { return; }

            if (!hit.collider.TryGetComponent<Unit>(out Unit unit)) { return; }

            if (!unit.isOwned) { return; }


            // Shaky Code
            if (!selectedUnits.Contains(unit))
            {
                selectedUnits.Add(unit);
                unit.select();
            }
            else
            {
                selectedUnits.Remove(unit);
                unit.deselect();
            }

            /*
            foreach (Unit selectedUnit in selectedUnits)
            {
                selectedUnit.select();
            }
            */

            return;
        }

        // MultiSelect

        Vector2 min = Vector2.Min(startPos, endPos);
        Vector2 max = Vector2.Max(startPos, endPos);

        foreach(Unit unit in player.getUnits())
        {
            if(unit == null || selectedUnits.Contains(unit)) { continue; }

            Vector3 screenPosition = mainCamera.WorldToScreenPoint(unit.transform.position);

            if(screenPosition.x >= min.x && screenPosition.x <= max.x && screenPosition.y >= min.y && screenPosition.y <= max.y)
            {
                selectedUnits.Add(unit);
                unit.select();
            }
        }


    }

    private void removeSelections()
    {
        foreach (Unit selectedUnit in selectedUnits)
        {
            selectedUnit.deselect();
        }

        selectedUnits.Clear();
    }

    public List<Unit> getSelectedUnits()
    {
        return selectedUnits;
    }
}
