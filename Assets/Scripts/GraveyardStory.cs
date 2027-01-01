using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class GraveyardStory : MonoBehaviour
{
    private const string DayOneNoteText = "You are a graveyard watchkeeper. You have 5 days to exit, or you will stay here as the graveyard watchman forever.";
    private const string DayTwoNoteText = "A token is hidden somewhere. You have 1 minute 30 seconds to find it, open the gate and exit.";
    private const float TokenHuntDurationSeconds = 90f;
    private static readonly Color BloodRed = new Color(0.48f, 0.012f, 0.035f, 1f);

    public static GraveyardStory Instance { get; private set; }
    public UnityEvent OnTokenNoteClosed = new UnityEvent();
    public UnityEvent TimeExpired = new UnityEvent();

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
    private VideoPlayer jumpScareVideo;
    private VideoPlayer escapeVideo;
    private AudioSource jumpScareVideoAudio;
    private AudioSource escapeVideoAudio;
    private Canvas videoCanvas;
    private RawImage videoOverlay;
    private RenderTexture jumpScareTexture;
    private RenderTexture escapeTexture;
    private readonly List<Transform> gateHinges = new List<Transform>();
    private readonly List<Quaternion> gateClosedRotations = new List<Quaternion>();
    private readonly List<float> gateSwingDirections = new List<float>();
    private GameObject escapeCar;
    private GameObject escapeRoute;
    private Coroutine gateOpeningRoutine;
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
    private bool escapeSequenceActive;
    private bool deathSequenceActive;
    private bool deathFinalScreen;
    private bool deathGhostVisible;
    private bool videoOverlayActive;
    private bool gateOpen;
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
    private float taskReminderRemaining;
    private float escapeEndingRemaining;
    private int escapeEndingStage;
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
    private readonly HashSet<VideoPlayer> failedVideos = new HashSet<VideoPlayer>();
    private readonly HashSet<VideoPlayer> finishedVideos = new HashSet<VideoPlayer>();
    private readonly HashSet<VideoPlayer> renderedFrames = new HashSet<VideoPlayer>();
    private Bounds escapeRouteBounds;
    private Vector3 escapeCarTargetPoint;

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

        CreateVideoOverlay();
        PrepareVideo("JumpScare", out jumpScareVideo, out jumpScareVideoAudio, out jumpScareTexture);
        PrepareVideo("Escape", out escapeVideo, out escapeVideoAudio, out escapeTexture);

        OnTokenNoteClosed.AddListener(StartTokenHunt);
        TimeExpired.AddListener(BeginDeathSequence);
        SetupExitGateInteraction();
        SetupEscapeCarInteraction();
        SetupGateHinges();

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
        if (jumpScareVideo != null) jumpScareVideo.Stop();
        if (escapeVideo != null) escapeVideo.Stop();
        if (jumpScareTexture != null) { jumpScareTexture.Release(); Destroy(jumpScareTexture); }
        if (escapeTexture != null) { escapeTexture.Release(); Destroy(escapeTexture); }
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
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.tKey.wasPressedThisFrame && taskVisible && !taskCompleted &&
            !noteOpen && !deathSequenceActive && !deathFinalScreen && !videoOverlayActive)
            taskReminderRemaining = 4f;
        if (taskReminderRemaining > 0f)
            taskReminderRemaining = Mathf.Max(0f, taskReminderRemaining - Time.unscaledDeltaTime);
        if (escapeEndingStage == 1)
        {
            escapeEndingRemaining -= Time.unscaledDeltaTime;
            if (escapeEndingRemaining <= 0f) escapeEndingStage = 2;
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

        if (noteOpen || deathSequenceActive || deathFinalScreen || escaped || escapeSequenceActive || player == null) return;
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
        taskReminderRemaining = 0f;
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
        timerRemaining = TokenHuntDurationSeconds;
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
        if (exitGateRoot == null)
        {
            Debug.LogWarning("ExitGate was not found; gate interaction is unavailable.", this);
            return;
        }

        fallbackGateParts = new[] { exitGateRoot };
        exitGateInitiallyActive = exitGateRoot.activeSelf;
        Bounds gateBounds = GetCombinedRenderBounds(exitGateRoot);
        if (gateBounds.size == Vector3.zero)
            gateBounds = new Bounds(exitGateRoot.transform.position, Vector3.one * 2f);

        exitGateInteractionObject = new GameObject("ExitGate Interaction Point");
        exitGateInteractionObject.transform.position = gateBounds.center;
        exitGateInteractionObject.AddComponent<ExitGateStoryInteractable>().Configure(this, gateBounds);
    }

    private void SetupGateHinges()
    {
        if (exitGateRoot == null) return;
        List<GameObject> doors = new List<GameObject>();
        for (int i = 0; i < exitGateRoot.transform.childCount; i++)
        {
            GameObject child = exitGateRoot.transform.GetChild(i).gameObject;
            if (child.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
            string name = child.name.ToLowerInvariant();
            if ((name.Contains("door") && !name.Contains("frame")) || name.Contains("leaf") || name.EndsWith("_l") || name.EndsWith("_r"))
                doors.Add(child);
        }
        if (doors.Count < 2)
        {
            doors.Clear();
            for (int i = 0; i < exitGateRoot.transform.childCount; i++)
            {
                GameObject child = exitGateRoot.transform.GetChild(i).gameObject;
                if (child.GetComponentsInChildren<Renderer>(true).Length > 0) doors.Add(child);
            }
        }
        if (doors.Count == 0) doors.Add(exitGateRoot);

        Bounds firstBounds = GetCombinedRenderBounds(doors[0]);
        Vector3 firstCenter = exitGateRoot.transform.InverseTransformPoint(firstBounds.center);
        Vector3 secondCenter = doors.Count > 1
            ? exitGateRoot.transform.InverseTransformPoint(GetCombinedRenderBounds(doors[1]).center)
            : firstCenter + Vector3.right;
        bool alongX = Mathf.Abs(secondCenter.x - firstCenter.x) >= Mathf.Abs(secondCenter.z - firstCenter.z);
        float assemblyCenter = 0f;
        for (int i = 0; i < doors.Count; i++)
            assemblyCenter += alongX
                ? exitGateRoot.transform.InverseTransformPoint(GetCombinedRenderBounds(doors[i]).center).x
                : exitGateRoot.transform.InverseTransformPoint(GetCombinedRenderBounds(doors[i]).center).z;
        assemblyCenter /= doors.Count;

        for (int i = 0; i < doors.Count; i++)
        {
            Bounds worldBounds = GetCombinedRenderBounds(doors[i]);
            Bounds localBounds = WorldBoundsToLocal(exitGateRoot.transform, worldBounds);
            EnsureBoundsCollider(doors[i], worldBounds);
            float center = alongX ? localBounds.center.x : localBounds.center.z;
            float extent = alongX ? localBounds.extents.x : localBounds.extents.z;
            bool isLowSide = center < assemblyCenter;
            Vector3 pivotLocal = localBounds.center;
            if (alongX) pivotLocal.x = center + (isLowSide ? -extent : extent);
            else pivotLocal.z = center + (isLowSide ? -extent : extent);
            AddGateHinge(doors[i], exitGateRoot.transform.TransformPoint(pivotLocal));
        }
    }

    private static Bounds GetCombinedRenderBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static void EnsureBoundsCollider(GameObject target, Bounds worldBounds)
    {
        if (target.GetComponentsInChildren<Collider>(true).Length > 0) return;
        BoxCollider box = target.AddComponent<BoxCollider>();
        Bounds localBounds = WorldBoundsToLocal(target.transform, worldBounds);
        box.center = localBounds.center;
        box.size = new Vector3(Mathf.Max(0.25f, localBounds.size.x), Mathf.Max(0.25f, localBounds.size.y), Mathf.Max(0.25f, localBounds.size.z));
    }

    private void AddGateHinge(GameObject leafObject, Vector3 pivotPosition)
    {
        Transform leaf = leafObject.transform;
        Transform originalParent = leaf.parent;
        Vector3 swingDirectionLocal = escapeCar != null
            ? exitGateRoot.transform.InverseTransformPoint(escapeCarTargetPoint) - exitGateRoot.transform.InverseTransformPoint(exitGateInteractionObject.transform.position)
            : Vector3.forward;
        swingDirectionLocal.y = 0f;
        swingDirectionLocal.Normalize();
        Vector3 leafFromPivot = exitGateRoot.transform.InverseTransformPoint(GetCombinedRenderBounds(leafObject).center) -
            exitGateRoot.transform.InverseTransformPoint(pivotPosition);
        leafFromPivot.y = 0f;
        Vector3 rotationalMotionTowardPositive = Vector3.Cross(Vector3.up, leafFromPivot);
        float swingDirection = Vector3.Dot(rotationalMotionTowardPositive, swingDirectionLocal) >= 0f ? 1f : -1f;
        GameObject hingeObject = new GameObject("Runtime Exit Gate Hinge " + leafObject.name);
        Transform hinge = hingeObject.transform;
        hinge.SetParent(originalParent, true);
        hinge.position = pivotPosition;
        hinge.rotation = exitGateRoot.transform.rotation;
        leaf.SetParent(hinge, true);
        gateHinges.Add(hinge);
        gateClosedRotations.Add(hinge.localRotation);
        gateSwingDirections.Add(swingDirection);
    }

    private IEnumerator SwingGateOpen()
    {
        const float duration = 1.15f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            for (int i = 0; i < gateHinges.Count; i++)
            {
                gateHinges[i].localRotation = gateClosedRotations[i] * Quaternion.Euler(0f, gateSwingDirections[i] * 105f * t, 0f);
            }
            yield return null;
        }
        gateOpeningRoutine = null;
    }

    private void ResetGateState()
    {
        gateOpen = false;
        if (gateOpeningRoutine != null)
        {
            StopCoroutine(gateOpeningRoutine);
            gateOpeningRoutine = null;
        }
        for (int i = 0; i < gateHinges.Count; i++)
            if (gateHinges[i] != null) gateHinges[i].localRotation = gateClosedRotations[i];
        if (exitGateRoot != null) exitGateRoot.SetActive(exitGateInitiallyActive);
        else
            for (int i = 0; i < fallbackGateParts.Length; i++)
                if (fallbackGateParts[i] != null)
                    fallbackGateParts[i].SetActive(i < fallbackGateInitiallyActive.Length && fallbackGateInitiallyActive[i]);
        if (escapeRoute != null) escapeRoute.SetActive(false);
    }

    private void SetupEscapeCarInteraction()
    {
        escapeCar = FindSceneObject("EscapeCar");
        if (escapeCar == null)
        {
            Debug.LogWarning("EscapeCar was not found in this scene; the car interaction and route could not be created.", this);
            return;
        }

        EscapeCarStoryInteractable interactable = escapeCar.GetComponent<EscapeCarStoryInteractable>();
        if (interactable == null) interactable = escapeCar.AddComponent<EscapeCarStoryInteractable>();
        Renderer[] carRenderers = escapeCar.GetComponentsInChildren<Renderer>(true);
        bool hasCarBounds = carRenderers.Length > 0;
        Bounds carBounds = hasCarBounds ? carRenderers[0].bounds : new Bounds(escapeCar.transform.position, Vector3.zero);
        for (int i = 1; i < carRenderers.Length; i++) carBounds.Encapsulate(carRenderers[i].bounds);
        Vector3 interactionPoint = hasCarBounds ? carBounds.center : escapeCar.transform.position;
        escapeCarTargetPoint = interactionPoint;
        if (escapeCar.GetComponentsInChildren<Collider>(true).Length == 0)
        {
            BoxCollider box = escapeCar.AddComponent<BoxCollider>();
            Bounds localBounds = WorldBoundsToLocal(escapeCar.transform, carBounds);
            box.center = localBounds.center;
            box.size = new Vector3(Mathf.Max(0.25f, localBounds.size.x), Mathf.Max(0.25f, localBounds.size.y), Mathf.Max(0.25f, localBounds.size.z));
        }
        interactable.Configure(this, carBounds);
        BuildEscapeRoute(interactionPoint, hasCarBounds ? carBounds.min.y : escapeCar.transform.position.y);
        RemoveGeneratedWallsAlongEscapeRoute();
    }

    private static Bounds WorldBoundsToLocal(Transform root, Bounds worldBounds)
    {
        Vector3 first = root.InverseTransformPoint(worldBounds.min);
        Bounds local = new Bounds(first, Vector3.zero);
        for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
                for (int z = 0; z <= 1; z++)
                {
                    Vector3 corner = new Vector3(x == 0 ? worldBounds.min.x : worldBounds.max.x,
                        y == 0 ? worldBounds.min.y : worldBounds.max.y,
                        z == 0 ? worldBounds.min.z : worldBounds.max.z);
                    local.Encapsulate(root.InverseTransformPoint(corner));
                }
        return local;
    }

    private void BuildEscapeRoute(Vector3 carPoint, float carGroundY)
    {
        if (exitGateInteractionObject == null) return;
        Vector3 start = exitGateInteractionObject.transform.position;
        start.y = carGroundY;
        Vector3 delta = carPoint - start;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 1f) return;
        Vector3 forward = delta / distance;
        escapeRouteBounds = new Bounds(start, Vector3.zero);
        escapeRouteBounds.Encapsulate(carPoint);
        escapeRouteBounds.Expand(new Vector3(7f, 4f, 7f));
        Vector3 center = start + forward * (distance * 0.5f);
        center.y = carGroundY - 0.18f;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        escapeRoute = new GameObject("Runtime Escape Route");
        escapeRoute.transform.SetParent(transform, false);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Escape Route Ground";
        ground.transform.SetParent(escapeRoute.transform, true);
        ground.transform.SetPositionAndRotation(center, rotation);
        ground.transform.localScale = new Vector3(5.5f, 0.36f, distance + 3f);
        ApplyRouteMaterial(ground, new Color(0.19f, 0.20f, 0.19f));
        float barrierStart = 2.5f;
        float barrierEnd = 2f;
        float barrierLength = Mathf.Max(0f, distance - barrierStart - barrierEnd);
        if (barrierLength > 0.25f)
        {
            Vector3 barrierCenter = start + forward * (barrierStart + barrierLength * 0.5f);
            AddRouteBarrier(escapeRoute.transform, barrierCenter, rotation, -2.9f, barrierLength, "Left");
            AddRouteBarrier(escapeRoute.transform, barrierCenter, rotation, 2.9f, barrierLength, "Right");
        }
        escapeRoute.SetActive(false);
    }

    private static void ApplyRouteMaterial(GameObject item, Color color)
    {
        Renderer renderer = item.GetComponent<Renderer>();
        if (renderer == null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = "Runtime Escape Route Material", color = color };
        renderer.sharedMaterial = material;
    }

    private static void AddRouteBarrier(Transform parent, Vector3 center, Quaternion rotation,
        float side, float length, string name)
    {
        GameObject barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barrier.name = "Escape Route Safety Barrier " + name;
        barrier.transform.SetParent(parent, true);
        Vector3 sideways = rotation * Vector3.right;
        barrier.transform.SetPositionAndRotation(center + sideways * side + Vector3.up * 0.95f, rotation);
        barrier.transform.localScale = new Vector3(0.25f, 1.9f, length);
        ApplyRouteMaterial(barrier, new Color(0.12f, 0.13f, 0.13f));
        Renderer renderer = barrier.GetComponent<Renderer>();
        if (renderer != null) renderer.enabled = false;
    }

    private void RemoveGeneratedWallsAlongEscapeRoute()
    {
        if (escapeRoute == null || escapeRouteBounds.size == Vector3.zero) return;
        GameObject graveyard = FindSceneObject("Generated Graveyard");
        if (graveyard == null) return;
        Transform[] generated = graveyard.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < generated.Length; i++)
        {
            Transform item = generated[i];
            if (item == graveyard.transform || item.parent != graveyard.transform) continue;
            bool generatedPathBorder = item.name == "Combined Path Border";
            bool generatedOuterBoundary = item.name.StartsWith("Invisible Outer Boundary ", System.StringComparison.Ordinal);
            if (!generatedPathBorder && !generatedOuterBoundary) continue;

            Collider collider = item.GetComponent<Collider>();
            if (collider == null || !collider.bounds.Intersects(escapeRouteBounds)) continue;
            collider.enabled = false;
            if (generatedPathBorder)
            {
                Renderer pathBorderRenderer = item.GetComponent<Renderer>();
                if (pathBorderRenderer != null) pathBorderRenderer.enabled = false;
            }
        }
    }

    internal bool CanInteractWithExitGate => !escaped && !gateOpen;

    internal bool CanInteractWithEscapeCar => gateOpen && !escaped && !escapeSequenceActive && !deathSequenceActive;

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

        gateOpen = true;
        timerActive = false;
        RemoveTask();
        if (exitGateRoot == null)
            for (int i = 0; i < fallbackGateParts.Length; i++)
                if (fallbackGateParts[i] != null) fallbackGateParts[i].SetActive(false);
        if (escapeRoute != null) escapeRoute.SetActive(true);
        if (gateOpeningRoutine != null) StopCoroutine(gateOpeningRoutine);
        gateOpeningRoutine = StartCoroutine(SwingGateOpen());
        ShowTask("Get to the car.");
    }

    internal void InteractWithEscapeCar()
    {
        if (!CanInteractWithEscapeCar) return;
        escapeSequenceActive = true;
        timerActive = false;
        RemoveTask();
        SetPlayerControlsEnabled(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        videoOverlayActive = true;
        StartCoroutine(PlayEscapeVideo());
    }

    private IEnumerator PlayEscapeVideo()
    {
        if (escapeVideo == null)
            Debug.LogWarning("Escape ending was not shown: Resources.LoadAll<VideoClip>(\"Escape\") returned no playable clip.", this);
        yield return PlayPreparedVideo(escapeVideo, escapeVideoAudio);
        videoOverlayActive = false;
        escapeSequenceActive = false;
        if (escapeVideo != null && finishedVideos.Contains(escapeVideo))
        {
            escaped = true;
            escapeEndingStage = 1;
            escapeEndingRemaining = 1.7f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            SetPlayerControlsEnabled(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ShowTask("Get to the car.");
            Debug.LogWarning("Escape ending was not shown because the Escape video did not finish playback.", this);
        }
    }

    private void ExpireTokenHunt()
    {
        if (!timerActive) return;
        timerActive = false;
        timeExpired = true;
        SetPlayerControlsEnabled(false);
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

        videoOverlayActive = true;
        yield return PlayPreparedVideo(jumpScareVideo, jumpScareVideoAudio);
        bool usedVideo = jumpScareVideo != null && finishedVideos.Contains(jumpScareVideo);
        videoOverlayActive = false;
        if (!usedVideo)
        {
            CreateDeathGhost();
            PlayDeathScream();
            yield return new WaitForSecondsRealtime(2f);
            if (deathScreamSource != null) deathScreamSource.Stop();
            if (deathGhost != null) Destroy(deathGhost);
        }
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
        ResetGateState();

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

    private void CreateVideoOverlay()
    {
        GameObject canvasObject = new GameObject("Fullscreen Video Overlay", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        videoCanvas = canvasObject.GetComponent<Canvas>();
        videoCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        videoCanvas.overrideSorting = true;
        videoCanvas.sortingOrder = short.MaxValue;
        videoCanvas.enabled = false;

        GameObject imageObject = new GameObject("Video Image", typeof(RectTransform), typeof(RawImage));
        imageObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        videoOverlay = imageObject.GetComponent<RawImage>();
        videoOverlay.raycastTarget = false;
        videoOverlay.color = Color.white;
    }

    private void PrepareVideo(string resourcePath, out VideoPlayer video, out AudioSource audio, out RenderTexture target)
    {
        video = null;
        audio = null;
        target = null;
        VideoClip[] clips = resourcePath == "Escape"
            ? Resources.LoadAll<VideoClip>("Escape")
            : Resources.LoadAll<VideoClip>("JumpScare");
        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning("Resources.LoadAll<VideoClip>(\"" + resourcePath + "\") found no clips; the original sequence will be used.", this);
            return;
        }
        string preferredName = resourcePath == "Escape" ? "Escape" : "JumpScare";
        VideoClip clip = clips[0];
        for (int i = 0; i < clips.Length; i++)
            if (string.Equals(clips[i].name, preferredName, System.StringComparison.OrdinalIgnoreCase))
            {
                clip = clips[i];
                break;
            }
        if (clips.Length > 1 && clip == clips[0] && !string.Equals(clip.name, preferredName, System.StringComparison.OrdinalIgnoreCase))
            Debug.LogWarning("Resources/" + resourcePath + " has multiple clips but no clip named " + preferredName + "; using " + clip.name + ".", this);
        if (playerCamera == null)
        {
            Debug.LogWarning("No player camera was found for Resources/" + resourcePath + "; the original sequence will be used.", this);
            return;
        }

        GameObject host = new GameObject("Prepared Video " + clip.name);
        host.transform.SetParent(transform, false);
        audio = host.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = false;
        audio.spatialBlend = 0f;
        audio.volume = 1f;
        int width = clip.width > 0 ? (int)clip.width : 1920;
        int height = clip.height > 0 ? (int)clip.height : 1080;
        target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            name = clip.name + " Fullscreen Render Texture",
            useMipMap = false,
            autoGenerateMips = false
        };
        target.Create();
        video = host.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = false;
        video.waitForFirstFrame = true;
        video.skipOnDrop = true;
        video.source = VideoSource.VideoClip;
        video.clip = clip;
        video.renderMode = VideoRenderMode.RenderTexture;
        video.targetTexture = target;
        video.sendFrameReadyEvents = true;
        video.audioOutputMode = VideoAudioOutputMode.AudioSource;
        video.controlledAudioTrackCount = 1;
        video.EnableAudioTrack(0, true);
        video.SetTargetAudioSource(0, audio);
        video.errorReceived += OnVideoError;
        video.loopPointReached += OnVideoFinished;
        video.frameReady += OnVideoFrameReady;
        video.Prepare();
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        failedVideos.Add(source);
        Debug.LogWarning("Video " + source.name + " failed: " + message + "; the original sequence will be used.", this);
    }

    private void OnVideoFinished(VideoPlayer source)
    {
        finishedVideos.Add(source);
    }

    private void OnVideoFrameReady(VideoPlayer source, long frame)
    {
        if (frame >= 0) renderedFrames.Add(source);
    }

    private IEnumerator PlayPreparedVideo(VideoPlayer video, AudioSource videoAudio)
    {
        if (video == null || videoAudio == null)
        {
            Debug.LogWarning("Video playback could not start because its VideoPlayer or audio source was not created.", this);
            yield break;
        }
        float elapsed = 0f;
        while (!video.isPrepared && !failedVideos.Contains(video) && elapsed < 10f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!video.isPrepared || failedVideos.Contains(video))
        {
            Debug.LogWarning("Video " + video.name + " could not be prepared; the original sequence will be used.", this);
            yield break;
        }

        finishedVideos.Remove(video);
        renderedFrames.Remove(video);
        videoOverlay.texture = video.targetTexture;
        ConfigureVideoCrop(video.clip);
        videoCanvas.enabled = true;
        StopOtherGameAudio(videoAudio);
        video.Play();
        elapsed = 0f;
        bool hasPicture = false;
        while (!failedVideos.Contains(video) && elapsed < 5f)
        {
            if (renderedFrames.Contains(video))
            {
                yield return new WaitForEndOfFrame();
                if (HasVisibleVideoPixels(video.targetTexture))
                {
                    hasPicture = true;
                    break;
                }
            }
            elapsed += 0.2f;
            yield return new WaitForSecondsRealtime(0.2f);
        }
        if (!hasPicture)
        {
            failedVideos.Add(video);
            video.Stop();
            videoCanvas.enabled = false;
            Debug.LogWarning("Video " + video.name + " did not render a frame; the original sequence will be used.", this);
            yield break;
        }
        elapsed = 0f;
        while (!finishedVideos.Contains(video) && !failedVideos.Contains(video) && elapsed < 180f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!finishedVideos.Contains(video))
        {
            video.Stop();
            if (!failedVideos.Contains(video))
                Debug.LogWarning("Video " + video.name + " did not finish; the original sequence will be used.", this);
        }
        else video.Stop();
        videoCanvas.enabled = false;
        videoOverlay.texture = null;
    }

    private void ConfigureVideoCrop(VideoClip clip)
    {
        float videoAspect = clip != null && clip.height > 0 ? (float)clip.width / clip.height : 16f / 9f;
        float screenAspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
        Rect uv = new Rect(0f, 0f, 1f, 1f);
        if (screenAspect > videoAspect)
        {
            uv.height = videoAspect / screenAspect;
            uv.y = (1f - uv.height) * 0.5f;
        }
        else
        {
            uv.width = screenAspect / videoAspect;
            uv.x = (1f - uv.width) * 0.5f;
        }
        videoOverlay.uvRect = uv;
    }

    private static bool HasVisibleVideoPixels(RenderTexture source)
    {
        if (source == null || !source.IsCreated()) return false;
        RenderTexture probeTarget = RenderTexture.GetTemporary(8, 4, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D probe = new Texture2D(8, 4, TextureFormat.RGBA32, false, false);
        try
        {
            Graphics.Blit(source, probeTarget);
            RenderTexture.active = probeTarget;
            probe.ReadPixels(new Rect(0, 0, 8, 4), 0, 0, false);
            probe.Apply(false, false);
            Color[] pixels = probe.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
                if (Mathf.Max(pixels[i].r, Mathf.Max(pixels[i].g, pixels[i].b)) > 0.025f)
                    return true;
            return false;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(probeTarget);
            Destroy(probe);
        }
    }

    private static void StopOtherGameAudio(AudioSource videoAudio)
    {
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
            if (sources[i] != null && sources[i] != videoAudio)
                sources[i].Stop();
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
        taskReminderRemaining = 0f;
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
        if (videoOverlayActive) return;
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
        float height = Mathf.Min(Screen.height * 0.42f, 320f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.color = new Color(0.13f, 0.025f, 0.035f, 0.97f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = old;
        titleStyle.normal.textColor = BloodRed;
        if (escapeEndingStage == 1)
        {
            GUI.Label(new Rect(panel.x, panel.center.y - 48f, panel.width, 96f), "You escaped", titleStyle);
            return;
        }
        GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, panel.height * 0.52f), "this world", titleStyle);
        Rect restart = new Rect(panel.center.x - 90f, panel.yMax - 68f, 180f, 44f);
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
        bool reminder = taskReminderRemaining > 0f;
        bool showText = reminder || taskCompleted || introAlpha > 0f || hovered;
        float textAlpha = reminder ? 1f : (taskCompleted ? baseAlpha : (hovered && introAlpha <= 0f ? 1f : introAlpha));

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
        GUI.Label(new Rect(icon.x - 4f, icon.yMax + 1f, icon.width + 8f, hintSize + 4f), "Task", tabStyle);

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
