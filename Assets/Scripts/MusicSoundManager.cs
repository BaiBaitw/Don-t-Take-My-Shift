using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// One sound: clip + its own volume + its own start offset.
///
/// Offset (seconds):
///   > 0 : start this many seconds LATER (delay)
///   < 0 : start this many seconds INTO the clip (skips silence at the start, so it sounds earlier)
///   = 0 : play normally
/// </summary>
[Serializable]
public class Sound
{
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("> 0 = delay the start by this many seconds\n< 0 = skip this many seconds at the start of the clip")]
    public float offset = 0f;

    public bool HasClip => clip != null;
}

/// <summary>
/// Music and sound manager for the whole game. Put one in each scene (on any GameObject).
///
/// Calling from other scripts:
///   MusicSoundManager.Instance.PlayError();
///   MusicSoundManager.Instance.PlayType();        // random type1 ~ type3
///   MusicSoundManager.Instance.PlayDial(5);       // dial5
///   ...the Play methods can also be hooked to a Button's OnClick.
///
/// Every sound has its own Volume (0 ~ 1) and Offset (seconds) in the Inspector.
/// Final volume = Music Volume / SFX Volume (master) x the sound's own Volume.
///
/// Level music:
///   Pick this scene's track in "Current Level Music". It loops automatically on start.
///   Normal levels (6 games):
///     - FinishedStageCount reaches 3 (stage 3 cleared) -> music fades out over GameManager.GameOverLoadDelay seconds
///     - GameManager.IsGameOver becomes true            -> music fades out in 1 s, gameOverMusic plays
///   Superman level:
///     - Entered from the Menu scene -> fisheyeZoomInSfx plays on start (not on scene reload)
///     - SupermanGameManager.IsGameOver becomes true -> SupermanMusic fades out in 1 s, leaderBoardBGM plays
///     - SupermanGameManager.IsLeaving  becomes true -> leaderBoardBGM fades out in 1 s
///
/// GameManager values are read by name (field or property, public or private),
/// so GameManager does not need any changes for this script.
/// </summary>
public class MusicSoundManager : MonoBehaviour
{
    public static MusicSoundManager Instance { get; private set; }

    // ============================================================
    //  Sound categories
    // ============================================================
    public enum LevelMusic
    {
        None,
        Typist,
        Illustrator,
        Composer,
        Factory,
        Engineer,
        Scam,
        Superman
    }

    [Serializable]
    public class CommonSounds
    {
        public Sound error = new Sound();
        public Sound gameOverMusic = new Sound();
        [Tooltip("Loop gameOverMusic")]
        public bool gameOverMusicLoop = false;
        public Sound playerCry = new Sound();
        public Sound playerCryHard = new Sound();
        public Sound playerDrop = new Sound();
        public Sound metalDrop = new Sound();
        public Sound zoomIn = new Sound();
        public Sound zoomOut = new Sound();
        public Sound crowdFootsteps = new Sound();
        [Tooltip("crowdFootsteps can only be played once within this many seconds. Calls during the cooldown are ignored")]
        public float crowdFootstepsCooldown = 20f;
        public Sound robotSlideWalkSound = new Sound();
        public Sound irisTransition = new Sound();
    }

    [Serializable]
    public class LevelMusicClips
    {
        public Sound TypistMusic = new Sound();
        public Sound IllustratorMusic = new Sound();
        public Sound ComposerMusic = new Sound();
        public Sound FactoryMusic = new Sound();
        public Sound EngineerMusic = new Sound();
        public Sound ScamMusic = new Sound();
        public Sound SupermanMusic = new Sound();

        public Sound Get(LevelMusic level)
        {
            switch (level)
            {
                case LevelMusic.Typist: return TypistMusic;
                case LevelMusic.Illustrator: return IllustratorMusic;
                case LevelMusic.Composer: return ComposerMusic;
                case LevelMusic.Factory: return FactoryMusic;
                case LevelMusic.Engineer: return EngineerMusic;
                case LevelMusic.Scam: return ScamMusic;
                case LevelMusic.Superman: return SupermanMusic;
                default: return null;
            }
        }
    }

    [Serializable]
    public class TypistSFX
    {
        [Tooltip("type1 ~ type3. One is picked at random on each call")]
        public Sound[] type = NewArray(3);
        public Sound enter = new Sound();
    }

