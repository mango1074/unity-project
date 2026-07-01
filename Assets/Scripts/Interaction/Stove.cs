using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections; // 코루틴을 쓰기 위해 넣음

public class Stove : MonoBehaviour
{
    [SerializeField] private RectTransform stoveUI;
    [SerializeField] private StoveHUD stoveHUD;

    private bool isHeating = false;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }
        // 1. 키보드가 연결되어 있는지 안전하게 확인
        if (Keyboard.current == null)
        {
            return;
        }
        if (Keyboard.current.eKey.wasPressedThisFrame && stoveUI.localScale == Vector3.zero)
        {
            Show();
        }
        if (Keyboard.current.escapeKey.wasPressedThisFrame && stoveUI.localScale == Vector3.one)
        {
            Hide();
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
        if (isHeating == false)
        {
            stoveHUD.HeatText();
            StartCoroutine(HeatUpRoutine());
        }
        else
        {
            isHeating = false;
            stoveHUD.ButtonInActive();
            if (Manager.Instance.temperature >= 90 && Manager.Instance.temperature <= 110)
            {
                Debug.Log("성공!");
            }
            else if (Manager.Instance.temperature <= 90)
            {
                Debug.Log("덜 익었음");
            }
            else
            {
                Debug.Log("탔음");
            }
        }
    }

    // 온도를 지속적으로 올리는 코루틴 함수
    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;
        Debug.Log("오븐 코루틴 시작!");

        // 예: 온도가 180도가 될 때까지 반복 실행
        while (true)
        {
            if (isHeating == false)
            {
                break;
            }
            Manager.Instance.temperature += 1f; // 원하는 만큼 온도 증가
            Debug.Log($"현재 온도: {Manager.Instance.temperature}도");

            // 0.1초 동안 실행을 잠시 멈췄다가 다음 줄로 진행 (원하는 시간 조절 가능)
            yield return new WaitForSeconds(0.1f);
        }
    }
}
