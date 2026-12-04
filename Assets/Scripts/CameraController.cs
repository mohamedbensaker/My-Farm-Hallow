using UnityEngine;

public class CameraController : MonoBehaviour
{
    public float offsetZ = 5f;
    public float smoothing = 2f;

    //player transform component
    Transform playerPos;

    void Start()
    {
        //Find the player gameobject in the scene and get its transform component
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) playerPos = player.transform;
    }

    // LateUpdate so the camera moves after the player (no jitter)
    void LateUpdate()
    {
        FollowPlayer();
    }

    //Following the player
    void FollowPlayer()
    {
        if (playerPos == null) return;

        //Position the camera should be in
        Vector3 targetPosition = new Vector3(playerPos.position.x, transform.position.y, playerPos.position.z - offsetZ);

        //Set the position accordingly
        transform.position = Vector3.Lerp(transform.position, targetPosition, smoothing * Time.deltaTime);
    }
}
