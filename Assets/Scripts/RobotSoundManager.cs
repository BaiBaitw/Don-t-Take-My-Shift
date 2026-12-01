using UnityEngine;

/// <summary>
/// Robot sound manager.
/// - Watches CountdownBar.IsRunning on the countdownTimer object:
///     true  -> plays RobotMachineWorking (loop)
///     false -> pauses it (resumes from the same position next time)
/// - Counts the "Robot" objects in the scene (spawned ones are usually named "Robot(Clone)").
///   The more robots, the louder: 0 robots = minVolume, maxRobotCount (14) robots = maxVolume.
/// - PlayMachineMoving(): plays machineMoving once; repeated calls within 20 seconds are ignored.
/// </summary>
public class RobotSoundManager : MonoBehaviour
{
    // ------------------------------------------------------------------
    // Audio
    // ------------------------------------------------------------------
    [Header("Audio")]
    [Tooltip("RobotMachineWorking clip (played on loop).")]
    [SerializeField] private AudioClip robotMachineWorking;

    [Tooltip("Created automatically if left empty.")]
    [SerializeField] private AudioSource audioSource;

    // ------------------------------------------------------------------
    // Machine Moving (one-shot with cooldown)
    // ------------------------------------------------------------------
    [Header("Machine Moving")]
    [Tooltip("machineMoving clip. Call PlayMachineMoving() to play it.")]
    [SerializeField] private AudioClip machineMoving;

    [Range(0f, 1f)]
    [SerializeField] private float machineMovingVolume = 1f;

    [Tooltip("After playing, further calls are ignored for this many seconds.")]
    [SerializeField] private float machineMovingCooldown = 20f;

    [Tooltip("Created automatically if left empty.")]
    [SerializeField] private AudioSource machineMovingSource;

    // ------------------------------------------------------------------
    // Countdown Timer
    // ------------------------------------------------------------------
    [Header("Countdown Timer")]
    [Tooltip("The countdownTimer object that has the CountdownBar script on it.")]
    [SerializeField] private GameObject countdownTimer;

    // ------------------------------------------------------------------
    // Robot Counting
    // ------------------------------------------------------------------
    [Header("Robot Counting")]
    [Tooltip("Name of the robot objects. \"(Clone)\" is ignored, so \"Robot(Clone)\" also counts.")]
    [SerializeField] private string robotName = "Robot";

    [Tooltip("If enabled, any name starting with robotName counts (e.g. \"Robot 1\", \"Robot_A\").\nThis object itself is always excluded.")]
    [SerializeField] private bool matchNameStartsWith = false;

    [Tooltip("Number of robots that reaches the maximum volume.")]
    [SerializeField] private int maxRobotCount = 14;

    [Tooltip("How often (seconds) to recount robots. Searching the scene every frame is expensive.")]
    [SerializeField] private float countInterval = 0.25f;

    // ------------------------------------------------------------------
    // Volume
    // ------------------------------------------------------------------
    [Header("Volume")]
    [Tooltip("Volume with 0 robots.")]
    [Range(0f, 1f)]
    [SerializeField] private float minVolume = 0f;

    [Tooltip("Volume with maxRobotCount robots or more.")]
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 1f;

