using UnityEngine;
using UnityEngine.UI;

public class StoveHUD : MonoBehaviour
{
    Slider tempSlider;
    Button button;
    Text buttonText;
    private void Awake()
    {
        tempSlider = GetComponentInChildren<Slider>();
        button = GetComponentInChildren<Button>();
        buttonText = GetComponentsInChildren<Text>()[0];
    }

    void LateUpdate()
    {
        tempSlider.value = Manager.Instance.temperature / 200;
    }
    public void HeatText()
    {
        buttonText.text = "중단하기";
    }
    public void ButtonInActive()
    {
        button.interactable = false;
    }
}
