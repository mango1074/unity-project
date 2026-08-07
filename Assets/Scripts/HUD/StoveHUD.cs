using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class StoveHUD : MonoBehaviour
{
    [SerializeField] Slider tempSlider;
    [SerializeField] Button button;
    [SerializeField] Text buttonText;
    [SerializeField] Image fill;
    [SerializeField] Text tempText;
    [SerializeField] Text resultText;
    [SerializeField] RectTransform successArea;
    [SerializeField] Text successStartText;
    [SerializeField] Text successEndText;
    [SerializeField] Image FoodImage;
    [SerializeField] ParticleSystem fireParticle;

    Color color;
    void LateUpdate()
    {
        if (Manager.Instance.temperature >= 90 - (Manager.Instance.stoveLevel - 1) * 5 &&
            Manager.Instance.temperature <= 110 + (Manager.Instance.stoveLevel - 1) * 5)
        {
            fill.color = Color.yellow;
            tempText.color = Color.yellow;
        }
        else if (Manager.Instance.temperature <= 90)
        {
            fill.color = Color.lightBlue; 
            tempText.color = Color.lightBlue;
        }
        else
        {
            fill.color = Color.red;
            tempText.color = Color.red;
        }
        tempSlider.value = Manager.Instance.temperature / 200;
        tempText.text = string.Format("{0}°", Manager.Instance.temperature);
        successStartText.text = string.Format("{0}°", 90 - (Manager.Instance.stoveLevel - 1) * 5);
        successEndText.text = string.Format("{0}°", 110 + (Manager.Instance.stoveLevel - 1) * 5);
    }
    public void HeatStart()
    {
        fireParticle.Play();
        buttonText.text = "중단하기";
    }
    public void HeatStop()
    {
        // 요리 자리에 요리 이름 들어갈 듯
        if (Manager.Instance.temperature >= 90 - (Manager.Instance.stoveLevel-1) * 5 && 
            Manager.Instance.temperature <= 110 + (Manager.Instance.stoveLevel-1) * 5)
        {
            resultText.color = Color.yellow;
            resultText.text = string.Format("최종상태: 요리 완성!");
            UnityEngine.ColorUtility.TryParseHtmlString("#C7CD90", out color);
            FoodImage.color = color;
        }
        else if (Manager.Instance.temperature <= 90)
        {
            resultText.color = Color.lightBlue;
            resultText.text = string.Format("최종상태: 덜 익은 요리");
        }
        else
        {
            resultText.color = Color.black;
            resultText.text = string.Format("최종상태: 탄 요리");
            UnityEngine.ColorUtility.TryParseHtmlString("#222222", out color);
            FoodImage.color = color;
        }
        fireParticle.Stop();
        buttonText.text = "요리 꺼내기";
    }
    public void PullFood()
    {
        button.interactable = false;
        // 인벤토리에 음식을 넣는 코드
    }
    public void StoveLevelUp()
    {
        Manager.Instance.stoveLevel += 1;
        // 크기 확장
        successArea.offsetMin = new Vector2(180 - (Manager.Instance.stoveLevel - 1) * 10, successArea.offsetMin.y);

        // 2. Right(x)와 Top(y) 수정
        // ★중요: 인스펙터의 Right 칸에 양수를 넣으려면 코드에서는 마이너스(-)를 붙여야 함!
        successArea.offsetMax = new Vector2(-180 + (Manager.Instance.stoveLevel - 1) * 10, successArea.offsetMax.y);
    }
    public void FoodImageChange(Item item)
    {
        FoodImage.sprite = item != null ? item.icon : null;
    }
    public void ShowMessage(string message)
    {
        resultText.text = message;
    }
    public void StoveHUDReset()
    {
        UnityEngine.ColorUtility.TryParseHtmlString("#FFFFFF", out color);
        FoodImage.color = color; // 색깔을 초기색깔로 변환
        button.interactable = true;
        Manager.Instance.temperature = 0;
        buttonText.text = "가열 시작";
        resultText.text = "";
    }
}
