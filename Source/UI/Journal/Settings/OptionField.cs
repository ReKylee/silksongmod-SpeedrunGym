using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Journal;

/// <summary>
/// Keeps the whole choice on one tab stop. Left and right change the value.
/// Up and down still move between journal controls.
/// </summary>
internal sealed class OptionField : Selectable, IPointerClickHandler, ISubmitHandler {
    internal Action<int> Change = null!;

    public override void OnMove(AxisEventData eventData) {
        if (eventData.moveDir is MoveDirection.Left or MoveDirection.Right) {
            Change(eventData.moveDir == MoveDirection.Left ? -1 : 1);
            eventData.Use();
        } else base.OnMove(eventData);
    }

    public void OnSubmit(BaseEventData eventData) => Change(1);

    public void OnPointerClick(PointerEventData eventData) {
        if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
        var field = (RectTransform)transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(field, eventData.position,
                eventData.pressEventCamera, out var point))
            Change(point.x < field.rect.center.x ? -1 : 1);
    }
}
