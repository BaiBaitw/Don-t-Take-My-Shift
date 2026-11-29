using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss sound manager.
/// - PlayBossSpeaking(length)        : plays a random clip from bossSpeaking1~6
/// - PlayBossSpeakingForPass(length) : plays a random clip from BossSpeakingForPass1~2
///     length > 0 : the clip plays for this many seconds, then fades out at the end
///     length <= 0: the clip plays to its natural end
/// - SpeakInFromLeft / SpeakInFromRight / SpeakOutToLeft / SpeakOutToRight(seconds, forPass, length)
///                                   : random speaking clip with the same stereo pan movement as walking
/// - StopSpeaking(fadeOutTime)       : stops any speaking clip (fadeOutTime > 0 fades it out first)
/// - StopAllSounds()                 : stops speaking and walking
/// - WalkInFromLeft / WalkInFromRight / WalkOutToLeft / WalkOutToRight(seconds)
///                                   : loops the walking clip while panning, stops automatically after the given seconds
/// - StopWalking()                   : stops the walking sound at any time
/// - passScene = true                : on scene start, walking plays from the left to the center
///                                     over passSceneWalkDuration seconds
/// Every clip has its own Volume and Offset, editable in the Inspector.
/// </summary>
public class BossSoundManager : MonoBehaviour
{
    [System.Serializable]
    public class SoundClip
    {
        [Tooltip("Display name only (shown as the array element label in the Inspector).")]
        public string name;

        public AudioClip clip;

        [Range(0f, 1f)]
        public float volume = 1f;

        [Tooltip("Start time calibration in seconds.\nPositive: delay playback by this many seconds.\nNegative: start playing from |offset| seconds into the clip (trims leading silence).")]
        public float offset = 0f;

        public SoundClip(string name) { this.name = name; }
    }

    // ------------------------------------------------------------------
    // Pass Scene
    // ------------------------------------------------------------------
    [Header("Pass Scene")]
    [Tooltip("If enabled, the walking sound plays automatically on scene start, walking in from the left to the center.")]
    public bool passScene = false;

    [Tooltip("Pass Scene: seconds to walk from the left to the center (walking stops when time is up).")]
    [Min(0f)]
    public float passSceneWalkDuration = 3f;

    // ------------------------------------------------------------------
    // Audio Sources
    // ------------------------------------------------------------------
    [Header("Audio Sources (created automatically if left empty)")]
    [SerializeField] private AudioSource speakingSource;
    [SerializeField] private AudioSource walkingSource;

    // ------------------------------------------------------------------
    // Boss Speaking
    // ------------------------------------------------------------------
    [Header("Boss Speaking (random pick)")]
    [SerializeField] private SoundClip[] bossSpeaking = CreateList("bossSpeaking", 6);

    [Header("Boss Speaking For Pass (random pick)")]
    [SerializeField] private SoundClip[] bossSpeakingForPass = CreateList("BossSpeakingForPass", 2);

    [Header("Speaking Options")]
    [Tooltip("If enabled, the same clip will never play twice in a row.")]
    [SerializeField] private bool avoidRepeat = true;

    [Tooltip("If enabled, a new speaking clip stops the one currently playing.\n(Calls with a length, and directional speaking, always use the main source.)")]
    [SerializeField] private bool interruptPreviousSpeaking = true;

    [Tooltip("Fade-out time in seconds at the end of a speaking clip when a length is given.\nThe fade finishes exactly at the given length.")]
    [Min(0f)]
    [SerializeField] private float speakingFadeOutTime = 0.5f;

    [Tooltip("Fade-out curve. X: fade progress 0~1, Y: volume 1 -> 0.")]
    [SerializeField] private AnimationCurve speakingFadeOutCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    [Tooltip("Directional speaking: if enabled, the clip fades out when the pan duration ends.\nIf disabled, the clip keeps playing at its final position.")]
    [SerializeField] private bool stopSpeakingWhenPanEnds = false;