    [Serializable]
    public class IllustratorSFX
    {
        public Sound paperFlip = new Sound();
    }

    [Serializable]
    public class ComposerSFX
    {
        [Tooltip("note1 ~ note10. PlayNote(1) plays note1 ... PlayNote(10) plays note10")]
        public Sound[] note = NewArray(10);
        [Tooltip("errorComposer1, errorComposer2. One is picked at random on each call")]
        public Sound[] errorComposer = NewArray(2);
    }

    [Serializable]
    public class FactorySFX
    {
        public Sound tear = new Sound();
        public Sound rip = new Sound();
    }

    [Serializable]
    public class EngineerSFX
    {
        [Tooltip("mouseClick1 ~ mouseClick3. One is picked at random on each call")]
        public Sound[] mouseClick = NewArray(3);
        public Sound finishCode = new Sound();
    }

    [Serializable]
    public class ScamSFX
    {
        public Sound dial1 = new Sound();
        public Sound dial2 = new Sound();
        public Sound dial3 = new Sound();
        public Sound dial4 = new Sound();
        public Sound dial5 = new Sound();
        public Sound dial6 = new Sound();
        public Sound dial7 = new Sound();
        public Sound dial8 = new Sound();
        public Sound dial9 = new Sound();
        public Sound dialx = new Sound();
        public Sound dialxx = new Sound();
        public Sound call = new Sound();

        public Sound GetDial(int n)
        {
            switch (n)
            {
                case 1: return dial1;
                case 2: return dial2;
                case 3: return dial3;
                case 4: return dial4;
                case 5: return dial5;
                case 6: return dial6;
                case 7: return dial7;
                case 8: return dial8;
                case 9: return dial9;
                default: return null;
            }
        }
    }

    [Serializable]
    public class SupermanSFX
    {
        public Sound countdownSfx = new Sound();
        public Sound goSfx = new Sound();
        public Sound getPoint = new Sound();
        public Sound feverGetPoint_addTime = new Sound();
        public Sound leaderboardTurnOn = new Sound();
        public Sound buttonClickSfx = new Sound();
        public Sound buttonClickReleseSfx = new Sound();
        [Tooltip("Plays automatically when the Superman scene is entered from the Menu scene (not on scene reload)")]
        public Sound fisheyeZoomInSfx = new Sound();
        public Sound fisheyeZoomOutSfx = new Sound();
        [Tooltip("Leaderboard music, played when Superman ends (IsGameOver)")]
        public Sound leaderBoardBGM = new Sound();
        public bool leaderBoardBGMLoop = true;
    }

    [Serializable]
    public class PassSounds
    {
        public Sound PassMusic = new Sound();
        public bool passMusicLoop = true;
    }

    private static Sound[] NewArray(int size)
    {
        var arr = new Sound[size];
        for (int i = 0; i < size; i++) arr[i] = new Sound();
        return arr;
    }

    // ============================================================
    //  Inspector
    // ============================================================
    [Header("Level Music For This Scene (pick one)")]
    [SerializeField] private LevelMusic currentLevelMusic = LevelMusic.None;
    [Tooltip("Play the level music automatically on Start")]
    [SerializeField] private bool playLevelMusicOnStart = true;

