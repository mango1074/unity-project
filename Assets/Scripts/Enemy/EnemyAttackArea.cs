using UnityEngine;

public class EnemyAttackArea : MonoBehaviour
{
    private SpriteRenderer sr;
    private float duration;
    private float timer;
    private bool isShowing=false;
    private Rigidbody2D followBody;
    private Vector2 followOffset;
    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }
    public void Setup(Vector2 pos, float width, float height, float duration)
    {
        followBody = null; // 풀에서 다시 꺼낼 때 이전 적과의 연결을 해제한다.
        this.duration = duration;
        transform.localScale = new Vector3(width, height, 1f);
        transform.position = pos;

        timer=0;
        isShowing=true;
        Color color = sr.color;
        color.a = 0f;
        sr.color = color;
    }
    public void Follow(Rigidbody2D body, Vector2 offset)
    {
        followBody = body;
        followOffset = offset;
    }
    void LateUpdate()
    {
        // 실제 폭발 판정과 같은 Rigidbody 위치와 중심 보정값을 사용한다.
        if (isShowing && followBody != null)
            transform.position = followBody.position + followOffset;
    }
    void Update()
    {
        if(!isShowing)
            return;
        
        timer+=Time.deltaTime;
        Color color = sr.color;
        color.a = Mathf.Clamp01(timer/duration);
        sr.color = color;
        if (timer >= duration)
        {
            isShowing = false;
            gameObject.SetActive(false);
        }
    }
    public void Stop()
    {
        isShowing = false;
        gameObject.SetActive(false);
    }
    void OnDisable()
    {
        isShowing = false;
        followBody = null;
    }
}
