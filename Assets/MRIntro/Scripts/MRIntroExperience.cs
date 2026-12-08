using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AIChing.MRIntro
{
    /// <summary>
    /// Runtime-built first-use experience for the MR prototype:
    /// passthrough -> voice prompt -> five seconds of silence -> warp -> blank VR.
    /// </summary>
    public sealed class MRIntroExperience : MonoBehaviour
    {
        private const float PanelDistance = 1.25f;
        private const float PanelScale = 0.00128f;
        private const float TransitionDuration = 3.8f;

        private readonly List<RectTransform> waveformBars = new List<RectTransform>();

        private Camera headCamera;
        private VoiceActivityCapture voiceCapture;
        private RectTransform windowTransform;
        private CanvasGroup windowCanvasGroup;
        private TMP_Text statusText;
        private TMP_Text promptText;
        private float panelAppearedAt;
        private bool transitioning;
        private Vector3 followVelocity;

        /// <summary>
        /// The captured in-memory recording. A later speech-to-text/chatbot stage can consume this.
        /// </summary>
        public AudioClip CapturedQuestion => voiceCapture != null ? voiceCapture.LastUtterance : null;

        private IEnumerator Start()
        {
            HideMRTemplateDemoContent();

            float cameraTimeout = Time.realtimeSinceStartup + 8f;
            while (headCamera == null && Time.realtimeSinceStartup < cameraTimeout)
            {
                headCamera = FindHeadCamera();
                if (headCamera == null)
                    yield return null;
            }

            if (headCamera == null)
            {
                Debug.LogError("MR Intro could not find the XR head camera.");
                enabled = false;
                yield break;
            }

            CreateChatbotWindow();
            voiceCapture = gameObject.AddComponent<VoiceActivityCapture>();
            voiceCapture.SpeechBegan += HandleSpeechBegan;
            voiceCapture.UtteranceCaptured += HandleUtteranceCaptured;
            voiceCapture.BeginCapture();
        }

        private void Update()
        {
            if (windowTransform == null || transitioning)
                return;

            float appear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, Time.unscaledTime - panelAppearedAt));
            windowTransform.localScale = Vector3.one * PanelScale * Mathf.Lerp(0.72f, 1f, appear);
            windowCanvasGroup.alpha = appear;

            UpdateStatusText();
            UpdateWaveform();
        }

        private void LateUpdate()
        {
            if (headCamera == null || windowTransform == null || transitioning)
                return;

            Transform head = headCamera.transform;
            Vector3 desiredPosition = head.position + head.forward * PanelDistance - head.up * 0.035f;
            Quaternion desiredRotation = Quaternion.LookRotation(head.forward, head.up);
            float followTime = Mathf.Max(0.025f, 0.11f - Time.unscaledDeltaTime);
            windowTransform.position = Vector3.SmoothDamp(
                windowTransform.position,
                desiredPosition,
                ref followVelocity,
                followTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime);
            windowTransform.rotation = Quaternion.Slerp(
                windowTransform.rotation,
                desiredRotation,
                1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
        }

        private static Camera FindHeadCamera()
        {
            if (Camera.main != null)
                return Camera.main;

            Camera[] cameras = Object.FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i].enabled)
                    return cameras[i];
            }

            return cameras.Length > 0 ? cameras[0] : null;
        }

        private static void HideMRTemplateDemoContent()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
                return;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                string rootName = roots[i].name;
                if (rootName == "Environment" || rootName == "Lighting" || rootName == "UI")
                    roots[i].SetActive(false);
            }
        }

        private void CreateChatbotWindow()
        {
            GameObject window = new GameObject(
                "Chatbot Welcome Window (Runtime)",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));

            windowTransform = window.GetComponent<RectTransform>();
            windowTransform.SetParent(transform, false);
            windowTransform.sizeDelta = new Vector2(900f, 520f);
            windowTransform.localScale = Vector3.one * PanelScale * 0.72f;

            Canvas canvas = window.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = headCamera;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;

            CanvasScaler scaler = window.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 18f;
            scaler.referencePixelsPerUnit = 100f;

            windowCanvasGroup = window.GetComponent<CanvasGroup>();
            windowCanvasGroup.alpha = 0f;
            windowCanvasGroup.interactable = false;
            windowCanvasGroup.blocksRaycasts = false;

            Transform head = headCamera.transform;
            windowTransform.position = head.position + head.forward * PanelDistance - head.up * 0.035f;
            windowTransform.rotation = Quaternion.LookRotation(head.forward, head.up);

            Image backdrop = CreateImage(
                "Glass Backdrop",
                windowTransform,
                new Color32(8, 13, 29, 246),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
            Outline outline = backdrop.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(69, 224, 255, 150);
            outline.effectDistance = new Vector2(3f, -3f);
            outline.useGraphicAlpha = true;

            CreateImage(
                "Top Accent",
                windowTransform,
                new Color32(85, 224, 255, 255),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, -5f),
                Vector2.zero);

            CreateImage(
                "Header Surface",
                windowTransform,
                new Color32(20, 31, 57, 235),
                new Vector2(0f, 0.79f),
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            CreateImage(
                "AI Badge",
                windowTransform,
                new Color32(36, 191, 226, 255),
                new Vector2(0.045f, 0.835f),
                new Vector2(0.125f, 0.955f),
                Vector2.zero,
                Vector2.zero);

            CreateText(
                "AI Badge Text",
                windowTransform,
                "AI",
                28f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Color.white,
                new Vector2(0.045f, 0.835f),
                new Vector2(0.125f, 0.955f),
                Vector2.zero,
                Vector2.zero);

            CreateText(
                "Header Title",
                windowTransform,
                "AI CHING  /  CHATBOT",
                28f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                new Color32(225, 242, 255, 255),
                new Vector2(0.15f, 0.84f),
                new Vector2(0.7f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            CreateText(
                "Privacy Label",
                windowTransform,
                "VOICE READY",
                18f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineRight,
                new Color32(105, 239, 201, 255),
                new Vector2(0.7f, 0.84f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            promptText = CreateText(
                "Question",
                windowTransform,
                "What would you like to ask?",
                52f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                new Color32(244, 249, 255, 255),
                new Vector2(0.07f, 0.58f),
                new Vector2(0.93f, 0.76f),
                Vector2.zero,
                Vector2.zero);

            CreateText(
                "Voice Instruction",
                windowTransform,
                "Speak naturally. I'll listen until you're finished.",
                25f,
                FontStyles.Normal,
                TextAlignmentOptions.Center,
                new Color32(160, 183, 213, 255),
                new Vector2(0.08f, 0.49f),
                new Vector2(0.92f, 0.59f),
                Vector2.zero,
                Vector2.zero);

            CreateWaveform(windowTransform);

            CreateImage(
                "Status Surface",
                windowTransform,
                new Color32(17, 29, 53, 245),
                new Vector2(0.075f, 0.105f),
                new Vector2(0.925f, 0.235f),
                Vector2.zero,
                Vector2.zero);

            statusText = CreateText(
                "Voice Status",
                windowTransform,
                "Preparing the microphone...",
                23f,
                FontStyles.Normal,
                TextAlignmentOptions.Center,
                new Color32(188, 220, 241, 255),
                new Vector2(0.09f, 0.105f),
                new Vector2(0.91f, 0.235f),
                Vector2.zero,
                Vector2.zero);

            CreateText(
                "Editor Hint",
                windowTransform,
                "EDITOR TEST  •  HOLD SPACE TO SPEAK, THEN RELEASE",
                15f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                new Color32(91, 116, 151, 255),
                new Vector2(0.1f, 0.035f),
                new Vector2(0.9f, 0.09f),
                Vector2.zero,
                Vector2.zero);

            panelAppearedAt = Time.unscaledTime;
        }

        private void CreateWaveform(RectTransform parent)
        {
            const int barCount = 31;
            for (int i = 0; i < barCount; i++)
            {
                float x = Mathf.Lerp(0.12f, 0.88f, i / (float)(barCount - 1));
                Image bar = CreateImage(
                    "Voice Bar " + (i + 1),
                    parent,
                    Color.Lerp(new Color32(73, 219, 255, 255), new Color32(143, 90, 255, 255), i / (float)(barCount - 1)),
                    new Vector2(x, 0.365f),
                    new Vector2(x, 0.365f),
                    Vector2.zero,
                    Vector2.zero);

                RectTransform rect = bar.rectTransform;
                rect.sizeDelta = new Vector2(9f, 12f);
                waveformBars.Add(rect);
            }
        }

        private void UpdateStatusText()
        {
            if (voiceCapture == null || statusText == null)
                return;

            switch (voiceCapture.State)
            {
                case VoiceCaptureState.Initializing:
                    statusText.text = "Preparing the microphone...";
                    break;
                case VoiceCaptureState.RequestingPermission:
                    statusText.text = "Please allow microphone access to continue.";
                    break;
                case VoiceCaptureState.Calibrating:
                    statusText.text = "Calibrating for your room...";
                    break;
                case VoiceCaptureState.WaitingForSpeech:
                    statusText.text = "I'm listening — start speaking when you're ready.";
                    break;
                case VoiceCaptureState.Listening:
                    statusText.text = "Listening...";
                    break;
                case VoiceCaptureState.SilenceCountdown:
                    statusText.text = string.Format(
                        "Got it — entering the virtual space in {0:0.0}s",
                        voiceCapture.SilenceRemaining);
                    break;
                case VoiceCaptureState.PermissionDenied:
                    statusText.text = "Microphone access was denied. Editor test: hold SPACE.";
                    break;
                case VoiceCaptureState.MicrophoneUnavailable:
                    statusText.text = "No microphone found. Editor test: hold SPACE.";
                    break;
                case VoiceCaptureState.Complete:
                    statusText.text = "Opening the virtual space...";
                    break;
            }
        }

        private void UpdateWaveform()
        {
            float level = voiceCapture != null ? voiceCapture.CurrentLevel : 0f;
            float threshold = voiceCapture != null ? Mathf.Max(0.018f, voiceCapture.SpeechThreshold) : 0.03f;
            float normalized = Mathf.Clamp01(level / (threshold * 2.4f));
            float time = Time.unscaledTime * Mathf.Lerp(2f, 9f, normalized);

            for (int i = 0; i < waveformBars.Count; i++)
            {
                RectTransform bar = waveformBars[i];
                float waveA = Mathf.Abs(Mathf.Sin(time + i * 0.56f));
                float waveB = Mathf.Abs(Mathf.Sin(time * 0.63f - i * 0.31f));
                float targetHeight = 10f + normalized * (30f + 70f * waveA * waveB);
                Vector2 size = bar.sizeDelta;
                size.y = Mathf.Lerp(size.y, targetHeight, 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime));
                bar.sizeDelta = size;
            }
        }

        private void HandleSpeechBegan()
        {
            if (promptText != null)
                promptText.color = new Color32(116, 233, 255, 255);
        }

        private void HandleUtteranceCaptured(AudioClip utterance)
        {
            if (!transitioning)
                StartCoroutine(TransitionToVirtualSpace());
        }

        private IEnumerator TransitionToVirtualSpace()
        {
            transitioning = true;
            if (statusText != null)
                statusText.text = "Opening the virtual space...";

            voiceCapture.StopCapture();
            WarpTunnelEffect warp = headCamera.gameObject.AddComponent<WarpTunnelEffect>();
            warp.Begin(TransitionDuration);

            float startedAt = Time.unscaledTime;
            bool virtualSpaceEntered = false;
            while (Time.unscaledTime - startedAt < TransitionDuration)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - startedAt) / TransitionDuration);
                warp.SetProgress(progress);

                if (windowCanvasGroup != null)
                    windowCanvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.19f, progress));
                if (windowTransform != null)
                {
                    float shrink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.22f, progress));
                    windowTransform.localScale = Vector3.one * PanelScale * Mathf.Lerp(1f, 0.68f, shrink);
                    windowTransform.position += headCamera.transform.forward * (Time.unscaledDeltaTime * shrink * 1.8f);
                }

                if (!virtualSpaceEntered && progress >= 0.92f)
                {
                    virtualSpaceEntered = true;
                    EnterBlankVirtualSpace();
                }

                yield return null;
            }

            if (!virtualSpaceEntered)
                EnterBlankVirtualSpace();

            if (windowTransform != null)
                Destroy(windowTransform.gameObject);
            Destroy(warp);
        }

        private void EnterBlankVirtualSpace()
        {
            // An opaque camera clear is the most portable way to end a passthrough
            // underlay on OpenXR/Meta while leaving the XR tracking rig alive.
            headCamera.clearFlags = CameraClearFlags.SolidColor;
            headCamera.backgroundColor = Color.black;
            headCamera.cullingMask = 0;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            Camera[] cameras = Object.FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != headCamera)
                    cameras[i].enabled = false;
            }

            // Provider names differ between AR Foundation, Meta OpenXR versions,
            // and vendor runtimes, so this intentionally avoids a hard SDK dependency.
            Behaviour[] behaviours = Object.FindObjectsOfType<Behaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null || behaviour == this || behaviour == voiceCapture)
                    continue;

                string typeName = behaviour.GetType().FullName ?? behaviour.GetType().Name;
                string objectName = behaviour.gameObject.name;
                bool isPassthroughProvider =
                    typeName.IndexOf("Passthrough", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("ARCameraBackground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("ARCameraManager", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("Passthrough", System.StringComparison.OrdinalIgnoreCase) >= 0;

                if (isPassthroughProvider)
                    behaviour.enabled = false;
            }
        }

        private static Image CreateImage(
            string name,
            RectTransform parent,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            Image image = gameObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateText(
            string name,
            RectTransform parent,
            string content,
            float fontSize,
            FontStyles fontStyle,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            TextMeshProUGUI text = gameObject.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        private void OnDestroy()
        {
            if (voiceCapture == null)
                return;

            voiceCapture.SpeechBegan -= HandleSpeechBegan;
            voiceCapture.UtteranceCaptured -= HandleUtteranceCaptured;
        }
    }
}
