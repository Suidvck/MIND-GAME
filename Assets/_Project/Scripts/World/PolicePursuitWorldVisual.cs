using MindGame.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MindGame.World
{
    /// <summary>
    /// Projects civilian-report pursuit events as a compact, diegetic red/blue alert beacon
    /// above the reporting resident. The visual has no authority over pursuit rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PolicePursuitWorldVisual : MonoBehaviour
    {
        private const string GameplaySceneName = "MindGame";
        private const string TownRootName = "[World_Town]";
        private const float BeaconHeight = 2.35f;
        private const float BlinkInterval = 0.16f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private GameObject beaconRoot;
        private Transform beaconTransform;
        private Transform sourceTransform;
        private Renderer redRenderer;
        private Renderer blueRenderer;
        private Material redMaterial;
        private Material blueMaterial;
        private MaterialPropertyBlock redBlock;
        private MaterialPropertyBlock blueBlock;
        private float blinkTimer;
        private bool redLit = true;
        private bool pursuitActive;
        private string activeSourceId;

        public bool IsAlertVisible => beaconRoot != null && beaconRoot.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoaded()
        {
            SceneManager.sceneLoaded -= EnsureTownVisual;
            SceneManager.sceneLoaded += EnsureTownVisual;
        }

        private static void EnsureTownVisual(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.name != GameplaySceneName) return;

            GameObject townRoot = GameObject.Find(TownRootName);
            if (townRoot != null && townRoot.GetComponent<PolicePursuitWorldVisual>() == null)
            {
                townRoot.AddComponent<PolicePursuitWorldVisual>();
            }
        }

        private void Awake()
        {
            BuildBeacon();
        }

        private void OnEnable()
        {
            GameEvents.OnPolicePursuitUpdated += HandlePursuitUpdated;
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPolicePursuitUpdated -= HandlePursuitUpdated;
            GameEvents.OnGameEnded -= HandleGameEnded;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
        }

        private void OnDestroy()
        {
            if (redMaterial != null) Destroy(redMaterial);
            if (blueMaterial != null) Destroy(blueMaterial);
        }

        private void Update()
        {
            if (!pursuitActive || beaconRoot == null) return;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            blinkTimer += deltaTime;
            if (blinkTimer >= BlinkInterval)
            {
                blinkTimer -= BlinkInterval;
                redLit = !redLit;
                ApplyBeaconEmission();
            }
            beaconTransform.Rotate(0f, 150f * deltaTime, 0f, Space.Self);
        }

        private void HandlePursuitUpdated(PolicePursuitSnapshot snapshot)
        {
            if (!snapshot.isActive)
            {
                SetAlertVisible(false);
                return;
            }

            if (!pursuitActive || activeSourceId != snapshot.sourceNpcId)
            {
                activeSourceId = snapshot.sourceNpcId;
                sourceTransform = FindReportingResident(activeSourceId);
                AttachBeacon(sourceTransform);
            }

            pursuitActive = true;
            SetAlertVisible(true);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string details)
        {
            SetAlertVisible(false);
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.PolicePursuit) SetAlertVisible(false);
        }

        private void SetAlertVisible(bool visible)
        {
            pursuitActive = visible;
            if (beaconRoot != null && beaconRoot.activeSelf != visible)
            {
                beaconRoot.SetActive(visible);
            }

            if (!visible)
            {
                activeSourceId = null;
                sourceTransform = null;
                if (beaconRoot != null) beaconRoot.transform.SetParent(transform, false);
                if (beaconRoot != null) beaconRoot.transform.localPosition = Vector3.zero;
            }
        }

        private void AttachBeacon(Transform target)
        {
            if (beaconRoot == null) return;

            Transform parent = target != null ? target : transform;
            beaconRoot.transform.SetParent(parent, false);
            beaconRoot.transform.localPosition = target != null ? Vector3.up * BeaconHeight : Vector3.zero;
            beaconRoot.transform.localRotation = Quaternion.identity;
        }

        private static Transform FindReportingResident(string npcId)
        {
            string objectName = npcId switch
            {
                "npc_civilian_ivan" => "NPC_Ivan",
                "npc_civilian_nadia" => "NPC_Nadia",
                "npc_civilian_boris" => "NPC_Boris",
                "npc_civilian_elena" => "NPC_Elena",
                "npc_civilian_dmitri" => "NPC_Dmitri",
                _ => null
            };
            GameObject resident = string.IsNullOrEmpty(objectName) ? null : GameObject.Find(objectName);
            return resident != null ? resident.transform : null;
        }

        private void BuildBeacon()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;

            redMaterial = CreateAlertMaterial(shader, new Color(1f, 0.045f, 0.025f, 1f));
            blueMaterial = CreateAlertMaterial(shader, new Color(0.025f, 0.25f, 1f, 1f));
            redBlock = new MaterialPropertyBlock();
            blueBlock = new MaterialPropertyBlock();

            beaconRoot = new GameObject("PolicePursuitAlertBeacon");
            beaconRoot.transform.SetParent(transform, false);
            beaconRoot.SetActive(false);
            beaconTransform = beaconRoot.transform;

            CreateBeaconPart("BeaconMast", PrimitiveType.Cube, Vector3.zero,
                new Vector3(0.045f, 0.48f, 0.045f), redMaterial, out _);
            CreateBeaconPart("BeaconRed", PrimitiveType.Cube, new Vector3(-0.12f, 0.25f, 0f),
                new Vector3(0.18f, 0.13f, 0.14f), redMaterial, out redRenderer);
            CreateBeaconPart("BeaconBlue", PrimitiveType.Cube, new Vector3(0.12f, 0.25f, 0f),
                new Vector3(0.18f, 0.13f, 0.14f), blueMaterial, out blueRenderer);
            CreateBeaconPart("BeaconRotor", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f),
                new Vector3(0.42f, 0.035f, 0.06f), redMaterial, out _);

            ApplyBeaconEmission();
        }

        private static Material CreateAlertMaterial(Shader shader, Color color)
        {
            Material material = new Material(shader)
            {
                name = "Runtime_PursuitAlert_URPLit",
                enableInstancing = true
            };
            material.SetColor(BaseColorId, color);
            material.SetColor(EmissionColorId, color * 2.2f);
            material.EnableKeyword("_EMISSION");
            return material;
        }

        private void CreateBeaconPart(string partName, PrimitiveType primitiveType, Vector3 localPosition,
            Vector3 localScale, Material material, out Renderer partRenderer)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = partName;
            part.transform.SetParent(beaconTransform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            partRenderer = part.GetComponent<Renderer>();
            partRenderer.sharedMaterial = material;
            partRenderer.shadowCastingMode = ShadowCastingMode.Off;
            partRenderer.receiveShadows = false;
        }

        private void ApplyBeaconEmission()
        {
            if (redRenderer == null || blueRenderer == null) return;

            redRenderer.GetPropertyBlock(redBlock);
            redBlock.SetColor(EmissionColorId, redLit ? Color.red * 2.5f : Color.red * 0.12f);
            redRenderer.SetPropertyBlock(redBlock);

            blueRenderer.GetPropertyBlock(blueBlock);
            blueBlock.SetColor(EmissionColorId, redLit ? Color.blue * 0.12f : Color.blue * 2.5f);
            blueRenderer.SetPropertyBlock(blueBlock);
        }
    }
}
