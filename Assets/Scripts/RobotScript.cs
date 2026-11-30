using UnityEngine;

public class RobotScript : MonoBehaviour
{
    public Animator myAnimator;

    [Header("Scene Objects")]
    public string timerManagerName = "TimerManager";
    public string supermanManagerName = "SupermanManager";

    private CountdownBar countdownBar;
    private bool useIsActive = false;    // True when SupermanManager exists in the scene

    private static readonly int WalkHash = Animator.StringToHash("Walk");
    private static readonly int WorkHash = Animator.StringToHash("Work");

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
    }

    private void OnEnable()
    {
        // The level was switched back on: the Animator was reset while disabled,
        // so apply the current state again right away
        ApplyWork();
    }

    private void FindCountdownBar()
    {
        GameObject timerManager = GameObject.Find(timerManagerName);
        if (timerManager != null)
        {
            countdownBar = timerManager.GetComponent<CountdownBar>();
        }
    }

    // LateUpdate: read after CountdownBar has finished its Update this frame
    private void LateUpdate()
    {
        ApplyWork();
    }

    private void ApplyWork()
    {
        if (myAnimator == null || !myAnimator.isActiveAndEnabled) return;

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

    public void Walk()
    {
        myAnimator.SetBool(WalkHash, true);
    }

    public void StopWalking()
    {
        myAnimator.SetBool(WalkHash, false);
    }
}