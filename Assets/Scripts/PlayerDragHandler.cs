using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Lets the player be picked up with the mouse while the countdown is running.
/// - Held: the player swings left / right as you move the mouse.
/// - The player can only be lifted up (with a small tolerance below the home height).
/// - Released above the home height: falls straight down, lands with a scale-only bounce,
///   plays the drop sound, then walks home.
/// - Released at the home height: walks straight home.
/// Walking and bouncing are done with scale changes only (no Animator parameters are used).
/// Attach this to the player object.
/// </summary>
[DisallowMultipleComponent]
public class PlayerDragHandler : MonoBehaviour
{
    private enum DragState { Idle, Dragging, Falling, Walking }

    // ======================================================================
    // Inspector
    // ======================================================================

    [Header("References")]
    [Tooltip("Leave empty to find it automatically on the object named Timer Manager Name.")]
    public CountdownBar countdownBar;

    [Tooltip("Name of the scene object that has the CountdownBar script.")]
    public string timerManagerName = "TimerManager";

    [Tooltip("Leave empty to find it automatically on the object named Music Sound Manager Name.")]
    public MusicSoundManager musicSoundManager;

    [Tooltip("Name of the scene object that has the MusicSoundManager script.")]
    public string musicSoundManagerName = "MusicSoundManager";

    [Tooltip("Camera used to convert the mouse position. Leave empty to use Camera.main.")]
    public Camera targetCamera;

    [Header("Home Position")]
    [Tooltip("Seconds to wait after the scene starts before saving the player's home position,\n" +
             "scale and rotation. Use this when another script plays an intro animation\n" +
             "(e.g. the player dropping in). The player can't be grabbed until then.\n" +
             "Another script can also call SetHomeToCurrentPosition() to save it right away.")]
    public float homeCaptureDelay = 2f;

    [Header("Grab")]
    [Tooltip("Order in Layer used while the player is grabbed (the Sorting Layer stays the same).")]
    public int grabbedSortingOrder = 10;

    [Tooltip("Keep the offset between the mouse and the player when grabbing.\n" +
             "Unchecked = the player snaps to the mouse position.")]
    public bool keepGrabOffset = true;

    [Tooltip("How far (units) the mouse may go BELOW the home height before the player is released.\n" +
             "The player itself never goes below the home height.\n" +
             "Bigger = clicking and small mouse wobbles feel smoother.")]
    public float releaseBelowTolerance = 0.5f;

    [Header("Swing While Held")]
    [Tooltip("Degrees of tilt per unit/second of sideways mouse speed.")]
    public float swingAmount = 3f;

    [Tooltip("Maximum tilt angle (degrees).")]
    public float maxSwingAngle = 35f;

    [Tooltip("How strongly the tilt springs toward its target. Higher = snappier.")]
    public float swingStiffness = 120f;

    [Tooltip("How quickly the swinging calms down. Lower = wobbles longer.")]
    public float swingDamping = 8f;

    [Tooltip("How smooth the mouse speed reading is (0 = raw, closer to 1 = smoother).")]
    [Range(0f, 0.95f)]
    public float swingSpeedSmoothing = 0.6f;

    [Tooltip("Flip the swing direction if it looks backwards (depends on the sprite's pivot).")]
    public bool invertSwing = false;

    [Header("Fall (released above the home height)")]
    [Tooltip("Falling acceleration (units per second squared).")]
    public float gravity = 30f;

    [Tooltip("How much the player stretches (taller and thinner) while falling fast.")]
    [Range(0f, 0.5f)]
    public float fallStretchAmount = 0.15f;

    [Tooltip("Fall speed (units per second) at which the full stretch is reached.")]
    public float fallStretchFullSpeed = 12f;

    [Header("Landing Bounce (scale only)")]
    [Tooltip("Squash amount for a drop from Full Squash Height or higher.")]
    [Range(0f, 0.8f)]
    public float bounceSquashAmount = 0.45f;

    [Tooltip("Squash amount for a very short drop.")]
    [Range(0f, 0.8f)]
    public float minBounceSquashAmount = 0.15f;

    [Tooltip("Drop height (units) that gives the full Bounce Squash Amount.")]
    public float fullSquashHeight = 3f;

    [Tooltip("Squash / stretch wobbles per second after landing. Higher = bouncier.")]
    public float bounceFrequency = 4f;

