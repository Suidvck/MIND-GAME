using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// End-of-session WIN / LOSE overlay showing exact GameEndReason, details,
    /// Civilians Approved / Spies Neutralized counters, and Restart Prototype button.
    /// Zero Update()/LateUpdate().
    /// </summary>
    public sealed class EndStateOverlayView : MonoBehaviour
    {
        private const string WinHeaderText = "ชนะ — ภารกิจสำเร็จ";
        private const string LoseHeaderText = "แพ้ — ภารกิจล้มเหลว";

        private static readonly Color WinBannerColor = new Color(0.14f, 0.56f, 0.28f, 0.98f);
        private static readonly Color LoseBannerColor = new Color(0.74f, 0.16f, 0.16f, 0.98f);

        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private Image headerBannerBackground;
        [SerializeField] private Text headerText;
        [SerializeField] private Text reasonText;
        [SerializeField] private Text detailText;
        [SerializeField] private Text summaryCountersText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button selectChapterButton, mainMenuButton;

        public bool IsOverlayVisible => overlayRoot != null && overlayRoot.activeSelf;
        public GameObject OverlayRoot => overlayRoot;
        public Text HeaderText => headerText;
        public Text ReasonText => reasonText;
        public Text DetailText => detailText;
        public Text SummaryCountersText => summaryCountersText;
        public Button RestartButton => restartButton;

        /// <summary>
        /// Wires overlay elements from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            Image headerBanner,
            Text header,
            Text reason,
            Text detail,
            Text counters,
            Button restart,
            Button selectChapter = null,
            Button mainMenu = null)
        {
            overlayRoot = root;
            headerBannerBackground = headerBanner;
            headerText = header;
            reasonText = reason;
            detailText = detail;
            summaryCountersText = counters;
            restartButton = restart;
            selectChapterButton=selectChapter;mainMenuButton=mainMenu;
        }

        private void Awake()
        {
            if (restartButton != null)
            {
                restartButton.onClick.AddListener(OnClickRestart);
            }
            if(selectChapterButton!=null)selectChapterButton.onClick.AddListener(OnClickSelectChapter);
            if(mainMenuButton!=null)mainMenuButton.onClick.AddListener(OnClickMainMenu);
        }

        private void OnEnable()
        {
            GameEvents.OnGameEnded += HandleGameEnded;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameEnded -= HandleGameEnded;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
        }

        private void Start()
        {
            ApplyCampaignStyle();
            if (ServiceRegistry.TryGet(out ITownSessionController townSession))
            {
                HandlePhaseChanged(townSession.CurrentPhase);
            }
            else if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                HandlePhaseChanged(session.CurrentPhase);
            }
            else if (overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }
        }

        private void ApplyCampaignStyle()
        {
            if (overlayRoot == null) return;
            Transform card = overlayRoot.transform.Find("EndStateCard");
            if (card != null) UiCinematicSkin.ApplyPanel(card.GetComponent<Image>(), true);
            UiCinematicSkin.ApplyButtons(overlayRoot.transform, restartButton);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            if (overlayRoot != null)
            {
                overlayRoot.SetActive(true);
            }

            if (headerText != null)
            {
                headerText.text = won ? WinHeaderText : LoseHeaderText;
            }

            if (headerBannerBackground != null)
            {
                headerBannerBackground.color = won ? WinBannerColor : LoseBannerColor;
            }

            if (reasonText != null)
            {
                reasonText.text = FormatReasonLabel(reason);
            }

            if (detailText != null)
            {
                detailText.text = detail ?? string.Empty;
            }

            if (summaryCountersText != null)
            {
                if (ServiceRegistry.TryGet(out ITownSessionController townSession))
                {
                    int spiesEliminated = townSession.SpiesEliminatedCount;
                    int totalSpies = townSession.TotalSpiesCount;
                    int intelCount = townSession.GetCollectedIntel() != null ? townSession.GetCollectedIntel().Count : 0;
                    summaryCountersText.text = $"สายลับที่จัดการแล้ว: {spiesEliminated} / {totalSpies}   |   ข่าวกรองที่เก็บได้: {intelCount}";
                }
                else if (ServiceRegistry.TryGet(out IGameSessionController session))
                {
                    summaryCountersText.text = $"พลเรือนที่ยืนยันแล้ว: {session.CiviliansApprovedCount}   |   สายลับที่จัดการแล้ว: {session.SpiesEliminatedCount}";
                }
                else
                {
                    summaryCountersText.text = "พลเรือนที่ยืนยันแล้ว: 0   |   สายลับที่จัดการแล้ว: 0";
                }
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.GameOverWin && phase != GamePhase.GameOverLose && overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }
        }

        private static string FormatReasonLabel(GameEndReason reason)
        {
            switch (reason)
            {
                case GameEndReason.AllThreatsNeutralized:
                    return "สาเหตุ: กำจัดภัยคุกคามทั้งหมดแล้ว";
                case GameEndReason.KilledCivilian:
                    return "สาเหตุ: สังหารพลเรือน";
                case GameEndReason.PublicCombatViolation:
                    return "สาเหตุ: ต่อสู้ในที่สาธารณะ";
                case GameEndReason.SpyAllowedToPass:
                    return "สาเหตุ: ปล่อยสายลับผ่านไป";
                case GameEndReason.SuspicionMaxed:
                    return "สาเหตุ: ความระแวงเต็มระดับ";
                case GameEndReason.PlayerDefeated:
                    return "สาเหตุ: ผู้เล่นพ่ายแพ้";
                case GameEndReason.MissionFailed:
                    return "สาเหตุ: ภารกิจล้มเหลว";
                default:
                    return "สาเหตุ: ไม่มี";
            }
        }

        private static void OnClickRestart()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            if (ServiceRegistry.TryGet(out IAudioService audio))
            {
                audio.PlayCue(AudioCueType.UiClick);
            }

            if (ServiceRegistry.TryGet(out ITownSessionController townSession))
            {
                townSession.RestartGame();
            }
            else if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.RestartGame();
            }
        }

        private static void OnClickSelectChapter(){if(ServiceRegistry.TryGet(out ICampaignFlowController campaign))campaign.OpenChapterSelect();}
        private static void OnClickMainMenu(){if(ServiceRegistry.TryGet(out ICampaignFlowController campaign))campaign.OpenMainMenu();}
    }
}
