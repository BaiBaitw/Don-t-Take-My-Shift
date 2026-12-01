using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Robot:
/// - "Work" animation follows the CountdownBar (IsActive in Superman mode, IsRunning otherwise).
/// - The player can grab the robot with the left mouse button while CountdownBar.IsRunning is true.
///   Drag behaviour follows NpcScript's Drag Settings / Drag Swing Settings:
///     * swings left / right while held (damped spring), dangling from the grab point
///     * can't be dragged below its original height (Drag Down Tolerance), unless Allow Below Ground is on
///     * released above the original height: falls, plays the drop sound, squash & stretch bounce
///     * then walks back to its original position ("Walk" left / right, "BackWalk" up)
///     * Order in Layer = Drag Sorting Order while held, restored on landing
/// - Can only be grabbed after NpcScript has walked it in and called StopWalking().
///   The position where it stopped (including its height) is its original position.
/// - When spawned, calls RobotSoundManager.PlayMachineMoving() (found on the "RobotSoundManager" object).
/// Needs a Collider2D on this object or a child, so it can be clicked.
/// </summary>
public class RobotScript : MonoBehaviour
{
    public Animator myAnimator;

    [Header("Scene Objects")]
    [Tooltip("Name of the scene object with SupermanGameManager. If it exists, Work follows CountdownBar.IsActive")]
    public string supermanManagerName = "SupermanManager";

    [Tooltip("RobotSoundManager that plays the machine-moving sound when this robot is spawned. " +
             "If empty, it is found on the RobotSoundManager object at start.")]
    public RobotSoundManager robotSoundManager;

    [Tooltip("Name of the scene object that has the RobotSoundManager script.")]
    public string robotSoundManagerName = "RobotSoundManager";

    [Header("Drag Settings")]
    [Tooltip("Allow the player to grab this robot with the left mouse button (only while the countdown is running).\n" +
             "The robot needs a Collider2D on itself or a child object.")]
    public bool enableDrag = true;

    [Tooltip("Off (robot spawned by NpcScript): it can only be grabbed after it has walked in and stopped " +
             "(StopWalking() called). That stop position is its original position.\n" +
             "On: for a robot placed in the scene by hand; its starting position is the original position.")]
    public bool startArrived = false;

    [Tooltip("CountdownBar used to check IsRunning. If empty, it is found on the TimerManager object at start.")]
    public CountdownBar countdownBar;

    [Tooltip("Name of the scene object that has the CountdownBar script.")]
    public string timerManagerName = "TimerManager";

    [Tooltip("MusicSoundManager used to play the drop sound. If empty, it is found on the MusicSoundManager object at start.")]
    public MusicSoundManager musicSoundManager;

    [Tooltip("Name of the scene object that has the MusicSoundManager script.")]
    public string musicSoundManagerName = "MusicSoundManager";

    [Tooltip("Play the drop sound this many seconds BEFORE the robot lands (fixed part of the offset).\n" +
             "0 = exactly at landing.")]
    public float dropSoundOffset = 0.1f;

    [Tooltip("Extra seconds of offset per unit of release height (above the original height).\n" +
             "Total offset = Drop Sound Offset + this x release height.")]
    public float dropSoundOffsetPerHeight = 0.02f;

    [Tooltip("Gravity when the robot is dropped above its original position (units per second squared).")]
    public float fallGravity = 30f;