    [Tooltip("How quickly the wobble fades. Lower = bounces longer.")]
    public float bounceDamping = 4f;

    [Tooltip("Seconds the landing wobble lasts.")]
    public float bounceDuration = 1f;

    [Tooltip("Seconds to wait after the wobble before walking home.")]
    public float pauseBeforeWalk = 0.1f;

    [Header("Drop Sound")]
    [Tooltip("Call MusicSoundManager.PlayPlayerDrop() when the player lands.")]
    public bool playDropSound = true;

    [Tooltip("Seconds BEFORE landing to call the sound (negative = after landing).\n" +
             "Use this to cover the sound's own start delay.")]
    public float dropSoundBaseOffset = 0.05f;

    [Tooltip("Extra seconds earlier for every unit of drop height\n" +
             "(drop height = release height - home height).\n" +
             "Total offset = Base Offset + Offset Per Unit x drop height.")]
    public float dropSoundOffsetPerUnit = 0f;

    [Tooltip("Drops lower than this (units) make no sound.")]
    public float minDropHeightForSound = 0.1f;

    [Header("Walk Home (scale only, no animation)")]
    [Tooltip("Walk speed back to the home position (units per second).")]
    public float walkSpeed = 2f;

    [Tooltip("Steps per second.")]
    public float stepsPerSecond = 4f;

    [Tooltip("How much the player squashes and stretches on each step.")]
    [Range(0f, 0.5f)]
    public float stepSquashAmount = 0.08f;

    [Tooltip("Flip the player horizontally so it faces the direction it walks.")]
    public bool faceWalkDirection = true;

    [Tooltip("Check this if the player's sprite faces RIGHT by default.\n" +
             "If the player walks backwards, toggle this.")]
    public bool facesRightByDefault = true;

    [Header("Gizmos")]
    public bool showGizmos = true;

    // ======================================================================
    // State
    // ======================================================================

    private DragState state = DragState.Idle;
    private Coroutine moveRoutine;
    private Coroutine dropSoundRoutine;

    private Vector3 homePos;
    private Vector3 baseScale;
    private Quaternion baseRotation;
    private Vector3 grabOffset;

    // Visual scale
    private float facing = 1f;          // 1 = original facing, -1 = flipped
    private float squash = 0f;          // > 0 = flatter, < 0 = taller

    // Swing
    private float swingAngle = 0f;
    private float swingVelocity = 0f;
    private float dragVelocityX = 0f;
    private float lastDragX = 0f;
    private bool rotationDirty = false;

    // Sorting
    private SortingGroup sortingGroup;
    private Renderer[] renderers;
    private int originalGroupOrder;
    private int[] originalRendererOrders;
    private bool sortingChanged = false;

    private Collider2D[] colliders;
    private bool warnedNoCountdown = false;
    private bool gameOverLocked = false;
    private bool homeCaptured = false;

    /// <summary>True while the player is grabbed, falling or walking home.</summary>
    public bool IsBusy => state != DragState.Idle;

    // ======================================================================
    // Unity
    // ======================================================================

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider2D>();
        sortingGroup = GetComponent<SortingGroup>();
        renderers = GetComponentsInChildren<Renderer>(true);

