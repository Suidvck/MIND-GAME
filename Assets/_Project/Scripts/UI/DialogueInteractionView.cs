using System.Text;
using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Compact bottom dialogue & lure bait overlay shown ONLY when DialogueOverlaySnapshot.isOpen is true.
    /// Supports both pointer clicks and [1], [2], [3], [Esc] keyboard shortcuts with zero Update() GC.
    /// </summary>
    public sealed class DialogueInteractionView : MonoBehaviour
    {
        private const string GiveNoneLabel = "[2] มอบของ (ไม่ได้ถือของ)";
        private const string GiveCoffeeLabel = "[2] มอบกาแฟ";
        private const string GiveCigaretteLabel = "[2] มอบบุหรี่";
        private const string GiveNewspaperLabel = "[2] มอบหนังสือพิมพ์";

        private static readonly string[] BaitKeyPrefixes = { "[1] ", "[2] ", "[3] " };

        [Header("Root & Dialogue Copy")]
        [SerializeField] private GameObject dialogueRoot;
        [SerializeField] private Text speakerNameText;
        [SerializeField] private Text coverStoryText;
        [SerializeField] private Text dialogueLineText;
        [SerializeField] private RawImage residentPortrait;

        [Header("Normal Mode Actions")]
        [SerializeField] private GameObject normalActionsRoot;
        [SerializeField] private Button observeTalkButton;
        [SerializeField] private Button giveItemButton;
        [SerializeField] private Text giveItemButtonText;
        [SerializeField] private Button lureButton;
        [SerializeField] private Button leaveButton;

        [Header("Lure Bait Mode Actions")]
        [SerializeField] private GameObject lureBaitsRoot;
        [SerializeField] private Button[] baitButtons;
        [SerializeField] private Text[] baitButtonTexts;
        [SerializeField] private Button lureBackButton;

        private readonly StringBuilder baitTextBuilder = new StringBuilder(160);

        private bool isDialogueOpen;
        private bool isShowingLureBaits;
        private string activeNpcId = string.Empty;
        private ShelfItemType currentHeldItem = ShelfItemType.None;
        private int lastStateUpdateFrame = -1;
        private string loadedPortraitPath;

        public bool IsDialogueVisible => dialogueRoot != null && dialogueRoot.activeSelf;
        public bool IsShowingLureBaits => isShowingLureBaits;
        public string ActiveNpcId => activeNpcId;
        public GameObject DialogueRoot => dialogueRoot;
        public Text SpeakerNameText => speakerNameText;
        public Text CoverStoryText => coverStoryText;
        public Text DialogueLineText => dialogueLineText;
        public GameObject NormalActionsRoot => normalActionsRoot;
        public GameObject LureBaitsRoot => lureBaitsRoot;
        public Button ObserveTalkButton => observeTalkButton;
        public Button GiveItemButton => giveItemButton;
        public Text GiveItemButtonText => giveItemButtonText;
        public Button LureButton => lureButton;
        public Button LeaveButton => leaveButton;
        public Button[] BaitButtons => baitButtons;
        public Text[] BaitButtonTexts => baitButtonTexts;
        public Button LureBackButton => lureBackButton;

        /// <summary>
        /// Wires all Dialogue overlay containers, texts, and action buttons from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            Text speakerTxt,
            Text coverTxt,
            Text lineTxt,
            GameObject normalRoot,
            Button observeBtn,
            Button giveBtn,
            Text giveBtnTxt,
            Button lureActionBtn,
            Button leaveActionBtn,
            GameObject baitsRoot,
            Button[] baitBtns,
            Text[] baitTxts,
            Button backBtn)
        {
            dialogueRoot = root;
            speakerNameText = speakerTxt;
            coverStoryText = coverTxt;
            dialogueLineText = lineTxt;
            normalActionsRoot = normalRoot;
            observeTalkButton = observeBtn;
            giveItemButton = giveBtn;
            giveItemButtonText = giveBtnTxt;
            lureButton = lureActionBtn;
            leaveButton = leaveActionBtn;
            lureBaitsRoot = baitsRoot;
            baitButtons = baitBtns;
            baitButtonTexts = baitTxts;
            lureBackButton = backBtn;
        }

        public void ConfigurePortrait(RawImage portrait) { residentPortrait=portrait; }

        private void Awake()
        {
            if (observeTalkButton != null)
            {
                observeTalkButton.onClick.AddListener(TriggerObserveTalk);
            }

            if (giveItemButton != null)
            {
                giveItemButton.onClick.AddListener(TriggerGiveHeldItem);
            }

            if (lureButton != null)
            {
                lureButton.onClick.AddListener(TriggerOpenLureBaits);
            }

            if (leaveButton != null)
            {
                leaveButton.onClick.AddListener(TriggerBackOrLeave);
            }

            if (lureBackButton != null)
            {
                lureBackButton.onClick.AddListener(TriggerBackOrLeave);
            }

            if (baitButtons != null)
            {
                if (baitButtons.Length > 0 && baitButtons[0] != null)
                {
                    baitButtons[0].onClick.AddListener(OnClickBait0);
                }

                if (baitButtons.Length > 1 && baitButtons[1] != null)
                {
                    baitButtons[1].onClick.AddListener(OnClickBait1);
                }

                if (baitButtons.Length > 2 && baitButtons[2] != null)
                {
                    baitButtons[2].onClick.AddListener(OnClickBait2);
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnDialogueOverlayUpdated += HandleDialogueOverlayUpdated;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnDialogueOverlayUpdated -= HandleDialogueOverlayUpdated;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void Start()
        {
            ApplyCampaignStyle();
            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                if (session.CurrentPhase != GamePhase.DialogueOverlay)
                {
                    HideDialogue();
                }
            }
            else
            {
                HideDialogue();
            }
        }

        private void ApplyCampaignStyle()
        {
            if (dialogueRoot == null) return;
            UiCinematicSkin.ApplyPanel(dialogueRoot.GetComponent<Image>());
            UiCinematicSkin.ApplyButtons(dialogueRoot.transform, lureButton);
        }

        private void Update()
        {
            if (!isDialogueOpen ||
                IntelNotesOverlayView.IsAnyOpen ||
                IntelNotesOverlayView.LastEscapeConsumedFrame == Time.frameCount ||
                lastStateUpdateFrame == Time.frameCount)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                GameEvents.RaiseIntelDossierToggleRequested();
                return;
            }

            if (isShowingLureBaits)
            {
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                {
                    SelectBaitOption(0);
                    return;
                }

                if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                {
                    SelectBaitOption(1);
                    return;
                }

                if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
                {
                    SelectBaitOption(2);
                    return;
                }

                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    TriggerBackOrLeave();
                }

                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
            {
                TriggerObserveTalk();
                return;
            }

            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
            {
                TriggerGiveHeldItem();
                return;
            }

            if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
            {
                TriggerOpenLureBaits();
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                TriggerBackOrLeave();
            }
        }

        /// <summary>
        /// Triggers [1] Observe & Talk on the active Town session controller.
        /// </summary>
        public void TriggerObserveTalk()
        {
            ClearUiSelection();
            if (!isDialogueOpen)
            {
                return;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                session.RequestSmallTalkObservation();
            }
        }

        /// <summary>
        /// Triggers [2] Give Held Item when the player is holding a plaza prop.
        /// </summary>
        public void TriggerGiveHeldItem()
        {
            ClearUiSelection();
            if (!isDialogueOpen || currentHeldItem == ShelfItemType.None)
            {
                return;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                string targetNpcId = !string.IsNullOrEmpty(activeNpcId)
                    ? activeNpcId
                    : session.ActiveDialogueNpcId;
                session.GiveHeldItemToNpc(targetNpcId);
            }
        }

        /// <summary>
        /// Switches the dialogue strip into [3] Lure to Back Alley bait selection mode.
        /// </summary>
        public void TriggerOpenLureBaits()
        {
            ClearUiSelection();
            if (!isDialogueOpen)
            {
                return;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                session.OpenLureSelectionInDialogue();
            }
        }

        /// <summary>
        /// Handles [Esc]: returns from Lure Bait mode to normal dialogue, or leaves dialogue.
        /// </summary>
        public void TriggerBackOrLeave()
        {
            ClearUiSelection();
            if (!isDialogueOpen)
            {
                return;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                if (isShowingLureBaits)
                {
                    session.BackFromLureSelection();
                }
                else
                {
                    session.CloseDialogue();
                }
            }
        }

        /// <summary>
        /// Selects one of the 3 Lure Bait options ([1]/[2]/[3]) for the active NPC.
        /// </summary>
        public void SelectBaitOption(int index)
        {
            ClearUiSelection();
            if (!isDialogueOpen || !isShowingLureBaits)
            {
                return;
            }

            if (ServiceRegistry.TryGet(out ITownSessionController session))
            {
                session.SelectLureBaitForActiveNpc(index);
            }
        }

        private void HandleDialogueOverlayUpdated(DialogueOverlaySnapshot snapshot)
        {
            lastStateUpdateFrame = Time.frameCount;

            if (!snapshot.isOpen)
            {
                HideDialogue();
                return;
            }

            isDialogueOpen = true;
            isShowingLureBaits = snapshot.showingLureBaits;
            activeNpcId = snapshot.npcId ?? string.Empty;
            UpdatePortrait(activeNpcId);
            currentHeldItem = snapshot.heldItem;

            SetActiveIfChanged(dialogueRoot, true);

            if (speakerNameText != null)
            {
                speakerNameText.text = snapshot.npcName ?? string.Empty;
            }

            if (coverStoryText != null)
            {
                coverStoryText.text = snapshot.coverStory ?? string.Empty;
            }

            if (dialogueLineText != null)
            {
                dialogueLineText.text = snapshot.currentLine ?? string.Empty;
            }

            SetActiveIfChanged(normalActionsRoot, !isShowingLureBaits);
            SetActiveIfChanged(lureBaitsRoot, isShowingLureBaits);

            UpdateGiveItemButton(snapshot.heldItem);

            if (isShowingLureBaits)
            {
                PopulateBaitOptions(snapshot.lureBaits);
            }
        }

        private void UpdatePortrait(string npcId)
        {
            if(residentPortrait==null)return;
            string path=ResolvePortraitPath(npcId);
            if(path==loadedPortraitPath)return;
            loadedPortraitPath=path;
            Texture2D texture=string.IsNullOrEmpty(path)?null:Resources.Load<Texture2D>(path);
            residentPortrait.texture=texture;residentPortrait.enabled=texture!=null;
        }

        private static string ResolvePortraitPath(string npcId)
        {
            if(string.IsNullOrEmpty(npcId))return string.Empty;
            if(npcId.IndexOf("ivan",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Ivan";
            if(npcId.IndexOf("nadia",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Nadia";
            if(npcId.IndexOf("viktor",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Viktor";
            if(npcId.IndexOf("boris",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Boris";
            if(npcId.IndexOf("elena",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Elena";
            if(npcId.IndexOf("dmitri",System.StringComparison.OrdinalIgnoreCase)>=0)return "Art/Portraits/Portrait_Dmitri";
            return string.Empty;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.DialogueOverlay)
            {
                HideDialogue();
            }
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            HideDialogue();
        }

        private void HideDialogue()
        {
            isDialogueOpen = false;
            isShowingLureBaits = false;
            activeNpcId = string.Empty;
            currentHeldItem = ShelfItemType.None;
            SetActiveIfChanged(dialogueRoot, false);
        }

        private void UpdateGiveItemButton(ShelfItemType heldItem)
        {
            bool hasItem = heldItem != ShelfItemType.None;
            if (giveItemButton != null)
            {
                giveItemButton.interactable = hasItem;
            }

            if (giveItemButtonText != null)
            {
                switch (heldItem)
                {
                    case ShelfItemType.Coffee:
                        giveItemButtonText.text = GiveCoffeeLabel;
                        break;
                    case ShelfItemType.Cigarette:
                        giveItemButtonText.text = GiveCigaretteLabel;
                        break;
                    case ShelfItemType.Newspaper:
                        giveItemButtonText.text = GiveNewspaperLabel;
                        break;
                    default:
                        giveItemButtonText.text = GiveNoneLabel;
                        break;
                }
            }
        }

        private void PopulateBaitOptions(LureBaitOption[] options)
        {
            if (baitButtons == null)
            {
                return;
            }

            int optionCount = options != null ? options.Length : 0;
            for (int i = 0; i < baitButtons.Length; i++)
            {
                Button btn = baitButtons[i];
                bool hasOption = i < optionCount && options[i] != null;

                if (btn != null)
                {
                    SetActiveIfChanged(btn.gameObject, hasOption);
                    btn.interactable = hasOption;
                }

                if (hasOption && baitButtonTexts != null && i < baitButtonTexts.Length && baitButtonTexts[i] != null)
                {
                    baitTextBuilder.Length = 0;
                    if (i < BaitKeyPrefixes.Length)
                    {
                        baitTextBuilder.Append(BaitKeyPrefixes[i]);
                    }
                    baitTextBuilder.Append(options[i].optionText ?? string.Empty);
                    baitButtonTexts[i].text = baitTextBuilder.ToString();
                }
            }
        }

        private void OnClickBait0() => SelectBaitOption(0);
        private void OnClickBait1() => SelectBaitOption(1);
        private void OnClickBait2() => SelectBaitOption(2);

        private static void SetActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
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