    [Tooltip("Squash & stretch shape played on landing.\n" +
             "X = time (0 = landing, 1 = end). Y = squash amount:\n" +
             "positive = squashed (wider + shorter), negative = stretched (thinner + taller), 0 = normal.\n" +
             "End the curve at 0 so the robot returns to its normal size.")]
    public AnimationCurve bounceCurve = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.15f, 1f),
        new Keyframe(0.4f, -0.6f),
        new Keyframe(0.65f, 0.3f),
        new Keyframe(0.85f, -0.1f),
        new Keyframe(1f, 0f));

    [Tooltip("How strong the squash & stretch is. 0.3 = up to 30% wider / shorter at the curve's peak.")]
    public float bounceStrength = 0.3f;

    [Tooltip("Duration (seconds) of the squash & stretch bounce.")]
    public float bounceDuration = 0.5f;

    [Tooltip("Walking speed when the robot walks back to its original position (units per second).")]
    public float returnWalkSpeed = 2f;

    [Tooltip("Order in Layer used while the robot is grabbed (same Sorting Layer). " +
             "Restored when the robot lands (or right after release if it doesn't fall).")]
    public int dragSortingOrder = 10;

    [Tooltip("How far (units) the mouse may go below the original height while holding the robot " +
             "before it is released. Inside this range the robot just stays on the ground line.")]
    public float dragDownTolerance = 0.5f;

    [Tooltip("Off (same as NpcScript): the robot can't go below its original height.\n" +
             "On: it can be dragged lower, and walks back up with BackWalk.")]
    public bool allowBelowGround = false;

    [Header("Drag Swing Settings")]
    [Tooltip("How much the robot swings when moved left / right while held " +
             "(degrees per unit/second of mouse speed). Use a negative value to swing the other way.")]
    public float swingStrength = 4f;

    [Tooltip("Maximum swing angle (degrees).")]
    public float maxSwingAngle = 35f;

    [Tooltip("How fast the swing springs toward its target angle. Higher = snappier.")]
    public float swingStiffness = 60f;

    [Tooltip("How quickly the swing calms down. Higher = less wobble.")]
    public float swingDamping = 6f;

    [Header("Walk Back Animation")]
    [Tooltip("Animator bool parameter set to true while the robot walks left / right.")]
    public string walkParameter = "Walk";

    [Tooltip("Animator bool parameter set to true while the robot walks upward.")]
    public string backWalkParameter = "BackWalk";

    [Tooltip("Check this if the robot's walk animation faces RIGHT by default.\n" +
             "If the robot looks backwards while walking back, toggle this.")]
    public bool robotFacesRightByDefault = true;

    [Tooltip("Object flipped (Scale X) to face left / right while the Walk animation plays.\n" +
             "Empty = automatic: the spawned prefab root (parent named \"...(Clone)\", the same object NpcScript flips), " +
             "otherwise this object.\n" +
             "Flipping the root means an Animator on this object can't override the flip.")]
    public Transform flipTarget;

    [Tooltip("Print which object is flipped (and its Scale X) every time the robot starts walking left / right. " +
             "Turn on if the flip doesn't show.")]
    public bool logFacing = false;

    [Tooltip("Only used with Allow Below Ground: on = walk up first, then sideways. Off = sideways first.")]
    public bool walkUpFirst = true;

    // ---------- Runtime ----------
    private bool useIsActive;              // True when SupermanManager exists in the scene

    private static RobotScript currentlyDragged;   // only one robot can be held at a time

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => currentlyDragged = null;

    private bool isDragging;
    private Coroutine returnRoutine;
    private Vector3 dragOffset;
    private Vector3 homeAnchored;          // Original position, in the space of facingTransform's parent
                                           // (follows level slides, not changed by flipping)
    private Vector3 originalScale;
    private Quaternion originalRotation;

    // Left / right flipping
    private Transform facingTransform;     // Object whose Scale X is flipped
    private Vector3 facingOriginalScale;   // Its scale when the robot arrived (original facing)
    private float facingSign;              // Scale X sign to keep while walking back (0 = not forcing)

    // True once NpcScript has finished walking the robot in (StopWalking called)
    private bool hasArrived;

    // Swing state
    private float swingAngle;
    private float swingVelocity;
    private float lastMouseX;
    private float smoothedMouseVelX;

    // Original sorting
    private SortingGroup sortingGroup;
    private int originalGroupOrder;
    private Renderer[] robotRenderers;
    private int[] originalRendererOrders;
    private bool sortingRaised;

    private readonly HashSet<int> boolParams = new HashSet<int>();

    private static readonly int WalkHash = Animator.StringToHash("Walk");
    private static readonly int WorkHash = Animator.StringToHash("Work");

    /// <summary>True while the robot is held, falling or walking back</summary>
    public bool IsBusy => isDragging || returnRoutine != null;

    /// <summary>True once the robot has finished walking in and can be grabbed</summary>
    public bool HasArrived => hasArrived;

    // ============================================================
    //  Lifecycle
    // ============================================================
    private void Awake()
    {
        myAnimator = GetComponent<Animator>();

        // Search the whole scene for SupermanManager
        GameObject supermanObj = GameObject.Find(supermanManagerName);
        if (supermanObj != null && supermanObj.GetComponent<SupermanGameManager>() != null)
        {
            useIsActive = true;
        }

        FindCountdownBar();

        // Find the RobotSoundManager for the spawn sound
        if (robotSoundManager == null)
        {
            GameObject robotSoundObj = GameObject.Find(robotSoundManagerName);
            if (robotSoundObj != null) robotSoundManager = robotSoundObj.GetComponent<RobotSoundManager>();
            if (robotSoundManager == null)
                Debug.LogWarning($"[{name}] RobotScript: no RobotSoundManager found on '{robotSoundManagerName}'. Spawn sound is disabled.", this);
        }

        if (enableDrag && musicSoundManager == null)
        {
            GameObject soundObj = GameObject.Find(musicSoundManagerName);
            if (soundObj != null) musicSoundManager = soundObj.GetComponent<MusicSoundManager>();
            if (musicSoundManager == null)
                Debug.LogWarning($"[{name}] RobotScript: no MusicSoundManager found on '{musicSoundManagerName}'. Drop sound is disabled.", this);
        }

        if (enableDrag && GetComponentInChildren<Collider2D>(true) == null)
            Debug.LogWarning($"[{name}] RobotScript: no Collider2D on this object or its children, so it can't be clicked.", this);

        if (myAnimator != null && myAnimator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in myAnimator.parameters)
                if (p.type == AnimatorControllerParameterType.Bool) boolParams.Add(p.nameHash);
        }

        originalScale = transform.localScale;
        originalRotation = transform.rotation;
        hasArrived = startArrived;

        // Automatic: the spawned prefab root ("...(Clone)") if this script sits on a child of it,
        // otherwise this object. Never a level / container object.
        facingTransform = flipTarget != null ? flipTarget
                        : (transform.parent != null && transform.parent.name.EndsWith("(Clone)")) ? transform.parent
                        : transform;
        facingOriginalScale = facingTransform.localScale;
        SaveHome();

        SaveOriginalSorting();
    }

    private void Start()
    {
        // Robot spawned: play the machine-moving sound (once, not again when a level is switched back on)
        if (robotSoundManager != null)
        {
            robotSoundManager.PlayMachineMoving();
        }
    }

    private void OnEnable()
    {
        // The level was switched back on: the Animator was reset while disabled,
        // so apply the current state again right away
        ApplyWork();
    }

    private void OnDisable()
    {
        // Switched off in the middle of a drag / fall / walk back:
        // coroutines stop on their own, so put the robot back where it belongs
        if (IsBusy)
        {
            if (returnRoutine != null)
            {
                StopCoroutine(returnRoutine);
                returnRoutine = null;
            }
            isDragging = false;

            SetMoveAnimation(false, false);
            transform.localScale = originalScale;
            RestoreFacing();
            ResetSwing();
            RestoreSorting();
            transform.position = GetHomeWorldPosition();
        }

        if (currentlyDragged == this) currentlyDragged = null;
    }

    private void FindCountdownBar()
    {
        if (countdownBar != null) return;

        GameObject timerManager = GameObject.Find(timerManagerName);
        if (timerManager != null)
        {
            countdownBar = timerManager.GetComponent<CountdownBar>();
        }
    }

    // ============================================================
    //  Drag
    // ============================================================
    private void Update()
    {
        if (!enableDrag) return;

        if (countdownBar == null) FindCountdownBar();
        bool canDrag = CanDrag();

        if (isDragging)
        {
            // Let go when the mouse is released, or when the countdown stops
            if (!canDrag || !IsMouseHeld())
            {
                ReleaseDrag();
                return;
            }

            Vector3 mouseWorld = GetMouseWorldPosition();
            Vector3 targetPos = mouseWorld + dragOffset;
            float groundY = GetHomeWorldPosition().y;

            // Same as NpcScript: a small downward range is allowed so clicks feel smooth;
            // going further down releases it at ground level
            if (!allowBelowGround && targetPos.y < groundY - dragDownTolerance)
            {
                targetPos.y = groundY;
                ResetSwing();
                transform.position = targetPos;
                ReleaseDrag();
                return;
            }

            // Swing based on how fast the mouse moves left / right
            UpdateSwingWhileDragging(mouseWorld.x);

            // Dangle from the grab point: rotate the offset around the mouse
            Quaternion swing = Quaternion.Euler(0f, 0f, swingAngle);
            Vector3 finalPos = mouseWorld + swing * dragOffset;

            if (!allowBelowGround && finalPos.y < groundY)
            {
                finalPos.y = groundY;
            }

            transform.rotation = originalRotation * swing;
            transform.position = finalPos;
            return;
        }

        // After release (while falling), let the swing settle back to upright
        if (swingAngle != 0f || swingVelocity != 0f)
        {
            StepSwingSpring(0f);
            transform.rotation = originalRotation * Quaternion.Euler(0f, 0f, swingAngle);

            if (Mathf.Abs(swingAngle) < 0.05f && Mathf.Abs(swingVelocity) < 0.05f)
            {
                ResetSwing();
            }
        }

        // Only after the robot has walked in and stopped
        if (canDrag && hasArrived && IsMousePressedThisFrame() &&
            currentlyDragged == null && IsMouseOverRobot())
        {
            BeginDrag();
        }
    }

    private bool CanDrag()
    {
        return countdownBar != null && countdownBar.IsRunning;
    }

    private void BeginDrag()
    {
        // The original position was saved when the robot finished walking in (StopWalking).
        // Grabbed again while falling / walking back: just stop that.
        if (returnRoutine != null)
        {
            StopCoroutine(returnRoutine);
            returnRoutine = null;
        }
        else
        {
            originalRotation = transform.rotation;
        }

        isDragging = true;
        currentlyDragged = this;

        SetMoveAnimation(false, false);
        transform.localScale = originalScale;
        RestoreFacing();
        ResetSwing();
        RaiseSorting();

        Vector3 mouseWorld = GetMouseWorldPosition();
        dragOffset = transform.position - mouseWorld;
        lastMouseX = mouseWorld.x;
        smoothedMouseVelX = 0f;
    }

    private void ReleaseDrag()
    {
        isDragging = false;
        if (currentlyDragged == this) currentlyDragged = null;

        returnRoutine = StartCoroutine(ReturnHomeRoutine());
    }

    // ---------- Drag swing (same as NpcScript) ----------

    private void UpdateSwingWhileDragging(float mouseX)
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Smoothed horizontal mouse speed (world units per second)
        float rawVelX = (mouseX - lastMouseX) / dt;
        lastMouseX = mouseX;
        smoothedMouseVelX = Mathf.Lerp(smoothedMouseVelX, rawVelX, 1f - Mathf.Exp(-15f * dt));

        // Moving right makes the body lag behind (swing left), and vice versa
        float targetAngle = Mathf.Clamp(-smoothedMouseVelX * swingStrength, -maxSwingAngle, maxSwingAngle);
        StepSwingSpring(targetAngle);
    }

    // Damped spring toward the target angle, so the swing overshoots a little and wobbles
    private void StepSwingSpring(float targetAngle)
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        swingVelocity += (targetAngle - swingAngle) * swingStiffness * dt;
        swingVelocity *= Mathf.Exp(-swingDamping * dt);
        swingAngle = Mathf.Clamp(swingAngle + swingVelocity * dt, -maxSwingAngle, maxSwingAngle);
    }

    private void ResetSwing()
    {
        swingAngle = 0f;
        swingVelocity = 0f;
        smoothedMouseVelX = 0f;
        transform.rotation = originalRotation;
    }

    // ============================================================
    //  Fall -> squash & stretch -> walk back
    // ============================================================
    private IEnumerator ReturnHomeRoutine()
    {
        Vector3 home = GetHomeWorldPosition();

        if (transform.position.y > home.y + 0.001f)
        {
            // Fall to the ground (the original height)
            float velocityY = 0f;

            // Drop sound timing: play it early by an offset based on the release height
            float releaseHeight = transform.position.y - home.y;
            float fallTime = Mathf.Sqrt(2f * releaseHeight / Mathf.Max(fallGravity, 0.0001f));
            float soundLead = dropSoundOffset + dropSoundOffsetPerHeight * releaseHeight;
            float soundTime = Mathf.Max(0f, fallTime - soundLead);
            float fallElapsed = 0f;
            bool soundPlayed = false;

            while (true)
            {
                fallElapsed += Time.deltaTime;
                if (!soundPlayed && fallElapsed >= soundTime)
                {
                    PlayDropSound();
                    soundPlayed = true;
                }

                velocityY -= fallGravity * Time.deltaTime;

                Vector3 p = transform.position;
                p.y += velocityY * Time.deltaTime;

                float groundY = GetHomeWorldPosition().y;
                if (p.y <= groundY)
                {
                    p.y = groundY;
                    transform.position = p;
                    break;
                }

                transform.position = p;
                yield return null;
            }

            // Landed: drop sound (if not played yet), stand upright,
            // back to the original Order in Layer, then the squash & stretch bounce
            if (!soundPlayed) PlayDropSound();
            ResetSwing();
            RestoreSorting();
            yield return ScaleBounceRoutine();
        }
        else
        {
            // No fall: stand upright and restore the Order in Layer right away
            ResetSwing();
            RestoreSorting();

            if (!allowBelowGround)
            {
                // Make sure it's exactly on the ground line
                Vector3 p = transform.position;
                p.y = home.y;
                transform.position = p;
            }
        }

        // Walk back to the original position
        home = GetHomeWorldPosition();
        Vector3 cur = transform.position;

        if (cur.y < home.y - 0.001f)
        {
            // Below the original height (Allow Below Ground): up with BackWalk + sideways with Walk
            Vector3 corner = walkUpFirst
                ? new Vector3(cur.x, home.y, cur.z)
                : new Vector3(home.x, cur.y, cur.z);
            yield return WalkToRoutine(corner);
        }
        yield return WalkToRoutine(new Vector3(home.x, home.y, transform.position.z));

        // Back home: reset everything (facing goes back to how it was when it arrived)
        SetMoveAnimation(false, false);
        transform.localScale = originalScale;
        RestoreFacing();
        ResetSwing();
        RestoreSorting();
        transform.position = GetHomeWorldPosition();
        returnRoutine = null;
    }

    private void PlayDropSound()
    {
        if (musicSoundManager != null)
        {
            musicSoundManager.PlayMetalDrop();
        }
    }

    // Squash & stretch using the robot's scale (keeps the current facing direction)
    private IEnumerator ScaleBounceRoutine()
    {
        Vector3 baseScale = transform.localScale;

        if (bounceCurve == null || bounceCurve.length == 0 || bounceDuration <= 0f)
        {
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < bounceDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / bounceDuration);
            float squash = bounceCurve.Evaluate(t) * bounceStrength;

            // Squash = wider + shorter, stretch = thinner + taller
            transform.localScale = new Vector3(
                baseScale.x * (1f + squash),
                baseScale.y * (1f - squash),
                baseScale.z);

            yield return null;
        }

        transform.localScale = baseScale;
    }

    // Walks in a straight line: sideways = Walk (facing the direction), up = BackWalk
    private IEnumerator WalkToRoutine(Vector3 target)
    {
        target.z = transform.position.z;
        Vector3 segment = target - transform.position;
        if (segment.sqrMagnitude < 0.0001f) yield break;

        bool vertical = Mathf.Abs(segment.y) > Mathf.Abs(segment.x);
        bool movingUp = vertical && segment.y > 0f;

        // Walk animation starts: flip to face left / right first
        if (!vertical) SetFacing(Mathf.Sign(segment.x));
        SetMoveAnimation(!vertical, movingUp);

        while ((transform.position - target).sqrMagnitude > 0.0001f)
        {
            transform.position = Vector3.MoveTowards(
                transform.position, target, returnWalkSpeed * Time.deltaTime);
            yield return null;
        }
        transform.position = target;

        SetMoveAnimation(false, false);
    }

    // direction: +1 = face right, -1 = face left (in world space).
    // Flips the Facing Transform's Scale X, keeping the robot exactly where it is on screen.
    private void SetFacing(float direction)
    {
        if (facingTransform == null) return;

        float wantSign = (direction > 0f) == robotFacesRightByDefault ? 1f : -1f;
        Transform anchor = facingTransform.parent;
        float anchorSign = anchor != null && anchor.lossyScale.x < 0f ? -1f : 1f;

        facingSign = wantSign * anchorSign;
        EnforceFacing();

        if (logFacing)
            Debug.Log($"[RobotScript] '{name}' walks {(direction > 0f ? "RIGHT" : "LEFT")}: " +
                      $"flipping '{facingTransform.name}', Scale X = {facingTransform.localScale.x}", this);
    }

    // Keeps the Facing Transform's Scale X at the wanted sign (keeps the robot where it is on screen)
    private void EnforceFacing()
    {
        if (facingSign == 0f || facingTransform == null) return;

        Vector3 scale = facingTransform.localScale;
        if (Mathf.Sign(scale.x) == facingSign) return;

        Vector3 keep = transform.position;
        scale.x = Mathf.Abs(scale.x) * facingSign;
        facingTransform.localScale = scale;
        transform.position = keep;   // flipping the root would otherwise mirror this object's position
    }

    // Back to the facing the robot had when it arrived
    private void RestoreFacing()
    {
        facingSign = 0f;
        if (facingTransform == null) return;

        Vector3 keep = transform.position;
        facingTransform.localScale = facingOriginalScale;
        transform.position = keep;
    }

    // Saves the current position as the original position
    private void SaveHome()
    {
        Transform anchor = facingTransform != null ? facingTransform.parent : transform.parent;
        homeAnchored = anchor != null ? anchor.InverseTransformPoint(transform.position) : transform.position;
    }

    private Vector3 GetHomeWorldPosition()
    {
        Transform anchor = facingTransform != null ? facingTransform.parent : transform.parent;
        return anchor != null ? anchor.TransformPoint(homeAnchored) : homeAnchored;
    }

    // ============================================================
    //  Work animation
    // ============================================================
    // LateUpdate: read after CountdownBar has finished its Update this frame
    private void LateUpdate()
    {
        // The Animator writes its animated values after Update, so an animation that keys Scale
        // would undo the flip. Re-apply it here, after the Animator, every frame while walking back.
        EnforceFacing();

        ApplyWork();
    }

    private void ApplyWork()
    {
        if (myAnimator == null || !myAnimator.isActiveAndEnabled) return;

        // No working while held, falling or walking back
        if (IsBusy)
        {
            myAnimator.SetBool(WorkHash, false);
            return;
        }

        if (countdownBar == null)
        {
            FindCountdownBar();
            if (countdownBar == null) return;
        }

        // Superman mode: IsActive (stays true between questions)
        // Otherwise:     IsRunning
        bool shouldWork = useIsActive ? countdownBar.IsActive : countdownBar.IsRunning;

        // Set every frame (cheap). A cached value would go out of sync
        // when the Animator is reset by the level being disabled.
        myAnimator.SetBool(WorkHash, shouldWork);
    }

    // ============================================================
    //  Sorting (same as NpcScript)
    // ============================================================
    private void SaveOriginalSorting()
    {
        // A SortingGroup on this object, or on the prefab root right above it
        sortingGroup = GetComponent<SortingGroup>();
        if (sortingGroup == null && transform.parent != null)
            sortingGroup = transform.parent.GetComponent<SortingGroup>();
        if (sortingGroup != null) originalGroupOrder = sortingGroup.sortingOrder;

        robotRenderers = GetComponentsInChildren<Renderer>(true);
        originalRendererOrders = new int[robotRenderers.Length];
        for (int i = 0; i < robotRenderers.Length; i++)
        {
            originalRendererOrders[i] = robotRenderers[i].sortingOrder;
        }
    }

    // Sets Order in Layer to dragSortingOrder (Sorting Layer unchanged).
    // With several renderers, their order relative to each other is kept.
    private void RaiseSorting()
    {
        if (sortingRaised) return;
        sortingRaised = true;

        // Read the current values again: NpcScript copies the NPC's sorting after this robot's Awake
        if (sortingGroup != null)
        {
            originalGroupOrder = sortingGroup.sortingOrder;
            sortingGroup.sortingOrder = dragSortingOrder;
            return;
        }

        if (robotRenderers.Length == 0) return;

        int baseOrder = int.MaxValue;
        for (int i = 0; i < robotRenderers.Length; i++)
        {
            if (robotRenderers[i] == null) continue;
            originalRendererOrders[i] = robotRenderers[i].sortingOrder;
            baseOrder = Mathf.Min(baseOrder, originalRendererOrders[i]);
        }

        for (int i = 0; i < robotRenderers.Length; i++)
        {
            if (robotRenderers[i] != null)
            {
                robotRenderers[i].sortingOrder = dragSortingOrder + (originalRendererOrders[i] - baseOrder);
            }
        }
    }

    private void RestoreSorting()
    {
        if (!sortingRaised) return;
        sortingRaised = false;

        if (sortingGroup != null)
        {
            sortingGroup.sortingOrder = originalGroupOrder;
            return;
        }

        for (int i = 0; i < robotRenderers.Length; i++)
        {
            if (robotRenderers[i] != null)
            {
                robotRenderers[i].sortingOrder = originalRendererOrders[i];
            }
        }
    }

    // ============================================================
    //  Animation / input helpers
    // ============================================================
    private void SetMoveAnimation(bool walk, bool backWalk)
    {
        SetBoolIfExists(walkParameter, walk);
        SetBoolIfExists(backWalkParameter, backWalk);
    }

    // Sets a bool parameter only if it exists on the Animator, to avoid Animator warnings
    private void SetBoolIfExists(string param, bool value)
    {
        if (string.IsNullOrEmpty(param) || myAnimator == null || !myAnimator.isActiveAndEnabled) return;
        int hash = Animator.StringToHash(param);
        if (boolParams.Contains(hash)) myAnimator.SetBool(hash, value);
    }

    private bool IsMouseOverRobot()
    {
        Vector2 point = GetMouseWorldPosition();
        foreach (Collider2D col in Physics2D.OverlapPointAll(point))
        {
            if (col.transform == transform || col.transform.IsChildOf(transform))
            {
                return true;
            }
        }
        return false;
    }

    private Vector3 GetMouseWorldPosition()
    {
        Camera cam = Camera.main;
        if (cam == null) return transform.position;

        Vector3 screenPos = GetMouseScreenPosition();
        screenPos.z = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);

        Vector3 world = cam.ScreenToWorldPoint(screenPos);
        world.z = transform.position.z;
        return world;
    }

    // Supports both the new Input System and the old Input Manager
    private static Vector3 GetMouseScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero;
#else
        return Input.mousePosition;
#endif
    }

    private static bool IsMousePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private static bool IsMouseHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    // ============================================================
    //  Public (called by NpcScript)
    // ============================================================
    /// <summary>NpcScript: the robot starts walking in. It can't be grabbed until it stops.</summary>
    public void Walk()
    {
        hasArrived = false;
        myAnimator.SetBool(WalkHash, true);
    }

    /// <summary>
    /// NpcScript: the robot has walked in and stopped.
    /// This position (and height) becomes its original position, and it can now be grabbed.
    /// </summary>
    public void StopWalking()
    {
        myAnimator.SetBool(WalkHash, false);

        if (!IsBusy)
        {
            // Facing after NpcScript's flip = the original facing
            if (facingTransform != null) facingOriginalScale = facingTransform.localScale;
            SaveHome();
            originalRotation = transform.rotation;
            hasArrived = true;
        }
    }
}