        // Save the original sorting so it can be restored later
        if (sortingGroup != null)
        {
            originalGroupOrder = sortingGroup.sortingOrder;
        }
        else
        {
            originalRendererOrders = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalRendererOrders[i] = renderers[i].sortingOrder;
            }
        }
    }

    private void Start()
    {
        StartCoroutine(CaptureHomeAfterDelay());

        if (countdownBar == null)
        {
            GameObject timerObject = GameObject.Find(timerManagerName);
            if (timerObject != null)
                countdownBar = timerObject.GetComponent<CountdownBar>();

            if (countdownBar == null)
            {
                Debug.LogWarning($"[{name}] PlayerDragHandler: no CountdownBar found on an object named " +
                                 $"\"{timerManagerName}\". Dragging is disabled.", this);
                warnedNoCountdown = true;
            }
        }

        if (musicSoundManager == null)
        {
            GameObject soundObject = GameObject.Find(musicSoundManagerName);
            if (soundObject != null)
                musicSoundManager = soundObject.GetComponent<MusicSoundManager>();

            if (musicSoundManager == null)
            {
                Debug.LogWarning($"[{name}] PlayerDragHandler: no MusicSoundManager found on an object named " +
                                 $"\"{musicSoundManagerName}\". The drop sound will not play.", this);
            }
        }

        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void Update()
    {
        // Game over takes control of the player
        if (gameOverLocked) return;

        // Wait until the home position has been saved (intro animation finished)
        if (!homeCaptured) return;

        if (state == DragState.Dragging)
        {
            // Release when the mouse is let go, or when the countdown stops
            if (MouseReleasedThisFrame() || !MouseHeld() || !CountdownRunning())
            {
                Release();
            }
            else
            {
                DragToMouse();
            }
        }
        else if (MousePressedThisFrame() && CountdownRunning() && IsMouseOverPlayer())
        {
            StartGrab();
        }

        UpdateSwing();
    }

    // ======================================================================
    // Public
    // ======================================================================

    /// <summary>
    /// Called by the game manager (SendMessage("GameOver") on the player object reaches this too).
    /// Stops any drag / fall / walk, puts the player back home, and disables dragging.
    /// </summary>
    public void GameOver()
    {
        gameOverLocked = true;
        if (homeCaptured && (state != DragState.Idle || rotationDirty))
        {
            CancelAndSnapHome();
        }
    }

    /// <summary>
    /// Save the current position, scale and rotation as the home state, and allow grabbing.
    /// Call this from the intro script when its animation ends, or let Home Capture Delay do it.
    /// </summary>
    public void SetHomeToCurrentPosition()
    {
        if (state != DragState.Idle) return;

        homePos = transform.position;
        baseScale = transform.localScale;
        baseRotation = transform.localRotation;
        homeCaptured = true;
    }

    /// <summary>True once the home position has been saved.</summary>
    public bool HomeCaptured => homeCaptured;

    private IEnumerator CaptureHomeAfterDelay()
    {
        if (homeCaptureDelay > 0f)
        {
            yield return new WaitForSeconds(homeCaptureDelay);
        }

        // Skip if another script already saved it
        if (!homeCaptured)
        {
            SetHomeToCurrentPosition();
        }
    }

    // ======================================================================
    // Grab / drag / release
    // ======================================================================

    private void StartGrab()
    {
        StopMoveRoutine();

        state = DragState.Dragging;

        // Reset the visual scale while held
        facing = 1f;
        squash = 0f;
        ApplyVisualScale();

        Vector3 mouseWorld = GetMouseWorldPosition();
        grabOffset = keepGrabOffset ? transform.position - mouseWorld : Vector3.zero;
        grabOffset.z = 0f;

        lastDragX = transform.position.x;
        dragVelocityX = 0f;

        ApplyGrabSorting();
    }

    private void DragToMouse()
    {
        Vector3 target = GetMouseWorldPosition() + grabOffset;
        target.z = transform.position.z;

        // Pulled too far below the home height: release at the home height
        if (target.y < homePos.y - releaseBelowTolerance)
        {
            target.y = homePos.y;
            transform.position = target;
            UpdateDragVelocity();
            Release();
            return;
        }

        // Within the tolerance the player just stays on the ground line
        target.y = Mathf.Max(target.y, homePos.y);
        transform.position = target;
        UpdateDragVelocity();
    }

    private void UpdateDragVelocity()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float rawVelocity = (transform.position.x - lastDragX) / dt;
        dragVelocityX = Mathf.Lerp(rawVelocity, dragVelocityX, swingSpeedSmoothing);
        lastDragX = transform.position.x;
    }

    private void Release()
    {
        if (transform.position.y > homePos.y + 0.001f)
        {
            moveRoutine = StartCoroutine(FallRoutine());
        }
        else
        {
            // Already on the ground: go back to the original Order in Layer right away
            RestoreSorting();
            moveRoutine = StartCoroutine(WalkHomeRoutine());
        }
    }

    // ======================================================================
    // Swing (rotation spring)
    // ======================================================================

    private void UpdateSwing()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Sideways speed fades out once the player is let go
        if (state != DragState.Dragging)
        {
            dragVelocityX = Mathf.Lerp(dragVelocityX, 0f, 10f * dt);
        }

        float target = 0f;
        if (state == DragState.Dragging)
        {
            float direction = invertSwing ? 1f : -1f;
            target = Mathf.Clamp(dragVelocityX * swingAmount * direction, -maxSwingAngle, maxSwingAngle);
        }

        bool settled = state != DragState.Dragging &&
                       Mathf.Abs(swingAngle) < 0.01f && Mathf.Abs(swingVelocity) < 0.01f;

        if (settled)
        {
            if (rotationDirty)
            {
                swingAngle = 0f;
                swingVelocity = 0f;
                transform.localRotation = baseRotation;
                rotationDirty = false;
            }
            return;
        }

        float accel = swingStiffness * (target - swingAngle) - swingDamping * swingVelocity;
        swingVelocity += accel * dt;
        swingAngle += swingVelocity * dt;

        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, swingAngle);
        rotationDirty = true;
    }

    // ======================================================================
    // Fall + scale-only bounce
    // ======================================================================

    private IEnumerator FallRoutine()
    {
        state = DragState.Falling;

        Vector3 start = transform.position;
        float dropHeight = start.y - homePos.y;
        float g = Mathf.Max(gravity, 0.01f);
        float fallTime = Mathf.Sqrt(2f * dropHeight / g);

        // Schedule the drop sound with a height-based offset
        if (playDropSound && dropHeight >= minDropHeightForSound)
        {
            float offset = dropSoundBaseOffset + dropSoundOffsetPerUnit * dropHeight;
            dropSoundRoutine = StartCoroutine(PlayDropSoundAfter(fallTime - offset));
        }

        // Step 1: fall straight down to the home height
        float t = 0f;
        while (t < fallTime)
        {
            t = Mathf.Min(t + Time.deltaTime, fallTime);

            Vector3 pos = transform.position;
            pos.y = start.y - 0.5f * g * t * t;
            transform.position = pos;

            // Stretch taller while falling fast
            float speed = g * t;
            squash = -fallStretchAmount * Mathf.Clamp01(speed / Mathf.Max(fallStretchFullSpeed, 0.01f));
            ApplyVisualScale();

            yield return null;
        }

        Vector3 landed = transform.position;
        landed.y = homePos.y;
        transform.position = landed;

        // Landed: go back to the original Order in Layer
        RestoreSorting();

        // Step 2: squash-and-stretch wobble (scale only, the position stays on the ground)
        float heightRatio = Mathf.Clamp01(dropHeight / Mathf.Max(fullSquashHeight, 0.01f));
        float amplitude = Mathf.Lerp(minBounceSquashAmount, bounceSquashAmount, heightRatio);

        float bt = 0f;
        while (bt < bounceDuration)
        {
            bt += Time.deltaTime;
            squash = amplitude * Mathf.Exp(-bounceDamping * bt) * Mathf.Cos(2f * Mathf.PI * bounceFrequency * bt);
            ApplyVisualScale();
            yield return null;
        }

        squash = 0f;
        ApplyVisualScale();

        if (pauseBeforeWalk > 0f)
        {
            yield return new WaitForSeconds(pauseBeforeWalk);
        }

        moveRoutine = StartCoroutine(WalkHomeRoutine());
    }

    private IEnumerator PlayDropSoundAfter(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (musicSoundManager != null)
        {
            musicSoundManager.PlayPlayerDrop();
        }
        dropSoundRoutine = null;
    }

    // ======================================================================
    // Walk home (scale only)
    // ======================================================================

    private IEnumerator WalkHomeRoutine()
    {
        state = DragState.Walking;

        // Face the walking direction
        float dirX = homePos.x - transform.position.x;
        facing = 1f;
        if (faceWalkDirection && Mathf.Abs(dirX) > 0.01f)
        {
            bool walkingRight = dirX > 0f;
            facing = (walkingRight == facesRightByDefault) ? 1f : -1f;
        }

        float phase = 0f;

        while ((transform.position - homePos).sqrMagnitude > 0.0001f)
        {
            transform.position = Vector3.MoveTowards(transform.position, homePos, walkSpeed * Time.deltaTime);

            // Squash and stretch to fake walking steps
            phase += Time.deltaTime * stepsPerSecond * Mathf.PI;
            squash = stepSquashAmount * Mathf.Sin(phase);
            ApplyVisualScale();

            yield return null;
        }

        transform.position = homePos;
        FinishAndReset();
    }

    // ======================================================================
    // Helpers
    // ======================================================================

    private void FinishAndReset()
    {
        facing = 1f;
        squash = 0f;
        transform.localScale = baseScale;
        RestoreSorting();
        state = DragState.Idle;
        moveRoutine = null;
    }

    private void CancelAndSnapHome()
    {
        StopMoveRoutine();

        swingAngle = 0f;
        swingVelocity = 0f;
        dragVelocityX = 0f;
        transform.localRotation = baseRotation;
        rotationDirty = false;

        transform.position = homePos;
        FinishAndReset();
    }

    private void StopMoveRoutine()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        if (dropSoundRoutine != null)
        {
            StopCoroutine(dropSoundRoutine);
            dropSoundRoutine = null;
        }
    }

    // squash > 0: wider and shorter. squash < 0: narrower and taller.
    private void ApplyVisualScale()
    {
        transform.localScale = new Vector3(
            baseScale.x * facing * (1f + squash),
            baseScale.y * (1f - squash),
            baseScale.z);
    }

    private bool CountdownRunning()
    {
        if (countdownBar == null)
        {
            if (!warnedNoCountdown)
            {
                Debug.LogWarning($"[{name}] PlayerDragHandler: CountdownBar is missing, dragging is disabled.", this);
                warnedNoCountdown = true;
            }
            return false;
        }
        return countdownBar.IsRunning;
    }

    // ---------- Sorting ----------

    private void ApplyGrabSorting()
    {
        if (sortingGroup != null)
        {
            sortingGroup.sortingOrder = grabbedSortingOrder;
        }
        else if (renderers.Length > 0)
        {
            // Keep the relative order between this object's renderers
            int baseOrder = int.MaxValue;
            foreach (int order in originalRendererOrders) baseOrder = Mathf.Min(baseOrder, order);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sortingOrder = grabbedSortingOrder + (originalRendererOrders[i] - baseOrder);
            }
        }
        sortingChanged = true;
    }

    private void RestoreSorting()
    {
        if (!sortingChanged) return;

        if (sortingGroup != null)
        {
            sortingGroup.sortingOrder = originalGroupOrder;
        }
        else
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sortingOrder = originalRendererOrders[i];
            }
        }
        sortingChanged = false;
    }

    // ---------- Mouse ----------

    private bool MousePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private bool MouseReleasedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
