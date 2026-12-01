using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

public class NpcScript : MonoBehaviour
{
    public enum RobotEntrySide
    {
        Random,      // Randomly picks Left or Right
        Left,
        Right,
        MiddleLeft,  // Side + vertical path on the left
        MiddleRight  // Side + vertical path on the right
    }

    [Header("Bobbing Settings")]
    [Tooltip("Vertical distance to offset between Position A and Position B.")]
    public float moveOffset = 0.2f;

    [Header("Random Timing Settings")]
    [Tooltip("Minimum time to stay at current position (in seconds).")]
    public float minInterval = 0.2f;

    [Tooltip("Maximum time to stay at current position (in seconds).")]
    public float maxInterval = 1.2f;

    [Header("Robot Settings")]
    [Tooltip("Robot prefab (must have RobotScript attached).")]
    public GameObject robot;

    [Tooltip("Where the robot enters from (the NPC exits toward the same side).\n" +
             "Random picks Left or Right each time.\n" +
             "Middle-Left / Middle-Right use the Middle Entry/Exit Settings below.")]
    public RobotEntrySide robotEntrySide = RobotEntrySide.Random;

    [Tooltip("Minimum random delay (seconds) before the robot spawns after RobotSwitch is called.")]
    public float robotSpawnMinDelay = 0f;

    [Tooltip("Maximum random delay (seconds) before the robot spawns after RobotSwitch is called.")]
    public float robotSpawnMaxDelay = 2f;

    [Tooltip("Robot movement speed (units per second).")]
    public float robotMoveSpeed = 3f;

    [Tooltip("Left / Right: horizontal distance from the NPC where the robot spawns.")]
    public float robotSpawnDistance = 8f;

    [Tooltip("Offset from the NPC position where the robot stops (0 = exactly at the NPC).")]
    public Vector3 robotTargetOffset = Vector3.zero;

    [Tooltip("Check this if the robot prefab's walk animation faces RIGHT by default.\n" +
             "The robot is flipped horizontally so it always faces the direction it walks.\n" +
             "If the robot looks backwards, toggle this.")]
    public bool robotFacesRightByDefault = true;

