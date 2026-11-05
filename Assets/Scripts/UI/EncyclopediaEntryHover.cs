using System;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class EncyclopediaEntryHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action<bool> OnHover;
    public void OnPointerEnter(PointerEventData eventData) => OnHover?.Invoke(true);
    public void OnPointerExit(PointerEventData eventData) => OnHover?.Invoke(false);
}
