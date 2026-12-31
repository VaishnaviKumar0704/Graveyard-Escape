using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TowerFireSequence : MonoBehaviour
{
    private const float TriggerDistance = 4f;
    private static readonly Color BloodRed = new Color(0.46f, 0.006f, 0.018f, 1f);

    private TowerButtonInteractable button;
    private Transform fireTarget;
    private ParticleSystem flames;
    private Light fireLight;
    private AudioSource scream;
    private FirstPersonController playerControls;
    private PlayerInteraction playerInteraction;
    private CharacterController characterController;
    private Transform playerTransform;
    private float fadeAlpha;
    private bool fireStarted;
    private bool sequenceStarted;
    private bool sequenceComplete;
    private bool wallsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallAtPlayStart()
    {
        TowerFireSequence sequence = Object.FindFirstObjectByType<TowerFireSequence>();
        if (sequence == null)
        {
            GameObject host = new GameObject("Tower Fire Sequence Runtime");
            sequence = host.AddComponent<TowerFireSequence>();
        }
        sequence.BindButton();
    }

    private void Awake()
    {
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            playerTransform = player.transform;
            playerControls = player.GetComponent<FirstPersonController>();
            playerInteraction = player.GetComponent<PlayerInteraction>();
            if (playerInteraction == null) playerInteraction = player.AddComponent<PlayerInteraction>();
            characterController = player.GetComponent<CharacterController>();
            // A play session always starts with normal movement available. The sequence
            // below temporarily disables these components only while the faint plays.
            SetControlsEnabled(true);
        }

        GameObject target = GameObject.Find("BurningThing");
        if (target == null)
        {
            GameObject fireSpot = GameObject.Find("FireSpot");
            if (fireSpot != null)
            {
                target = new GameObject("BurningThing");
                target.transform.SetParent(fireSpot.transform, false);
            }
        }
        if (target != null)
        {
            fireTarget = target.transform;
            CreateFireEffect(fireTarget);
        }
    }

    private void OnDestroy()
    {
        if (button != null) button.OnPressed.RemoveListener(BeginFire);
    }

    private void Update()
    {
        if (!fireStarted || sequenceStarted || sequenceComplete || playerTransform == null || fireTarget == null)
            return;
        if ((playerTransform.position - fireTarget.position).sqrMagnitude <= TriggerDistance * TriggerDistance)
            StartCoroutine(PlayBlackoutSequence());
    }

    private void BindButton()
    {
        TowerButtonInteractable found = Object.FindFirstObjectByType<TowerButtonInteractable>();
        if (button == found) return;
        if (button != null) button.OnPressed.RemoveListener(BeginFire);
        button = found;
        if (button != null) button.OnPressed.AddListener(BeginFire);
    }

    private void BeginFire()
    {
        if (fireStarted || sequenceStarted || sequenceComplete) return;
        if (fireTarget == null) return;
        fireStarted = true;
        if (flames != null) flames.Play(true);
        if (fireLight != null) fireLight.enabled = true;

        if (scream == null)
        {
            scream = fireTarget.gameObject.AddComponent<AudioSource>();
            AudioClip[] clips = Resources.LoadAll<AudioClip>("scream");
            scream.clip = clips != null && clips.Length > 0 ? clips[0] : MakePlaceholderScream();
            Debug.Log("Tower fire scream playing: " + scream.clip.name, this);
            scream.playOnAwake = false;
            scream.loop = true;
            scream.spatialBlend = 1f;
            scream.dopplerLevel = 0f;
            scream.rolloffMode = AudioRolloffMode.Logarithmic;
            scream.minDistance = 1.5f;
            scream.maxDistance = 85f;
            scream.volume = 0.9f;
        }
        scream.Play();
    }

    private void CreateFireEffect(Transform target)
    {
        GameObject effect = new GameObject("Tower Sequence Fire Effect");
        effect.transform.SetParent(target, false);
        effect.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        effect.transform.localScale = Vector3.one * 2.5f;
        effect.SetActive(false);

        GameObject flameObject = new GameObject("Flames");
        flameObject.transform.SetParent(effect.transform, false);
        flames = flameObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = flames.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.025f, 0.008f), new Color(1f, 0.42f, 0.025f));
        main.gravityModifier = -0.18f;
        main.maxParticles = 180;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = flames.emission;
        emission.rateOverTime = 100f;
        ParticleSystem.ShapeModule shape = flames.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 13f;
        shape.radius = 1.25f;
        ParticleSystemRenderer renderer = flameObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = CreateFlameMaterial();

        GameObject lightObject = new GameObject("Flickering Fire Light");
        lightObject.transform.SetParent(effect.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.8f, 0f);
        fireLight = lightObject.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1f, 0.19f, 0.025f);
        fireLight.intensity = 8.5f;
        fireLight.range = 36f;
        fireLight.shadows = LightShadows.None;
        fireLight.enabled = false;

        effect.SetActive(true);
        flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void LateUpdate()
    {
        if (fireStarted && !sequenceStarted && fireLight != null)
            fireLight.intensity = 4.4f + Mathf.PerlinNoise(Time.time * 10f, 0.31f) * 2.2f;
    }

    private static Material CreateFlameMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material material = new Material(shader);
        material.name = "Runtime Fire Billboards";
        Texture2D softDisc = new Texture2D(32, 32, TextureFormat.RGBA32, false, true);
        softDisc.name = "Runtime Fire Soft Disc";
        softDisc.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x + 0.5f) / 16f - 1f;
                float dy = (y + 0.5f) / 16f - 1f;
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * 32 + x] = new Color(1f, 1f, 1f, alpha);
            }
        softDisc.SetPixels(pixels);
        softDisc.Apply(false, true);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", softDisc);
        else if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", softDisc);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        material.renderQueue = 3000;
        return material;
    }

    private static AudioClip MakePlaceholderScream()
    {
        const int rate = 22050;
        const float duration = 3f;
        int sampleCount = Mathf.RoundToInt(rate * duration);
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)rate;
            float envelope = Mathf.Sin(Mathf.PI * t / duration);
            float fundamental = 470f + 145f * Mathf.Sin(t * 1.9f) + 60f * Mathf.Sin(t * 4.3f);
            phase += 2f * Mathf.PI * fundamental / rate;
            float voice = Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 2.03f) * 0.23f + Mathf.Sin(phase * 3.97f) * 0.1f;
            float rasp = (Mathf.PerlinNoise(t * 73f, 5.2f) - 0.5f) * 0.18f;
            samples[i] = (voice + rasp) * envelope * 0.62f;
        }
        AudioClip clip = AudioClip.Create("Generated Scream Placeholder", sampleCount, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private IEnumerator PlayBlackoutSequence()
    {
        sequenceStarted = true;
        fireStarted = false;
        if (scream != null) scream.Stop();
        if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (fireLight != null) fireLight.enabled = false;
        try
        {
            SetControlsEnabled(false);
            yield return Fade(0f, 1f, 0.65f);
            yield return new WaitForSeconds(5f);

            MovePlayerToBed();
            CloseRoomDoor();
            TurnRoomWallsBloodRed();
            yield return new WaitForSeconds(0.25f);
            yield return Fade(1f, 0f, 2.4f);
            sequenceComplete = true;
        }
        finally
        {
            fadeAlpha = 0f;
            SetControlsEnabled(true);
        }
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;
        fadeAlpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            fadeAlpha = Mathf.SmoothStep(from, to, t);
            yield return null;
        }
        fadeAlpha = to;
    }

    private void SetControlsEnabled(bool enabled)
    {
        if (playerControls != null) playerControls.enabled = enabled;
        if (playerInteraction != null) playerInteraction.enabled = enabled;
        if (characterController != null) characterController.enabled = enabled;
    }

    private void MovePlayerToBed()
    {
        GameObject bed = GameObject.Find("Bed Mattress");
        if (playerTransform == null || bed == null) return;
        Renderer bedRenderer = bed.GetComponent<Renderer>();
        if (bedRenderer == null) bedRenderer = bed.GetComponentInChildren<Renderer>();
        if (bedRenderer == null) return;

        bool controllerWasEnabled = characterController != null && characterController.enabled;
        if (characterController != null) characterController.enabled = false;
        Vector3 destination = bedRenderer.bounds.center;
        destination.y = bedRenderer.bounds.max.y + 0.04f;
        playerTransform.position = destination;
        playerTransform.rotation = Quaternion.Euler(0f, bed.transform.eulerAngles.y, 0f);
        if (characterController != null) characterController.enabled = controllerWasEnabled;
    }

    private static void CloseRoomDoor()
    {
        GameObject hinge = GameObject.Find("Wooden Door Hinge");
        if (hinge == null) return;
        DoorInteractable door = hinge.GetComponent<DoorInteractable>();
        if (door != null) door.CloseDoor();
    }

    private void TurnRoomWallsBloodRed()
    {
        if (wallsChanged) return;
        GameObject room = GameObject.Find("Generated Room");
        if (room == null) return;
        Renderer[] renderers = room.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].gameObject.name.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            Material[] originals = renderers[i].sharedMaterials;
            Material[] copies = new Material[originals.Length];
            for (int m = 0; m < originals.Length; m++)
            {
                if (originals[m] == null) continue;
                Material copy = new Material(originals[m]);
                copy.name = originals[m].name + " (Blood Red Runtime)";
                if (copy.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", null);
                if (copy.HasProperty("_MainTex")) copy.SetTexture("_MainTex", null);
                if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", BloodRed);
                if (copy.HasProperty("_Color")) copy.SetColor("_Color", BloodRed);
                if (copy.HasProperty("_Metallic")) copy.SetFloat("_Metallic", 0f);
                if (copy.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", 0.16f);
                copies[m] = copy;
            }
            renderers[i].sharedMaterials = copies;
        }
        wallsChanged = true;
    }

    private void OnGUI()
    {
        if (fadeAlpha <= 0f) return;
        Color oldColor = GUI.color;
        int oldDepth = GUI.depth;
        GUI.depth = -1000;
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(fadeAlpha));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.blackTexture);
        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}
