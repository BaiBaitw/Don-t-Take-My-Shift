using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Serialization;

public class TypistGame : MonoBehaviour
{
    [Header("【Prefab & Container Setup】")]
    [Tooltip("Prefab for a single character (requires a TextMeshProUGUI component).")]
    public GameObject letterPrefab;
    [Tooltip("UI container for generated characters (e.g., a Panel with Horizontal Layout Group).")]
    public Transform textContainer;

    [Header("【Length & Probability Settings】")]
    [Range(5, 20)]
    [Tooltip("Minimum character count per line.")]
    public int minLength = 5;
    [Range(5, 20)]
    [Tooltip("Maximum character count per line.")]
    public int maxLength = 15;
    [Range(0f, 1f)]
    [Tooltip("Probability of selecting from the phrase bank (0 = all random, 1 = all phrase bank).")]
    public float phraseProbability = 0.3f;
    [Min(0)]
    [Tooltip("How many characters each IncreaseDifficulty() call adds to both Min Length and Max Length.")]
    public int difficultyStep = 2;

    [Header("【Text Transparency Settings】")]
    [Range(0f, 1f)]
    [Tooltip("Alpha value for uncompleted letters (e.g., 0.5 = 50% black/transparency).")]
    public float uncompletedAlpha = 0.5f;
    [Tooltip("Invisible placeholder glyph used for space slots so they keep the width of a normal letter.")]
    public char spacePlaceholder = 'n';


    [Header("【Cursor Settings】")]
    [Tooltip("Cursor GameObject displayed during normal typing.")]
    public GameObject normalCursor;
    [Tooltip("Cursor GameObject displayed when an input error occurs.")]
    public GameObject errorCursor;
    [Tooltip("Blink interval for the normal cursor (in seconds).")]
    public float cursorBlinkInterval = 0.5f;
    [Range(0.5f, 1f)]
    [Tooltip("How long the red error state (Error Redbox + error cursor) stays visible after a typo (in seconds).")]
    public float errorFlashDuration = 0.5f;

    [Header("【Error Redbox Settings】")]
    [Tooltip("Red box Image shown when an input error occurs (and kept on Game Over). The background itself always stays visible.")]
    [FormerlySerializedAs("errorBackground")]   // Keeps the reference previously assigned to Error Background
    public Image errorRedbox;

    [Header("【UI & External Script References】")]
    [Tooltip("Button to complete the current line/stage.")]
    public Button enterButton;
    [Tooltip("How long EnterButton shows its Pressed Sprite when the keyboard Enter key is pressed (in seconds).")]
    public float enterButtonPressedDuration = 0.15f;
    [Tooltip("GameManager script reference (handles totalLevels and CompleteCurrentStage).")]
    public GameManager gameManager;
    [Tooltip("Player GameObject. Its PlayerScript (or SupermanPlayerScript if PlayerScript is missing) is fetched at runtime and PlayWrongAnimation() is called on every typo.")]
    public GameObject player;
    [Tooltip("ScreenShake script reference. Shake() is called on every typo (uses ScreenShake's Default Settings).")]
    public ScreenShake screenShake;
    [Tooltip("CountdownBar GameObject. Its CountdownBar component is fetched at runtime and ApplyPenalty(countdownPenalty) is called on every typo.")]
    public GameObject countdownBar;
    [Tooltip("Value passed to CountdownBar.ApplyPenalty() on every typo.")]
    public float countdownPenalty = 1f;
    [Tooltip("MusicSoundManager GameObject. Its MusicSoundManager component is fetched at runtime to play PlayType() / PlayEnter() / PlayError().")]
    public GameObject musicSoundManager;

    // Player script fetched from the Player GameObject (PlayerScript first, SupermanPlayerScript as fallback)
    private PlayerScript playerScript;
    private SupermanPlayerScript supermanPlayerScript;

    // CountdownBar component fetched from the CountdownBar GameObject
    private CountdownBar countdownBarScript;

    // MusicSoundManager component fetched from the musicSoundManager GameObject
    private MusicSoundManager soundManager;

