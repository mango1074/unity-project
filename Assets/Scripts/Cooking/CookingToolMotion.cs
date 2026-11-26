using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Input-driven tool movement in the world and in the cooking card.</summary>
[DisallowMultipleComponent]
public sealed class CookingToolMotion : MonoBehaviour
{
    [SerializeField] private Sprite worldBaseSprite;
    [SerializeField] private Sprite worldMovingSprite;
    [SerializeField] private Sprite worldWaterSprite;

    private ItemProcessType process;
    private bool initialized;
    private SpriteRenderer source, movingPart, water, ingredient;
    private Sprite originalSprite, restingSprite;
    private Image food, waterUI;
    private readonly List<RectTransform> movingUI = new List<RectTransform>();
    private readonly List<Vector3> uiPositions = new List<Vector3>();
    private readonly List<Quaternion> uiRotations = new List<Quaternion>();
    private Vector3 foodPosition, foodScale;
    private Quaternion foodRotation;
    private float actionTime = -1f;
    private float waterFill;
    private const float ChopDuration = 0.24f;
    private const float FlipDuration = 0.52f;

    public bool IsActing => actionTime >= 0f;
    internal Sprite EquipmentPreview => originalSprite;

    public static CookingToolMotion Attach(MonoBehaviour station, ItemProcessType type, Image preview)
    {
        var motion = station.GetComponent<CookingToolMotion>();
        if (motion == null) motion = station.gameObject.AddComponent<CookingToolMotion>();
        if (motion.initialized) return motion;
        motion.initialized = true;
        motion.process = type;
        motion.food = preview;
        motion.source = station.GetComponent<SpriteRenderer>();
        if (motion.source != null) motion.originalSprite = motion.source.sprite;
        motion.BuildWorld();
        motion.BuildUI();
        motion.ResetMotion();
        motion.ApplyRestingSprite();
        return motion;
    }

    private static Sprite Load(string name) => Resources.Load<Sprite>("CookingMotion/" + name);

    private SpriteRenderer WorldLayer(string name, Sprite sprite, int order)
    {
        var obj = new GameObject(name, typeof(SpriteRenderer));
        obj.transform.SetParent(transform, false);
        var renderer = obj.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        if (source != null)
        {
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + order;
        }
        renderer.enabled = sprite != null;
        return renderer;
    }

    private void BuildWorld()
    {
        if (process == ItemProcessType.Slice)
        {
            restingSprite = worldBaseSprite != null ? worldBaseSprite : Load("SliceBoard");
            var knife = worldMovingSprite != null ? worldMovingSprite : Load("Knife");
            movingPart = WorldLayer("MovingKnife", knife, 3);
        }
        else if (process == ItemProcessType.Fry)
        {
            restingSprite = worldBaseSprite != null ? worldBaseSprite : Load("FryBase");
            var pan = worldMovingSprite != null ? worldMovingSprite : Load("FryPan");
            movingPart = WorldLayer("MovingPan", pan, 2);
        }
        else if (process == ItemProcessType.Boil)
        {
            var fill = worldWaterSprite != null ? worldWaterSprite : Load("PotWater");
            water = WorldLayer("PotWater", fill, 1);
        }

        if (process == ItemProcessType.Slice || process == ItemProcessType.Fry)
            ingredient = WorldLayer("CookingIngredient", null, process == ItemProcessType.Slice ? 2 : 3);
    }

    private void BuildUI()
    {
        if (food == null) return;
        foodPosition = food.rectTransform.localPosition;
        foodScale = food.rectTransform.localScale;
        foodRotation = food.rectTransform.localRotation;
        var stage = food.transform.parent;
        if (process == ItemProcessType.Slice)
        {
            RememberUI(stage.Find("KnifeBlade") as RectTransform);
            RememberUI(stage.Find("KnifeHandle") as RectTransform);
            foreach (var part in movingUI) part.SetAsLastSibling();
        }
        else if (process == ItemProcessType.Fry)
            RememberUI(stage.Find("FryingPan") as RectTransform);
        else if (process == ItemProcessType.Boil)
        {
            var pot = stage.Find("CookingPot") as RectTransform;
            if (pot == null) return;
            var obj = new GameObject("FillingWater", typeof(RectTransform), typeof(Image));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(stage, false);
            rect.anchorMin = pot.anchorMin;
            rect.anchorMax = pot.anchorMax;
            rect.pivot = pot.pivot;
            rect.anchoredPosition = pot.anchoredPosition;
            rect.sizeDelta = new Vector2(230f, 230f);
            rect.SetSiblingIndex(pot.GetSiblingIndex() + 1);
            waterUI = obj.GetComponent<Image>();
            waterUI.sprite = Load("PotWaterUI");
            waterUI.type = Image.Type.Filled;
            waterUI.fillMethod = Image.FillMethod.Vertical;
            waterUI.fillOrigin = 0;
            waterUI.raycastTarget = false;
        }
    }

    private void RememberUI(RectTransform rect)
    {
        if (rect == null) return;
        movingUI.Add(rect);
        uiPositions.Add(rect.localPosition);
        uiRotations.Add(rect.localRotation);
    }

