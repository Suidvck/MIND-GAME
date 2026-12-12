using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Screen feedback for theft timing and police escapes.</summary>
    public sealed class StealthJuiceOverlayView : MonoBehaviour
    {
        [SerializeField] private GameObject qteRoot;
        [SerializeField] private Text qteTitle;
        [SerializeField] private Text qteDirection;
        [SerializeField] private Text qteBeatText;
        [SerializeField] private Image qteTimerFill;
        [SerializeField] private GameObject pursuitRoot;
        [SerializeField] private Text pursuitStatus;
        [SerializeField] private Image pursuitProgress;
        [SerializeField] private Image dangerFlash;

        private float flashStrength;
        private float pulseTime;
        private bool wasQteActive;
        private const float QteBeatDuration = 0.8f;
        private bool wasPursuitActive;
        private Transform pulseTarget;
        private Vector3 pulseBaseScale;

        public void ConfigureReferences(GameObject qte, Text title, Text direction, Text beat, Image timer,
            GameObject pursuit, Text status, Image progress, Image flash)
        {
            qteRoot = qte; qteTitle = title; qteDirection = direction; qteBeatText = beat; qteTimerFill = timer;
            pursuitRoot = pursuit; pursuitStatus = status; pursuitProgress = progress; dangerFlash = flash;
            if (qteRoot != null) qteRoot.SetActive(false);
            if (pursuitRoot != null) pursuitRoot.SetActive(false);
            if (dangerFlash != null) { Color c = dangerFlash.color; c.a = 0f; dangerFlash.color = c; dangerFlash.gameObject.SetActive(false); }
        }

        private void OnEnable()
        {
            GameEvents.OnTheftQteUpdated += HandleQte;
            GameEvents.OnPolicePursuitUpdated += HandlePursuit;
            GameEvents.OnGameEnded += HandleGameEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnTheftQteUpdated -= HandleQte;
            GameEvents.OnPolicePursuitUpdated -= HandlePursuit;
            GameEvents.OnGameEnded -= HandleGameEnded;
        }

        private void Update()
        {
            if (dangerFlash != null && flashStrength > 0f)
            {
                flashStrength = Mathf.MoveTowards(flashStrength, 0f, Time.unscaledDeltaTime * 1.8f);
                Color c = dangerFlash.color; c.a = flashStrength * (0.45f + 0.2f * Mathf.Sin(Time.unscaledTime * 18f)); dangerFlash.color = c;
                if (flashStrength <= 0f)
                {
                    c.a = 0f;
                    dangerFlash.color = c;
                    dangerFlash.gameObject.SetActive(false);
                }
            }
            if (pulseTarget != null)
            {
                pulseTime += Time.unscaledDeltaTime * 12f;
                float scale = 1f + Mathf.Sin(pulseTime) * 0.045f;
                pulseTarget.localScale = pulseBaseScale * scale;
            }
        }

        private void HandleQte(TheftQteSnapshot snapshot)
        {
            if (qteRoot == null) return;
            if (snapshot.isActive && !wasQteActive) PlayCue(AudioCueType.SuspicionAlert);
            if (!snapshot.isActive && wasQteActive)
            {
                if (snapshot.succeeded) PlayCue(AudioCueType.PickpocketSuccess);
                else { PlayCue(AudioCueType.SuspicionAlert); TriggerDangerFlash(0.8f); }
            }
            wasQteActive = snapshot.isActive;
            qteRoot.SetActive(snapshot.isActive);
            if (!snapshot.isActive) { pulseTarget = null; return; }
            if (qteTitle != null) qteTitle.text = "ล้วงกระเป๋า — กดให้ตรงจังหวะ";
            if (qteDirection != null) qteDirection.text = DirectionLabel(snapshot.expectedDirection);
            if (qteBeatText != null) qteBeatText.text = "จังหวะ " + Mathf.Max(1, snapshot.beatIndex) + " / " + snapshot.beatCount;
            if (qteTimerFill != null) qteTimerFill.fillAmount = snapshot.timeRemaining > 0f ? Mathf.Clamp01(snapshot.timeRemaining / QteBeatDuration) : 0f;
            pulseTarget = qteDirection != null ? qteDirection.transform : null;
            if (pulseTarget != null) { pulseBaseScale = Vector3.one; pulseTime = 0f; }
            TriggerDangerFlash(0.35f);
        }

        private void HandlePursuit(PolicePursuitSnapshot snapshot)
        {
            if (pursuitRoot == null) return;
            if (snapshot.isActive && !wasPursuitActive) PlayCue(AudioCueType.SuspicionAlert);
            if (!snapshot.isActive && wasPursuitActive) PlayCue(AudioCueType.ActCasual);
            wasPursuitActive = snapshot.isActive;
            pursuitRoot.SetActive(snapshot.isActive);
            if (!snapshot.isActive) return;
            if (pursuitStatus != null)
            {
                int escaped = Mathf.Clamp(snapshot.successfulEscapes, 0, snapshot.escapeLimit);
                pursuitStatus.text = "ตำรวจไล่ตาม  •  หนีพ้น " + escaped + " / " + snapshot.escapeLimit + (snapshot.underOfficerSight ? "  •  ถูกมองเห็น!" : "  •  หลบสายตาและหนีให้พ้น");
            }
            if (pursuitProgress != null) pursuitProgress.fillAmount = Mathf.Clamp01(snapshot.escapeProgress);
            TriggerDangerFlash(snapshot.underOfficerSight ? 0.42f : 0.14f);
        }

        private void HandleGameEnded(bool won, GameEndReason reason, string detail)
        {
            if (reason != GameEndReason.MissionFailed) return;
            PlayCue(AudioCueType.Defeat);
            TriggerDangerFlash(0.8f);
            pulseTarget = null;
        }

        private void TriggerDangerFlash(float strength)
        {
            flashStrength = Mathf.Max(flashStrength, strength);
            if (dangerFlash == null) return;
            if (!dangerFlash.gameObject.activeSelf) dangerFlash.gameObject.SetActive(true);
        }

        private static void PlayCue(AudioCueType cue)
        {
            if (ServiceRegistry.TryGet(out IAudioService audio)) audio.PlayCue(cue);
        }

        private static string DirectionLabel(string direction)
        {
            if (string.IsNullOrEmpty(direction)) return "กดทิศทางที่แสดง";
            switch (direction.ToLowerInvariant())
            {
                case "left": case "ซ้าย": return "←  ซ้าย";
                case "right": case "ขวา": return "ขวา  →";
                case "up": case "ขึ้น": return "↑  ขึ้น";
                case "down": case "ลง": return "ลง  ↓";
                default: return direction;
            }
        }
    }
}
