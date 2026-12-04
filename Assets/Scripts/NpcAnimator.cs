using UnityEngine;

/// <summary>
/// Gives a villager real animations: idles, waves when the player walks up, and talks while their
/// dialogue is on screen. Uses Resources/Animation/NPC.controller (made by Farm > Setup Animations).
/// If the controller or a humanoid avatar is missing, it does nothing and NpcIdle's procedural idle is used instead.
/// </summary>
public class NpcAnimator : MonoBehaviour
{
    public bool Animated { get; private set; }

    Animator animator;
    Npc npc;
    Transform player;
    bool playerNear;
    float nextWave;
    bool talking;

    const float WaveDistance = 5f;
    const float LeaveDistance = 8f;
    const float WaveCooldown = 25f;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int WaveHash = Animator.StringToHash("Wave");
    static readonly int TalkHash = Animator.StringToHash("Talk");

    void Start()
    {
        npc = GetComponent<Npc>();
        animator = GetComponentInChildren<Animator>(true);
        var ctrl = Resources.Load<RuntimeAnimatorController>("Animation/NPC");
        if (animator == null || ctrl == null || animator.avatar == null || !animator.avatar.isHuman) return;

        animator.runtimeAnimatorController = ctrl;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        animator.enabled = true;
        animator.Play(IdleHash, 0, Random.value);   // desync the villagers
        Animated = true;
    }

    void Update()
    {
        if (!Animated) return;

        if (player == null)
        {
            var pc = PlayerController.Local != null ? PlayerController.Local : FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        // Talk while this villager's line is on screen
        bool speaking = npc != null && Dialogue.Active && Dialogue.Speaker == npc.npcName;
        if (speaking && !talking)
        {
            talking = true;
            Fade(TalkHash);
        }
        else if (!speaking && talking)
        {
            talking = false;
            Fade(IdleHash);
        }
        if (talking || player == null || IntroStory.Playing) return;

        // Wave when the player comes over (not again until they have walked away and the cooldown passed)
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        float dist = d.magnitude;
        if (!playerNear && dist < WaveDistance)
        {
            playerNear = true;
            if (Time.time >= nextWave)
            {
                nextWave = Time.time + WaveCooldown;
                Fade(WaveHash);
            }
        }
        else if (playerNear && dist > LeaveDistance)
        {
            playerNear = false;
        }
    }

    void Fade(int hash)
    {
        if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, 0.25f, 0);
    }
}
