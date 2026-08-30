using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

[AddComponentMenu("Cooking/Stove HUD")]
public class StoveHUD : MonoBehaviour
{
    [SerializeField] private Slider tempSlider;
    [SerializeField] private Button button;
    [SerializeField] private Text buttonText;
    [SerializeField] private Image fill;
    [SerializeField] private Text tempText;
    [SerializeField] private Text resultText;
    [SerializeField] private RectTransform successArea;
    [SerializeField] private Text successStartText;
    [SerializeField] private Text successEndText;
    [FormerlySerializedAs("FoodImage")]
    [SerializeField] private Image foodImage;
    [SerializeField] private ParticleSystem fireParticle;

    private Stove stove;
    private readonly Color defaultFoodColor = Color.white;

    public void Bind(Stove sourceStove)
    {
        stove = sourceStove;
    }

    private void LateUpdate()
    {
        if (stove == null)
        {
            return;
        }

        float temperature = stove.CurrentTemperature;

        if (fill != null && tempText != null)
        {
            if (stove.IsSuccessfulTemperature())
            {
                fill.color = Color.yellow;
                tempText.color = Color.yellow;
            }
            else if (temperature < stove.SuccessMinimum)
            {
                fill.color = Color.lightBlue;
                tempText.color = Color.lightBlue;
            }
            else
            {
                fill.color = Color.red;
                tempText.color = Color.red;
            }
        }

        if (tempSlider != null)
        {
            tempSlider.value = temperature / Mathf.Max(1f, stove.MaximumTemperature);
        }

        if (tempText != null)
        {
            tempText.text = $"{temperature:0}°";
        }

        if (successStartText != null)
        {
            successStartText.text = $"{stove.SuccessMinimum:0}°";
        }

        if (successEndText != null)
        {
            successEndText.text = $"{stove.SuccessMaximum:0}°";
        }

        UpdateSuccessArea();
    }

    public void HeatStart()
    {
        fireParticle?.Play();

        if (buttonText != null)
        {
            buttonText.text = "중단하기";
        }

        if (button != null)
        {
            button.interactable = true;
        }
    }

    public void HeatStop()
    {
        if (stove == null)
        {
            return;
        }

        if (stove.IsSuccessfulTemperature())
        {
            SetResult(Color.yellow, "최종상태: 요리 완성!");

            if (ColorUtility.TryParseHtmlString("#C7CD90", out Color cookedColor) && foodImage != null)
            {
                foodImage.color = cookedColor;
            }
        }
        else if (stove.CurrentTemperature < stove.SuccessMinimum)
        {
            SetResult(Color.lightBlue, "최종상태: 덜 익은 요리");
        }
        else
        {
            SetResult(Color.black, "최종상태: 탄 요리");

            if (ColorUtility.TryParseHtmlString("#222222", out Color burntColor) && foodImage != null)
            {
                foodImage.color = burntColor;
            }
        }

        fireParticle?.Stop();

        if (buttonText != null)
        {
            buttonText.text = "요리 꺼내기";
        }
    }

    public void StoveLevelUp()
    {
        if (Manager.Instance == null)
        {
            return;
        }

        Manager.Instance.stoveLevel += 1;
        UpdateSuccessArea();
    }

    public void FoodImageChange(Item item)
    {
        if (foodImage != null)
        {
            foodImage.sprite = item != null ? item.icon : null;
            foodImage.color = defaultFoodColor;
            foodImage.preserveAspect = true;
            foodImage.enabled = item != null && item.icon != null;
        }
    }

    public void ShowMessage(string message)
    {
        if (resultText != null)
        {
            resultText.text = message;
        }
    }

    public void StoveHUDReset()
    {
        if (foodImage != null)
        {
            foodImage.color = defaultFoodColor;
            foodImage.sprite = null;
            foodImage.preserveAspect = true;
            foodImage.enabled = false;
        }

        if (button != null)
        {
            button.interactable = true;
        }

        if (buttonText != null)
        {
            buttonText.text = "가열 시작";
        }

        if (resultText != null)
        {
            resultText.text = string.Empty;
        }

        fireParticle?.Stop();
    }

    private void SetResult(Color color, string message)
    {
        if (resultText == null)
        {
            return;
        }

        resultText.color = color;
        resultText.text = message;
    }

    private void UpdateSuccessArea()
    {
        if (stove == null || successArea == null)
        {
            return;
        }

        float maximumTemperature = Mathf.Max(1f, stove.MaximumTemperature);
        successArea.anchorMin = new Vector2(stove.SuccessMinimum / maximumTemperature, 0f);
        successArea.anchorMax = new Vector2(stove.SuccessMaximum / maximumTemperature, 1f);
        successArea.offsetMin = Vector2.zero;
        successArea.offsetMax = Vector2.zero;
    }
}
