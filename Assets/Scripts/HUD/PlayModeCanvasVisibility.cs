using UnityEngine;

// 편집 중에는 Canvas를 꺼 두고, 게임이 시작될 때 표시 기능만 켭니다.
// UI 오브젝트 자체를 끄지 않아 단축키와 관리자 연결은 유지됩니다.
[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
public class PlayModeCanvasVisibility : MonoBehaviour
{
    [SerializeField] private Canvas[] runtimeCanvases;

    private void Awake()
    {
        if (runtimeCanvases == null) return;

        foreach (Canvas target in runtimeCanvases)
        {
            if (target != null) target.enabled = true;
        }
    }
}
