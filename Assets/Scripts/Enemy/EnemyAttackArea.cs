using UnityEngine;

public class EnemyAttackArea : MonoBehaviour
{
    private SpriteRenderer sr;
    private float duration;
    private float timer;
    private bool isShowing=false;
    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }
    public void Setup(Vector2 pos, float width, float height, float duration)
    {
        this.duration = duration;
        transform.localScale = new Vector3(width, height, 1f);
        transform.position = pos;

        timer=0;
        isShowing=true;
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
}