    // Internal state variables
    private string currentTargetText = "";
    private string previousTargetText = "";   // Last line's text, used to avoid repeating it
    private int currentIndex = 0;
    private bool isGameActive = false;
    private bool isLineCompleted = false;
    private bool hasError = false;
    private Coroutine blinkCoroutine;
    private Coroutine errorFlashCoroutine;
    private Coroutine enterButtonVisualCoroutine;
    private Sprite enterButtonNormalSprite;      // EnterButton's original sprite, cached at Start
    private bool isEnterButtonHighlighted = false; // Line completed: waiting for Enter
    private bool isEnterButtonPressing = false;    // Keyboard Enter pressed visual is playing

    // Original parents of the cursors, so they can be moved out before letters are destroyed
    private Transform normalCursorHome;
    private Transform errorCursorHome;

    // Phrase bank dictionary: business-related phrases (meetings, budgets, investment, strategy, layoffs...), a few business-letter greetings and occasional AI-related ones (Length as Key, Array of 20 phrases as Value)
    private Dictionary<int, string[]> aiPhraseBank;

    private readonly string charPool = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNOPQRSTUVWXYZ ";

    private void Awake()
    {
        InitializeAIPhraseBank();

        if (normalCursor != null) normalCursorHome = normalCursor.transform.parent;
        if (errorCursor != null) errorCursorHome = errorCursor.transform.parent;

        // Remember EnterButton's normal sprite (done in Awake so it is ready before any StartGame call)
        if (enterButton != null)
        {
            Image enterImg = enterButton.targetGraphic as Image;
            if (enterImg != null) enterButtonNormalSprite = enterImg.sprite;
        }

        // Get the PlayerScript component from the Player GameObject
        if (player != null)
        {
            playerScript = player.GetComponent<PlayerScript>();

            // If there is no PlayerScript, try SupermanPlayerScript instead
            if (playerScript == null)
            {
                supermanPlayerScript = player.GetComponent<SupermanPlayerScript>();
            }

            if (playerScript == null && supermanPlayerScript == null)
            {
                Debug.LogWarning("TypistGame: Neither PlayerScript nor SupermanPlayerScript was found on the Player GameObject.", player);
            }
        }

        // Get the CountdownBar component from the CountdownBar GameObject
        if (countdownBar != null)
        {
            countdownBarScript = countdownBar.GetComponent<CountdownBar>();
            if (countdownBarScript == null)
            {
                Debug.LogWarning("TypistGame: CountdownBar script was not found on the CountdownBar GameObject.", countdownBar);
            }
        }

        // Get the MusicSoundManager component from the musicSoundManager GameObject
        if (musicSoundManager != null)
        {
            soundManager = musicSoundManager.GetComponent<MusicSoundManager>();
            if (soundManager == null)
            {
                Debug.LogWarning("TypistGame: MusicSoundManager script was not found on the musicSoundManager GameObject.", musicSoundManager);
            }
        }
    }

    private void Start()
    {
        if (enterButton != null)
        {
            // Mouse click on EnterButton: play the Enter sound, then try to advance
            enterButton.onClick.AddListener(OnEnterButtonClicked);
        }

        SetErrorRedboxVisible(false);
        HideCursors();
    }

    private void Update()
    {
        if (!isGameActive) return;

        // Stop the game immediately when GameManager reports Game Over
        if (gameManager != null && gameManager.IsGameOver)
        {
            StopGameOnGameOver();
            return;
        }

        // When current line is completed, listen for Enter key to advance to next stage
        bool enterKeyDown = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

        // Show EnterButton's pressed visual whenever Enter is pressed, even if the line is not finished yet
        if (enterKeyDown)
        {
            PlayEnterButtonPressedVisual();
            if (soundManager != null) soundManager.PlayEnter();
        }
        else if (IsKeyboardKeyDown())
        {
            // Any other keyboard key: typing sound (mouse clicks are excluded)
            if (soundManager != null) soundManager.PlayType();
        }

        if (isLineCompleted)
        {
            // Only advance to the next stage when the current line is completed
            if (enterKeyDown)
            {
                OnEnterPressed();
            }
            return;
        }

        // Enter pressed before the line is finished: count it as a typo (does not advance)
        if (enterKeyDown)
        {
            TriggerTypoError();
        }

        // Handle typing input (including Spacebar)
        if (Input.anyKeyDown)
        {
            foreach (char c in Input.inputString)
            {
                // Filter out Return and Backspace inputs from standard string processing
                if (c == '\b' || c == '\n' || c == '\r') continue;

                CheckInputChar(c);
            }
        }
    }

    // Upper limit for line length (matches the [Range(5, 20)] sliders and the phrase bank)
    private const int MaxAllowedLength = 20;