    [Header("Master Volume")]
    [Tooltip("Multiplied with each music track's own Volume")]
    [Range(0f, 1f)][SerializeField] private float musicVolume = 0.8f;
    [Tooltip("Multiplied with each sound effect's own Volume")]
    [Range(0f, 1f)][SerializeField] private float sfxVolume = 1f;
    [Tooltip("Optional: Mixer Group for music")]
    [SerializeField] private AudioMixerGroup musicMixerGroup;
    [Tooltip("Optional: Mixer Group for sound effects")]
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("Audio Sources (created automatically)")]
    [Tooltip("Optional music AudioSource. A second one is created automatically so tracks can fade between them")]
    [SerializeField] private AudioSource musicSource;
    [Tooltip("How many sound effects can play at the same time")]
    [SerializeField] private int sfxVoices = 12;

    [Header("Common Sounds")]
    [SerializeField] private CommonSounds common = new CommonSounds();

    [Header("Level Music (6 Levels + Superman)")]
    [SerializeField] private LevelMusicClips levelMusic = new LevelMusicClips();

    [Header("Typist SFX")]
    [SerializeField] private TypistSFX typist = new TypistSFX();

    [Header("Illustrator SFX")]
    [SerializeField] private IllustratorSFX illustrator = new IllustratorSFX();

    [Header("Composer SFX")]
    [SerializeField] private ComposerSFX composer = new ComposerSFX();

    [Header("Factory SFX")]
    [SerializeField] private FactorySFX factory = new FactorySFX();

    [Header("Engineer SFX")]
    [SerializeField] private EngineerSFX engineer = new EngineerSFX();

    [Header("Scam SFX")]
    [SerializeField] private ScamSFX scam = new ScamSFX();

    [Header("Superman SFX")]
    [SerializeField] private SupermanSFX superman = new SupermanSFX();

    [Header("Pass Level")]
    [SerializeField] private PassSounds pass = new PassSounds();

    [Header("Normal Levels: GameManager Link")]
    [Tooltip("Object with the GameManager script. Empty = found by name")]
    [SerializeField] private GameObject gameManagerObject;
    [SerializeField] private string gameManagerObjectName = "GameManager";
    [SerializeField] private string gameManagerTypeName = "GameManager";
    [Tooltip("Name of the cleared-stage count field / property in GameManager")]
    [SerializeField] private string stageCountMember = "FinishedStageCount";
    [Tooltip("Music fades out when this many stages are cleared")]
    [SerializeField] private int fadeOutAtStage = 3;
    [Tooltip("Name of the fade time field / property in GameManager")]
    [SerializeField] private string fadeTimeMember = "GameOverLoadDelay";

    [Header("Superman Level: SupermanGameManager Link")]
    [Tooltip("Object with the SupermanGameManager script. Empty = the object named GameManager, then the whole scene")]
    [SerializeField] private GameObject supermanManagerObject;
    [SerializeField] private string supermanManagerTypeName = "SupermanGameManager";
    [Tooltip("Name of the Menu scene (fisheyeZoomInSfx only plays when coming from this scene)")]
    [SerializeField] private string menuSceneName = "Menu";

    [Header("State Names / Fade Times")]
    [SerializeField] private string isGameOverMember = "IsGameOver";
    [SerializeField] private string isLeavingMember = "IsLeaving";
    [Tooltip("Seconds for the level music to fade out on IsGameOver")]
    [SerializeField] private float gameOverFadeTime = 1f;
    [Tooltip("Seconds for leaderBoardBGM to fade out on IsLeaving")]
    [SerializeField] private float leavingFadeTime = 1f;
    [Tooltip("On: the new music starts after the old music has faded out.\nOff: the new music starts right away while the old one fades (crossfade)")]
    [SerializeField] private bool waitForFadeBeforeNextMusic = false;

    [Header("Random Sounds")]
    [Tooltip("Never play the same clip twice in a row when picking at random")]
    [SerializeField] private bool avoidSameClipTwice = true;

    // ============================================================
    //  Runtime
    // ============================================================
    private readonly AudioSource[] music = new AudioSource[2];
    private readonly float[] musicTrackVolume = { 1f, 1f };   // each source's current track volume
    private readonly Coroutine[] fades = new Coroutine[2];
    private int cur;
    private Coroutine switchRoutine;

    private readonly List<AudioSource> sfxPool = new List<AudioSource>();
    private int sfxNext;
    private readonly Dictionary<Sound[], int> lastRandom = new Dictionary<Sound[], int>();
    private float lastCrowdFootstepsTime = float.NegativeInfinity;

    private Component watchTarget;              // GameManager or SupermanGameManager
    private MemberInfo mIsGameOver, mIsLeaving, mStageCount, mFadeTime;
    private bool prevGameOver, prevLeaving;
    private int prevStageCount;
    private bool stageFadeDone, gameOverDone, leavingDone;

    private bool IsSuperman => currentLevelMusic == LevelMusic.Superman;

    // Scene history: used to tell whether we came from the Menu scene
    private static string s_currentScene;
    private static string s_previousScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void InitSceneTracking()
    {
        s_currentScene = null;
        s_previousScene = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        s_previousScene = s_currentScene;
        s_currentScene = scene.name;
    }

    // ============================================================
    //  Lifecycle
    // ============================================================
    private void Awake()
    {
        Instance = this;
        SetupSources();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        ResolveWatchTarget();

        if (playLevelMusicOnStart) PlayLevelMusic();

        if (IsSuperman && s_previousScene == menuSceneName)
            PlayFisheyeZoomIn();
    }

    private void Update()
    {
        if (watchTarget == null) return;

        bool gameOver = ReadBool(mIsGameOver);

        if (IsSuperman)
        {
            if (!gameOverDone && gameOver && !prevGameOver)
            {
                gameOverDone = true;
                SwitchMusic(superman.leaderBoardBGM, superman.leaderBoardBGMLoop, gameOverFadeTime);
            }

            bool leaving = ReadBool(mIsLeaving);
            if (!leavingDone && leaving && !prevLeaving)
            {
                leavingDone = true;
                FadeOutMusic(leavingFadeTime);
            }
            prevLeaving = leaving;
        }
        else
        {
            // Stage 3 cleared -> fade out over GameOverLoadDelay seconds
            int count = ReadInt(mStageCount);
            if (!stageFadeDone && !gameOverDone && mStageCount != null &&
                prevStageCount < fadeOutAtStage && count >= fadeOutAtStage)
            {
                stageFadeDone = true;
                float t = mFadeTime != null ? ReadFloat(mFadeTime) : 1f;
                FadeOutMusic(t);
            }
            prevStageCount = count;

            // IsGameOver -> fade out in 1 s, then gameOverMusic
            if (!gameOverDone && gameOver && !prevGameOver)
            {
                gameOverDone = true;
                SwitchMusic(common.gameOverMusic, common.gameOverMusicLoop, gameOverFadeTime);
            }
        }

        prevGameOver = gameOver;
    }

    // ============================================================
    //  Public: music
    // ============================================================

    /// <summary>Plays the level music picked in the Inspector (looping).</summary>
    public void PlayLevelMusic()
    {
        Sound track = levelMusic.Get(currentLevelMusic);
        if (track == null || !track.HasClip)
        {
            if (currentLevelMusic != LevelMusic.None)
                Debug.LogWarning($"[MusicSoundManager] No clip assigned to {currentLevelMusic}Music.", this);
            return;
        }
        SwitchMusic(track, true, 0f);
    }

    /// <summary>Changes the level music and plays it (for switching from code).</summary>
    public void PlayLevelMusic(LevelMusic level)
    {
        currentLevelMusic = level;
        PlayLevelMusic();
    }

    public void PlayGameOverMusic() => SwitchMusic(common.gameOverMusic, common.gameOverMusicLoop, gameOverFadeTime);
    public void PlayLeaderBoardBGM() => SwitchMusic(superman.leaderBoardBGM, superman.leaderBoardBGMLoop, gameOverFadeTime);
    public void PlayPassMusic() => SwitchMusic(pass.PassMusic, pass.passMusicLoop, 0f);

    /// <summary>Fades the current music out over duration seconds, then stops it.</summary>
    public void FadeOutMusic(float duration)
    {
        CancelPendingSwitch();
        FadeOut(cur, duration);
    }

    public void StopMusic()
    {
        CancelPendingSwitch();
        for (int i = 0; i < music.Length; i++)
        {
            StopFade(i);
            music[i].Stop();
        }
    }

    public void SetMusicVolume(float v)
    {
        musicVolume = Mathf.Clamp01(v);
        for (int i = 0; i < music.Length; i++)
            if (music[i] != null && fades[i] == null) music[i].volume = musicVolume * musicTrackVolume[i];
    }

    public void SetSfxVolume(float v) => sfxVolume = Mathf.Clamp01(v);

    // ============================================================
    //  Public: sound effects
    // ============================================================
    public void PlayError() => PlaySound(common.error);
    public void PlayPlayerCry() => PlaySound(common.playerCry);
    public void PlayPlayerCryHard() => PlaySound(common.playerCryHard);
    public void PlayPlayerDrop() => PlaySound(common.playerDrop);
    public void PlayMetalDrop() => PlaySound(common.metalDrop);
    public void PlayZoomIn() => PlaySound(common.zoomIn);
    public void PlayZoomOut() => PlaySound(common.zoomOut);

    /// <summary>True when crowdFootsteps is off cooldown and can be played now.</summary>
    public bool CanPlayCrowdFootsteps =>
        Time.unscaledTime - lastCrowdFootstepsTime >= common.crowdFootstepsCooldown;

    /// <summary>Plays crowdFootsteps. Ignored if it was played less than crowdFootstepsCooldown (20 s) ago.</summary>
    public void PlayCrowdFootsteps()
    {
        if (!common.crowdFootsteps.HasClip || !CanPlayCrowdFootsteps) return;
        lastCrowdFootstepsTime = Time.unscaledTime;
        PlaySound(common.crowdFootsteps);
    }
    public void PlayRobotSlideWalk() => PlaySound(common.robotSlideWalkSound);
    public void PlayIrisTransition() => PlaySound(common.irisTransition);

    // Typist
    public void PlayType() => PlayRandom(typist.type);
    public void PlayEnter() => PlaySound(typist.enter);

    // Illustrator
    public void PlayPaperFlip() => PlaySound(illustrator.paperFlip);

    // Composer
    /// <summary>Plays note1 ~ note10: PlayNote(1) = note1 ... PlayNote(10) = note10.</summary>
    public void PlayNote(int number)
    {
        if (composer.note == null || number < 1 || number > composer.note.Length)
        {
            Debug.LogWarning($"[MusicSoundManager] PlayNote({number}): only 1 ~ 10 is accepted.", this);
            return;
        }
        PlaySound(composer.note[number - 1]);
    }
    public void PlayErrorComposer() => PlayRandom(composer.errorComposer);

    // Factory
    public void PlayTear() => PlaySound(factory.tear);
    public void PlayRip() => PlaySound(factory.rip);

    // Engineer
    public void PlayMouseClick() => PlayRandom(engineer.mouseClick);
    public void PlayFinishCode() => PlaySound(engineer.finishCode);

    // Scam
    /// <summary>Plays dial1 ~ dial9.</summary>
    public void PlayDial(int number)
    {
        Sound s = scam.GetDial(number);
        if (s == null)
        {
            Debug.LogWarning($"[MusicSoundManager] PlayDial({number}): only 1 ~ 9 is accepted.", this);
            return;
        }
        PlaySound(s);
    }
    public void PlayDialX() => PlaySound(scam.dialx);
    public void PlayDialXX() => PlaySound(scam.dialxx);
    public void PlayCall() => PlaySound(scam.call);

    // Superman
    public void PlayCountdown() => PlaySound(superman.countdownSfx);
    public void PlayGo() => PlaySound(superman.goSfx);
    public void PlayGetPoint() => PlaySound(superman.getPoint);
    public void PlayFeverGetPointAddTime() => PlaySound(superman.feverGetPoint_addTime);
    public void PlayLeaderboardTurnOn() => PlaySound(superman.leaderboardTurnOn);
    public void PlayButtonClick() => PlaySound(superman.buttonClickSfx);
    public void PlayButtonClickRelease() => PlaySound(superman.buttonClickReleseSfx);
    public void PlayFisheyeZoomIn() => PlaySound(superman.fisheyeZoomInSfx);
    public void PlayFisheyeZoomOut() => PlaySound(superman.fisheyeZoomOutSfx);

    /// <summary>Plays a Sound once as a sound effect, using its own Volume and Offset.</summary>
    public void PlaySound(Sound sound)
    {
        if (sound == null || !sound.HasClip) return;
        AudioSource src = GetFreeSfxSource();
        src.loop = false;
        StartWithOffset(src, sound.clip, sound.offset, sfxVolume * sound.volume);
    }

    /// <summary>Plays any clip once (volume 1, no offset).</summary>
    public void PlaySfx(AudioClip clip)
    {
        if (clip == null) return;
        AudioSource src = GetFreeSfxSource();
        src.loop = false;
        StartWithOffset(src, clip, 0f, sfxVolume);
    }

    // ============================================================
    //  Playback with offset
    // ============================================================

    /// <summary>
    /// offset > 0 : PlayDelayed (uses the audio clock, sample accurate)
    /// offset < 0 : start |offset| seconds into the clip
    /// </summary>
    private static void StartWithOffset(AudioSource src, AudioClip clip, float offset, float volume)
    {
        src.Stop();
        src.clip = clip;
        src.volume = volume;

        if (offset < 0f)
        {
            src.time = Mathf.Clamp(-offset, 0f, Mathf.Max(0f, clip.length - 0.01f));
            src.Play();
        }
        else
        {
            src.time = 0f;
            if (offset > 0f) src.PlayDelayed(offset);
            else src.Play();
        }
    }

    private AudioSource GetFreeSfxSource()
    {
        // isPlaying is also true for a source that is waiting on PlayDelayed
        for (int i = 0; i < sfxPool.Count; i++)
        {
            int idx = (sfxNext + i) % sfxPool.Count;
            if (!sfxPool[idx].isPlaying)
            {
                sfxNext = (idx + 1) % sfxPool.Count;
                return sfxPool[idx];
            }
        }
        // All busy: reuse the oldest one
        AudioSource s = sfxPool[sfxNext];
        sfxNext = (sfxNext + 1) % sfxPool.Count;
        return s;
    }

    // ============================================================
    //  Music playback / fading
    // ============================================================
    private void SetupSources()
    {
        if (musicSource == null) musicSource = CreateSource("Music A");

        music[0] = musicSource;
        music[1] = CreateSource("Music B");

        foreach (AudioSource s in music)
        {
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            if (musicMixerGroup != null) s.outputAudioMixerGroup = musicMixerGroup;
        }
        musicSource.Stop();

        int voices = Mathf.Max(1, sfxVoices);
        for (int i = 0; i < voices; i++)
        {
            AudioSource s = CreateSource("SFX " + (i + 1));
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            if (sfxMixerGroup != null) s.outputAudioMixerGroup = sfxMixerGroup;
            sfxPool.Add(s);
        }
    }

    private AudioSource CreateSource(string label)
    {
        var go = new GameObject($"[{label}]");
        go.transform.SetParent(transform, false);
        return go.AddComponent<AudioSource>();
    }

    /// <summary>Fades out the current music and plays the new track.</summary>
    private void SwitchMusic(Sound track, bool loop, float fadeOutOld)
    {
        CancelPendingSwitch();

        if (track == null || !track.HasClip)
        {
            Debug.LogWarning("[MusicSoundManager] The music to play has no clip assigned; only fading out.", this);
            FadeOut(cur, fadeOutOld);
            return;
        }

        int old = cur;
        bool oldPlaying = music[old].isPlaying;
        FadeOut(old, fadeOutOld);

        if (waitForFadeBeforeNextMusic && oldPlaying && fadeOutOld > 0f)
            switchRoutine = StartCoroutine(PlayAfter(fadeOutOld, track, loop));
        else
            StartOnOtherSource(track, loop);
    }

    private IEnumerator PlayAfter(float delay, Sound track, bool loop)
    {
        yield return new WaitForSecondsRealtime(delay);
        switchRoutine = null;
        StartOnOtherSource(track, loop);
    }

    private void StartOnOtherSource(Sound track, bool loop)
    {
        // Reuse the current source if it has stopped; otherwise use the other one so the old track keeps fading
        int next = music[cur].isPlaying ? 1 - cur : cur;
        StopFade(next);

        AudioSource s = music[next];
        s.loop = loop;
        musicTrackVolume[next] = track.volume;
        StartWithOffset(s, track.clip, track.offset, musicVolume * track.volume);
        cur = next;
    }

    private void FadeOut(int index, float duration)
    {
        StopFade(index);
        AudioSource s = music[index];
        if (!s.isPlaying) return;

        if (duration <= 0f)
        {
            s.Stop();
            return;
        }
        fades[index] = StartCoroutine(FadeRoutine(index, duration));
    }

    private IEnumerator FadeRoutine(int index, float duration)
    {
        AudioSource s = music[index];
        float start = s.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;   // still fades when Time.timeScale = 0
            s.volume = Mathf.Lerp(start, 0f, t / duration);
            yield return null;
        }
        s.Stop();
        fades[index] = null;
    }

    private void StopFade(int index)
    {
        if (fades[index] == null) return;
        StopCoroutine(fades[index]);
        fades[index] = null;
    }

    private void CancelPendingSwitch()
    {
        if (switchRoutine == null) return;
        StopCoroutine(switchRoutine);
        switchRoutine = null;
    }

    // ============================================================
    //  Random sounds
    // ============================================================
    private void PlayRandom(Sound[] sounds)
    {
        if (sounds == null || sounds.Length == 0) return;

        // Only pick from slots that have a clip
        var valid = new List<int>(sounds.Length);
        for (int i = 0; i < sounds.Length; i++)
            if (sounds[i] != null && sounds[i].HasClip) valid.Add(i);
        if (valid.Count == 0) return;

        if (avoidSameClipTwice && valid.Count > 1 && lastRandom.TryGetValue(sounds, out int last))
            valid.Remove(last);

        int pick = valid[UnityEngine.Random.Range(0, valid.Count)];
        lastRandom[sounds] = pick;
        PlaySound(sounds[pick]);
    }

    // ============================================================
    //  Reading GameManager / SupermanGameManager values
    // ============================================================
    private void ResolveWatchTarget()
    {
        if (currentLevelMusic == LevelMusic.None) return;

        if (IsSuperman)
        {
            if (supermanManagerObject != null)
                watchTarget = FindComponentByTypeName(supermanManagerObject, supermanManagerTypeName);
            if (watchTarget == null)
            {
                GameObject go = GameObject.Find(gameManagerObjectName);
                if (go != null) watchTarget = FindComponentByTypeName(go, supermanManagerTypeName);
            }
            if (watchTarget == null) watchTarget = FindInScene(supermanManagerTypeName);
        }
        else
        {
            GameObject go = gameManagerObject != null ? gameManagerObject : GameObject.Find(gameManagerObjectName);
            if (go != null) watchTarget = FindComponentByTypeName(go, gameManagerTypeName);
        }

        if (watchTarget == null)
        {
            Debug.LogWarning(IsSuperman
                ? $"[MusicSoundManager] {supermanManagerTypeName} not found. Game Over / Leaving music changes will not work."
                : $"[MusicSoundManager] No object named \"{gameManagerObjectName}\" with {gameManagerTypeName} found. Stage-clear fade / Game Over music will not work.", this);
            return;
        }

        Type t = watchTarget.GetType();
        mIsGameOver = FindMember(t, isGameOverMember);
        if (mIsGameOver == null) WarnMissing(isGameOverMember);

        if (IsSuperman)
        {
            mIsLeaving = FindMember(t, isLeavingMember);
            if (mIsLeaving == null) WarnMissing(isLeavingMember);
        }
        else
        {
            mStageCount = FindMember(t, stageCountMember);
            mFadeTime = FindMember(t, fadeTimeMember);
            if (mStageCount == null) WarnMissing(stageCountMember);
            if (mFadeTime == null) WarnMissing(fadeTimeMember + " (fade time falls back to 1 s)");
        }

        prevGameOver = ReadBool(mIsGameOver);
        prevLeaving = ReadBool(mIsLeaving);
        prevStageCount = ReadInt(mStageCount);
    }

    private void WarnMissing(string member)
    {
        Debug.LogWarning($"[MusicSoundManager] \"{member}\" not found in {watchTarget.GetType().Name}.", this);
    }

    private const BindingFlags Flags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>Finds a field or property by name (base classes and private included). Also tries a lowercase first letter, e.g. gameOverLoadDelay.</summary>
    private static MemberInfo FindMember(Type type, string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string lower = char.ToLowerInvariant(name[0]) + name.Substring(1);

        foreach (string n in new[] { name, lower })
        {
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(n, Flags);
                if (p != null && p.CanRead && p.GetIndexParameters().Length == 0) return p;

                FieldInfo f = t.GetField(n, Flags);
                if (f != null) return f;
            }
        }
        return null;
    }

    private object ReadValue(MemberInfo m)
    {
        if (m == null || watchTarget == null) return null;
        try
        {
            return m is PropertyInfo p ? p.GetValue(watchTarget) : ((FieldInfo)m).GetValue(watchTarget);
        }
        catch (Exception) { return null; }
    }

    private bool ReadBool(MemberInfo m) => ReadValue(m) is bool b && b;

    private int ReadInt(MemberInfo m)
    {
        object v = ReadValue(m);
        return v == null ? 0 : Convert.ToInt32(v);
    }

    private float ReadFloat(MemberInfo m)
    {
        object v = ReadValue(m);
        return v == null ? 0f : Convert.ToSingle(v);
    }

    private static Component FindComponentByTypeName(GameObject go, string typeName)
    {
        foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
        {
            if (mb == null) continue;
            for (Type t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                if (t.Name == typeName) return mb;
        }
        return null;
    }

    private static Component FindInScene(string typeName)
    {
#if UNITY_2023_1_OR_NEWER
        MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        MonoBehaviour[] all = FindObjectsOfType<MonoBehaviour>(true);
#endif
        foreach (MonoBehaviour mb in all)
            if (mb != null && mb.GetType().Name == typeName) return mb;
        return null;
    }

    private void OnValidate()
    {
        // Keep the arrays at the right size so the Inspector shows the correct slots
        EnsureSize(ref typist.type, 3);
        EnsureSize(ref composer.note, 10);
        EnsureSize(ref composer.errorComposer, 2);
        EnsureSize(ref engineer.mouseClick, 3);

        if (Application.isPlaying) SetMusicVolume(musicVolume);
    }

    private static void EnsureSize(ref Sound[] arr, int size)
    {
        if (arr != null && arr.Length == size) return;
        var n = new Sound[size];
        if (arr != null) Array.Copy(arr, n, Mathf.Min(arr.Length, size));
        for (int i = 0; i < size; i++) if (n[i] == null) n[i] = new Sound();
        arr = n;
    }
}

