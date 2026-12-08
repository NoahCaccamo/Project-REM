using KinematicCharacterController.Examples;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Yarn.Unity;

/// <summary>
/// Lets the player drive Yarn Spinner dialogue with the keyboard while talking to an NPC.
/// WASD changes the selected option, the confirm keys submit the option or advance the line.
/// Add one to any object in the scene (e.g. next to the DialogueRunner).
/// </summary>
public class DialogueWASDInput : MonoBehaviour
{
    [SerializeField] private LineAdvancer lineAdvancer;
    [SerializeField] private KeyCode[] confirmKeys = { KeyCode.E, KeyCode.Space, KeyCode.Return };

    private bool wasInDialogue;
    private BaseInputModule inputModule;

    private void Awake()
    {
        if (lineAdvancer == null)
        {
            lineAdvancer = FindAnyObjectByType<LineAdvancer>();
        }
    }

    private void Update()
    {
        bool inDialogue = ExamplePlayer.Instance != null && ExamplePlayer.Instance.InDialogue;

        if (inDialogue != wasInDialogue)
        {
            SetUIModuleEnabled(!inDialogue);
            wasInDialogue = inDialogue;
        }

        if (!inDialogue || EventSystem.current == null) return;

        if (Input.GetKeyDown(KeyCode.W)) Navigate(Vector2.up);
        else if (Input.GetKeyDown(KeyCode.S)) Navigate(Vector2.down);
        else if (Input.GetKeyDown(KeyCode.A)) Navigate(Vector2.left);
        else if (Input.GetKeyDown(KeyCode.D)) Navigate(Vector2.right);

        if (ConfirmPressed())
        {
            Confirm();
        }
    }

    private void OnDisable()
    {
        // Never leave the UI input module switched off
        if (wasInDialogue)
        {
            SetUIModuleEnabled(true);
            wasInDialogue = false;
        }
    }

    private bool ConfirmPressed()
    {
        for (int i = 0; i < confirmKeys.Length; i++)
        {
            if (Input.GetKeyDown(confirmKeys[i])) return true;
        }
        return false;
    }

    // The EventSystem's own module would also move the selection with WASD (Horizontal/Vertical axes)
    // and submit on Space/Enter, which would double up with this script, so it's paused during dialogue.
    private void SetUIModuleEnabled(bool value)
    {
        if (EventSystem.current == null) return;

        if (inputModule == null)
        {
            inputModule = EventSystem.current.currentInputModule != null
                ? EventSystem.current.currentInputModule
                : EventSystem.current.GetComponent<BaseInputModule>();
        }
        if (inputModule != null)
        {
            inputModule.enabled = value;
        }
    }

    private Selectable GetSelected()
    {
        GameObject go = EventSystem.current.currentSelectedGameObject;
        if (go == null || !go.activeInHierarchy) return null;
        return go.GetComponent<Selectable>();
    }

    private void Navigate(Vector2 direction)
    {
        Selectable current = GetSelected();

        if (current == null)
        {
            // Nothing selected yet: pick the top-most visible option
            Selectable first = FindTopSelectable();
            if (first != null)
            {
                EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
            return;
        }

        Selectable next = null;
        if (direction == Vector2.up) next = current.FindSelectableOnUp();
        else if (direction == Vector2.down) next = current.FindSelectableOnDown();
        else if (direction == Vector2.left) next = current.FindSelectableOnLeft();
        else if (direction == Vector2.right) next = current.FindSelectableOnRight();

        if (next != null)
        {
            EventSystem.current.SetSelectedGameObject(next.gameObject);
        }
    }

    private void Confirm()
    {
        Selectable current = GetSelected();

        if (current != null && current.IsInteractable())
        {
            // Options are on screen: submit the highlighted one
            ExecuteEvents.Execute(current.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            return;
        }

        if (lineAdvancer != null)
        {
            lineAdvancer.RequestNextContent();
        }
    }

    private static Selectable FindTopSelectable()
    {
        Selectable best = null;
        float bestY = float.NegativeInfinity;

        List<Selectable> all = Selectable.allSelectablesArray.Length > 0
            ? new List<Selectable>(Selectable.allSelectablesArray)
            : new List<Selectable>();

        foreach (Selectable s in all)
        {
            if (s == null || !s.isActiveAndEnabled || !s.IsInteractable()) continue;

            float y = s.transform.position.y;
            if (y > bestY)
            {
                bestY = y;
                best = s;
            }
        }
        return best;
    }
}