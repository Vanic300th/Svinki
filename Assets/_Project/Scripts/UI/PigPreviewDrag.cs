using System;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class PigPreviewDrag : MonoBehaviour, IDragHandler
{
    public event Action<float> Dragged;

    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta.x);
}