#if UNITY_EDITOR
/// <summary>
/// Draws each Sound in the Inspector as:
///   Name     [ AudioClip                    ]
///            Volume [------o---] 0.80   Offset [ 0.000 ]
/// Array elements are labelled type1, type2, note1 ... instead of "Element 0".
/// </summary>
[CustomPropertyDrawer(typeof(Sound))]
public class SoundDrawer : PropertyDrawer
{
    private const float Gap = 2f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight * 2f + Gap * 3f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty clip = property.FindPropertyRelative("clip");
        SerializedProperty volume = property.FindPropertyRelative("volume");
        SerializedProperty offset = property.FindPropertyRelative("offset");

        label = new GUIContent(ElementLabel(property, label), label.tooltip);

        EditorGUI.BeginProperty(position, label, property);

        float line = EditorGUIUtility.singleLineHeight;
        Rect row1 = new Rect(position.x, position.y + Gap, position.width, line);
        Rect row2 = new Rect(position.x, row1.yMax + Gap, position.width, line);

        // Row 1: name + clip
        Rect content = EditorGUI.PrefixLabel(row1, GUIUtility.GetControlID(FocusType.Passive), label);
        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;
        EditorGUI.PropertyField(content, clip, GUIContent.none);

        // Row 2: volume slider + offset, aligned under the clip field
        Rect r2 = new Rect(content.x, row2.y, content.width, line);
        float offsetW = Mathf.Min(110f, r2.width * 0.4f);
        Rect volRect = new Rect(r2.x, r2.y, r2.width - offsetW - 6f, line);
        Rect offRect = new Rect(volRect.xMax + 6f, r2.y, offsetW, line);

