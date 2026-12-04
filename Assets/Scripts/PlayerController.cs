using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public static PlayerController Local { get; private set; }

    //Movement Components
    private CharacterController controller;
    private Animator animator;

    [Header("Movement System")]
    public float walkSpeed = 4f;
    public float runSpeed = 8f;
    public float gravity = -20f;
    public float turnSpeed = 720f;

    float verticalVelocity;

    // Action animations (dig, water, plant, carry, yawn): movement waits until the action ends,
    // but walking input after a short moment cancels it so the controls never feel stuck.
    float actionUntil, actionStart;
    bool fishingPose;
    const float ActionCancelAfter = 0.35f;

    //Interaction components
    PlayerInteraction playerInteraction;
    public PlayerInteraction Interaction { get { return playerInteraction; } }

    void Awake() { Local = this; }

    void OnDestroy() { if (Local == this) Local = null; }

    /// <summary>
    /// Cross-fades the Animator to an action state (see Farm > Setup Animations) and holds the player still
    /// for up to maxSeconds (the clip length if shorter). Returns false if the state does not exist.
    /// </summary>
    public bool PlayAction(string state, float maxSeconds)
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return false;

        animator.CrossFadeInFixedTime(hash, 0.12f, 0);
        float len = maxSeconds;
        foreach (var c in animator.runtimeAnimatorController.animationClips)
        {
            if (c != null && c.name == ClipName(state)) { len = Mathf.Min(maxSeconds, c.length * 0.92f); break; }
        }
        actionStart = Time.time;
        actionUntil = Time.time + len;
        CurrentAction = state;
        if (state == "FishCast") fishingPose = true;
        return true;
    }

    static string ClipName(string state)
    {
        switch (state)
        {
            case "Dig": return "Digging";
            case "Plant": return "DigAndPlant";
            case "Water": return "Watering";
            case "FishCast": return "FishingCast";
            case "FishIdle": return "FishingIdle";
            case "Carry": return "BoxWalkArc";
            default: return state;
        }
    }

    public bool InAction { get { return Time.time < actionUntil; } }

    /// <summary>The action state playing right now (Dig, Water...), or null. HeldItem uses it to keep the right tool in hand.</summary>
    public string CurrentAction { get; private set; }

    /// <summary>Turns the player to face a point (used before fishing, shipping...).</summary>
    public void Face(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    void CancelAction()
    {
        actionUntil = 0f;
        CurrentAction = null;
        if (animator != null && animator.HasState(0, Animator.StringToHash("Idle")))
            animator.CrossFadeInFixedTime("Idle", 0.15f, 0);
    }

    void Start()
    {
        //Get movement components
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();

        //Get interaction component
        playerInteraction = GetComponentInChildren<PlayerInteraction>();

        // Show the selected tool in the player's hand
        if (GetComponent<HeldItem>() == null) gameObject.AddComponent<HeldItem>();
    }

    void Update()
    {
        bool blocked = GameUI.Blocking;

        float h = blocked ? 0f : Input.GetAxisRaw("Horizontal");
        float v = blocked ? 0f : Input.GetAxisRaw("Vertical");
        bool sprint = !blocked && Input.GetButton("Sprint");

        // Fishing ended (caught, escaped or cancelled): stand back up
        if (fishingPose && !FishingSpot.Busy)
        {
            fishingPose = false;
            CancelAction();
        }

        // The action's time is up but the clip may still be playing (some clips are longer than the gameplay action):
        // return to Idle now, so the animation never keeps going after the player has switched tools
        if (!InAction && CurrentAction != null && !fishingPose) CancelAction();

        if (InAction)
        {
            bool wantsMove = Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f;
            if (wantsMove && Time.time - actionStart > ActionCancelAfter) CancelAction();
            else
            {
                Move(0f, 0f, false);
                return;
            }
        }

        Move(h, v, sprint);

        if (!blocked) HandleActions();
    }

    void Move(float h, float v, bool wantsSprint)
    {
        Vector3 dir = new Vector3(h, 0f, v);
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        bool moving = dir.sqrMagnitude > 0.01f;
        bool running = moving && wantsSprint;
        float speed = running ? runSpeed : walkSpeed;

        // Gravity
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = dir * speed;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        if (moving)
        {
            Quaternion target = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        if (animator != null)
        {
            animator.SetBool("Running", running);
            animator.SetFloat("Speed", moving ? speed : 0f);
        }
    }

    void HandleActions()
    {
        var inv = Inventory.I;
        if (inv == null || playerInteraction == null) return;
        if (Dialogue.ClosedFrame == Time.frameCount) return;

        // Use the selected item (hoe, watering can, seeds) / harvest
        if (Input.GetButtonDown("Fire1")) playerInteraction.UseSelected();

        // Talk / shop / sleep / ship
        if (Input.GetKeyDown(KeyCode.E)) playerInteraction.Interact(this);

        // Hotbar
        float scroll = Input.mouseScrollDelta.y;
        if (scroll > 0f) inv.Cycle(-1);
        else if (scroll < 0f) inv.Cycle(1);

        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            KeyCode k = i < 9 ? KeyCode.Alpha1 + i : (i == 9 ? KeyCode.Alpha0 : (i == 10 ? KeyCode.Minus : KeyCode.Equals));
            if (Input.GetKeyDown(k)) inv.selected = i;
        }
    }
}