    // ------------------------------------------------------------------
    // Walking
    // ------------------------------------------------------------------
    [Header("Walking (Loop)")]
    [SerializeField] private SoundClip walking = new SoundClip("walking");

    [Tooltip("Maximum stereo pan amount (1 = fully left / right).")]
    [Range(0f, 1f)]
    [SerializeField] private float panRange = 1f;

    [Tooltip("Pan movement curve (X: time progress 0~1, Y: movement progress 0~1).")]
    [SerializeField] private AnimationCurve panCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    // ------------------------------------------------------------------
    // Edge Fade (walking and directional speaking)
    // Volume is based on the current pan position: center = full volume,
    // the closer to the far left / right, the quieter.
    // ------------------------------------------------------------------
    [Header("Edge Fade (quieter near far left / right)")]
    [Tooltip("Enable the edge fade for walking and directional speaking.")]
    [SerializeField] private bool enableEdgeFade = true;

    [Tooltip("Walking: volume multiplier at the far left / right edge (0 = silent, 1 = no fade).")]
    [Range(0f, 1f)]
    [SerializeField] private float walkingEdgeVolume = 0.15f;

    [Tooltip("Speaking: volume multiplier at the far left / right edge (0 = silent, 1 = no fade).")]
    [Range(0f, 1f)]
    [SerializeField] private float speakingEdgeVolume = 0.3f;

    [Tooltip("Fade shape. X: distance from center (0 = center, 1 = edge), Y: fade amount (0 = full volume, 1 = edge volume).")]
    [SerializeField] private AnimationCurve edgeFadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Timing")]
    [Tooltip("If enabled, timing ignores Time.timeScale (keeps running while the game is paused).")]
    [SerializeField] private bool useUnscaledTime = false;

    // ------------------------------------------------------------------
    // Testing
    // ------------------------------------------------------------------
    [Header("Testing (use the component's context menu in Play Mode)")]
    [SerializeField] private float testWalkDuration = 3f;
    [SerializeField] private float testSpeakLength = 2f;

    private int lastSpeakingIndex = -1;
    private int lastPassIndex = -1;

    private Coroutine walkRoutine;
    private Coroutine speakPanRoutine;
    private Coroutine speakFadeRoutine;
    private readonly List<Coroutine> pendingOneShots = new List<Coroutine>();

    private float walkVolumeFactor = 1f;  // edge fade multiplier for walking
    private SoundClip currentSpeak;       // clip currently on the main speaking source
    private float speakFadeFactor = 1f;   // end fade-out multiplier for speaking

    public bool IsWalking => walkRoutine != null;

    /// <summary>True while a speaking clip is playing (or scheduled to play).</summary>
    public bool IsSpeaking => (speakingSource != null && speakingSource.isPlaying) || pendingOneShots.Count > 0;

    // ==================================================================
    #region Unity Lifecycle

    private void Awake()
    {
        if (speakingSource == null) speakingSource = gameObject.AddComponent<AudioSource>();
        if (walkingSource == null) walkingSource = gameObject.AddComponent<AudioSource>();

        SetupSource(speakingSource);
        SetupSource(walkingSource);
        walkingSource.loop = true;
    }

    private void Start()
    {
        // Pass Scene: walk in from the left to the center as soon as the scene starts
        if (passScene) WalkInFromLeft(passSceneWalkDuration);
    }

    private void LateUpdate()
    {
        // Volumes are applied here every frame, after pan / fade coroutines have run,
        // so Inspector volume changes take effect live.
        if (walkingSource != null && walkingSource.isPlaying)
            walkingSource.volume = walking.volume * walkVolumeFactor;

        if (currentSpeak != null && speakingSource != null)
            ApplySpeakingVolume();
    }

    private static void SetupSource(AudioSource src)
    {
        src.playOnAwake = false;
        src.spatialBlend = 0f; // must be 2D for panStereo to work
        src.loop = false;
    }

    #endregion

    // ==================================================================
    #region Boss Speaking (public API)