        float oldLabelW = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 48f;
        volume.floatValue = EditorGUI.Slider(volRect, new GUIContent("Volume", "This sound's own volume (x master volume)"),
            volume.floatValue, 0f, 1f);
        EditorGUIUtility.labelWidth = 42f;
        EditorGUI.PropertyField(offRect, offset, new GUIContent("Offset",
            "Seconds. > 0 = delay the start, < 0 = skip this much at the start of the clip"));
        EditorGUIUtility.labelWidth = oldLabelW;

        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }

    /// <summary>"Element 0" in array "type" becomes "type1".</summary>
    private static string ElementLabel(SerializedProperty property, GUIContent label)
    {
        string path = property.propertyPath;
        int dataIdx = path.LastIndexOf(".Array.data[", StringComparison.Ordinal);
        if (dataIdx < 0) return label.text;

        int open = dataIdx + ".Array.data[".Length;
        int close = path.IndexOf(']', open);
        if (close < 0 || !int.TryParse(path.Substring(open, close - open), out int index)) return label.text;

        string arrayPath = path.Substring(0, dataIdx);
        int dot = arrayPath.LastIndexOf('.');
        string arrayName = dot >= 0 ? arrayPath.Substring(dot + 1) : arrayPath;
        return arrayName + (index + 1);
    }
}
#endif