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

    private Transform player;
    private FirstPersonController playerControls;
    private CharacterController characterController;
    private Camera playerCamera;
    private Transform fireTarget;
    private TowerButtonInteractable towerButton;
    private TowerFireSequence fireSequence;
    private GameObject tokenObject;
    private GameObject exitGateRoot;
    private GameObject[] fallbackGateParts = new GameObject[0];
    private GameObject exitGateInteractionObject;
    private bool wakeListenerBound;
    private bool buttonListenerBound;
    private bool tabCursorActive;
    private bool blackoutWasActive;
    private bool tokenHuntStarted;
    private bool timerActive;
    private bool hasToken;
    private bool timeExpired;
    private bool escaped;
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
    private bool restoreControlsEnabled;
    private bool restoreControllerEnabled;
    private float titleRemaining;
    private float thoughtRemaining;
    private float timerRemaining;
    private float taskAge;
    private float taskFadeRemaining;
    private float taskIntroRemaining;
    private float taskIntroFadeRemaining;
    private string titleText;
    private string thoughtText;
    private string taskText;
    private string pendingTaskText;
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
        if (timerActive && !noteOpen && !escaped)
        {
            timerRemaining = Mathf.Max(0f, timerRemaining - Time.unscaledDeltaTime);
            if (timerRemaining <= 0f) ExpireTokenHunt();
        }
        if (titleRemaining > 0f) titleRemaining -= Time.unscaledDeltaTime;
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

        if (noteOpen || player == null) return;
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
        if (tokenHuntStarted || escaped) return;
        tokenHuntStarted = true;
        timerActive = true;
        timerRemaining = 180f;
        timeExpired = false;
        hasToken = false;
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

    private void RestartCurrentScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex >= 0) SceneManager.LoadScene(activeScene.buildIndex);
        else SceneManager.LoadScene(activeScene.name);
    }

    private void UpdateTabCursor()
    {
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
        dayTwo = true;
        titleText = "Day 2";
        titleRemaining = 4.2f;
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
            if (tokenNote) OnTokenNoteClosed.Invoke();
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
        if (tokenHuntStarted && !escaped) DrawCountdown();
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
        if (!noteOpen) return;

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