    [Tooltip("Speed curve for the upward move (Middle-Left / Middle-Right).\n" +
             "X = time (0 = start, 1 = end), Y = progress from A to B (0 = A, 1 = B).\n" +
             "A straight diagonal line = linear movement.")]
    public AnimationCurve robotUpMoveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("Duration (seconds) of the upward move. 0 = use Robot Move Speed to calculate it.")]
    public float robotUpMoveDuration = 0f;

    [Tooltip("Animator bool parameter set to true while the robot moves upward (bottom to top).")]
    public string backWalkParameter = "BackWalk";

    [Tooltip("Spawn the robot under the same parent as this NPC in the Hierarchy.\n" +
             "If the NPC has no parent, the robot is spawned at the scene root.")]
    public bool spawnUnderNpcParent = true;

    [Header("Robot Sorting Settings")]
    [Tooltip("Copy this NPC's Sorting Layer and Order in Layer to the spawned robot.")]
    public bool matchNpcSorting = true;

    [Tooltip("Added to the NPC's Order in Layer (e.g. 1 = robot draws in front of the NPC, -1 = behind).")]
    public int robotSortingOrderOffset = 0;

    [Header("NPC Exit Settings")]
    [Tooltip("When the robot is within this distance of its stop position, the NPC starts moving out.")]
    public float npcExitTriggerDistance = 3f;

    [Tooltip("NPC movement speed when exiting (units per second).")]
    public float npcExitSpeed = 3f;

    [Tooltip("Left / Right: how far the NPC moves horizontally when exiting.")]
    public float npcExitDistance = 8f;

    [Tooltip("Check this if the NPC's walk animation faces RIGHT by default.\n" +
             "The NPC is flipped horizontally so it faces the direction it walks when exiting.\n" +
             "If the NPC looks backwards, toggle this.")]
    public bool npcFacesRightByDefault = true;

    [Tooltip("NPC Animator bool parameter set to true while the NPC moves left / right.")]
    public string npcWalkParameter = "Walk";

    [Tooltip("NPC Animator bool parameter set to true while the NPC moves up or down.")]
    public string npcFrontWalkParameter = "FrontWalk";

    [Header("Scam Scene Settings")]
    [Tooltip("When checked, a Guard comes in first (same side and path as the robot), walks to the NPC " +
             "and is removed when it touches the NPC. Then the NPC exits, and the robot enters " +
             "only after the NPC has fully left.")]
    public bool scamScene = false;

    [Tooltip("Guard prefab.")]
    public GameObject guard;

    [Tooltip("Guard movement speed (units per second).")]
    public float guardMoveSpeed = 3f;

    [Tooltip("The Guard 'touches' the NPC when it gets within this distance. Then the Guard is removed.")]
    public float guardTouchDistance = 0.5f;

    [Tooltip("Check this if the Guard prefab's walk animation faces RIGHT by default.\n" +
             "If the Guard looks backwards, toggle this.")]
    public bool guardFacesRightByDefault = true;

    [Tooltip("Guard Animator bool parameter set to true while the Guard moves left / right.")]
    public string guardWalkParameter = "Walk";

    [Tooltip("Guard Animator bool parameter set to true while the Guard moves upward.")]
    public string guardBackWalkParameter = "BackWalk";

    [Header("Middle Entry/Exit Settings")]
    [Tooltip("Middle-Left / Middle-Right: horizontal distance of the robot's path.")]
    public float robotMiddleSideDistance = 4f;

    [Tooltip("Middle-Left / Middle-Right: vertical distance of the robot's path.")]
    public float robotMiddleDownDistance = 4f;

    [Tooltip("Middle-Left / Middle-Right: how far the NPC moves sideways before moving down.")]
    public float npcMiddleSideDistance = 4f;

    [Tooltip("Middle-Left / Middle-Right: how far the NPC moves down after moving sideways.")]
    public float npcMiddleDownDistance = 4f;

    [Header("Drag Settings")]
    [Tooltip("Allow the player to grab this NPC with the left mouse button (only while the countdown is running).\n" +
             "The NPC needs a Collider2D on itself or a child object.")]
    public bool enableDrag = true;

    [Tooltip("CountdownBar used to check IsRunning. If empty, it is found on the TimerManager object at start.")]
    public CountdownBar countdownBar;

    [Tooltip("Name of the scene object that has the CountdownBar script.")]
    public string timerManagerName = "TimerManager";

    [Tooltip("MusicSoundManager used to play the drop sound. If empty, it is found on the MusicSoundManager object at start.")]
    public MusicSoundManager musicSoundManager;

    [Tooltip("Name of the scene object that has the MusicSoundManager script.")]
    public string musicSoundManagerName = "MusicSoundManager";

    [Tooltip("Play the drop sound this many seconds BEFORE the NPC lands (fixed part of the offset).\n" +
             "0 = exactly at landing.")]
    public float dropSoundOffset = 0.1f;

    [Tooltip("Extra seconds of offset per unit of release height (above the original height).\n" +
             "Total offset = Drop Sound Offset + this x release height.")]
    public float dropSoundOffsetPerHeight = 0.02f;

    [Tooltip("Gravity when the NPC is dropped above its original position (units per second squared).")]
    public float fallGravity = 30f;

    [Tooltip("Squash & stretch shape played on landing.\n" +
             "X = time (0 = landing, 1 = end). Y = squash amount:\n" +
             "positive = squashed (wider + shorter), negative = stretched (thinner + taller), 0 = normal.\n" +
             "End the curve at 0 so the NPC returns to its normal size.")]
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

    [Tooltip("Walking speed when the NPC walks back to its original position (units per second).")]
    public float returnWalkSpeed = 2f;

    [Tooltip("Order in Layer used while the NPC is grabbed (same Sorting Layer). " +
             "Restored when the NPC lands (or right after release if it doesn't fall).")]
    public int dragSortingOrder = 10;

    [Tooltip("How far (units) the mouse may go below the original height while holding the NPC " +
             "before it is released. Inside this range the NPC just stays on the ground line.")]
    public float dragDownTolerance = 0.5f;

    [Header("Drag Swing Settings")]
    [Tooltip("How much the NPC swings when moved left / right while held " +
             "(degrees per unit/second of mouse speed). Use a negative value to swing the other way.")]
    public float swingStrength = 4f;

    [Tooltip("Maximum swing angle (degrees).")]
    public float maxSwingAngle = 35f;

    [Tooltip("How fast the swing springs toward its target angle. Higher = snappier.")]
    public float swingStiffness = 60f;

    [Tooltip("How quickly the swing calms down. Higher = less wobble.")]
    public float swingDamping = 6f;

    private Vector3 posA;
    private Vector3 posB;

    private Coroutine bobbingRoutine;
    private bool hasSwitched;

    // Drag state
    private static NpcScript currentlyDragged;   // only one NPC can be held at a time
    private bool isDragging;
    private bool isExiting;
    private Coroutine returnRoutine;
    private Vector3 dragOffset;
    private Vector3 originalScale;
    private Quaternion originalRotation;
    private Animator npcAnimator;

    // Swing state
    private float swingAngle;
    private float swingVelocity;
    private float lastMouseX;
    private float smoothedMouseVelX;

    // Original sorting, saved so it can be restored after dragging
    private SortingGroup npcSortingGroup;
    private int originalGroupOrder;
    private Renderer[] npcRenderers;
    private int[] originalRendererOrders;
    private bool sortingRaised;

    /// <summary>True once RobotSwitch() has been executed. It can only run once.</summary>
    public bool HasSwitched => hasSwitched;

    private void Start()
    {
        // Define exact Position A (bottom) and Position B (top)
        posA = transform.localPosition;
        posB = posA + new Vector3(0, moveOffset, 0);

        originalScale = transform.localScale;
        originalRotation = transform.rotation;
        npcAnimator = GetComponentInChildren<Animator>(true);
        SaveOriginalSorting();

        // Find the CountdownBar on the TimerManager object
        if (enableDrag && countdownBar == null)
        {
            GameObject timerManager = GameObject.Find(timerManagerName);
            if (timerManager != null)
            {
                countdownBar = timerManager.GetComponent<CountdownBar>();
            }

            if (countdownBar == null)
            {
                Debug.LogWarning($"[{name}] NpcScript: no CountdownBar found on '{timerManagerName}'. Dragging is disabled.", this);
            }
        }

        // Find the MusicSoundManager for the drop sound
        if (enableDrag && musicSoundManager == null)
        {
            GameObject soundManagerObject = GameObject.Find(musicSoundManagerName);
            if (soundManagerObject != null)
            {
                musicSoundManager = soundManagerObject.GetComponent<MusicSoundManager>();
            }

            if (musicSoundManager == null)
            {
                Debug.LogWarning($"[{name}] NpcScript: no MusicSoundManager found on '{musicSoundManagerName}'. Drop sound is disabled.", this);
            }
        }

        bobbingRoutine = StartCoroutine(SteppyBobbingRoutine());
    }

    private void OnDisable()
    {
        if (currentlyDragged == this)
        {
            currentlyDragged = null;
        }
        isDragging = false;
    }

    // ---------- Drag ----------

    private void Update()
    {
        if (!enableDrag)
        {
            return;
        }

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

            // The NPC can only be lifted up. A small downward range (dragDownTolerance) is allowed
            // so clicks feel smooth; inside it the NPC stays on the ground line.
            // Going further down releases it at ground level, so it always walks back on the same line.
            float groundY = GetNpcBaseWorldPosition().y;
            if (targetPos.y < groundY - dragDownTolerance)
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

            // Never go below the ground line
            if (finalPos.y < groundY)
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

        if (canDrag && IsMousePressedThisFrame() && currentlyDragged == null && IsMouseOverNpc())
        {
            BeginDrag();
        }
    }

    private bool CanDrag()
    {
        return countdownBar != null && countdownBar.IsRunning && !isExiting;
    }

    private void BeginDrag()
    {
        isDragging = true;
        currentlyDragged = this;

        StopBobbing();
        if (returnRoutine != null)
        {
            StopCoroutine(returnRoutine);
            returnRoutine = null;
        }

        SetNpcMoveAnimation(false, false);
        transform.localScale = originalScale;
        ResetSwing();
        RaiseSorting();

        Vector3 mouseWorld = GetMouseWorldPosition();
        dragOffset = transform.position - mouseWorld;
        lastMouseX = mouseWorld.x;
        smoothedMouseVelX = 0f;
    }

    // ---------- Drag swing ----------

    private void UpdateSwingWhileDragging(float mouseX)
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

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
        if (dt <= 0f)
        {
            return;
        }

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

    private void ReleaseDrag()
    {
        isDragging = false;
        if (currentlyDragged == this)
        {
            currentlyDragged = null;
        }

        returnRoutine = StartCoroutine(ReturnHomeRoutine());
    }

    // Stops dragging / falling / walking back (used when the NPC starts exiting)
    private void CancelDragAndReturn()
    {
        if (returnRoutine != null)
        {
            StopCoroutine(returnRoutine);
            returnRoutine = null;
        }

        isDragging = false;
        if (currentlyDragged == this)
        {
            currentlyDragged = null;
        }

        SetNpcMoveAnimation(false, false);
        transform.localScale = originalScale;
        ResetSwing();
        RestoreSorting();
    }

    // Above the original position: fall to the ground, squash & stretch bounce, then walk back.
    // At ground level (the NPC can't go below it): walk back sideways directly.
    private IEnumerator ReturnHomeRoutine()
    {
        Vector3 home = GetNpcBaseWorldPosition();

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

                if (p.y <= home.y)
                {
                    p.y = home.y;
                    transform.position = p;
                    break;
                }

                transform.position = p;
                yield return null;
            }

            // Landed: make sure the drop sound has played, stand upright,
            // back to the original Order in Layer, then play the squash & stretch bounce
            if (!soundPlayed)
            {
                PlayDropSound();
            }
            ResetSwing();
            RestoreSorting();
            yield return ScaleBounceRoutine();
        }
        else
        {
            // No fall (released at ground level): stand upright and restore the Order in Layer right away
            ResetSwing();
            RestoreSorting();

            // Make sure it's exactly on the ground line
            Vector3 p = transform.position;
            p.y = home.y;
            transform.position = p;
        }

        // Walk sideways back to the original position
        yield return WalkToRoutine(new Vector3(home.x, home.y, transform.position.z));

        // Back home: reset and start bobbing again
        SetNpcMoveAnimation(false, false);
        transform.localScale = originalScale;
        ResetSwing();
        RestoreSorting();
        transform.localPosition = posA;
        returnRoutine = null;
        bobbingRoutine = StartCoroutine(SteppyBobbingRoutine());
    }

    private void PlayDropSound()
    {
        if (musicSoundManager != null)
        {
            musicSoundManager.PlayPlayerDrop();
        }
    }

    // Squash & stretch using the NPC's scale (keeps the current facing direction)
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

    // Walks in a straight line back toward home (no walk animations are played)
    private IEnumerator WalkToRoutine(Vector3 target)
    {
        Vector3 segment = target - transform.position;
        if (segment.sqrMagnitude < 0.0001f)
        {
            yield break;
        }

        // Face the walking direction when moving sideways
        bool vertical = Mathf.Abs(segment.y) > Mathf.Abs(segment.x);
        if (!vertical)
        {
            SetNpcFacing(Mathf.Sign(segment.x));
        }

        while ((transform.position - target).sqrMagnitude > 0.0001f)
        {
            transform.position = Vector3.MoveTowards(
                transform.position, target, returnWalkSpeed * Time.deltaTime);
            yield return null;
        }
        transform.position = target;
    }

    private bool IsMouseOverNpc()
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
        if (cam == null)
        {
            return transform.position;
        }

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

    private void StopBobbing()
    {
        if (bobbingRoutine != null)
        {
            StopCoroutine(bobbingRoutine);
            bobbingRoutine = null;
        }
    }

    // direction: +1 = face right, -1 = face left
    private void SetNpcFacing(float direction)
    {
        float defaultFacing = npcFacesRightByDefault ? 1f : -1f;
        Vector3 scale = originalScale;
        scale.x = Mathf.Abs(originalScale.x) * (direction == defaultFacing ? 1f : -1f);
        transform.localScale = scale;
    }

    private void SetNpcMoveAnimation(bool walk, bool frontWalk)
    {
        SetAnimatorBool(npcAnimator, npcWalkParameter, walk);
        SetAnimatorBool(npcAnimator, npcFrontWalkParameter, frontWalk);
    }

    // ---------- Drag sorting ----------

    private void SaveOriginalSorting()
    {
        npcSortingGroup = GetComponent<SortingGroup>();
        if (npcSortingGroup != null)
        {
            originalGroupOrder = npcSortingGroup.sortingOrder;
        }

        npcRenderers = GetComponentsInChildren<Renderer>(true);
        originalRendererOrders = new int[npcRenderers.Length];
        for (int i = 0; i < npcRenderers.Length; i++)
        {
            originalRendererOrders[i] = npcRenderers[i].sortingOrder;
        }
    }

    // Sets Order in Layer to dragSortingOrder (Sorting Layer unchanged).
    // With several renderers, their order relative to each other is kept.
    private void RaiseSorting()
    {
        if (sortingRaised)
        {
            return;
        }
        sortingRaised = true;

        if (npcSortingGroup != null)
        {
            npcSortingGroup.sortingOrder = dragSortingOrder;
            return;
        }

        if (npcRenderers.Length == 0)
        {
            return;
        }

        int baseOrder = int.MaxValue;
        foreach (int order in originalRendererOrders)
        {
            baseOrder = Mathf.Min(baseOrder, order);
        }

        for (int i = 0; i < npcRenderers.Length; i++)
        {
            if (npcRenderers[i] != null)
            {
                npcRenderers[i].sortingOrder = dragSortingOrder + (originalRendererOrders[i] - baseOrder);
            }
        }
    }

    private void RestoreSorting()
    {
        if (!sortingRaised)
        {
            return;
        }
        sortingRaised = false;

        if (npcSortingGroup != null)
        {
            npcSortingGroup.sortingOrder = originalGroupOrder;
            return;
        }

        for (int i = 0; i < npcRenderers.Length; i++)
        {
            if (npcRenderers[i] != null)
            {
                npcRenderers[i].sortingOrder = originalRendererOrders[i];
            }
        }
    }

    // Original Order in Layer of a renderer (ignores the temporary drag order)
    private int GetOriginalOrder(Renderer r)
    {
        if (sortingRaised && npcRenderers != null)
        {
            int index = System.Array.IndexOf(npcRenderers, r);
            if (index >= 0)
            {
                return originalRendererOrders[index];
            }
        }
        return r.sortingOrder;
    }

    private IEnumerator SteppyBobbingRoutine()
    {
        bool isAtB = false;

        while (true)
        {
            // Instantly snap to the other position without any transition/lerping
            transform.localPosition = isAtB ? posA : posB;
            isAtB = !isAtB;

            // Wait for a random duration before snapping back
            float randomWait = Random.Range(minInterval, maxInterval);
            yield return new WaitForSeconds(randomWait);
        }
    }

    /// <summary>
    /// Spawns a robot on the chosen side and moves it to this NPC's position.
    /// When the robot gets close enough, the NPC moves out toward the side the robot came from.
    /// Can only be executed once.
    /// </summary>
    public void RobotSwitch()
    {
        // RobotSwitch can only be executed once
        if (hasSwitched)
        {
            Debug.LogWarning($"[{name}] NpcScript: RobotSwitch can only be executed once.", this);
            return;
        }

        if (robot == null)
        {
            Debug.LogWarning($"[{name}] NpcScript: robot prefab is not assigned.", this);
            return;
        }

        hasSwitched = true;

        // Crowd footsteps sound when the switch starts
        if (MusicSoundManager.Instance != null)
        {
            MusicSoundManager.Instance.PlayCrowdFootsteps();
        }

        RobotEntrySide entry = robotEntrySide;
        if (entry == RobotEntrySide.Random)
        {
            entry = Random.value < 0.5f ? RobotEntrySide.Left : RobotEntrySide.Right;
        }
        GetSideInfo(entry, out float side, out bool isMiddle);

        // Random delay before the robot spawns
        float minDelay = Mathf.Min(robotSpawnMinDelay, robotSpawnMaxDelay);
        float maxDelay = Mathf.Max(robotSpawnMinDelay, robotSpawnMaxDelay);
        float delay = Random.Range(minDelay, maxDelay);

        StartCoroutine(RobotSwitchRoutine(side, isMiddle, delay));
    }

    private IEnumerator RobotSwitchRoutine(float side, bool isMiddle, float delay)
    {
        // Wait the random spawn delay (the NPC keeps bobbing while waiting)
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        Vector3 npcBase = GetNpcBaseWorldPosition();
        Vector3 target = npcBase + robotTargetOffset;
        bool npcExitAlreadyStarted = false;

        // Scam Scene: the Guard comes in first, touches the NPC, then the NPC exits
        if (scamScene)
        {
            if (guard == null)
            {
                Debug.LogWarning($"[{name}] NpcScript: Scam Scene is on but the Guard prefab is not assigned. " +
                                 "Skipping the Guard.", this);
            }
            else
            {
                yield return GuardRoutine(npcBase, side, isMiddle);

                // The NPC exits, and the robot only starts after the NPC has fully left
                npcExitAlreadyStarted = true;
                yield return NpcExitRoutine(side, isMiddle);
            }
        }

        List<Vector3> robotPath = BuildRobotPath(target, side, isMiddle);

        // Entering from the left = walking right (+1), entering from the right = walking left (-1).
        GameObject newRobot = SpawnCharacter(robot, robotPath[0], -side, robotFacesRightByDefault);

        // RobotScript and Animator live on a child object of the prefab
        RobotScript robotScript = newRobot.GetComponentInChildren<RobotScript>(true);
        if (robotScript == null)
        {
            Debug.LogWarning($"[{name}] The spawned robot has no RobotScript on itself or its children.", newRobot);
        }

        Animator robotAnimator = newRobot.GetComponentInChildren<Animator>(true);

        yield return MoveRobotRoutine(newRobot.transform, robotScript, robotAnimator,
                                      robotPath, target, side, isMiddle, npcExitAlreadyStarted);
    }

    // Spawns a prefab at the NPC's Hierarchy path / sorting, flipped to face the walking direction.
    private GameObject SpawnCharacter(GameObject prefab, Vector3 position, float walkDirection, bool facesRightByDefault)
    {
        // Spawn at the same Hierarchy path as this NPC (same parent), keeping the world position
        Transform spawnParent = spawnUnderNpcParent ? transform.parent : null;
        GameObject obj = Instantiate(prefab, position, prefab.transform.rotation, spawnParent);

        // Place it right after this NPC among its siblings
        if (spawnParent != null)
        {
            obj.transform.SetSiblingIndex(transform.GetSiblingIndex() + 1);
        }

        // Flip so the walk animation faces the walking direction
        float defaultFacing = facesRightByDefault ? 1f : -1f;
        if (walkDirection != defaultFacing)
        {
            Vector3 scale = obj.transform.localScale;
            scale.x = -scale.x;
            obj.transform.localScale = scale;
        }

        if (matchNpcSorting)
        {
            ApplyNpcSorting(obj);
        }

        return obj;
    }

    // Scam Scene: the Guard walks the same path as the robot toward the NPC.
    // Left / Right: walks horizontally to the NPC.
    // Middle-Left / Middle-Right: walks up to the NPC's height, then sideways toward the NPC.
    // When it touches the NPC, the Guard is removed.
    private IEnumerator GuardRoutine(Vector3 npcBase, float side, bool isMiddle)
    {
        List<Vector3> path = BuildRobotPath(npcBase, side, isMiddle);
        GameObject newGuard = SpawnCharacter(guard, path[0], -side, guardFacesRightByDefault);
        Transform guardTransform = newGuard.transform;
        Animator guardAnimator = newGuard.GetComponentInChildren<Animator>(true);

        bool touched = false;

        for (int i = 1; i < path.Count && !touched; i++)
        {
            Vector3 waypoint = path[i];

            // Up -> BackWalk, left / right -> Walk
            Vector3 segment = waypoint - path[i - 1];
            bool movingUp = segment.y > 0f && Mathf.Abs(segment.y) > Mathf.Abs(segment.x);
            SetAnimatorBool(guardAnimator, guardBackWalkParameter, movingUp);
            SetAnimatorBool(guardAnimator, guardWalkParameter, !movingUp);

            while (guardTransform != null &&
                   (guardTransform.position - waypoint).sqrMagnitude > 0.0001f)
            {
                guardTransform.position = Vector3.MoveTowards(
                    guardTransform.position, waypoint, guardMoveSpeed * Time.deltaTime);

                // Touched the NPC
                if (Vector3.Distance(guardTransform.position, npcBase) <= guardTouchDistance)
                {
                    touched = true;
                    break;
                }

                yield return null;
            }

            if (guardTransform == null)
            {
                yield break;
            }
        }

        // Remove the Guard (also if it reached the NPC without hitting the touch distance)
        if (newGuard != null)
        {
            Destroy(newGuard);
        }
    }

    private IEnumerator MoveRobotRoutine(Transform robotTransform, RobotScript robotScript, Animator robotAnimator,
                                         List<Vector3> path, Vector3 target, float side, bool isMiddle,
                                         bool npcExitAlreadyStarted)
    {
        // In Scam Scene the NPC is already exiting, so the trigger distance is not used
        bool npcExitStarted = npcExitAlreadyStarted;
        bool isWalking = false;

        // path[0] is the spawn position, so start moving toward path[1]
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 waypoint = path[i];

            Vector3 segment = waypoint - path[i - 1];
            bool movingUp = segment.y > 0f && Mathf.Abs(segment.y) > Mathf.Abs(segment.x);

            if (movingUp)
            {
                // Moving bottom to top: only BackWalk, no Walk animation
                if (isWalking && robotScript != null)
                {
                    robotScript.StopWalking();
                }
                isWalking = false;
                SetBackWalk(robotAnimator, true);
            }
            else
            {
                // Moving left / right: Walk animation only
                SetBackWalk(robotAnimator, false);
                if (!isWalking && robotScript != null)
                {
                    robotScript.Walk();
                }
                isWalking = true;
            }

            if (movingUp && robotUpMoveCurve != null && robotUpMoveCurve.length > 0)
            {
                // Upward move: follow the speed curve from A (start) to B (waypoint)
                Vector3 startPos = robotTransform.position;
                float duration = robotUpMoveDuration > 0f
                    ? robotUpMoveDuration
                    : Vector3.Distance(startPos, waypoint) / Mathf.Max(robotMoveSpeed, 0.0001f);

                float elapsed = 0f;
                while (robotTransform != null && elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float progress = robotUpMoveCurve.Evaluate(t);
                    robotTransform.position = Vector3.LerpUnclamped(startPos, waypoint, progress);

                    if (!npcExitStarted &&
                        Vector3.Distance(robotTransform.position, target) <= npcExitTriggerDistance)
                    {
                        npcExitStarted = true;
                        StartCoroutine(NpcExitRoutine(side, isMiddle));
                    }

                    yield return null;
                }
            }
            else
            {
                // Linear move
                while (robotTransform != null &&
                       (robotTransform.position - waypoint).sqrMagnitude > 0.0001f)
                {
                    robotTransform.position = Vector3.MoveTowards(
                        robotTransform.position, waypoint, robotMoveSpeed * Time.deltaTime);

                    // Start the NPC exit once the robot is close enough to its stop position
                    if (!npcExitStarted &&
                        Vector3.Distance(robotTransform.position, target) <= npcExitTriggerDistance)
                    {
                        npcExitStarted = true;
                        StartCoroutine(NpcExitRoutine(side, isMiddle));
                    }

                    yield return null;
                }
            }

            if (robotTransform == null)
            {
                break;
            }
            robotTransform.position = waypoint;
        }

        SetBackWalk(robotAnimator, false);

        if (isWalking && robotScript != null)
        {
            robotScript.StopWalking();
        }

        // Safety: make sure the NPC exits even if the trigger distance was never reached
        if (!npcExitStarted)
        {
            StartCoroutine(NpcExitRoutine(side, isMiddle));
        }
    }

    private IEnumerator NpcExitRoutine(float side, bool isMiddle)
    {
        // No more dragging once the NPC starts exiting; drop it if it's being held or walking back
        isExiting = true;
        CancelDragAndReturn();

        // Stop bobbing and snap back to the bottom position before moving out
        StopBobbing();
        transform.localPosition = posA;

        // Flip the NPC so it faces the direction it walks (it moves toward 'side')
        SetNpcFacing(side);

        List<Vector3> exitPath = BuildNpcExitPath(transform.position, side, isMiddle);

        foreach (Vector3 waypoint in exitPath)
        {
            // Left / right -> Walk, down -> FrontWalk
            Vector3 segment = waypoint - transform.position;
            bool movingDown = segment.y < 0f && Mathf.Abs(segment.y) > Mathf.Abs(segment.x);
            SetNpcMoveAnimation(!movingDown, movingDown);

            while ((transform.position - waypoint).sqrMagnitude > 0.0001f)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position, waypoint, npcExitSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = waypoint;
        }

        // Finished moving: turn off all walk animations
        SetNpcMoveAnimation(false, false);
    }

    // ---------- Animation helpers ----------

    private void SetBackWalk(Animator animator, bool value)
    {
        SetAnimatorBool(animator, backWalkParameter, value);
    }

    // Sets a bool parameter only if it exists on the Animator, to avoid Animator warnings
    private static void SetAnimatorBool(Animator animator, string parameter, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(parameter))
        {
            return;
        }

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == parameter && p.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(parameter, value);
                return;
            }
        }
    }

    // ---------- Sorting helpers ----------

    // Reads the NPC's sorting (SortingGroup first, then its own Renderer, then a child Renderer).
    private bool TryGetNpcSorting(out int sortingLayerID, out int sortingOrder)
    {
        // Uses the original order, even if the NPC is currently raised for dragging
        SortingGroup group = GetComponent<SortingGroup>();
        if (group != null)
        {
            sortingLayerID = group.sortingLayerID;
            sortingOrder = sortingRaised ? originalGroupOrder : group.sortingOrder;
            return true;
        }

        Renderer npcRenderer = GetComponent<Renderer>();
        if (npcRenderer == null)
        {
            npcRenderer = GetComponentInChildren<Renderer>();
        }

        if (npcRenderer != null)
        {
            sortingLayerID = npcRenderer.sortingLayerID;
            sortingOrder = GetOriginalOrder(npcRenderer);
            return true;
        }

        sortingLayerID = 0;
        sortingOrder = 0;
        return false;
    }

    // Applies the NPC's sorting to the robot.
    // If the robot has a SortingGroup, only that is changed.
    // Otherwise every Renderer is changed, keeping their relative order to each other.
    private void ApplyNpcSorting(GameObject robotObject)
    {
        if (!TryGetNpcSorting(out int layerID, out int order))
        {
            Debug.LogWarning($"[{name}] NpcScript: no Renderer or SortingGroup found on the NPC, sorting not copied.", this);
            return;
        }

        order += robotSortingOrderOffset;

        SortingGroup robotGroup = robotObject.GetComponent<SortingGroup>();
        if (robotGroup != null)
        {
            robotGroup.sortingLayerID = layerID;
            robotGroup.sortingOrder = order;
            return;
        }

        Renderer[] renderers = robotObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        int baseOrder = int.MaxValue;
        foreach (Renderer r in renderers)
        {
            baseOrder = Mathf.Min(baseOrder, r.sortingOrder);
        }

        foreach (Renderer r in renderers)
        {
            int relativeOrder = r.sortingOrder - baseOrder;
            r.sortingLayerID = layerID;
            r.sortingOrder = order + relativeOrder;
        }
    }

    // ---------- Path helpers ----------

    // side: -1 = left, +1 = right
    private static void GetSideInfo(RobotEntrySide entry, out float side, out bool isMiddle)
    {
        side = (entry == RobotEntrySide.Left || entry == RobotEntrySide.MiddleLeft) ? -1f : 1f;
        isMiddle = entry == RobotEntrySide.MiddleLeft || entry == RobotEntrySide.MiddleRight;
    }

    // Robot path: [spawn, (corner), target]
    // Middle paths are the reverse of the NPC's exit: come up from below, then move sideways to the NPC.
    private List<Vector3> BuildRobotPath(Vector3 target, float side, bool isMiddle)
    {
        List<Vector3> path = new List<Vector3>();

        if (isMiddle)
        {
            Vector3 corner = target + new Vector3(side * robotMiddleSideDistance, 0f, 0f);
            path.Add(corner + Vector3.down * robotMiddleDownDistance);
            path.Add(corner);
        }
        else
        {
            path.Add(target + new Vector3(side * robotSpawnDistance, 0f, 0f));
        }

        path.Add(target);
        return path;
    }

    // NPC exit path (waypoints after the start position)
    // Middle paths: move sideways first, then move down.
    private List<Vector3> BuildNpcExitPath(Vector3 start, float side, bool isMiddle)
    {
        List<Vector3> path = new List<Vector3>();

        if (isMiddle)
        {
            Vector3 corner = start + new Vector3(side * npcMiddleSideDistance, 0f, 0f);
            path.Add(corner);
            path.Add(corner + Vector3.down * npcMiddleDownDistance);
        }
        else
        {
            path.Add(start + new Vector3(side * npcExitDistance, 0f, 0f));
        }

        return path;
    }

    // The NPC bobs up and down, so use the bottom position (Position A) as the target
    // to avoid the robot stopping at the raised height.
    private Vector3 GetNpcBaseWorldPosition()
    {
        if (!Application.isPlaying)
        {
            return transform.position;
        }
        return transform.parent != null ? transform.parent.TransformPoint(posA) : posA;
    }

    // ---------- Scene view preview ----------

    // Draws the robot path (cyan) and NPC exit path (yellow) when this object is selected.
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying && hasSwitched)
        {
            return;
        }

        if (robotEntrySide == RobotEntrySide.Random)
        {
            DrawPathGizmos(RobotEntrySide.Left);
            DrawPathGizmos(RobotEntrySide.Right);
        }
        else
        {
            DrawPathGizmos(robotEntrySide);
        }
    }

    private void DrawPathGizmos(RobotEntrySide entry)
    {
        GetSideInfo(entry, out float side, out bool isMiddle);
        Vector3 npcPos = GetNpcBaseWorldPosition();

        Gizmos.color = Color.cyan;
        List<Vector3> robotPath = BuildRobotPath(npcPos + robotTargetOffset, side, isMiddle);
        Gizmos.DrawWireSphere(robotPath[0], 0.2f);
        for (int i = 0; i < robotPath.Count - 1; i++)
        {
            Gizmos.DrawLine(robotPath[i], robotPath[i + 1]);
        }

        Gizmos.color = Color.yellow;
        List<Vector3> exitPath = BuildNpcExitPath(npcPos, side, isMiddle);
        Vector3 prev = npcPos;
        foreach (Vector3 waypoint in exitPath)
        {
            Gizmos.DrawLine(prev, waypoint);
            prev = waypoint;
        }
        Gizmos.DrawWireSphere(prev, 0.2f);
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(NpcScript))]
public class NpcScriptEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Test", EditorStyles.boldLabel);

        NpcScript npc = (NpcScript)target;

        using (new EditorGUI.DisabledScope(!Application.isPlaying || npc.HasSwitched))
        {
            if (GUILayout.Button("Test RobotSwitch", GUILayout.Height(30)))
            {
                npc.RobotSwitch();
            }
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to use the test button.", MessageType.Info);
        }
        else if (npc.HasSwitched)
        {
            EditorGUILayout.HelpBox("RobotSwitch has already been executed (it can only run once).", MessageType.Info);
        }
    }
}
#endif