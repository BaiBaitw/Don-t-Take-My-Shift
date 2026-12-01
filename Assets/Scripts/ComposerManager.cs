using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ComposerManager : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Number prefab to spawn (must have a NumberDisplay component)")]
    public GameObject number;

    [Tooltip("Parent object that spawned numbers are placed under")]
    public GameObject noteContainer;

    [Tooltip("Red box shown on a wrong key press (hidden by default)")]
    public GameObject Error_RedBox;

    [Tooltip("Object that has the GameManager script attached")]
    public GameObject gameManager;

    [Tooltip("Player object (has PlayerScript or SupermanPlayerScript attached)")]
    public GameObject player;

    [Tooltip("Object that has the MusicSoundManager script attached")]
    public GameObject musicSoundManager;

    [Header("Keyboard Visuals")]
    [Tooltip("Keyboard background (always visible)")]
    public GameObject keyboard0;
    [Tooltip("Shown while key / button 1 is held")]
    public GameObject keyboard1;
    [Tooltip("Shown while key / button 2 is held")]
    public GameObject keyboard2;
    [Tooltip("Shown while key / button 3 is held")]
    public GameObject keyboard3;
    [Tooltip("Shown while key / button 4 is held")]
    public GameObject keyboard4;
    [Tooltip("Shown while key / button 5 is held")]
    public GameObject keyboard5;

    [Header("On-screen Buttons")]
    public Button button1;
    public Button button2;
    public Button button3;
    public Button button4;
    public Button button5;

    [Tooltip("Button Image color while the mouse is hovering over it")]
    public Color hoverColor = new Color(1f, 0.92f, 0.016f, 0.3f);

    [Header("Sequence Settings")]
    [Tooltip("How many numbers to spawn per sequence")]
    public int numberCount = 4;

    [Tooltip("Horizontal distance between each spawned number")]
    public float spacing = 1.5f;

    [Tooltip("How many numbers IncreaseDifficulty() adds each time it is called")]
    public int difficultyIncreaseAmount = 1;

    [Tooltip("Print the chosen melody name to the Console (for testing)")]
    public bool logMelodyName = true;

    [Header("Error Feedback")]
    [Tooltip("How long the red box stays visible (seconds)")]
    public float errorShowTime = 0.5f;

    [Tooltip("ScreenShake component to trigger on a wrong press (optional)")]
    public ScreenShake screenShake;

    [Tooltip("Object that has the CountdownBar script attached")]
    public GameObject countdownBar;

    [Tooltip("Value passed to CountdownBar.ApplyPenalty() on a wrong press")]
    public float penaltyAmount = 1f;

    // Internal state
    private readonly List<NumberDisplay> spawnedNumbers = new List<NumberDisplay>();
    private readonly List<int> answers = new List<int>();
    private int currentIndex = 0;
    private bool isPlaying = false;
    private GameManager gm;
    private CountdownBar countdown;
    private PlayerScript playerScript;
    private SupermanPlayerScript supermanPlayerScript;
    private MusicSoundManager musicSound;
    private ComposerMelodyBank.Melody currentMelody;
    private int lastMelodyIndex = -1;
    private int melodyPosition = 0;      // next note to play in the current melody
    private int questionsInStage = 0;    // sequences completed in the current stage
    private int stageQuestionTotal = 0;  // TotalCounts read at the start of the stage (0 = not available)
    private bool warnedNoTotalCounts = false;
    private Coroutine errorCoroutine;

    // Index 1-5 used; index 0 unused
    private GameObject[] keyboards;
    private Button[] buttons;
    private readonly int[] holdCounts = new int[6];

    private static readonly KeyCode[] alphaKeys =
        { KeyCode.None, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5 };
    private static readonly KeyCode[] keypadKeys =
        { KeyCode.None, KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5 };

    private void Awake()
    {
        if (Error_RedBox != null)
            Error_RedBox.SetActive(false);

        if (gameManager != null)
            gm = gameManager.GetComponent<GameManager>();

        if (countdownBar != null)
            countdown = countdownBar.GetComponent<CountdownBar>();

        if (player != null)
        {
            playerScript = player.GetComponent<PlayerScript>();
            if (playerScript == null)
                supermanPlayerScript = player.GetComponent<SupermanPlayerScript>();

            if (playerScript == null && supermanPlayerScript == null)
                Debug.LogWarning("[ComposerManager] Neither PlayerScript nor SupermanPlayerScript found on player.");
        }

        if (musicSoundManager != null)
        {
            musicSound = musicSoundManager.GetComponent<MusicSoundManager>();
            if (musicSound == null)
                Debug.LogWarning("[ComposerManager] MusicSoundManager not found on musicSoundManager.");
        }

        keyboards = new GameObject[] { keyboard0, keyboard1, keyboard2, keyboard3, keyboard4, keyboard5 };
        buttons = new Button[] { null, button1, button2, button3, button4, button5 };

        ResetKeyboardVisuals();
        SetupButtons();
    }

    /// <summary>
    /// Starts the game: clears any existing numbers and spawns a new sequence.
    /// </summary>
    public void StartGame()
    {
        if (gm == null && gameManager != null)
            gm = gameManager.GetComponent<GameManager>();

        ClearNumbers();
        HideErrorImmediately();
        ResetKeyboardVisuals();

        // Restart melody progress: the first sequence starts a new stage
        currentMelody = null;
        melodyPosition = 0;
        questionsInStage = 0;

        isPlaying = true;
        SpawnNumbers();
    }

    /// <summary>
    /// Increases the number of numbers spawned per sequence.
    /// </summary>
    public void IncreaseDifficulty()
    {
        numberCount += difficultyIncreaseAmount;
    }

    private void Update()
    {
        if (isPlaying && gm != null && gm.IsGameOver)
        {
            HandleGameOver();
            return;
        }

        for (int n = 1; n <= 5; n++)
        {
            if (Input.GetKeyDown(alphaKeys[n]) || Input.GetKeyDown(keypadKeys[n]))
                OnNumberDown(n);

            if (Input.GetKeyUp(alphaKeys[n]) || Input.GetKeyUp(keypadKeys[n]))
                OnNumberUp(n);
        }
    }

    // ---------- Input (shared by keyboard and buttons) ----------

    private void OnNumberDown(int n)
    {
        if (!isPlaying) return;

        if (gm != null && gm.IsGameOver)
        {
            HandleGameOver();
            return;
        }

        holdCounts[n]++;
        SetKeyboardVisual(n, true);

        CheckInput(n);
    }

    private void OnNumberUp(int n)
    {
        if (holdCounts[n] <= 0) return;

        holdCounts[n]--;
        if (holdCounts[n] == 0)
            SetKeyboardVisual(n, false);
    }

    private void SetupButtons()
    {
        for (int n = 1; n <= 5; n++)
        {
            if (buttons[n] == null) continue;

            int value = n; // capture for the closures
            EventTrigger trigger = buttons[n].gameObject.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = buttons[n].gameObject.AddComponent<EventTrigger>();

            AddTrigger(trigger, EventTriggerType.PointerDown, () => OnNumberDown(value));
            AddTrigger(trigger, EventTriggerType.PointerUp, () => OnNumberUp(value));

            // Hover highlight on the button's Image
            Image image = buttons[n].GetComponent<Image>();
            if (image != null)
            {
                Color normalColor = image.color;
                AddTrigger(trigger, EventTriggerType.PointerEnter, () => image.color = hoverColor);
                AddTrigger(trigger, EventTriggerType.PointerExit, () => image.color = normalColor);
            }
        }
    }

    private void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    // ---------- Keyboard visuals ----------

    private void SetKeyboardVisual(int n, bool show)
    {
        if (keyboards[n] != null)
            keyboards[n].SetActive(show);
    }

    private void ResetKeyboardVisuals()
    {
        if (keyboard0 != null)
            keyboard0.SetActive(true);

        for (int n = 1; n <= 5; n++)
        {
            holdCounts[n] = 0;
            SetKeyboardVisual(n, false);
        }
    }

    // ---------- Game logic ----------

    private void CheckInput(int pressed)
    {
        if (currentIndex >= answers.Count) return;

        if (pressed == answers[currentIndex])
        {
            // Correct: play the next note of the melody (independent of the key pressed)
            PlayNextMelodyNote();

            NumberDisplay display = spawnedNumbers[currentIndex];
            if (display != null)
                display.PressCurrent();

            currentIndex++;

            if (currentIndex >= answers.Count)
                OnSequenceComplete();
        }
        else
        {
            // Wrong
            ShowError();

            if (musicSound != null)
                musicSound.PlayErrorComposer();

            if (screenShake != null)
                screenShake.Shake();

            if (countdown != null)
                countdown.ApplyPenalty(penaltyAmount);

            PlayPlayerWrongAnimation();
        }
    }

    // ---------- Melody ----------

    // Called before spawning each sequence.
    // Picks a new melody only at the start of a stage; otherwise the melody continues.
    private void PrepareMelodyForSequence()
    {
        if (currentMelody != null && questionsInStage > 0)
            return; // same stage: keep playing the same melody from where it left off

        // New stage: read TotalCounts once and keep it for the whole stage
        stageQuestionTotal = ReadTotalCounts();

        // Notes needed for the whole stage (or just this sequence if TotalCounts is unavailable)
        int required = numberCount * Mathf.Max(1, stageQuestionTotal);

        PickMelody(required);
        melodyPosition = 0;
    }

    private void PickMelody(int requiredLength)
    {
        List<ComposerMelodyBank.Melody> bank = ComposerMelodyBank.Melodies;
        if (bank == null || bank.Count == 0)
        {
            currentMelody = null;
            return;
        }

        // Prefer melodies long enough for the whole stage, so they don't loop
        List<int> candidates = new List<int>();
        for (int i = 0; i < bank.Count; i++)
        {
            if (bank[i].notes.Length >= requiredLength)
                candidates.Add(i);
        }

        // None long enough: use the longest melodies available (they will loop)
        if (candidates.Count == 0)
        {
            int longest = 0;
            foreach (ComposerMelodyBank.Melody m in bank)
                longest = Mathf.Max(longest, m.notes.Length);

            // Allow melodies within 80% of the longest so there is still some variety
            int threshold = Mathf.CeilToInt(longest * 0.8f);
            for (int i = 0; i < bank.Count; i++)
            {
                if (bank[i].notes.Length >= threshold)
                    candidates.Add(i);
            }
        }

        // Avoid playing the same melody twice in a row
        if (candidates.Count > 1)
            candidates.Remove(lastMelodyIndex);

        lastMelodyIndex = candidates[Random.Range(0, candidates.Count)];
        currentMelody = bank[lastMelodyIndex];

        if (logMelodyName)
        {
            string totalInfo = stageQuestionTotal > 0 ? stageQuestionTotal.ToString() : "n/a";
            Debug.Log("[ComposerManager] Melody: " + currentMelody.name +
                      " (notes: " + currentMelody.notes.Length +
                      ", needed: " + requiredLength +
                      ", TotalCounts: " + totalInfo + ")");
        }
    }

    // Plays the next note of the melody and advances the position.
    // The position carries over between sequences in the same stage.
    private void PlayNextMelodyNote()
    {
        if (currentMelody == null || currentMelody.notes.Length == 0)
            return;

        int note = currentMelody.notes[melodyPosition % currentMelody.notes.Length];
        melodyPosition++;

        if (musicSound != null)
            musicSound.PlayNote(note);
    }

    // Called after each completed sequence; ends the stage after TotalCounts sequences.
    private void AdvanceStageProgress()
    {
        questionsInStage++;

        // No TotalCounts: every sequence is its own stage (original behaviour)
        if (stageQuestionTotal <= 0 || questionsInStage >= stageQuestionTotal)
            questionsInStage = 0;
    }

    // Reads GameManager.TotalCounts (field or property) via reflection.
    // Returns 0 if it doesn't exist, so the script still compiles and runs without it.
    private int ReadTotalCounts()
    {
        if (gm == null) return 0;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        System.Type type = gm.GetType();
        object value = null;

        PropertyInfo prop = type.GetProperty("TotalCounts", flags);
        if (prop != null && prop.CanRead)
        {
            value = prop.GetValue(gm, null);
        }
        else
        {
            FieldInfo field = type.GetField("TotalCounts", flags);
            if (field != null)
                value = field.GetValue(gm);
        }

        if (value == null)
        {
            if (!warnedNoTotalCounts)
            {
                Debug.Log("[ComposerManager] GameManager.TotalCounts not found. A new melody will be picked for every sequence.");
                warnedNoTotalCounts = true;
            }
            return 0;
        }

        try
        {
            return System.Convert.ToInt32(value);
        }
        catch
        {
            return 0;
        }
    }

    private void PlayPlayerWrongAnimation()
    {
        if (playerScript != null)
            playerScript.PlayWrongAnimation();
        else if (supermanPlayerScript != null)
            supermanPlayerScript.PlayWrongAnimation();
    }

    private void OnSequenceComplete()
    {
        if (gm != null)
            gm.CompleteCurrentStage();

        AdvanceStageProgress();

        if (gm != null && gm.IsFinished)
        {
            // Finished: keep the last sequence and stop floating
            isPlaying = false;
            ResetKeyboardVisuals();
            StopAllFloating();
            return;
        }

        // Next sequence
        ClearNumbers();
        SpawnNumbers();
    }

    private void HandleGameOver()
    {
        // Disables input (OnNumberDown returns early while isPlaying is false)
        isPlaying = false;
        ResetKeyboardVisuals();

        // Show the red box permanently (cancel any pending auto-hide)
        if (errorCoroutine != null)
        {
            StopCoroutine(errorCoroutine);
            errorCoroutine = null;
        }
        if (Error_RedBox != null)
            Error_RedBox.SetActive(true);

        StopAllFloating();
    }

    private void StopAllFloating()
    {
        foreach (NumberDisplay display in spawnedNumbers)
        {
            if (display != null)
                display.StopFloating();
        }
    }

    private void SpawnNumbers()
    {
        answers.Clear();
        spawnedNumbers.Clear();
        currentIndex = 0;

        PrepareMelodyForSequence();

        Transform parent = noteContainer.transform;

        for (int i = 0; i < numberCount; i++)
        {
            GameObject obj = Instantiate(number, parent);

            // Lay out to the right (anchoredPosition for UI, localPosition otherwise)
            RectTransform rt = obj.GetComponent<RectTransform>();
            if (rt != null)
                rt.anchoredPosition = new Vector2(i * spacing, 0f);
            else
                obj.transform.localPosition = new Vector3(i * spacing, 0f, 0f);

            int value = Random.Range(1, 6); // 1-5
            answers.Add(value);

            NumberDisplay display = obj.GetComponent<NumberDisplay>();
            if (display != null)
                display.ShowNumber(value);
            else
                Debug.LogWarning("[ComposerManager] NumberDisplay component not found on the number prefab.");

            spawnedNumbers.Add(display);
        }
    }

    private void ClearNumbers()
    {
        // Destroy every spawned number under noteContainer
        if (noteContainer != null)
        {
            for (int i = noteContainer.transform.childCount - 1; i >= 0; i--)
                Destroy(noteContainer.transform.GetChild(i).gameObject);
        }

        spawnedNumbers.Clear();
        answers.Clear();
        currentIndex = 0;
    }

    // ---------- Error feedback ----------

    private void ShowError()
    {
        if (Error_RedBox == null) return;

        if (errorCoroutine != null)
            StopCoroutine(errorCoroutine);

        errorCoroutine = StartCoroutine(ErrorRoutine());
    }

    private IEnumerator ErrorRoutine()
    {
        Error_RedBox.SetActive(true);
        yield return new WaitForSeconds(errorShowTime);
        Error_RedBox.SetActive(false);
        errorCoroutine = null;
    }

    private void HideErrorImmediately()
    {
        if (errorCoroutine != null)
        {
            StopCoroutine(errorCoroutine);
            errorCoroutine = null;
        }
        if (Error_RedBox != null)
            Error_RedBox.SetActive(false);
    }
}