    /// <summary>
    /// Plays a random clip from bossSpeaking1~6.
    /// length > 0: plays for length seconds and fades out at the end. length <= 0: plays the whole clip.
    /// </summary>
    public void PlayBossSpeaking(float length = 0f)
    {
        SoundClip s = PlayRandom(bossSpeaking, ref lastSpeakingIndex, "bossSpeaking", length > 0f);
        if (s != null && length > 0f) StartSpeakLength(s, length);
    }

    /// <summary>
    /// Plays a random clip from BossSpeakingForPass1~2.
    /// length > 0: plays for length seconds and fades out at the end. length <= 0: plays the whole clip.
    /// </summary>
    public void PlayBossSpeakingForPass(float length = 0f)
    {
        SoundClip s = PlayRandom(bossSpeakingForPass, ref lastPassIndex, "BossSpeakingForPass", length > 0f);
        if (s != null && length > 0f) StartSpeakLength(s, length);
    }

    /// <summary>
    /// Stops any speaking sound (PlayBossSpeaking, PlayBossSpeakingForPass and directional speaking),
    /// including clips still waiting for their Offset delay.
    /// fadeOutTime > 0: fades the current clip out over that many seconds before stopping.
    /// </summary>
    public void StopSpeaking(float fadeOutTime = 0f)
    {
        // Cancel PlayOneShot clips that are still waiting for their offset delay
        foreach (Coroutine c in pendingOneShots)
            if (c != null) StopCoroutine(c);
        pendingOneShots.Clear();

        if (fadeOutTime > 0f && currentSpeak != null && speakingSource != null && speakingSource.isPlaying)
        {
            float current = speakFadeFactor; // continue from the current level if already fading
            StopSpeakFade();
            speakFadeFactor = current;
            speakFadeRoutine = StartCoroutine(FadeOutAndStop(fadeOutTime, 0f));
            return;
        }

        StopSpeakPan();
        StopSpeakFade();

        // Stop() also cancels a pending PlayScheduled and cuts off PlayOneShot clips
        if (speakingSource != null)
        {
            speakingSource.Stop();
            speakingSource.panStereo = 0f;
        }
        currentSpeak = null;
        speakFadeFactor = 1f;
    }

    /// <summary>Stops all boss sounds (speaking and walking) immediately.</summary>
    public void StopAllSounds()
    {
        StopSpeaking();
        StopWalking();
    }

    // ------------------------------------------------------------------
    // Directional speaking (stereo pan, same four directions as walking)
    // duration        : pan movement time (<= 0 -> the pan lasts for the whole clip / length)
    // forPass = false -> bossSpeaking1~6, forPass = true -> BossSpeakingForPass1~2
    // length          : > 0 -> clip plays for length seconds and fades out at the end
    // ------------------------------------------------------------------

    /// <summary>Speak while entering from the left: pans from left to center over duration seconds.</summary>
    public void SpeakInFromLeft(float duration, bool forPass = false, float length = 0f) => StartSpeakPan(-panRange, 0f, duration, forPass, length);

    /// <summary>Speak while entering from the right: pans from right to center over duration seconds.</summary>
    public void SpeakInFromRight(float duration, bool forPass = false, float length = 0f) => StartSpeakPan(panRange, 0f, duration, forPass, length);

    /// <summary>Speak while leaving to the left: pans from center to left over duration seconds.</summary>
    public void SpeakOutToLeft(float duration, bool forPass = false, float length = 0f) => StartSpeakPan(0f, -panRange, duration, forPass, length);

    /// <summary>Speak while leaving to the right: pans from center to right over duration seconds.</summary>
    public void SpeakOutToRight(float duration, bool forPass = false, float length = 0f) => StartSpeakPan(0f, panRange, duration, forPass, length);

    #endregion

    // ==================================================================
    #region Speaking internals

