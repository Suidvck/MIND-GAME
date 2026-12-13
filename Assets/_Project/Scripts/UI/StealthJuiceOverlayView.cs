using System.Collections;
using MindGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MindGame.UI
{
    /// <summary>Visible timing feedback for the three-step theft QTE and pursuit escapes.</summary>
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
        private const float ResultDisplaySeconds = 1.25f;
        private bool wasPursuitActive;
        private Transform pulseTarget;
        private Vector3 pulseBaseScale;
        private Coroutine resultRoutine;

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
            if (resultRoutine != null) StopCoroutine(resultRoutine);
            resultRoutine = null;
        }

        private void Start()
        {
            UiCinematicSkin.ApplyPanel(qteRoot);
            UiCinematicSkin.ApplyPanel(pursuitRoot, true);
        }

        private void Update()
        {
            if (dangerFlash != null && flashStrength > 0f)
            {
                flashStrength = Mathf.MoveTowards(flashStrength, 0f, Time.unscaledDeltaTime * 1.8f);
                Color c = dangerFlash.color; c.a = flashStrength * (0.45f + 0.2f * Mathf.Sin(Time.unscaledTime * 18f)); dangerFlash.color = c;
                if (flashStrength <= 0f) { c.a = 0f; dangerFlash.color = c; dangerFlash.gameObject.SetActive(false); }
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
            if (resultRoutine != null) { StopCoroutine(resultRoutine); resultRoutine = null; }

            if (snapshot.isActive)
            {
                bool justStarted = !wasQteActive;
                if (justStarted) PlayCue(AudioCueType.SuspicionAlert);
                wasQteActive = true;
                qteRoot.SetActive(true);
                qteRoot.transform.SetAsLastSibling();
                if (qteTitle != null) qteTitle.text = "ล้วงกระเป๋า — กดปุ่มตามลูกศรให้ทัน";
                if (qteDirection != null)
                {
                    string arrow = DirectionLabel(snapshot.expectedDirection);
                    string binding = string.IsNullOrEmpty(snapshot.bindingLabel) ? arrow : snapshot.bindingLabel;
                    qteDirection.text = arrow + "\n" + binding;
                    qteDirection.color = new Color(0.42f, 0.92f, 0.96f, 1f);
                }
                if (qteBeatText != null) qteBeatText.text = $"จังหวะ {Mathf.Clamp(snapshot.beatIndex, 1, 3)} / 3   •   กดก่อนหมดเวลา";
                if (qteTimerFill != null) qteTimerFill.fillAmount = Mathf.Clamp01(snapshot.timeRemaining / QteBeatDuration);
                if (justStarted && qteDirection != null) { pulseTarget = qteDirection.transform; pulseBaseScale = pulseTarget.localScale; pulseTime = 0f; }
                TriggerDangerFlash(0.22f);
                return;
            }

            if (!wasQteActive) return;
            wasQteActive = false;
            pulseTarget = null;
            if (snapshot.succeeded) PlayCue(AudioCueType.PickpocketSuccess);
            else { PlayCue(AudioCueType.SuspicionAlert); TriggerDangerFlash(0.8f); }
            if (qteTitle != null) qteTitle.text = snapshot.succeeded ? "สำเร็จ — ล้วงของได้แล้ว" : "พลาด — เป้าหมายรู้ตัวแล้ว";
            if (qteDirection != null) qteDirection.text = snapshot.succeeded ? "✓" : "✕";
            if (qteBeatText != null) qteBeatText.text = snapshot.succeeded ? "ผ่านครบ 3 จังหวะ" : "จังหวะไม่ตรงหรือหมดเวลา";
            if (qteTimerFill != null) qteTimerFill.fillAmount = snapshot.succeeded ? 1f : 0f;
            qteRoot.SetActive(true);
            qteRoot.transform.SetAsLastSibling();
            resultRoutine = StartCoroutine(HideResult());
        }

        private IEnumerator HideResult()
        {
            yield return new WaitForSecondsRealtime(ResultDisplaySeconds);
            if (qteRoot != null) qteRoot.SetActive(false);
            resultRoutine = null;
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
                pursuitStatus.text = $"ตำรวจไล่ตาม  •  หนีพ้น {escaped} / {snapshot.escapeLimit}" + (snapshot.underOfficerSight ? "  •  ถูกมองเห็น!" : "  •  หลบสายตาและหนีให้พ้น");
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
            switch ((direction ?? string.Empty).ToLowerInvariant())
            {
                case "left": case "ซ้าย": return "←  ซ้าย";
                case "right": case "ขวา": return "ขวา  →";
                case "up": case "ขึ้น": return "↑  ขึ้น";
                case "down": case "ลง": return "ลง  ↓";
                default: return "กดปุ่มที่แสดง";
            }
        }
    }
}