    /// <summary>
    /// Increases difficulty: adds difficultyStep characters to both minLength and maxLength.
    /// Each value stops at 20 once it reaches the limit. Can be called from other scripts.
    /// Takes effect from the next generated line.
    /// </summary>
    public void IncreaseDifficulty()
    {
        minLength = Mathf.Min(minLength + difficultyStep, MaxAllowedLength);
        maxLength = Mathf.Min(maxLength + difficultyStep, MaxAllowedLength);

        // Safety: keep minLength from exceeding maxLength
        if (minLength > maxLength) minLength = maxLength;
    }

    /// <summary>
    /// Starts the game loop. Public so it can be called from other scripts or a UI Button's OnClick.
    /// </summary>
    public void StartGame()
    {
        // Do not allow starting again after Game Over
        if (gameManager != null && gameManager.IsGameOver) return;

        isGameActive = true;
        currentIndex = 0;
        GenerateNextLine();
    }

    /// <summary>
    /// Generates the next typing challenge line.
    /// </summary>
    private void GenerateNextLine()
    {
        ClearContainer();
        currentIndex = 0;
        isLineCompleted = false;
        hasError = false;
        SetErrorRedboxVisible(false);
        SetEnterButtonHighlighted(false);   // Back to the normal EnterButton look for the new stage

        // Pick a new text that is different from the previous line
        const int maxAttempts = 20;
        string candidate = "";
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            candidate = PickTargetText();
            if (candidate != previousTargetText) break;
        }
        currentTargetText = candidate;
        previousTargetText = currentTargetText;

        // Color definition for uncompleted letters (50% black by default)
        Color uncompletedColor = new Color(0f, 0f, 0f, uncompletedAlpha);

        // Instantiate character Prefabs
        for (int i = 0; i < currentTargetText.Length; i++)
        {
            GameObject letterObj = Instantiate(letterPrefab, textContainer);
            TextMeshProUGUI tmpText = letterObj.GetComponentInChildren<TextMeshProUGUI>();
            if (tmpText != null)
            {
                tmpText.text = currentTargetText[i].ToString();
                tmpText.color = uncompletedColor;
            }

            // Space character: show a fully transparent placeholder glyph so the slot keeps
            // the width of a normal letter but looks like a real blank gap.
            // The expected input is still ' ', so the player presses the Spacebar as before.
            if (currentTargetText[i] == ' ' && tmpText != null)
            {
                tmpText.text = spacePlaceholder.ToString();
                tmpText.color = new Color(0f, 0f, 0f, 0f);
            }
        }