    /// <summary>
    /// Picks and plays a random clip. Returns the clip played, or null if none.
    /// forceMainSource = true always restarts the main speaking source (needed for panning and fading).
    /// </summary>
    private SoundClip PlayRandom(SoundClip[] list, ref int lastIndex, string label, bool forceMainSource)
    {
        int index = PickRandomIndex(list, lastIndex);
        if (index < 0)
        {
            Debug.LogWarning($"[BossSoundManager] No playable clip in {label}. Assign AudioClips in the Inspector.", this);
            return null;
        }
        lastIndex = index;

        SoundClip s = list[index];

        if (forceMainSource || interruptPreviousSpeaking || !speakingSource.isPlaying)
        {
            StopSpeakPan();
            StopSpeakFade();
            speakingSource.Stop();

            currentSpeak = s;
            speakFadeFactor = 1f;
            speakingSource.panStereo = 0f; // plain speaking plays from the center
            speakingSource.clip = s.clip;
            speakingSource.loop = false;
            ApplySpeakingVolume();

            if (s.offset >= 0f)
            {
                speakingSource.time = 0f;
                // Scheduled on the DSP clock: more precise than a coroutine delay
                speakingSource.PlayScheduled(AudioSettings.dspTime + s.offset);
            }
            else
            {
                speakingSource.time = Mathf.Clamp(-s.offset, 0f, s.clip.length - 0.01f);
                speakingSource.Play();
            }
        }
        else
        {
            // Not interrupting: layer with PlayOneShot (offset handled as a delay)
            if (s.offset > 0f)
            {
                Coroutine c = null;
                c = StartCoroutine(PlayOneShotDelayed(s, () => pendingOneShots.Remove(c)));
                pendingOneShots.Add(c);
            }
            else
            {
                speakingSource.PlayOneShot(s.clip, s.volume);
            }
        }

        return s;
    }

    private IEnumerator PlayOneShotDelayed(SoundClip s, System.Action onDone)
    {
        yield return Wait(s.offset);
        speakingSource.PlayOneShot(s.clip, s.volume);
        onDone?.Invoke();
    }

    private void StartSpeakPan(float fromPan, float toPan, float duration, bool forPass, float length)
    {
        SoundClip s = forPass
            ? PlayRandom(bossSpeakingForPass, ref lastPassIndex, "BossSpeakingForPass", true)
            : PlayRandom(bossSpeaking, ref lastSpeakingIndex, "bossSpeaking", true);
        if (s == null) return;

        speakingSource.panStereo = fromPan;
        ApplySpeakingVolume();

        // duration <= 0: pan across the whole length (or the whole remaining clip)
        if (duration <= 0f)
            duration = length > 0f ? length : RemainingClipLength(s);

        speakPanRoutine = StartCoroutine(SpeakPanRoutine(s, fromPan, toPan, duration));

        if (length > 0f) StartSpeakLength(s, length);
    }

    private IEnumerator SpeakPanRoutine(SoundClip s, float fromPan, float toPan, float duration)
    {
        // Start panning when the clip actually starts (after the positive offset delay)
        if (s.offset > 0f) yield return Wait(s.offset);

        float t = 0f;
        while (t < duration)
        {
            t += DeltaTime;
            float k = panCurve.Evaluate(Mathf.Clamp01(t / duration));
            speakingSource.panStereo = Mathf.LerpUnclamped(fromPan, toPan, k);
            yield return null;
        }

        speakingSource.panStereo = toPan;
        speakPanRoutine = null;

        // Fade out instead of cutting off, unless a length fade is already running
        if (stopSpeakingWhenPanEnds && speakFadeRoutine == null && speakingSource.isPlaying)
            speakFadeRoutine = StartCoroutine(FadeOutAndStop(speakingFadeOutTime, 0f));
    }

    private void StartSpeakLength(SoundClip s, float length)
    {
        StopSpeakFade();

        float fade = Mathf.Min(speakingFadeOutTime, length);
        float holdTime = length - fade;
        if (s.offset > 0f) holdTime += s.offset; // length is counted from when the sound actually starts

        speakFadeRoutine = StartCoroutine(FadeOutAndStop(fade, holdTime));
    }