    public void Begin(Item item)
    {
        ResetMotion();
        if (ingredient != null && item != null && item.icon != null)
        {
            ingredient.sprite = item.icon;
            float size = Mathf.Max(item.icon.bounds.size.x, item.icon.bounds.size.y);
            ingredient.transform.localScale = Vector3.one * (0.34f / Mathf.Max(0.01f, size));
            ingredient.enabled = true;
        }
        Pose(0f, 0f);
    }

    public void Chop() { if (process == ItemProcessType.Slice) actionTime = 0f; }
    public void Flip() { if (process == ItemProcessType.Fry) actionTime = 0f; }

    public void SetWaterFill(float amount)
    {
        waterFill = Mathf.Clamp01(amount);
        if (water != null)
        {
            water.enabled = waterFill > 0f;
            water.transform.localScale = new Vector3(1f, Mathf.Lerp(0.12f, 1f, waterFill), 1f);
            // Custom fill art pivots at the bottom of the pot cavity.
            water.transform.localPosition = worldWaterSprite != null
                ? Vector3.zero
                : Vector3.down * ((1f - waterFill) * 0.25f);
        }
        if (waterUI != null)
        {
            waterUI.fillAmount = waterFill;
            waterUI.enabled = waterFill > 0f;
        }
    }

    public void StopAction()
    {
        actionTime = -1f;
        Pose(0f, 0f);
    }

    public void ResetMotion()
    {
        StopAction();
        SetWaterFill(0f);
        if (ingredient != null) ingredient.enabled = false;
    }

    private void Update()
    {
        if (actionTime < 0f) return;
        actionTime += Time.deltaTime;
        float duration = process == ItemProcessType.Slice ? ChopDuration : FlipDuration;
        float t = Mathf.Clamp01(actionTime / duration);
        if (process == ItemProcessType.Slice)
        {
            // Lift, strike quickly, then recover; the board stays stationary.
            float lift = t < 0.35f ? t / 0.35f : Mathf.Clamp01(1f - (t - 0.35f) / 0.2f);
            float impact = t > 0.5f && t < 0.8f ? Mathf.Sin((t - 0.5f) / 0.3f * Mathf.PI) : 0f;
            Pose(lift, impact);
        }
        else Pose(Mathf.Sin(t * Mathf.PI), t);
        if (t >= 1f) StopAction();
    }

    private void Pose(float lift, float phase)
    {
        bool chop = process == ItemProcessType.Slice;
        float angle = chop ? -28f * lift + 8f * phase : -22f * lift;
        var rotation = Quaternion.Euler(0f, 0f, angle);
        if (movingPart != null)
        {
            movingPart.transform.localPosition = new Vector3(chop ? -0.08f * lift : -0.09f * lift,
                chop ? 0.3f * lift - 0.04f * phase : 0.14f * lift, 0f);
            movingPart.transform.localRotation = rotation;
        }
        if (ingredient != null)
        {
            ingredient.transform.localPosition = new Vector3(chop ? 0f : -0.12f, 0.14f + (chop ? -0.025f * phase : 0.55f * lift), 0f);
            ingredient.transform.localRotation = Quaternion.Euler(0f, 0f, chop ? 0f : 360f * phase);
        }
        Vector3 pivot = chop ? new Vector3(145f, 65f, 0f) : Vector3.zero;
        var uiRotation = Quaternion.Euler(0f, 0f, chop ? -12f * lift + 8f * phase : angle);
        Vector3 delta = chop ? new Vector3(-18f * lift - 120f * phase, 22f * lift - 75f * phase, 0f)
            : new Vector3(-20f * lift, 28f * lift, 0f);
        for (int i = 0; i < movingUI.Count; i++)
        {
            if (movingUI[i] == null) continue;
            movingUI[i].localPosition = pivot + uiRotation * (uiPositions[i] - pivot) + delta;
            movingUI[i].localRotation = uiRotation * uiRotations[i];
        }
        if (food != null)
        {
            food.rectTransform.localPosition = foodPosition + (chop ? Vector3.down * (3f * phase) : Vector3.up * (95f * lift));
            food.rectTransform.localRotation = foodRotation * Quaternion.Euler(0f, 0f, chop ? 0f : 360f * phase);
            food.rectTransform.localScale = foodScale + (chop ? new Vector3(0.08f * phase, -0.08f * phase, 0f) : Vector3.zero);
        }
    }

    private void ApplyRestingSprite()
    {
        if (source != null && restingSprite != null) source.sprite = restingSprite;
        if (movingPart != null) movingPart.enabled = true;
    }

    private void OnEnable() => ApplyRestingSprite();
    private void OnDisable()
    {
        ResetMotion();
        if (source != null) source.sprite = originalSprite;
        if (movingPart != null) movingPart.enabled = false;
    }

    private void OnDestroy()
    {
        if (source != null) source.sprite = originalSprite;
        if (waterUI != null) Destroy(waterUI.gameObject);
    }
}
