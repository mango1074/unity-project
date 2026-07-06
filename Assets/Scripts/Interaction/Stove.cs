using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class Stove : MonoBehaviour
{
    [SerializeField] private RectTransform stoveUI; // 보이고 안보이게 하기용
    [SerializeField] private StoveHUD stoveHUD;
    [SerializeField] private GameObject Outline;
    [SerializeField] private FoodData foodData;

    private WaitForSeconds waitLong;
    private WaitForSeconds waitShort;
    private int waitNum=1;
    private bool isPlayerInside = false;
    private bool isHeating = false;
    private bool HeatEnd = false;
    private bool FoodPulled = false;
    private void Awake()
    {
        waitLong = new WaitForSeconds(0.1f);
        waitShort = new WaitForSeconds(0.001f);
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = true;
            Outline.SetActive(true);
        }
    }
    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = false;
            Outline.SetActive(false);
        }
    }
    private void Update()
    {
        if (isPlayerInside)
        {
            // 1. 키보드가 연결되어 있는지 안전하게 확인
            if (Keyboard.current == null)
            {
                return;
            }
            // e키 눌렀을 때 화면 안켜져 있으면 UI 띄우고 플레이어 못 움직이게 함
            // (나중에 요리 들고 e키 누르면 요리가 들어가는 걸 따로 작성할 예정)
            if (Keyboard.current.eKey.wasPressedThisFrame && stoveUI.localScale == Vector3.zero)
            {
                Manager.Instance.Interacting = true;
                Show();
            }
            if (Keyboard.current.escapeKey.wasPressedThisFrame && stoveUI.localScale == Vector3.one)
            {
                Manager.Instance.Interacting = false;
                Hide();

                if (FoodPulled)
                {
                    stoveHUD.StoveHUDReset();
                    isHeating = false;
                    HeatEnd = false;
                    FoodPulled = false;
                }
            }
        }
    }
    public void Show()
    {
        stoveUI.localScale = Vector3.one;
    }
    public void Hide()
    {
        stoveUI.localScale = Vector3.zero;
    }
    public void OnClick()
    {
        if (isHeating == false && HeatEnd == false)
        {
            stoveHUD.HeatStart();
            StartCoroutine(HeatUpRoutine());
        }
        else if (isHeating == true && HeatEnd == false)
        {
            isHeating = false;
            HeatEnd = true;
            stoveHUD.HeatStop();
        }
        else
        {
            FoodPulled = true;
            stoveHUD.PullFood();
        }
    }

    // 온도를 지속적으로 올리는 코루틴 함수
    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;

        switch (foodData.foodId)
        {
            case 0:
                // 온도가 200도가 될 때까지 반복 실행
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f; // 원하는 만큼 온도 증가

                    // 0.1초 동안 실행을 잠시 멈췄다가 다음 줄로 진행
                    yield return waitLong;
                }
                break;
            case 1:
                Manager.Instance.temperature = 200f;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature <=0)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature -= 1f;

                    yield return waitLong;
                }
                break;
            case 2:
                waitNum = 100;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f;
                    for (int i=0;i<waitNum; i++) yield return waitShort;
                    if (waitNum>1) waitNum--;
                }
                break;
            case 3:
                waitNum = 1;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f;

                    for (int i = 0; i < waitNum; i++) yield return waitShort;
                    waitNum++;
                }
                break;
        }
    }
}
