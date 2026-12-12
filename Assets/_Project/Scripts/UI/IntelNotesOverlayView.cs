using System.Collections.Generic;
using System.Text;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// On-demand [Tab] Intel Notes overlay showing extracted Hair Mind-Read & Pickpocket clues
    /// per resident using a pre-allocated pooled list of UI rows (zero Update GC, hidden by default).
    /// </summary>
    public sealed class IntelNotesOverlayView : MonoBehaviour
    {
        private const int MaxPooledRows = 18;

        private static readonly Color HairIntelBgColor = new Color(0.10f, 0.28f, 0.34f, 0.96f);
        private static readonly Color SpyEvidenceBgColor = new Color(0.42f, 0.13f, 0.14f, 0.96f);
        private static readonly Color CivilianEvidenceBgColor = new Color(0.14f, 0.30f, 0.22f, 0.96f);
        private static readonly Color Tier3BuffBgColor = new Color(0.38f, 0.28f, 0.09f, 0.98f);

        internal static bool IsAnyOpen { get; private set; }
        internal static int LastEscapeConsumedFrame { get; private set; } = -1;

        [Header("Overlay Hierarchy")]
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private Text headerText;
        [SerializeField] private Button closeButton;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform contentRect;
        [SerializeField] private GameObject emptyHintObject;
        [SerializeField] private Text residentRosterText;

        [Header("Pre-Allocated Intel Row Pool")]
        [SerializeField] private GameObject[] entryRowObjects;
        [SerializeField] private Image[] entryRowBackgrounds;
        [SerializeField] private Text[] entryRowTexts;

        private readonly string[] formattedEntries = new string[MaxPooledRows];
        private readonly StringBuilder formatBuilder = new StringBuilder(256);
        private readonly StringBuilder fullNotesBuilder = new StringBuilder(1024);
        private readonly StringBuilder residentBuilder = new StringBuilder(512);
        private readonly TownNpcSummarySnapshot[] residentSnapshots = new TownNpcSummarySnapshot[6];
        private int residentCount;

        private int entryCount;
        private int activeSlotCursor;
        private bool isOverlayOpen;
        private GamePhase currentPhase = GamePhase.TownExploration;

        public bool IsOverlayVisible => overlayRoot != null && overlayRoot.activeSelf;
        public GameObject OverlayRoot => overlayRoot;
        public int EntryCount => entryCount;
        public Text HeaderText => headerText;
        public Button CloseButton => closeButton;
        public GameObject[] EntryRowObjects => entryRowObjects;
        public Text[] EntryRowTexts => entryRowTexts;

        /// <summary>
        /// Wires overlay elements and pre-allocated pooled rows from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            Text header,
            Button closeBtn,
            ScrollRect scroll,
            RectTransform content,
            GameObject emptyHint,
            GameObject[] rowObjects,
            Image[] rowBackgrounds,
            Text[] rowTexts,
            Text rosterText = null)
        {
            overlayRoot = root;
            headerText = header;
            closeButton = closeBtn;
            scrollRect = scroll;
            contentRect = content;
            emptyHintObject = emptyHint;
            entryRowObjects = rowObjects;
            entryRowBackgrounds = rowBackgrounds;
            entryRowTexts = rowTexts;
            residentRosterText = rosterText;
        }

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(OnClickClose);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnIntelDossierToggleRequested += HandleToggleRequested;
            GameEvents.OnMindReadLogAdded += HandleMindReadLogAdded;
            GameEvents.OnMissionStatusChanged += HandleMissionStatusChanged;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnTownNpcUpdated += HandleTownNpcUpdated;
        }

        private void OnDisable()
        {
            GameEvents.OnIntelDossierToggleRequested -= HandleToggleRequested;
            GameEvents.OnMindReadLogAdded -= HandleMindReadLogAdded;
            GameEvents.OnMissionStatusChanged -= HandleMissionStatusChanged;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
            GameEvents.OnTownNpcUpdated -= HandleTownNpcUpdated;

            if (isOverlayOpen)
            {
                isOverlayOpen = false;
                IsAnyOpen = false;
            }
        }

        private void Start()
        {
            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                currentPhase = session.CurrentPhase;
            }

            SetVisible(false);
        }

        private void Update()
        {
            if (!isOverlayOpen)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                LastEscapeConsumedFrame = Time.frameCount;
                SetVisible(false);
                PlayUiClick();
            }
        }

        /// <summary>
        /// Shows or hides the Intel Notes overlay cleanly.
        /// </summary>
        public void SetVisible(bool visible)
        {
            isOverlayOpen = visible;
            IsAnyOpen = visible;

            if (overlayRoot != null && overlayRoot.activeSelf != visible)
            {
                overlayRoot.SetActive(visible);
            }

            if (visible)
            {
                RefreshResidentRoster();
                if (entryCount == 0 && ServiceRegistry.TryGet(out ITownSessionController session))
                {
                    SyncFromCollectedIntel(session.GetCollectedIntel());
                }

                if (scrollRect != null)
                {
                    scrollRect.verticalNormalizedPosition = 1f;
                }
            }
        }

        private void HandleTownNpcUpdated(TownNpcSummarySnapshot snapshot)
        {
            for(int i=0;i<residentCount;i++)if(residentSnapshots[i].npcId==snapshot.npcId){residentSnapshots[i]=snapshot;RenderResidentRoster();return;}
            if(residentCount<residentSnapshots.Length)residentSnapshots[residentCount++]=snapshot;
            RenderResidentRoster();
        }

        private void RefreshResidentRoster()
        {
            residentCount=0;
            if(ServiceRegistry.TryGet(out ITownSessionController session))
            {
                IReadOnlyList<ITownNpcController> residents=session.TownNpcs;
                for(int i=0;i<residents.Count&&residentCount<residentSnapshots.Length;i++)residentSnapshots[residentCount++]=residents[i].BuildTownSnapshot();
            }
            RenderResidentRoster();
        }

        private void RenderResidentRoster()
        {
            if(residentRosterText==null)return;
            residentBuilder.Length=0;residentBuilder.Append("RESIDENT ROSTER  /  ");
            for(int i=0;i<residentCount;i++)
            {
                TownNpcSummarySnapshot s=residentSnapshots[i];if(i>0)residentBuilder.Append("\n");residentBuilder.Append(s.displayName);residentBuilder.Append("  —  ");
                bool evidence=s.pocketEvidenceStolen||s.weaponIntelStolen;
                if(evidence&&s.role==NpcRole.Spy)residentBuilder.Append("CONFIRMED SPY");
                else if(evidence&&s.role==NpcRole.Civilian)residentBuilder.Append("CLEARED");
                else residentBuilder.Append("SUSPECT");
                if(s.isEliminated)residentBuilder.Append("  /  NEUTRALIZED");
            }
            residentRosterText.text=residentBuilder.ToString();
        }

        /// <summary>
        /// Toggles overlay visibility manually (useful for UI or PlayMode tests).
        /// </summary>
        public void ToggleVisible()
        {
            SetVisible(!isOverlayOpen);
        }

        /// <summary>
        /// Clears all pooled intel rows back to the empty dossier state.
        /// </summary>
        public void ClearIntelRows()
        {
            entryCount = 0;
            activeSlotCursor = 0;

            for (int i = 0; i < formattedEntries.Length; i++)
            {
                formattedEntries[i] = null;
            }

            if (entryRowObjects != null)
            {
                for (int i = 0; i < entryRowObjects.Length; i++)
                {
                    GameObject row = entryRowObjects[i];
                    if (row != null)
                    {
                        row.SetActive(false);
                        row.transform.SetSiblingIndex(i);
                    }
                }
            }

            if (emptyHintObject != null)
            {
                emptyHintObject.SetActive(true);
            }
        }

        /// <summary>
        /// Concatenates all currently stored intel rows for verification tests.
        /// </summary>
        public string GetFullNotesText()
        {
            fullNotesBuilder.Length = 0;
            int count = Mathf.Min(entryCount, formattedEntries.Length);
            for (int i = 0; i < count; i++)
            {
                if (string.IsNullOrEmpty(formattedEntries[i]))
                {
                    continue;
                }

                if (fullNotesBuilder.Length > 0)
                {
                    fullNotesBuilder.Append('\n');
                }

                fullNotesBuilder.Append(formattedEntries[i]);
            }

            return fullNotesBuilder.ToString();
        }

        private void HandleToggleRequested()
        {
            if (currentPhase == GamePhase.Boot ||
                currentPhase == GamePhase.AlleyCombat ||
                currentPhase == GamePhase.BackroomCombat ||
                currentPhase == GamePhase.GameOverWin ||
                currentPhase == GamePhase.GameOverLose)
            {
                return;
            }

            SetVisible(!isOverlayOpen);
            PlayUiClick();
        }

        private void HandleMindReadLogAdded(MindReadLogEntry entry)
        {
            AppendIntelEntry(entry);
        }

        private void HandleMissionStatusChanged(MissionStatusSnapshot snapshot)
        {
            if (snapshot.discoveredClueCount == 0 && entryCount > 0)
            {
                ClearIntelRows();
                SetVisible(false);
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            currentPhase = phase;
            if (phase == GamePhase.Boot ||
                phase == GamePhase.AlleyCombat ||
                phase == GamePhase.BackroomCombat ||
                phase == GamePhase.GameOverWin ||
                phase == GamePhase.GameOverLose)
            {
                SetVisible(false);
            }
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            SetVisible(false);
        }

        private void SyncFromCollectedIntel(IReadOnlyList<MindReadLogEntry> intelList)
        {
            if (intelList == null || intelList.Count == 0)
            {
                return;
            }

            for (int i = 0; i < intelList.Count; i++)
            {
                AppendIntelEntry(intelList[i]);
            }
        }

        private void AppendIntelEntry(MindReadLogEntry entry)
        {
            string formatted = FormatEntryText(entry);
            Color rowColor = ResolveEntryColor(entry);

            int storageIndex = activeSlotCursor % formattedEntries.Length;
            formattedEntries[storageIndex] = formatted;
            if (entryCount < formattedEntries.Length)
            {
                entryCount++;
            }

            if (emptyHintObject != null)
            {
                emptyHintObject.SetActive(false);
            }

            if (entryRowObjects != null && entryRowObjects.Length > 0)
            {
                int slot = activeSlotCursor % entryRowObjects.Length;
                GameObject rowGo = entryRowObjects[slot];
                if (rowGo != null)
                {
                    rowGo.SetActive(true);
                    rowGo.transform.SetAsLastSibling();
                }

                if (entryRowBackgrounds != null && slot < entryRowBackgrounds.Length && entryRowBackgrounds[slot] != null)
                {
                    entryRowBackgrounds[slot].color = rowColor;
                }

                if (entryRowTexts != null && slot < entryRowTexts.Length && entryRowTexts[slot] != null)
                {
                    entryRowTexts[slot].text = formatted;
                }
            }

            activeSlotCursor++;

            if (contentRect != null && gameObject.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            }
        }

        private string FormatEntryText(MindReadLogEntry entry)
        {
            formatBuilder.Length = 0;

            if (entry.sourceAction == StealthActionType.PluckHair || entry.tier == MindReadTier.Tier1Surface)
            {
                formatBuilder.Append("[HAIR · TIER 1] ");
            }
            else if (entry.tier == MindReadTier.Tier2Personal)
            {
                formatBuilder.Append("[POCKET · TIER 2] ");
            }
            else
            {
                formatBuilder.Append("[POCKET · TIER 3] ");
            }

            if (!string.IsNullOrEmpty(entry.npcName))
            {
                formatBuilder.Append(entry.npcName);
                formatBuilder.Append(" — ");
            }

            formatBuilder.Append(entry.itemName ?? string.Empty);

            if (!string.IsNullOrEmpty(entry.statusTag))
            {
                formatBuilder.Append(" (");
                formatBuilder.Append(entry.statusTag);
                formatBuilder.Append(')');
            }

            if (!string.IsNullOrEmpty(entry.mindReadText))
            {
                formatBuilder.Append('\n');
                formatBuilder.Append('"');
                formatBuilder.Append(entry.mindReadText);
                formatBuilder.Append('"');
            }

            return formatBuilder.ToString();
        }

        private static Color ResolveEntryColor(MindReadLogEntry entry)
        {
            if (entry.tier == MindReadTier.Tier3Core)
            {
                return Tier3BuffBgColor;
            }

            if (entry.tier == MindReadTier.Tier2Personal)
            {
                if (!string.IsNullOrEmpty(entry.statusTag) &&
                    entry.statusTag.Contains("SPY", System.StringComparison.Ordinal))
                {
                    return SpyEvidenceBgColor;
                }

                return CivilianEvidenceBgColor;
            }

            return HairIntelBgColor;
        }

        private void OnClickClose()
        {
            ClearUiSelection();
            SetVisible(false);
            PlayUiClick();
        }

        private static void PlayUiClick()
        {
            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(AudioCueType.UiClick);
            }
        }

        private static void ClearUiSelection()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
