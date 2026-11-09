using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class TavernPixelCursor : MonoBehaviour
{
    private static readonly Vector2 Hotspot = new Vector2(7, 5);
    private RawImage image;
    private bool ownsCursor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var texture = Resources.Load<Texture2D>("TavernUI/TavernDefaultCursor");
        if (texture == null) return;

        var root = new GameObject("TavernPixelCursor", typeof(RectTransform), typeof(Canvas));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        canvas.pixelPerfect = true;

        var icon = new GameObject("Pointer", typeof(RectTransform), typeof(RawImage));
        icon.transform.SetParent(root.transform, false);
        var graphic = icon.GetComponent<RawImage>();
        graphic.texture = texture;
        graphic.raycastTarget = false;
        graphic.enabled = false;
        graphic.rectTransform.anchorMin = graphic.rectTransform.anchorMax = Vector2.zero;
        graphic.rectTransform.pivot = new Vector2(0, 1);

        root.AddComponent<TavernPixelCursor>().image = graphic;
        DontDestroyOnLoad(root);
    }

    private void LateUpdate()
    {
        var mouse = Mouse.current;
        if (!Application.isFocused || mouse == null || Cursor.lockState == CursorLockMode.Locked)
        {
            RestoreSystemCursor();
            return;
        }

        var pointer = mouse.position.ReadValue();
        if (pointer.x < 0 || pointer.x >= Screen.width || pointer.y < 0 || pointer.y >= Screen.height)
        {
            RestoreSystemCursor();
            return;
        }

        if (!ownsCursor)
        {
            if (!Cursor.visible) return;
            Cursor.visible = false;
            ownsCursor = true;
        }

        int scale = Mathf.Clamp(Mathf.RoundToInt(Screen.dpi / 96f), 1, 3);
        var rect = image.rectTransform;
        rect.sizeDelta = new Vector2(image.texture.width * scale, image.texture.height * scale);
        rect.anchoredPosition = new Vector2(Mathf.Round(pointer.x) - Hotspot.x * scale,
            Mathf.Round(pointer.y) + Hotspot.y * scale);
        image.enabled = true;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) RestoreSystemCursor();
    }

    private void OnDisable() => RestoreSystemCursor();

    private void RestoreSystemCursor()
    {
        if (image != null) image.enabled = false;
        if (!ownsCursor) return;
        Cursor.visible = true;
        ownsCursor = false;
    }
}