    /// <summary>Waits holdTime seconds, fades the speaking source out over fadeTime, then stops it.</summary>
    private IEnumerator FadeOutAndStop(float fadeTime, float holdTime)
    {
        if (holdTime > 0f) yield return Wait(holdTime);

        if (fadeTime > 0f)
        {
            float startFactor = speakFadeFactor;
            float t = 0f;
            while (t < fadeTime)
            {
                t += DeltaTime;
                speakFadeFactor = startFactor * Mathf.Clamp01(speakingFadeOutCurve.Evaluate(Mathf.Clamp01(t / fadeTime)));
                yield return null;
            }
        }

        speakFadeRoutine = null;
        StopSpeaking();
    }

    private void ApplySpeakingVolume()
    {
        if (currentSpeak == null) return;
        speakingSource.volume = currentSpeak.volume
                              * EdgeFade(speakingSource.panStereo, speakingEdgeVolume)
                              * speakFadeFactor;
    }

    private void StopSpeakPan()
    {
        if (speakPanRoutine != null)
        {
            StopCoroutine(speakPanRoutine);
            speakPanRoutine = null;
        }
    }

    private void StopSpeakFade()
    {
        if (speakFadeRoutine != null)
        {
            StopCoroutine(speakFadeRoutine);
            speakFadeRoutine = null;
        }
        speakFadeFactor = 1f;
    }

    private static float RemainingClipLength(SoundClip s)
    {
        return Mathf.Max(0.01f, s.clip.length - Mathf.Max(0f, -s.offset));
    }

    private int PickRandomIndex(SoundClip[] list, int lastIndex)
    {
        if (list == null) return -1;

        var valid = new List<int>();
        for (int i = 0; i < list.Length; i++)
            if (list[i] != null && list[i].clip != null) valid.Add(i);

        if (valid.Count == 0) return -1;
        if (avoidRepeat && valid.Count > 1) valid.Remove(lastIndex);

        return valid[Random.Range(0, valid.Count)];
    }

    #endregion

    // ==================================================================
    #region Walking (public API)

    /// <summary>Walk in from the left: pans from left to center, stops after duration seconds.</summary>
    public void WalkInFromLeft(float duration) => StartWalk(-panRange, 0f, duration);

    /// <summary>Walk in from the right: pans from right to center, stops after duration seconds.</summary>
    public void WalkInFromRight(float duration) => StartWalk(panRange, 0f, duration);

    /// <summary>Walk out to the left: pans from center to left, stops after duration seconds.</summary>
    public void WalkOutToLeft(float duration) => StartWalk(0f, -panRange, duration);

    /// <summary>Walk out to the right: pans from center to right, stops after duration seconds.</summary>
    public void WalkOutToRight(float duration) => StartWalk(0f, panRange, duration);

    /// <summary>Stops the walking sound immediately.</summary>
    public void StopWalking()
    {
        if (walkRoutine != null)
        {
            StopCoroutine(walkRoutine);
            walkRoutine = null;
        }
        if (walkingSource != null) walkingSource.Stop();
    }

    private void StartWalk(float fromPan, float toPan, float duration)
    {
        if (walking.clip == null)
        {
            Debug.LogWarning("[BossSoundManager] No AudioClip assigned to walking.", this);
            return;
        }
        StopWalking();
        walkRoutine = StartCoroutine(WalkRoutine(fromPan, toPan, duration));
    }