        UpdateCursorPosition();
    }

    /// <summary>
    /// Picks one line of text: from the phrase bank (by phraseProbability) or a random string.
    /// </summary>
    private string PickTargetText()
    {
        int targetLength = Random.Range(minLength, maxLength + 1);

        if (Random.value < phraseProbability && aiPhraseBank.ContainsKey(targetLength))
        {
            string[] bank = aiPhraseBank[targetLength];
            return bank[Random.Range(0, bank.Length)];
        }

        return GenerateRandomString(targetLength);
    }

    /// <summary>
    /// Validates player input character (case-insensitive).
    /// </summary>
    private void CheckInputChar(char inputChar)
    {
        if (currentIndex >= currentTargetText.Length) return;

        char expectedChar = currentTargetText[currentIndex];

        // Case-insensitive: "A" and "a" both count as correct, so players never fail on letter case
        if (char.ToLowerInvariant(inputChar) == char.ToLowerInvariant(expectedChar))
        {
            // Correct input: hide Error Redbox if previously shown
            if (hasError)
            {
                StopErrorFlash();
                hasError = false;
                SetErrorRedboxVisible(false);
            }

            // Update completed character visual feedback (solid black: 100% alpha)
            SetLetterColor(currentIndex, new Color(0f, 0f, 0f, 1f));
            currentIndex++;

            if (currentIndex >= currentTargetText.Length)
            {
                // Current line completed: highlight EnterButton so the player knows to press Enter
                isLineCompleted = true;
                HideCursors();
                SetEnterButtonHighlighted(true);
            }
            else
            {
                UpdateCursorPosition();
            }
        }
        else
        {
            TriggerTypoError();
        }
    }

    /// <summary>
    /// Shows the Error Redbox and error cursor for errorFlashDuration seconds.
    /// </summary>
    private void TriggerTypoError()
    {
        StopErrorFlash();
        hasError = true;
        SetErrorRedboxVisible(true);
        ShowErrorCursor(currentIndex);
        errorFlashCoroutine = StartCoroutine(ErrorFlashRoutine());

        // Play the player's "wrong" animation
        if (playerScript != null)
        {
            playerScript.PlayWrongAnimation();
        }
        else if (supermanPlayerScript != null)
        {
            supermanPlayerScript.PlayWrongAnimation();
        }

        // Shake the camera and UI
        if (screenShake != null)
        {
            screenShake.Shake();
        }

        // Apply the time penalty on the countdown bar
        if (countdownBarScript != null)
        {
            countdownBarScript.ApplyPenalty(countdownPenalty);
        }

        // Error sound
        if (soundManager != null)
        {
            soundManager.PlayError();
        }
    }

    /// <summary>
    /// Keeps the error state visible for errorFlashDuration seconds, then returns to normal.
    /// </summary>
    private IEnumerator ErrorFlashRoutine()
    {
        yield return new WaitForSeconds(errorFlashDuration);
        errorFlashCoroutine = null;

        // If the game ended during the flash, Game Over keeps its own red state
        if (!isGameActive) yield break;

        hasError = false;
        SetErrorRedboxVisible(false);
        if (!isLineCompleted) UpdateCursorPosition();
    }

    private void StopErrorFlash()
    {
        if (errorFlashCoroutine != null)
        {
            StopCoroutine(errorFlashCoroutine);
            errorFlashCoroutine = null;
        }
    }

    /// <summary>
    /// Makes EnterButton briefly show its Pressed Sprite (Sprite Swap) or Pressed Color (Color Tint)
    /// when the keyboard Enter key is used.
    /// </summary>
    private void PlayEnterButtonPressedVisual()
    {
        if (enterButton == null || !enterButton.interactable) return;

        if (enterButtonVisualCoroutine != null) StopCoroutine(enterButtonVisualCoroutine);
        enterButtonVisualCoroutine = StartCoroutine(EnterButtonPressedRoutine());
    }

    private IEnumerator EnterButtonPressedRoutine()
    {
        isEnterButtonPressing = true;
        ApplyEnterButtonVisual();

        yield return new WaitForSeconds(enterButtonPressedDuration);

        isEnterButtonPressing = false;
        ApplyEnterButtonVisual();   // Returns to Highlighted or Normal, whichever is current
        enterButtonVisualCoroutine = null;
    }

    /// <summary>
    /// Turns EnterButton's Highlighted look on (line completed) or off (new stage / game end).
    /// </summary>
    private void SetEnterButtonHighlighted(bool highlighted)
    {
        isEnterButtonHighlighted = highlighted;
        ApplyEnterButtonVisual();
    }

    /// <summary>
    /// Applies EnterButton's look by priority: Pressed > Highlighted > Normal.
    /// Uses the sprites / colors set on the Button component.
    /// </summary>
    private void ApplyEnterButtonVisual()
    {
        if (enterButton == null || enterButton.targetGraphic == null) return;

        if (enterButton.transition == Selectable.Transition.SpriteSwap)
        {
            Image img = enterButton.targetGraphic as Image;
            if (img == null) return;

            SpriteState ss = enterButton.spriteState;
            if (enterButtonNormalSprite == null) enterButtonNormalSprite = img.sprite;

            Sprite target = enterButtonNormalSprite;
            if (isEnterButtonPressing && ss.pressedSprite != null) target = ss.pressedSprite;
            else if (isEnterButtonHighlighted && ss.highlightedSprite != null) target = ss.highlightedSprite;

            img.sprite = target;
        }
        else if (enterButton.transition == Selectable.Transition.ColorTint)
        {
            ColorBlock cb = enterButton.colors;
            Color target = cb.normalColor;
            if (isEnterButtonPressing) target = cb.pressedColor;
            else if (isEnterButtonHighlighted) target = cb.highlightedColor;

            enterButton.targetGraphic.CrossFadeColor(target * cb.colorMultiplier, isEnterButtonPressing ? 0f : cb.fadeDuration, true, true);
        }
    }

    /// <summary>
    /// Stops the game on Game Over: no more typing or Enter input is accepted.
    /// The current line stays on screen.
    /// </summary>
    private void StopGameOnGameOver()
    {
        isGameActive = false;
        isLineCompleted = false;
        hasError = false;
        StopErrorFlash();
        HideCursors();
        SetEnterButtonHighlighted(false);

        // Keep the Error Redbox and red error cursor shown permanently
        SetErrorRedboxVisible(true);
        if (textContainer.childCount > 0)
        {
            int cursorIndex = Mathf.Clamp(currentIndex, 0, textContainer.childCount - 1);
            ShowErrorCursor(cursorIndex);
        }
    }

    /// <summary>
    /// True when a keyboard key (not a mouse button) was pressed this frame.
    /// </summary>
    private bool IsKeyboardKeyDown()
    {
        if (!Input.anyKeyDown) return false;

        bool mouseDown = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
        return !mouseDown;
    }

    /// <summary>
    /// Called when EnterButton is clicked with the mouse: plays the Enter sound and tries to advance.
    /// </summary>
    private void OnEnterButtonClicked()
    {
        if (!isGameActive) return;

        if (soundManager != null) soundManager.PlayEnter();
        OnEnterPressed();
    }

    /// <summary>
    /// Proceeds to the next stage. Called by Enter key or EnterButton.
    /// </summary>
    public void OnEnterPressed()
    {
        if (!isGameActive || !isLineCompleted) return;

        // Ignore the Enter button if Game Over happened earlier in this frame
        if (gameManager != null && gameManager.IsGameOver)
        {
            StopGameOnGameOver();
            return;
        }

        // Call external GameManager function
        if (gameManager != null)
        {
            gameManager.CompleteCurrentStage();
        }

        // Stop here if GameManager reports that all stages are finished
        if (gameManager != null && gameManager.IsFinished)
        {
            isGameActive = false;
            isLineCompleted = false;
            ClearContainer();   // Also hides cursors and removes the last line's letters
            SetEnterButtonHighlighted(false);
            currentTargetText = "";
            currentIndex = 0;
            return;
        }

        // Generate next line
        GenerateNextLine();
    }

    /// <summary>
    /// Updates normal cursor position and blinking logic.
    /// </summary>
    private void UpdateCursorPosition()
    {
        if (errorCursor != null) errorCursor.SetActive(false);

        if (normalCursor != null && currentIndex < textContainer.childCount)
        {
            Transform targetCharTransform = textContainer.GetChild(currentIndex);
            normalCursor.transform.SetParent(targetCharTransform, false);
            normalCursor.transform.localPosition = Vector3.zero;

            if (blinkCoroutine != null) StopCoroutine(blinkCoroutine);
            blinkCoroutine = StartCoroutine(BlinkCursorRoutine());
        }
    }

    /// <summary>
    /// Displays the error cursor at current character position.
    /// </summary>
    private void ShowErrorCursor(int index)
    {
        if (blinkCoroutine != null)
        {
            StopCoroutine(blinkCoroutine);
            blinkCoroutine = null;
        }

        if (normalCursor != null) normalCursor.SetActive(false);

        if (errorCursor != null && index >= 0 && index < textContainer.childCount)
        {
            Transform targetCharTransform = textContainer.GetChild(index);
            errorCursor.transform.SetParent(targetCharTransform, false);
            errorCursor.transform.localPosition = Vector3.zero;
            errorCursor.SetActive(true);
        }
    }

    /// <summary>
    /// Normal cursor blinking routine.
    /// </summary>
    private IEnumerator BlinkCursorRoutine()
    {
        if (normalCursor == null) yield break;

        while (normalCursor != null)
        {
            normalCursor.SetActive(!normalCursor.activeSelf);
            yield return new WaitForSeconds(cursorBlinkInterval);
        }
    }

    private void HideCursors()
    {
        if (blinkCoroutine != null)
        {
            StopCoroutine(blinkCoroutine);
            blinkCoroutine = null;
        }
        if (normalCursor != null) normalCursor.SetActive(false);
        if (errorCursor != null) errorCursor.SetActive(false);
    }

    /// <summary>
    /// Shows or hides the Error Redbox. The background is not touched and always stays visible.
    /// </summary>
    private void SetErrorRedboxVisible(bool visible)
    {
        if (errorRedbox != null) errorRedbox.gameObject.SetActive(visible);
    }

    /// <summary>
    /// Sets text color for a specific instantiated letter Prefab.
    /// </summary>
    private void SetLetterColor(int index, Color color)
    {
        if (index < textContainer.childCount)
        {
            Transform letter = textContainer.GetChild(index);
            bool isSpace = index < currentTargetText.Length && currentTargetText[index] == ' ';

            TextMeshProUGUI tmpText = letter.GetComponentInChildren<TextMeshProUGUI>();
            if (tmpText != null)
            {
                // Space characters always stay fully transparent (blank gap).
                tmpText.color = isSpace ? new Color(0f, 0f, 0f, 0f) : color;
            }

        }
    }


    /// <summary>
    /// Generates a randomized character sequence including spaces.
    /// </summary>
    private string GenerateRandomString(int length)
    {
        char[] stringChars = new char[length];
        for (int i = 0; i < length; i++)
        {
            stringChars[i] = charPool[Random.Range(0, charPool.Length)];
        }
        return new string(stringChars);
    }

    private void ClearContainer()
    {
        StopErrorFlash();

        // Stop blinking and move the cursors out first, because they are parented to letter objects
        // and would otherwise be destroyed together with them.
        HideCursors();
        if (normalCursor != null) normalCursor.transform.SetParent(normalCursorHome, false);
        if (errorCursor != null) errorCursor.transform.SetParent(errorCursorHome, false);

        // Detach before Destroy: Destroy only happens at the end of the frame, so without detaching,
        // childCount / GetChild would still return the old letters when the new line is built.
        for (int i = textContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = textContainer.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }

    /// <summary>
    /// Initializes the phrase bank: mostly business-related phrases, a few business-letter
    /// greetings/closings, and occasional AI-related ones
    /// (Lengths 5 to 20, 20 entries each, exact length matching, letters and spaces only).
    /// </summary>
    private void InitializeAIPhraseBank()
    {
        aiPhraseBank = new Dictionary<int, string[]>()
        {
            // 長度 5
            { 5, new string[] {
                "Bonus", "Sales", "Costs", "Risks", "Quota",
                "Goals", "Pivot", "Audit", "Pitch", "Brand",
                "Loans", "Stock", "Trade", "Offer", "Taxes",
                "Funds", "Board", "Hired", "Fired", "Merge"
            }},
            // 長度 6
            { 6, new string[] {
                "Equity", "Launch", "Invest", "Merger", "Target",
                "Margin", "Report", "Budget", "Agenda", "Growth",
                "Profit", "Shares", "Assets", "Client", "Vendor",
                "Market", "Demand", "Payout", "Salary", "AI ROI"
            }},
            // 長度 7
            { 7, new string[] {
                "Layoffs", "Funding", "Rebrand", "Meeting", "New CEO",
                "Revenue", "Pay cut", "Minutes", "Big win", "Startup",
                "Pricing", "HR memo", "Synergy", "Payroll", "Roadmap",
                "Buy out", "Regards", "Buyback", "Dear HR", "AI boom"
            }},
            // 長度 8
            { 8, new string[] {
                "Leverage", "Contract", "Job cuts", "Downsize", "Dividend",
                "Ad spend", "Year end", "Low risk", "Earnings", "Big deal",
                "Pipeline", "Partners", "Investor", "New hire", "Scale up",
                "Stock up", "Deadline", "Strategy", "Forecast", "Dear Sir"
            }},
            // 長度 9
            { 9, new string[] {
                "Job offer", "Bank loan", "High risk", "Go global", "Team sync",
                "Follow up", "On budget", "Price war", "Deal done", "Profit up",
                "Burn rate", "Cut costs", "Sell high", "Cash flow", "New hires",
                "Go public", "Dear team", "Thank you", "Sincerely", "AI budget"
            }},
            // 長度 10
            { 10, new string[] {
                "Stock down", "Save costs", "Tax season", "High costs", "Tax return",
                "Legal team", "Big client", "Take notes", "Net profit", "Touch base",
                "Pitch deck", "Vote on it", "Next steps", "New client", "Sales down",
                "Cut prices", "Buy shares", "Hello team", "Dear board", "Dear Madam"
            }},
            // 長度 11
            { 11, new string[] {
                "Raise funds", "Bull market", "Share price", "Client call", "Stock price",
                "Lower costs", "Over budget", "Join forces", "Quarter end", "Sell shares",
                "Bear market", "Launch plan", "Head office", "Fiscal year", "New pricing",
                "Deal closed", "Many thanks", "Dear client", "Let me know", "AI strategy"
            }},
            // 長度 12
            { 12, new string[] {
                "Tight budget", "Finance team", "Slides ready", "Supply chain", "Record sales",
                "Call at noon", "Sales are up", "Cut the debt", "Stock market", "Call the CFO",
                "Reduce staff", "Audit report", "Company memo", "Market crash", "Team meeting",
                "To all staff", "To the board", "Thanks again", "Invest in AI", "AI cuts jobs"
            }},
            // 長度 13
            { 13, new string[] {
                "Cut the staff", "Pay the taxes", "Exit strategy", "Layoff notice", "Staff meeting",
                "Status report", "Press release", "You are hired", "Due diligence", "Read the memo",
                "Lost a client", "Meeting notes", "Join the call", "Branch office", "Earnings beat",
                "Present today", "Take the risk", "Dear Ms Jones", "Out of office", "Please advise"
            }},
            // 長度 14
            { 14, new string[] {
                "Series A round", "Hire new staff", "Client meeting", "Follow up soon", "Win the market",
                "Brand strategy", "Meeting at ten", "Read the terms", "Close the deal", "Fix the slides",
                "Five year plan", "Angel investor", "Year end bonus", "Long term plan", "Business model",
                "Please confirm", "Dear Mrs Brown", "Dear colleague", "AI led layoffs", "AI saves costs"
            }},
            // 長度 15
            { 15, new string[] {
                "Business review", "Budget is tight", "Manage the risk", "Client is happy", "Vendor contract",
                "Beat the rivals", "Merger approved", "Venture capital", "New partnership", "Progress report",
                "Client feedback", "Audit next week", "Update the deck", "Buy the company", "Make a decision",
                "Slides attached", "Gentle reminder", "Yours sincerely", "AI makes slides", "AI picks stocks"
            }},
            // 長度 16
            { 16, new string[] {
                "Meeting tomorrow", "Payment received", "Send the invoice", "Cut vendor costs", "Meeting canceled",
                "Compliance check", "Marketing budget", "Quarterly report", "Present to board", "Decide by Friday",
                "Shareholder vote", "Social media ads", "Open new offices", "Accept the offer", "Sell the company",
                "Present the plan", "Invoice attached", "Yours faithfully", "AI driven growth", "AI ready company"
            }},
            // 長度 17
            { 17, new string[] {
                "Market is booming", "We must cut costs", "Back to slide one", "Company valuation", "Need it by Friday",
                "Report to the CEO", "Meeting runs late", "Growth is slowing", "Freeze the budget", "Raise a new round",
                "Share your screen", "Layoffs next week", "Review the report", "Beat the forecast", "Review the budget",
                "Dear shareholders", "Contract attached", "Friendly reminder", "AI boosts revenue", "AI writes reports"
            }},
            // 長度 18
            { 18, new string[] {
                "Schedule a meeting", "We are over budget", "Performance review", "Sales goal reached", "Prepare the slides",
                "No bonus this year", "Market is volatile", "Approve the budget", "Practice the pitch", "Rehearse the pitch",
                "We lost the client", "Scale the business", "Meet the investors", "Plan for next year", "Present the budget",
                "Thanks for joining", "Please let me know", "Dear valued client", "AI startup funding", "Invest in AI tools"
            }},
            // 長度 19
            { 19, new string[] {
                "Investors are happy", "The merger is final", "Profits are falling", "Rebrand the company", "Review the strategy",
                "Stock price went up", "Sales dropped again", "Investors want more", "Make the final call", "The deal fell apart",
                "Launch next quarter", "Ask legal to review", "We need more budget", "Book the board room", "Stock price is down",
                "Present the results", "Please see attached", "Dear hiring manager", "AI runs the numbers", "Use AI to save time"
            }},
            // 長度 20
            { 20, new string[] {
                "Budget plan approved", "We beat the forecast", "Terms and conditions", "Present to investors", "Ask finance to check",
                "Restructure the team", "We missed the target", "Investors pulled out", "Return on investment", "Layoffs start Monday",
                "Layoffs hit the team", "Revenue fell sharply", "Dear valued customer", "Thanks for your time", "Thanks for coming in",
                "Best regards from HR", "Please find attached", "AI leads the meeting", "AI reduces headcount", "AI writes the slides"
            }}
        };
    }
}