    [Tooltip("Volume curve. X: robot count / maxRobotCount (0~1), Y: 0 = minVolume, 1 = maxVolume.")]
    [SerializeField] private AnimationCurve volumeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Tooltip("How fast the volume moves toward its target (volume units per second). 0 = instant.")]
    [SerializeField] private float volumeChangeSpeed = 1.5f;

    [Header("Debug (read only)")]
    [SerializeField] private int currentRobotCount;

    private CountdownBar countdownBar;
    private float countTimer;
    private bool hasStarted;   // has Play() been called at least once
    private bool isPaused;
    private float lastMachineMovingTime = float.NegativeInfinity;

    /// <summary>Current number of robots in the scene.</summary>
    public int RobotCount => currentRobotCount;

    // ==================================================================
    #region Unity Lifecycle

    private void Awake()
    {
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 0f; // 2D sound
        audioSource.clip = robotMachineWorking;
        audioSource.volume = minVolume;

        if (machineMovingSource == null) machineMovingSource = gameObject.AddComponent<AudioSource>();
        machineMovingSource.playOnAwake = false;
        machineMovingSource.loop = false;
        machineMovingSource.spatialBlend = 0f; // 2D sound

        if (countdownTimer != null)
            countdownBar = countdownTimer.GetComponent<CountdownBar>();

        if (countdownBar == null)
            Debug.LogWarning("[RobotSoundManager] No CountdownBar found. Assign the countdownTimer object in the Inspector.", this);
    }

    private void Start()
    {
        CountRobots();
        audioSource.volume = TargetVolume();
    }

    private void Update()
    {
        // Recount robots on an interval
        countTimer -= Time.deltaTime;
        if (countTimer <= 0f)
        {
            countTimer = countInterval;
            CountRobots();
        }

        UpdatePlayback();
        UpdateVolume();
    }

    #endregion

    // ==================================================================
    #region Playback

    private void UpdatePlayback()
    {
        if (countdownBar == null || robotMachineWorking == null) return;

        if (countdownBar.IsRunning)
        {
            if (!audioSource.isPlaying)
            {
                if (isPaused) audioSource.UnPause();  // resume where it stopped
                else
                {
                    audioSource.clip = robotMachineWorking;
                    audioSource.Play();
                }
                hasStarted = true;
                isPaused = false;
            }
        }
        else
        {
            if (hasStarted && !isPaused)
            {
                audioSource.Pause();
                isPaused = true;
            }
        }
    }

    /// <summary>Stops the sound completely (next time it starts from the beginning).</summary>
    public void StopSound()
    {
        audioSource.Stop();
        hasStarted = false;
        isPaused = false;
    }

    /// <summary>
    /// Plays machineMoving once. Calls within machineMovingCooldown seconds (default 20)
    /// of the last play are ignored, so repeated calls only play it once.
    /// Returns true if it actually played.
    /// </summary>
    public bool PlayMachineMoving()
    {
        if (machineMoving == null)
        {
            Debug.LogWarning("[RobotSoundManager] No AudioClip assigned to machineMoving.", this);
            return false;
        }

        if (Time.time - lastMachineMovingTime < machineMovingCooldown) return false; // still cooling down

        lastMachineMovingTime = Time.time;
        machineMovingSource.PlayOneShot(machineMoving, machineMovingVolume);
        return true;
    }

    /// <summary>True while machineMoving is cooling down (calls are being ignored).</summary>
    public bool IsMachineMovingOnCooldown => Time.time - lastMachineMovingTime < machineMovingCooldown;

    /// <summary>Clears the cooldown so the next PlayMachineMoving() call plays immediately.</summary>
    public void ResetMachineMovingCooldown() => lastMachineMovingTime = float.NegativeInfinity;

    #endregion

    // ==================================================================
    #region Robot Count & Volume

    private void CountRobots()
    {
        int count = 0;
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None); // active objects only

        foreach (Transform t in all)
        {
            if (t.gameObject == gameObject) continue; // skip "RobotSoundManager" itself
            if (IsRobot(t.name)) count++;
        }

        currentRobotCount = count;
    }

    private bool IsRobot(string objName)
    {
        string n = objName.Replace("(Clone)", "").Trim();
        return matchNameStartsWith ? n.StartsWith(robotName) : n == robotName;
    }

    private float TargetVolume()
    {
        float t = maxRobotCount > 0 ? Mathf.Clamp01((float)currentRobotCount / maxRobotCount) : 0f;
        return Mathf.Lerp(minVolume, maxVolume, volumeCurve.Evaluate(t));
    }

    private void UpdateVolume()
    {
        float target = TargetVolume();
        audioSource.volume = volumeChangeSpeed <= 0f
            ? target
            : Mathf.MoveTowards(audioSource.volume, target, volumeChangeSpeed * Time.deltaTime);
    }

    #endregion

    // ==================================================================
    #region Testing (component context menu, Play Mode only)

    [ContextMenu("Test/Play Machine Moving")] private void TestMachineMoving() => PlayMachineMoving();
    [ContextMenu("Test/Reset Machine Moving CD")] private void TestResetCooldown() => ResetMachineMovingCooldown();

    #endregion
}