using UnityEngine;

/// <summary>Procedural idle for villagers whose Animator is disabled: breathing, arm sway, head bob, and turning to face the player when near.</summary>
public class NpcIdle : MonoBehaviour
{
    Transform spine, head, shoulderL, shoulderR;
    Quaternion spine0, head0, shL0, shR0;
    float baseYaw, phase;
    Transform player;
    Npc npc;
    NpcAnimator anim;
    public static float FrontOffset = 180f;

    void Start()
    {
        foreach (var t in GetComponentsInChildren<Transform>())
        {
            string n = t.name;
            if (n == "Shoulder_L") shoulderL = t;
            else if (n == "Shoulder_R") shoulderR = t;
            else if (head == null && n.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<SkinnedMeshRenderer>() == null && t.GetComponent<MeshRenderer>() == null) head = t;
            else if (spine == null && n.IndexOf("Spine", System.StringComparison.OrdinalIgnoreCase) >= 0) spine = t;
        }
        if (spine != null) spine0 = spine.localRotation;
        if (head != null) head0 = head.localRotation;
        if (shoulderL != null) shL0 = shoulderL.localRotation;
        if (shoulderR != null) shR0 = shoulderR.localRotation;
        baseYaw = transform.eulerAngles.y;
        phase = Random.value * 6.28f;
        npc = GetComponent<Npc>();
    }

    void Update()
    {
        if (player == null)
        {
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        float targetYaw = baseYaw;
        if (player != null)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.magnitude < 4.5f && d.sqrMagnitude > 0.01f)
                targetYaw = Quaternion.LookRotation(d).eulerAngles.y + FrontOffset;
        }
        float y = Mathf.LerpAngle(transform.eulerAngles.y, targetYaw, 4f * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, y, 0f);
    }

    void LateUpdate()
    {
        // Real animations (Idle / Wave / Talk) are running: leave the bones to the Animator
        if (anim == null) anim = GetComponent<NpcAnimator>();
        if (anim != null && anim.Animated) return;

        float t = Time.time * 1.6f + phase;
        float breathe = Mathf.Sin(t);
        bool talking = npc != null && Dialogue.Typing && Dialogue.Speaker == npc.npcName;
        float nod = talking ? Mathf.Sin(Time.time * 15f) * 5f : 0f;
        if (spine != null) spine.localRotation = spine0 * Quaternion.Euler(breathe * 1.2f, 0f, 0f);
        if (head != null) head.localRotation = head0 * Quaternion.Euler(Mathf.Sin(t * 0.5f) * 2f + nod, Mathf.Sin(t * 0.3f) * 5f, 0f);
        if (shoulderL != null) shoulderL.localRotation = shL0 * Quaternion.Euler(0f, 0f, breathe * 2f);
        if (shoulderR != null) shoulderR.localRotation = shR0 * Quaternion.Euler(0f, 0f, -breathe * 2f);
    }
}