#else
        return Input.GetMouseButtonUp(0);
#endif
    }

    private bool MouseHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    private Vector2 GetMouseScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private Vector3 GetMouseWorldPosition()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) return transform.position;
        }

        Vector2 screen = GetMouseScreenPosition();
        float depth = transform.position.z - targetCamera.transform.position.z;
        Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
        world.z = transform.position.z;
        return world;
    }

    // Uses the player's Collider2D if it has one, otherwise the renderer bounds
    private bool IsMouseOverPlayer()
    {
        Vector3 mouseWorld = GetMouseWorldPosition();

        if (colliders != null && colliders.Length > 0)
        {
            foreach (Collider2D c in colliders)
            {
                if (c != null && c.enabled && c.OverlapPoint(mouseWorld))
                    return true;
            }
            return false;
        }

        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (mouseWorld.x >= b.min.x && mouseWorld.x <= b.max.x &&
                mouseWorld.y >= b.min.y && mouseWorld.y <= b.max.y)
                return true;
        }
        return false;
    }

    // ======================================================================
    // Guide lines in the Scene view
    // ======================================================================

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;

        Vector3 home = (Application.isPlaying && homeCaptured) ? homePos : transform.position;

        // Home position (magenta cross)
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(home + Vector3.left * 0.3f, home + Vector3.right * 0.3f);
        Gizmos.DrawLine(home + Vector3.up * 0.3f, home + Vector3.down * 0.3f);

        // Ground line: the player lands here and can't go below it
        Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
        Gizmos.DrawLine(home + Vector3.left * 5f, home + Vector3.right * 5f);

        // Release line: mouse below this releases the player
        Vector3 releaseLine = home + Vector3.down * releaseBelowTolerance;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
        Gizmos.DrawLine(releaseLine + Vector3.left * 5f, releaseLine + Vector3.right * 5f);

#if UNITY_EDITOR
        Handles.Label(home + Vector3.up * 0.4f, "Drag Home / Ground");
        Handles.Label(releaseLine + Vector3.down * 0.1f, "Release Line (mouse below = release)");
#endif
    }
}