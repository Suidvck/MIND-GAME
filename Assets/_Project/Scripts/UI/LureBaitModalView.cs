using MindGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>
    /// Displays the 3-option Lure Bait dialogue modal and forwards bait/cancel clicks
    /// to IGameSessionController. Zero Update()/LateUpdate() and zero per-frame allocations.
    /// </summary>
    public sealed class LureBaitModalView : MonoBehaviour
    {
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Text headerText;
        [SerializeField] private Button[] baitButtons;
        [SerializeField] private Text[] baitButtonTexts;
        [SerializeField] private Button cancelButton;

        public bool IsModalVisible => modalRoot != null && modalRoot.activeSelf;
        public Button[] BaitButtons => baitButtons;
        public Text[] BaitButtonTexts => baitButtonTexts;
        public Button CancelButton => cancelButton;

        /// <summary>
        /// Wires modal container, bait buttons, and cancel button from UISceneBuilder or tests.
        /// </summary>
        public void ConfigureReferences(
            GameObject root,
            Text header,
            Button[] buttons,
            Text[] buttonTexts,
            Button cancel)
        {
            modalRoot = root;
            headerText = header;
            baitButtons = buttons;
            baitButtonTexts = buttonTexts;
            cancelButton = cancel;
        }

        private void Awake()
        {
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

            if (cancelButton != null)
            {
                cancelButton.onClick.AddListener(OnClickCancel);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLureMenuRequested += HandleLureMenuRequested;
            GameEvents.OnLureMenuClosed += HandleLureMenuClosed;
            GameEvents.OnPhaseChanged += HandlePhaseChanged;
            GameEvents.OnGameEnded += HandleGameEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnLureMenuRequested -= HandleLureMenuRequested;
            GameEvents.OnLureMenuClosed -= HandleLureMenuClosed;
            GameEvents.OnPhaseChanged -= HandlePhaseChanged;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void Start()
        {
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                if (session.CurrentPhase != GamePhase.LureSelection && modalRoot != null)
                {
                    modalRoot.SetActive(false);
                }
            }
            else if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void HandleLureMenuRequested(LureBaitOption[] options)
        {
            if (modalRoot != null)
            {
                modalRoot.SetActive(true);
            }

            if (headerText != null)
            {
                headerText.text = "LURE TO BACKROOM — SELECT INTERROGATION BAIT";
            }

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
                    btn.gameObject.SetActive(hasOption);
                    btn.interactable = hasOption;
                }

                if (hasOption && baitButtonTexts != null && i < baitButtonTexts.Length && baitButtonTexts[i] != null)
                {
                    baitButtonTexts[i].text = options[i].optionText ?? string.Empty;
                }
            }
        }

        private void HandleLureMenuClosed()
        {
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.LureSelection && modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void OnClickBait0() => SelectBaitIndex(0);
        private void OnClickBait1() => SelectBaitIndex(1);
        private void OnClickBait2() => SelectBaitIndex(2);

        private static void SelectBaitIndex(int index)
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.SelectLureBait(index);
            }
        }

        private static void OnClickCancel()
        {
            ClearUiSelection();
            if (ServiceRegistry.TryGet(out IGameSessionController session))
            {
                session.CancelLureMenu();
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
