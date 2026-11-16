using UnityEngine.EventSystems;

public class MainMenuButton : UnityEngine.UI.Button
{
    private bool pointerInside;
    private bool selectedWithPointer;

    public override void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        base.OnPointerEnter(eventData);
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        base.OnPointerExit(eventData);
    }

    public override void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && IsInteractable())
        {
            selectedWithPointer = true;
        }

        base.OnPointerDown(eventData);
    }

    public override void OnSelect(BaseEventData eventData)
    {
        selectedWithPointer = eventData is PointerEventData;
        base.OnSelect(eventData);
    }

    protected override void InstantClearState()
    {
        pointerInside = false;
        selectedWithPointer = false;
        base.InstantClearState();
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        // Pointer focus stays available for keyboard navigation but should not keep the hover art visible.
        if (state == SelectionState.Selected && selectedWithPointer)
        {
            state = pointerInside ? SelectionState.Highlighted : SelectionState.Normal;
        }

        base.DoStateTransition(state, instant);
    }
}
