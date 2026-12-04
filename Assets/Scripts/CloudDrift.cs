using UnityEngine;

/// <summary>Slowly moves a cloud across the sky and wraps it round.</summary>
public class CloudDrift : MonoBehaviour
{
    public float speed = 0.8f;
    public float wrap = 180f;

    void Update()
    {
        Vector3 p = transform.position;
        p.x += speed * Time.deltaTime;
        if (p.x > wrap) p.x -= wrap * 2f;
        transform.position = p;
    }
}