    private IEnumerator WalkRoutine(float fromPan, float toPan, float duration)
    {
        walkingSource.clip = walking.clip;
        walkingSource.loop = true;
        walkingSource.panStereo = fromPan;
        walkVolumeFactor = EdgeFade(fromPan, walkingEdgeVolume);
        walkingSource.volume = walking.volume * walkVolumeFactor;

        // Offset: positive = delayed start, negative = start partway into the clip
        if (walking.offset > 0f)
        {
            yield return Wait(walking.offset);
            walkingSource.time = 0f;
        }
        else
        {
            walkingSource.time = Mathf.Clamp(-walking.offset, 0f, walking.clip.length - 0.01f);
        }

        walkingSource.Play();

        // duration <= 0: jump to the end position and keep looping until StopWalking() is called
        if (duration <= 0f)
        {
            walkingSource.panStereo = toPan;
            walkVolumeFactor = EdgeFade(toPan, walkingEdgeVolume);
            walkRoutine = null;
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += DeltaTime;
            float k = panCurve.Evaluate(Mathf.Clamp01(t / duration));

            float pan = Mathf.LerpUnclamped(fromPan, toPan, k);
            walkingSource.panStereo = pan;
            walkVolumeFactor = EdgeFade(pan, walkingEdgeVolume);
            yield return null;
        }

        walkingSource.Stop();
        walkRoutine = null;
    }

    #endregion

    // ==================================================================
    #region Helpers

    /// <summary>
    /// Volume multiplier for a pan position: 1 at the center, edgeVolume at the far left / right.
    /// Measured against the full stereo range, so a smaller panRange also fades less.
    /// </summary>
    private float EdgeFade(float pan, float edgeVolume)
    {
        if (!enableEdgeFade) return 1f;
        float distance = Mathf.Clamp01(Mathf.Abs(pan));
        return Mathf.Lerp(1f, edgeVolume, edgeFadeCurve.Evaluate(distance));
    }

    private float DeltaTime => useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    private object Wait(float seconds)
    {
        return useUnscaledTime ? (object)new WaitForSecondsRealtime(seconds) : new WaitForSeconds(seconds);
    }

    private static SoundClip[] CreateList(string prefix, int count)
    {
        var arr = new SoundClip[count];
        for (int i = 0; i < count; i++) arr[i] = new SoundClip($"{prefix}{i + 1}");
        return arr;
    }

    #endregion

    // ==================================================================
    #region Testing (component context menu, Play Mode only)

    [ContextMenu("Test/Boss Speaking")] private void TestSpeaking() => PlayBossSpeaking();
    [ContextMenu("Test/Boss Speaking (with length)")] private void TestSpeakingLength() => PlayBossSpeaking(testSpeakLength);
    [ContextMenu("Test/Boss Speaking For Pass")] private void TestPass() => PlayBossSpeakingForPass();
    [ContextMenu("Test/Boss Speaking For Pass (with length)")] private void TestPassLength() => PlayBossSpeakingForPass(testSpeakLength);
    [ContextMenu("Test/Speak In From Left")] private void TestSpeakInLeft() => SpeakInFromLeft(testWalkDuration);
    [ContextMenu("Test/Speak In From Right")] private void TestSpeakInRight() => SpeakInFromRight(testWalkDuration);
    [ContextMenu("Test/Speak Out To Left")] private void TestSpeakOutLeft() => SpeakOutToLeft(testWalkDuration);
    [ContextMenu("Test/Speak Out To Right")] private void TestSpeakOutRight() => SpeakOutToRight(testWalkDuration);
    [ContextMenu("Test/Stop Speaking")] private void TestStopSpeak() => StopSpeaking();
    [ContextMenu("Test/Stop Speaking (fade out)")] private void TestStopSpeakFade() => StopSpeaking(speakingFadeOutTime);
    [ContextMenu("Test/Walk In From Left")] private void TestInLeft() => WalkInFromLeft(testWalkDuration);
    [ContextMenu("Test/Walk In From Right")] private void TestInRight() => WalkInFromRight(testWalkDuration);
    [ContextMenu("Test/Walk Out To Left")] private void TestOutLeft() => WalkOutToLeft(testWalkDuration);
    [ContextMenu("Test/Walk Out To Right")] private void TestOutRight() => WalkOutToRight(testWalkDuration);
    [ContextMenu("Test/Stop Walking")] private void TestStopWalk() => StopWalking();
    [ContextMenu("Test/Stop All Sounds")] private void TestStopAll() => StopAllSounds();

    #endregion
}