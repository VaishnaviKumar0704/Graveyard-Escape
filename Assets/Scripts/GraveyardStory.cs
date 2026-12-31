using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class GraveyardStory : MonoBehaviour
{
    private const string DayOneNoteText = "You are a graveyard watchkeeper. You have 5 days to exit, or you will stay here as the graveyard watchman forever.";
    private const string DayTwoNoteText = "A token is hidden somewhere. You have 3 minutes to find it, open the gate and exit.";
    private static readonly Color BloodRed = new Color(0.48f, 0.012f, 0.035f, 1f);

    public static GraveyardStory Instance { get; private set; }
    public UnityEvent OnTokenNoteClosed = new UnityEvent();
    public UnityEvent TimeExpired = new UnityEvent();

    [SerializeField, Tooltip("For testing only: use a 15 second token timer instead of 3 minutes.")]
    private bool use15SecondTimerForTesting;

    private Transform player;
    private FirstPersonController playerControls;
    private PlayerInteraction playerInteraction;
    private CharacterController characterController;
    private Camera playerCamera;
    private Transform fireTarget;
    private TowerButtonInteractable towerButton;
    private TowerFireSequence fireSequence;
    private GameObject tokenObject;
    private GameObject exitGateRoot;
    private GameObject[] fallbackGateParts = new GameObject[0];
    private GameObject exitGateInteractionObject;
    private bool exitGateInitiallyActive;
    private bool[] fallbackGateInitiallyActive = new bool[0];
    private GameObject deathGhost;
    private AudioSource deathScreamSource;
    private Texture2D ghostEllipseTexture;
    private bool wakeListenerBound;
    private bool buttonListenerBound;
    private bool tabCursorActive;
    private bool blackoutWasActive;
    private bool tokenHuntStarted;
    private bool timerActive;
    private bool hasToken;
    private bool timeExpired;
    private bool escaped;
    private bool deathSequenceActive;
    private bool deathFinalScreen;
    private bool deathGhostVisible;
    private bool startTimerAfterTitle;
    private bool dayTwo;
    private bool noteOpen;
    private bool dayOneThoughtShown;
    private bool dayTwoThoughtShown;
    private bool dayOneTaskPending;
    private bool taskVisible;
    private bool taskCompleted;
    private bool fireThoughtShown;
    private bool roomBoundsReady;
    private bool enteredRoom;
    private bool wasInsideRoom;
    private int currentDay = 1;
    private bool restoreControlsEnabled;
    private bool restoreControllerEnabled;
    private float titleRemaining;
    private float thoughtRemaining;
    private float timerRemaining;
    private float deathFadeAlpha;
    private float taskAge;
    private float taskFadeRemaining;
    private float taskIntroRemaining;
    private float taskIntroFadeRemaining;
    private string titleText;
    private string thoughtText;
    private string taskText;
    private string pendingTaskText;
    private string deathMessage;
    private readonly Queue<string> thoughtQueue = new Queue<string>();
    private Bounds roomBounds;
    private GameObject dayOnePaper;
    private GameObject dayTwoPaper;
    private GUIStyle titleStyle;
    private GUIStyle noteStyle;
    private GUIStyle thoughtStyle;
    private GUIStyle hintStyle;
    private GUIStyle timerStyle;
    private Font bloodFont;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallAtPlayStart()
    {
        if (Object.FindFirstObjectByType<GraveyardStory>() != null) return;
        GameObject host = new GameObject("Graveyard Story Runtime");
        host.AddComponent<GraveyardStory>();
    }

    private void Awake()
    {
        Instance = this;
        GameObject playerObject = GameObject.Find("Player");
        if (playerObject != null)
        {
            player = playerObject.transform;
            playerControls = playerObject.GetComponent<FirstPersonController>();
            playerInteraction = playerObject.GetComponent<PlayerInteraction>();
            if (playerInteraction == null) playerInteraction = playerObject.AddComponent<PlayerInteraction>();
            characterController = playerObject.GetComponent<CharacterController>();
            playerCamera = playerObject.GetComponentInChildren<Camera>();
        }
        if (playerCamera == null) playerCamera = Camera.main;

        GameObject targetObject = GameObject.Find("BurningThing");
        if (targetObject != null) fireTarget = targetObject.transform;
        FindRoomBounds();
        if (player != null && roomBoundsReady)
        {
            wasInsideRoom = roomBounds.Contains(player.position);
            enteredRoom = wasInsideRoom;
        }

        Font[] fonts = Resources.LoadAll<Font>("BloodFont");
        bloodFont = Resources.Load<Font>("BloodFont");
        if (bloodFont == null && fonts.Length > 0) bloodFont = fonts[0];
        if (bloodFont == null) Debug.LogWarning("Resources/BloodFont not found; using the built-in handwritten-style fallback.", this);

        OnTokenNoteClosed.AddListener(StartTokenHunt);
        TimeExpired.AddListener(BeginDeathSequence);
        SetupExitGateInteraction();

        GameObject desk = GameObject.Find("Worn Desk Top");
        if (desk != null)
        {
            Renderer deskRenderer = desk.GetComponent<Renderer>();
            Vector3 paperPosition = deskRenderer != null
                ? deskRenderer.bounds.center + Vector3.up * (deskRenderer.bounds.extents.y + 0.018f)
                : desk.transform.position + Vector3.up * 0.12f;
            dayOnePaper = CreatePaper("Day 1 Watchkeeper Note", paperPosition, desk.transform.rotation, DayOneNoteText, true);
        }
        else Debug.LogWarning("Worn Desk Top not found; the Day 1 note was not placed.", this);

        titleText = "Day 1";
        titleRemaining = 4.2f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (fireSequence != null && wakeListenerBound)
            fireSequence.OnPlayerWoke.RemoveListener(OnPlayerWoke);
        if (buttonListenerBound && towerButton != null)
            towerButton.OnPressed.RemoveListener(OnTowerButtonPressed);
        TimeExpired.RemoveListener(BeginDeathSequence);
        OnTokenNoteClosed.RemoveListener(StartTokenHunt);
        if (deathScreamSource != null) Destroy(deathScreamSource);
        if (ghostEllipseTexture != null) Destroy(ghostEllipseTexture);
    }

    private void Update()
    {
        BindWakeEvent();
        BindButtonEvent();
        UpdateTabCursor();
        bool blackoutActive = fireSequence != null && fireSequence.IsBlackoutSequenceActive;
        if (blackoutActive && !blackoutWasActive)
        {
            RemoveTask();
            pendingTaskText = null;
            dayOneTaskPending = false;
        }
        blackoutWasActive = blackoutActive;
        if (timerActive && !noteOpen && !escaped && !deathSequenceActive)
        {
            timerRemaining = Mathf.Max(0f, timerRemaining - Time.unscaledDeltaTime);
            if (timerRemaining <= 0f) ExpireTokenHunt();
        }
        if (titleRemaining > 0f)
        {
            titleRemaining = Mathf.Max(0f, titleRemaining - Time.unscaledDeltaTime);
            if (titleRemaining <= 0f && startTimerAfterTitle)
            {
                startTimerAfterTitle = false;
                StartTokenHunt();
            }
        }
        if (thoughtRemaining > 0f)
        {
            thoughtRemaining -= Time.unscaledDeltaTime;
            if (thoughtRemaining <= 0f) ShowNextThought();
        }
        else if (thoughtQueue.Count > 0) ShowNextThought();

        bool taskPaused = noteOpen || blackoutActive;
        if (!taskPaused && taskVisible && taskCompleted)
        {
            taskFadeRemaining -= Time.unscaledDeltaTime;
            if (taskFadeRemaining <= 0f) taskVisible = false;
        }
        else if (!taskPaused && taskVisible)
        {
            taskAge += Time.unscaledDeltaTime;
            if (taskIntroRemaining > 0f)
            {
                taskIntroRemaining -= Time.unscaledDeltaTime;
                if (taskIntroRemaining <= 0f)
                {
                    taskIntroRemaining = 0f;
                    taskIntroFadeRemaining = 0.8f;
                }
            }
            else if (taskIntroFadeRemaining > 0f) taskIntroFadeRemaining -= Time.unscaledDeltaTime;
        }

        if (noteOpen || deathSequenceActive || deathFinalScreen || escaped || player == null) return;
        CheckRoomExit();
        if (!fireThoughtShown && fireTarget != null && IsVisible(fireTarget, 24f))
        {
            fireThoughtShown = true;
            QueueThought("What is this?");
        }
    }

    private void BindWakeEvent()
    {
        if (wakeListenerBound) return;
        fireSequence = Object.FindFirstObjectByType<TowerFireSequence>();
        if (fireSequence == null) return;
        fireSequence.OnPlayerWoke.AddListener(OnPlayerWoke);
        wakeListenerBound = true;
    }

    private void BindButtonEvent()
    {
        if (buttonListenerBound) return;
        towerButton = Object.FindFirstObjectByType<TowerButtonInteractable>();
        if (towerButton == null) return;
        towerButton.OnPressed.AddListener(OnTowerButtonPressed);
        buttonListenerBound = true;
    }

    public void ShowTask(string text)
    {
        taskText = text;
        taskVisible = !string.IsNullOrEmpty(text);
        taskCompleted = false;
        taskAge = 0f;
        taskFadeRemaining = 0f;
        taskIntroRemaining = 4f;
        taskIntroFadeRemaining = 0f;
    }

    public void CompleteTask()
    {
        if (!taskVisible || taskCompleted) return;
        taskCompleted = true;
        taskFadeRemaining = 1.25f;
        taskIntroRemaining = 0f;
        taskIntroFadeRemaining = 0f;
    }

    private void OnTowerButtonPressed()
    {
        CompleteTask();
        QueueThought("Oh no, what is that? I should go and check it out.");
        pendingTaskText = "Go to the campsite.";
    }

    private void StartTokenHunt()
    {
        if (tokenHuntStarted || escaped || deathSequenceActive || currentDay < 2) return;
        tokenHuntStarted = true;
        timerActive = true;
        timerRemaining = use15SecondTimerForTesting ? 15f : 180f;
        timeExpired = false;
        hasToken = false;
        if (tokenObject != null) Destroy(tokenObject);
        ShowTask("Find the token.");
        SpawnTokenUnderBed();
    }

    private void SpawnTokenUnderBed()
    {
        GameObject bed = FindSceneObject("Bed Mattress");
        if (bed == null)
        {
            Debug.LogWarning("Bed Mattress was not found; the token could not be placed.", this);
            return;
        }

        GameObject token = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        token.name = "Red Graveyard Token";
        token.transform.position = new Vector3(bed.transform.position.x, 0.09f, bed.transform.position.z);
        token.transform.rotation = Quaternion.identity;
        token.transform.localScale = new Vector3(0.18f, 0.025f, 0.18f);
        Renderer renderer = token.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.name = "Glowing Red Token Material";
        Color tokenRed = new Color(0.72f, 0.015f, 0.035f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tokenRed);
        if (material.HasProperty("_Color")) material.SetColor("_Color", tokenRed);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.8f);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.35f, 0f, 0.02f));
        }
        renderer.sharedMaterial = material;

        Light glow = token.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.025f, 0.055f);
        glow.intensity = 0.65f;
        glow.range = 1.3f;
        glow.shadows = LightShadows.None;

        TokenPickupInteractable pickup = token.AddComponent<TokenPickupInteractable>();
        pickup.Configure(this);
        tokenObject = token;
    }

    internal bool CanPickUpToken => timerActive && !hasToken;

    internal void PickUpToken()
    {
        if (!CanPickUpToken) return;
        hasToken = true;
        if (tokenObject != null) Destroy(tokenObject);
        tokenObject = null;
        ShowTask("Open the gate and exit.");
    }

    private void SetupExitGateInteraction()
    {
        exitGateRoot = FindSceneObject("ExitGate");
        List<GameObject> gateObjects = new List<GameObject>();
        if (exitGateRoot != null)
        {
            gateObjects.Add(exitGateRoot);
        }
        else
        {
            GameObject graveyard = FindSceneObject("Generated Graveyard");
            if (graveyard != null)
            {
                Transform[] descendants = graveyard.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < descendants.Length; i++)
                    if (descendants[i].name.StartsWith("Exit Gate")) gateObjects.Add(descendants[i].gameObject);
            }
            if (gateObjects.Count > 0)
                Debug.LogWarning("ExitGate was not found; using the existing Exit Gate mesh group.", this);
        }

        if (gateObjects.Count == 0)
        {
            Debug.LogWarning("ExitGate and the existing Exit Gate mesh group were not found.", this);
            return;
        }

        fallbackGateParts = gateObjects.ToArray();
        if (exitGateRoot != null)
        {
            exitGateInitiallyActive = exitGateRoot.activeSelf;
        }
        else
        {
            fallbackGateInitiallyActive = new bool[fallbackGateParts.Length];
            for (int i = 0; i < fallbackGateParts.Length; i++)
                fallbackGateInitiallyActive[i] = fallbackGateParts[i] != null && fallbackGateParts[i].activeSelf;
        }
        bool hasBounds = false;
        Bounds gateBounds = new Bounds();
        for (int i = 0; i < fallbackGateParts.Length; i++)
        {
            Renderer[] renderers = fallbackGateParts[i].GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                if (!hasBounds) { gateBounds = renderers[r].bounds; hasBounds = true; }
                else gateBounds.Encapsulate(renderers[r].bounds);
            }
        }

        exitGateInteractionObject = new GameObject("ExitGate Interaction Point");
        exitGateInteractionObject.transform.position = hasBounds ? gateBounds.center : fallbackGateParts[0].transform.position;
        exitGateInteractionObject.AddComponent<ExitGateStoryInteractable>().Configure(this);
    }

    internal bool CanInteractWithExitGate => !escaped;

    internal void InteractWithExitGate()
    {
        if (escaped) return;
        if (!hasToken)
        {
            thoughtQueue.Clear();
            thoughtText = "The gate is locked.";
            thoughtRemaining = 2.5f;
            return;
        }

        escaped = true;
        timerActive = false;
        RemoveTask();
        if (exitGateRoot != null) exitGateRoot.SetActive(false);
        else
            for (int i = 0; i < fallbackGateParts.Length; i++)
                if (fallbackGateParts[i] != null) fallbackGateParts[i].SetActive(false);

        if (playerControls != null) playerControls.enabled = false;
        if (characterController != null) characterController.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void ExpireTokenHunt()
    {
        if (!timerActive) return;
        timerActive = false;
        timeExpired = true;
        if (!hasToken && tokenObject != null) tokenObject.SetActive(false);
        TimeExpired.Invoke();
    }

    private void BeginDeathSequence()
    {
        if (deathSequenceActive || deathFinalScreen || escaped) return;
        StartCoroutine(PlayDeathSequence());
    }

    private IEnumerator PlayDeathSequence()
    {
        deathSequenceActive = true;
        deathFadeAlpha = 0f;
        deathMessage = null;
        deathGhostVisible = true;
        RemoveTask();
        thoughtQueue.Clear();
        thoughtText = null;
        thoughtRemaining = 0f;
        pendingTaskText = null;
        dayOneTaskPending = false;
        noteOpen = false;
        openNoteText = null;
        SetPlayerControlsEnabled(false);
        tabCursorActive = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        CreateDeathGhost();
        PlayDeathScream();
        yield return new WaitForSecondsRealtime(2f);
        if (deathScreamSource != null) deathScreamSource.Stop();
        if (deathGhost != null) Destroy(deathGhost);
        deathGhost = null;
        deathGhostVisible = false;

        yield return FadeDeathOverlay(0f, 1f, 0.9f);
        if (currentDay >= 5)
        {
            deathMessage = "You are the graveyard watchman forever.";
            deathFinalScreen = true;
            deathSequenceActive = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield break;
        }

        deathMessage = "You died";
        yield return new WaitForSecondsRealtime(1.8f);
        currentDay++;
        PrepareNextDay();
        SetPlayerControlsEnabled(true);
        deathSequenceActive = false;
        deathMessage = null;
        yield return FadeDeathOverlay(1f, 0f, 1f);
    }

    private IEnumerator FadeDeathOverlay(float from, float to, float duration)
    {
        float elapsed = 0f;
        deathFadeAlpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            deathFadeAlpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        deathFadeAlpha = to;
    }

    private void PrepareNextDay()
    {
        dayTwo = true;
        dayOneThoughtShown = true;
        dayTwoThoughtShown = true;
        fireThoughtShown = true;
        enteredRoom = true;
        wasInsideRoom = true;
        dayOneTaskPending = false;
        thoughtQueue.Clear();
        thoughtText = null;
        thoughtRemaining = 0f;
        RemoveTask();
        noteOpen = false;
        openNoteText = null;
        if (dayTwoPaper != null) dayTwoPaper.SetActive(false);

        if (tokenObject != null) Destroy(tokenObject);
        tokenObject = null;
        tokenHuntStarted = false;
        timerActive = false;
        timerRemaining = 0f;
        timeExpired = false;
        hasToken = false;
        escaped = false;
        if (exitGateRoot != null)
            exitGateRoot.SetActive(exitGateInitiallyActive);
        else
            for (int i = 0; i < fallbackGateParts.Length; i++)
                if (fallbackGateParts[i] != null)
                    fallbackGateParts[i].SetActive(i < fallbackGateInitiallyActive.Length && fallbackGateInitiallyActive[i]);

        RespawnOnBed();
        PlayerInteraction.RebuildRegistry();
        titleText = "Day " + currentDay;
        titleRemaining = 4.2f;
        startTimerAfterTitle = true;
    }

    private void RespawnOnBed()
    {
        GameObject bed = FindSceneObject("Bed Mattress");
        if (player == null || bed == null) return;
        Renderer bedRenderer = bed.GetComponent<Renderer>();
        if (bedRenderer == null) bedRenderer = bed.GetComponentInChildren<Renderer>();
        if (bedRenderer == null) return;

        if (characterController != null) characterController.enabled = false;
        player.position = new Vector3(bedRenderer.bounds.center.x, bedRenderer.bounds.max.y + 0.04f, bedRenderer.bounds.center.z);
        player.rotation = Quaternion.Euler(0f, bed.transform.eulerAngles.y, 0f);
        if (playerCamera != null) playerCamera.transform.localRotation = Quaternion.identity;
    }

    private void SetPlayerControlsEnabled(bool enabled)
    {
        if (playerInteraction == null && player != null) playerInteraction = player.GetComponent<PlayerInteraction>();
        if (playerControls != null) playerControls.enabled = enabled;
        if (playerInteraction != null) playerInteraction.enabled = enabled;
        if (characterController != null) characterController.enabled = enabled;
    }

    private void CreateDeathGhost()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        GameObject prefab = Resources.Load<GameObject>("Ghost");
        if (prefab == null || playerCamera == null)
        {
            Debug.Log(prefab == null ? "Resources/Ghost not found; showing the original fallback ghost." : "Player camera not found; showing the original fallback ghost.", this);
            return;
        }

        deathGhost = Instantiate(prefab, playerCamera.transform, false);
        deathGhost.name = "Death Ghost Scare";
        deathGhost.SetActive(true);
        deathGhost.transform.localPosition = Vector3.forward * 2f;
        deathGhost.transform.localRotation = Quaternion.identity;
        Collider[] colliders = deathGhost.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
        Rigidbody[] bodies = deathGhost.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = true;
            bodies[i].detectCollisions = false;
        }

        Renderer[] renderers = deathGhost.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Destroy(deathGhost);
            deathGhost = null;
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        float distance = 2f;
        float viewHeight = 2f * distance * Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float viewWidth = viewHeight * playerCamera.aspect;
        float fitScale = Mathf.Max(viewWidth * 1.15f / Mathf.Max(bounds.size.x, 0.01f), viewHeight * 1.15f / Mathf.Max(bounds.size.y, 0.01f));
        deathGhost.transform.localScale *= fitScale;
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 centerInCamera = playerCamera.transform.InverseTransformPoint(bounds.center);
        deathGhost.transform.localPosition += new Vector3(-centerInCamera.x, -centerInCamera.y, distance - centerInCamera.z);
    }

    private void PlayDeathScream()
    {
        if (playerCamera == null) return;
        if (deathScreamSource == null) deathScreamSource = playerCamera.gameObject.AddComponent<AudioSource>();
        deathScreamSource.Stop();
        deathScreamSource.clip = null;
        deathScreamSource.loop = false;
        deathScreamSource.spatialBlend = 0f;
        deathScreamSource.volume = 1f;
        AudioClip[] clips = Resources.LoadAll<AudioClip>("scream");
        AudioClip clip = clips != null && clips.Length > 0 ? clips[0] : CreateFallbackDeathScream();
        Debug.Log("Death scream playing: " + clip.name, this);
        deathScreamSource.PlayOneShot(clip, 1f);
    }

    private static AudioClip CreateFallbackDeathScream()
    {
        const int sampleRate = 22050;
        const float duration = 2f;
        int count = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[count];
        float phase = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Sin(Mathf.PI * t / duration);
            float frequency = 520f + 170f * Mathf.Sin(t * 2.1f) + 65f * Mathf.Sin(t * 4.7f);
            phase += 2f * Mathf.PI * frequency / sampleRate;
            samples[i] = (Mathf.Sin(phase) * 0.56f + Mathf.Sin(phase * 2.01f) * 0.25f + Mathf.Sin(phase * 4f) * 0.12f) * envelope * 0.8f;
        }
        AudioClip clip = AudioClip.Create("Original Death Scream Fallback", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void RestartCurrentScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex >= 0) SceneManager.LoadScene(activeScene.buildIndex);
        else SceneManager.LoadScene(activeScene.name);
    }

    private void UpdateTabCursor()
    {
        if (deathSequenceActive || deathFadeAlpha > 0.01f || deathFinalScreen)
        {
            tabCursorActive = false;
            if (deathFinalScreen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            return;
        }
        Keyboard keyboard = Keyboard.current;
        bool tabHeld = keyboard != null && keyboard.tabKey.isPressed;
        bool blackoutActive = fireSequence != null && fireSequence.IsBlackoutSequenceActive;
        if (tabHeld && !blackoutActive)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            tabCursorActive = true;
        }
        else if (tabCursorActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            tabCursorActive = false;
        }
    }

    public void RemoveTask()
    {
        taskVisible = false;
        taskCompleted = false;
        taskText = null;
        pendingTaskText = null;
        dayOneTaskPending = false;
        taskFadeRemaining = 0f;
        taskIntroRemaining = 0f;
        taskIntroFadeRemaining = 0f;
    }

    private void OnPlayerWoke()
    {
        currentDay = 2;
        dayTwo = true;
        titleText = "Day 2";
        titleRemaining = 4.2f;
        startTimerAfterTitle = false;
        if (fireTarget != null && dayTwoPaper == null)
        {
            Vector3 paperPosition = fireTarget.position + fireTarget.right * 0.72f + Vector3.up * 0.045f;
            dayTwoPaper = CreatePaper("Day 2 Token Note", paperPosition, Quaternion.identity, DayTwoNoteText, false);
            dayTwoPaper.SetActive(true);
        }
    }

    private void CheckRoomExit()
    {
        if (!roomBoundsReady) return;
        bool inside = roomBounds.Contains(player.position);
        if (inside)
        {
            enteredRoom = true;
            wasInsideRoom = true;
            return;
        }

        if (!enteredRoom || !wasInsideRoom) return;
        wasInsideRoom = false;
        if (dayTwo)
        {
            if (!dayTwoThoughtShown)
            {
                dayTwoThoughtShown = true;
                QueueThought("I should go to the campsite and find out what that was.");
            }
        }
        else if (!dayOneThoughtShown)
        {
            dayOneThoughtShown = true;
            QueueThought("Where am I? Why am I here? What am I doing?");
            dayOneTaskPending = true;
        }
    }

    private bool IsVisible(Transform target, float maxDistance)
    {
        if (playerCamera == null || target == null) return false;
        Renderer targetRenderer = target.GetComponentInChildren<Renderer>();
        Vector3 point = targetRenderer != null ? targetRenderer.bounds.center : target.position;
        Vector3 offset = point - playerCamera.transform.position;
        float distance = offset.magnitude;
        if (distance > maxDistance || distance < 0.01f) return false;
        Vector3 viewport = playerCamera.WorldToViewportPoint(point);
        if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
            return false;
        if (Physics.Raycast(playerCamera.transform.position, offset / distance, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.transform;
            if (hitTransform != target && !hitTransform.IsChildOf(target)) return false;
        }
        return true;
    }

    private void FindRoomBounds()
    {
        GameObject room = GameObject.Find("Generated Room");
        if (room == null) return;
        Renderer[] renderers = room.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        roomBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) roomBounds.Encapsulate(renderers[i].bounds);
        roomBounds.Expand(new Vector3(0.5f, 0.1f, 0.5f));
        roomBoundsReady = true;
    }

    private static GameObject FindSceneObject(string objectName)
    {
        return GameObject.Find(objectName);
    }

    private GameObject CreatePaper(string objectName, Vector3 position, Quaternion rotation, string text, bool initiallyActive)
    {
        GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = objectName;
        paper.transform.position = position;
        paper.transform.rotation = rotation;
        paper.transform.localScale = new Vector3(0.48f, 0.018f, 0.32f);
        Renderer renderer = paper.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.name = objectName + " Paper Material";
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.91f, 0.87f, 0.75f));
        if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.91f, 0.87f, 0.75f));
        renderer.sharedMaterial = material;

        StoryPaperInteractable interactable = paper.AddComponent<StoryPaperInteractable>();
        interactable.Configure(this, text, objectName == "Day 2 Token Note");
        paper.SetActive(initiallyActive);
        return paper;
    }

    internal void TogglePaper(string text, bool tokenNote)
    {
        if (noteOpen)
        {
            noteOpen = false;
            RestorePlayerMovement();
            if (tokenNote)
            {
                OnTokenNoteClosed.Invoke();
                if (dayTwoPaper != null) dayTwoPaper.SetActive(false);
            }
            return;
        }

        noteOpen = true;
        if (playerControls != null)
        {
            restoreControlsEnabled = playerControls.enabled;
            playerControls.enabled = false;
        }
        if (characterController != null)
        {
            restoreControllerEnabled = characterController.enabled;
            characterController.enabled = false;
        }
        openNoteText = text;
    }

    private string openNoteText;

    private void RestorePlayerMovement()
    {
        if (playerControls != null) playerControls.enabled = restoreControlsEnabled;
        if (characterController != null) characterController.enabled = restoreControllerEnabled;
    }

    private void QueueThought(string text)
    {
        thoughtQueue.Enqueue(text);
        if (thoughtRemaining <= 0f) ShowNextThought();
    }

    private void ShowNextThought()
    {
        if (thoughtQueue.Count == 0)
        {
            thoughtText = null;
            if (!string.IsNullOrEmpty(pendingTaskText))
            {
                string nextTask = pendingTaskText;
                pendingTaskText = null;
                ShowTask(nextTask);
                return;
            }
            if (dayOneTaskPending)
            {
                dayOneTaskPending = false;
                ShowTask("Find the button to ignite the firebed.");
            }
            return;
        }
        thoughtText = thoughtQueue.Dequeue();
        thoughtRemaining = 4.2f;
    }

    private void OnGUI()
    {
        EnsureStyles();
        if (deathSequenceActive || deathFinalScreen)
        {
            DrawDeathOverlay();
            return;
        }
        if (timerActive && !escaped) DrawCountdown();
        if (escaped)
        {
            DrawEscapeScreen();
            return;
        }
        if (titleRemaining > 0f && !string.IsNullOrEmpty(titleText))
        {
            float alpha = Mathf.Clamp01(Mathf.Min(titleRemaining, 1.2f) / 1.2f);
            titleStyle.normal.textColor = new Color(BloodRed.r, BloodRed.g, BloodRed.b, alpha);
            GUI.Label(new Rect(0f, Screen.height * 0.29f, Screen.width, 150f), titleText, titleStyle);
        }
        if (!string.IsNullOrEmpty(thoughtText) && thoughtRemaining > 0f)
        {
            float alpha = Mathf.Clamp01(Mathf.Min(thoughtRemaining, 0.8f) / 0.8f);
            thoughtStyle.normal.textColor = new Color(1f, 0.93f, 0.9f, alpha);
            GUI.Label(new Rect(Screen.width * 0.08f, Screen.height - 125f, Screen.width * 0.84f, 70f), thoughtText, thoughtStyle);
        }
        if (taskVisible && !noteOpen && (fireSequence == null || !fireSequence.IsBlackoutSequenceActive))
            DrawTaskTracker();
        if (!noteOpen)
        {
            if (deathFadeAlpha > 0f) DrawDeathFade();
            return;
        }

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        float width = Mathf.Min(Screen.width * 0.74f, 760f);
        float height = Mathf.Min(Screen.height * 0.56f, 390f);
        Rect note = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.color = new Color(0.9f, 0.86f, 0.73f, 1f);
        GUI.DrawTexture(note, Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(note.x + 40f, note.y + 36f, width - 80f, height - 100f), openNoteText, noteStyle);
        GUI.Label(new Rect(note.x, note.yMax - 56f, width, 36f), "Press E to close", hintStyle);
        if (deathFadeAlpha > 0f) DrawDeathFade();
    }

    private void DrawDeathOverlay()
    {
        if (deathGhostVisible)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.42f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (deathGhost == null) DrawFallbackGhost();
            return;
        }

        DrawDeathFade();
        if (string.IsNullOrEmpty(deathMessage)) return;
        titleStyle.normal.textColor = new Color(0.68f, 0.012f, 0.035f, 1f);
        if (deathFinalScreen)
        {
            GUI.Label(new Rect(Screen.width * 0.06f, Screen.height * 0.25f, Screen.width * 0.88f, Screen.height * 0.32f), deathMessage, titleStyle);
            Rect restart = new Rect(Screen.width * 0.5f - 100f, Screen.height * 0.69f, 200f, 54f);
            if (GUI.Button(restart, "Restart")) RestartCurrentScene();
        }
        else
        {
            GUI.Label(new Rect(0f, Screen.height * 0.37f, Screen.width, Screen.height * 0.22f), deathMessage, titleStyle);
        }
    }

    private void DrawDeathFade()
    {
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(deathFadeAlpha));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void DrawFallbackGhost()
    {
        if (ghostEllipseTexture == null) ghostEllipseTexture = CreateGhostEllipseTexture();
        float width = Screen.width;
        float height = Screen.height;
        Color old = GUI.color;
        GUI.color = new Color(0.84f, 0.88f, 0.9f, 0.96f);
        GUI.DrawTexture(new Rect(width * 0.18f, height * 0.37f, width * 0.64f, height * 0.98f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.16f, height * 0.04f, width * 0.68f, height * 0.76f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.2f, height * 0.82f, width * 0.24f, height * 0.3f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.39f, height * 0.84f, width * 0.22f, height * 0.3f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.57f, height * 0.82f, width * 0.24f, height * 0.3f), ghostEllipseTexture);
        GUI.color = new Color(0.045f, 0.012f, 0.025f, 1f);
        GUI.DrawTexture(new Rect(width * 0.33f, height * 0.31f, width * 0.14f, height * 0.19f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.53f, height * 0.31f, width * 0.14f, height * 0.19f), ghostEllipseTexture);
        GUI.DrawTexture(new Rect(width * 0.455f, height * 0.49f, width * 0.09f, height * 0.12f), ghostEllipseTexture);
        GUI.color = old;
    }

    private static Texture2D CreateGhostEllipseTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        texture.name = "Runtime Ghost Ellipse";
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / (size * 0.5f) - 1f;
                float dy = (y + 0.5f) / (size * 0.5f) - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = 1f - Mathf.SmoothStep(0.88f, 1f, distance);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void DrawCountdown()
    {
        int totalSeconds = Mathf.CeilToInt(timerRemaining);
        string text = (totalSeconds / 60).ToString("0") + ":" + (totalSeconds % 60).ToString("00");
        float margin = Mathf.Clamp(Screen.width * 0.025f, 12f, 36f);
        float width = Mathf.Clamp(Screen.width * 0.15f, 100f, 190f);
        float height = Mathf.Clamp(Screen.height * 0.06f, 42f, 68f);
        Rect rect = new Rect(margin, margin, width, height);
        Color old = GUI.color;
        GUI.color = new Color(0.03f, 0.01f, 0.015f, 0.76f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.78f, 0.78f, 1f);
        GUI.Label(rect, text, timerStyle);
        GUI.color = old;
    }

    private void DrawEscapeScreen()
    {
        Color old = GUI.color;
        GUI.color = new Color(0.015f, 0f, 0.008f, 0.76f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        float width = Mathf.Min(Screen.width * 0.6f, 620f);
        float height = Mathf.Min(Screen.height * 0.35f, 260f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.color = new Color(0.13f, 0.025f, 0.035f, 0.97f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = old;
        titleStyle.normal.textColor = BloodRed;
        GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, panel.height * 0.52f), "You escaped!", titleStyle);
        Rect restart = new Rect(panel.center.x - 90f, panel.yMax - 78f, 180f, 48f);
        if (GUI.Button(restart, "Restart")) RestartCurrentScene();
    }

    private void DrawTaskTracker()
    {
        Rect icon = GetDiamondRect();
        float pop = taskAge < 0.38f ? EaseOutBack(Mathf.Clamp01(taskAge / 0.38f)) : 1f;
        float iconSize = icon.width * pop;
        float fontSize = Mathf.Clamp(Screen.height * 0.024f, 15f, 27f);
        float baseAlpha = taskCompleted ? Mathf.Clamp01(taskFadeRemaining / 1.25f) : 1f;
        float introAlpha = taskIntroRemaining > 0f ? 1f : Mathf.Clamp01(taskIntroFadeRemaining / 0.8f);
        bool hovered = IsDiamondHovered(icon);
        bool showText = taskCompleted || introAlpha > 0f || hovered;
        float textAlpha = taskCompleted ? baseAlpha : (hovered && introAlpha <= 0f ? 1f : introAlpha);

        Color oldColor = GUI.color;
        Matrix4x4 oldMatrix = GUI.matrix;
        Vector2 center = icon.center;

        GUI.color = new Color(0.6f, 0.005f, 0.02f, baseAlpha * 0.18f);
        DrawDiamond(center, iconSize * 1.9f);
        GUI.color = new Color(0.92f, 0.025f, 0.045f, baseAlpha * 0.38f);
        DrawDiamond(center, iconSize * 1.35f);
        GUI.color = new Color(1f, 0.08f, 0.11f, baseAlpha);
        DrawDiamond(center, iconSize * 0.82f);
        if (taskCompleted)
        {
            GUI.color = new Color(1f, 0.9f, 0.86f, baseAlpha);
            DrawCheckmark(center, iconSize * 0.68f);
        }
        GUI.matrix = oldMatrix;
        float hintSize = Mathf.Clamp(Screen.height * 0.012f, 9f, 12f);
        GUIStyle tabStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(hintSize),
            fontStyle = FontStyle.Bold
        };
        GUI.color = new Color(1f, 0.8f, 0.8f, baseAlpha * 0.85f);
        GUI.Label(new Rect(icon.x - 4f, icon.yMax + 1f, icon.width + 8f, hintSize + 4f), "Tab", tabStyle);

        if (showText && textAlpha > 0f)
        {
            float margin = Mathf.Clamp(Screen.width * 0.018f, 8f, 24f);
            float gap = Mathf.Clamp(Screen.width * 0.018f, 8f, 20f);
            float maxTextWidth = Mathf.Min(Screen.width * 0.56f, 480f);
            float textX = Mathf.Max(margin, icon.xMin - gap - maxTextWidth);
            float textWidth = Mathf.Max(0f, icon.xMin - gap - textX);
            float textHeight = Mathf.Max(icon.height * 2.2f, fontSize * 2.4f);
            float textY = Mathf.Clamp(icon.center.y - textHeight * 0.5f, 2f, Screen.height - textHeight - 2f);
            GUI.color = new Color(1f, 0.91f, 0.88f, baseAlpha * textAlpha);
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                wordWrap = true,
                fontSize = Mathf.RoundToInt(fontSize),
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(textX, textY, textWidth, textHeight), taskText, style);
        }
        GUI.color = oldColor;
    }

    private Rect GetDiamondRect()
    {
        float size = Mathf.Clamp(Screen.height * 0.021f, 12f, 22f);
        float margin = Mathf.Clamp(Screen.width * 0.012f, 6f, 14f);
        return new Rect(Screen.width - margin - size, margin, size, size);
    }

    private bool IsDiamondHovered(Rect icon)
    {
        if (!tabCursorActive || Mouse.current == null) return false;
        Vector2 mouse = Mouse.current.position.ReadValue();
        mouse.y = Screen.height - mouse.y;
        return icon.Contains(mouse);
    }

    private static void DrawCheckmark(Vector2 center, float size)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, center + new Vector2(-size * 0.12f, size * 0.02f));
        GUI.DrawTexture(new Rect(center.x - size * 0.25f, center.y, size * 0.14f, size * 0.42f), Texture2D.whiteTexture);
        GUI.matrix = old;
        GUIUtility.RotateAroundPivot(-45f, center);
        GUI.DrawTexture(new Rect(center.x - size * 0.02f, center.y - size * 0.12f, size * 0.14f, size * 0.58f), Texture2D.whiteTexture);
        GUIUtility.RotateAroundPivot(45f, center);
    }

    private static void DrawDiamond(Vector2 center, float size)
    {
        GUIUtility.RotateAroundPivot(45f, center);
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), Texture2D.whiteTexture);
        GUIUtility.RotateAroundPivot(-45f, center);
    }

    private static float EaseOutBack(float value)
    {
        const float overshoot = 1.70158f;
        float shifted = value - 1f;
        return 1f + (1f + overshoot) * shifted * shifted * shifted + overshoot * shifted * shifted;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Screen.height / 6, 64, 150),
            fontStyle = FontStyle.BoldAndItalic
        };
        if (bloodFont != null) titleStyle.font = bloodFont;
        noteStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Screen.height / 27, 24, 38),
            wordWrap = true,
            richText = true
        };
        noteStyle.normal.textColor = new Color(0.16f, 0.09f, 0.07f);
        thoughtStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Screen.height / 30, 24, 40),
            wordWrap = true,
            fontStyle = FontStyle.Italic
        };
        hintStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        hintStyle.normal.textColor = new Color(0.2f, 0.1f, 0.08f);
        timerStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Screen.height / 22, 22, 46),
            fontStyle = FontStyle.Bold
        };
        timerStyle.normal.textColor = new Color(1f, 0.8f, 0.8f);
    }
}
