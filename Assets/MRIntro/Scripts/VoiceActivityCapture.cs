using System;
using System.Collections;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace AIChing.MRIntro
{
    public enum VoiceCaptureState
    {
        Initializing,
        RequestingPermission,
        Calibrating,
        WaitingForSpeech,
        Listening,
        SilenceCountdown,
        Complete,
        PermissionDenied,
        MicrophoneUnavailable
    }

    /// <summary>
    /// Records the microphone into a circular buffer and performs lightweight,
    /// local voice activity detection. No cloud service is required at this stage.
    /// </summary>
    public sealed class VoiceActivityCapture : MonoBehaviour
    {
        [Header("Capture")]
        [SerializeField] private int sampleRate = 16000;
        [SerializeField] private int recordingBufferSeconds = 60;
        [SerializeField] private float calibrationSeconds = 1.25f;

        [Header("Voice activity")]
        [SerializeField] private float minimumSpeechThreshold = 0.012f;
        [SerializeField] private float speechAttackSeconds = 0.12f;
        [SerializeField] private float silenceBeforeTransition = 5f;
        [SerializeField] private int analysisWindowSamples = 512;

        public VoiceCaptureState State { get; private set; } = VoiceCaptureState.Initializing;
        public float CurrentLevel { get; private set; }
        public float SpeechThreshold { get; private set; }
        public float SilenceRemaining { get; private set; }
        public AudioClip LastUtterance { get; private set; }
        public bool HasDetectedSpeech { get; private set; }

        public event Action SpeechBegan;
        public event Action<AudioClip> UtteranceCaptured;

        private AudioClip microphoneClip;
        private string microphoneDevice;
        private float[] analysisBuffer;
        private bool captureStarted;
        private bool microphoneReady;
        private float calibrationStartedAt;
        private float noiseFloor = 0.004f;
        private float speechAttack;
        private float lastVoiceAt;
        private int speechStartSample;
        private int lastVoiceSample;

        public void BeginCapture()
        {
            if (captureStarted)
                return;

            captureStarted = true;
            analysisBuffer = new float[Mathf.Max(128, analysisWindowSamples)];
            SpeechThreshold = minimumSpeechThreshold;
            StartCoroutine(StartMicrophoneRoutine());
        }

        public void StopCapture()
        {
            if (!string.IsNullOrEmpty(microphoneDevice) && Microphone.IsRecording(microphoneDevice))
                Microphone.End(microphoneDevice);

            microphoneReady = false;
        }

        private IEnumerator StartMicrophoneRoutine()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                State = VoiceCaptureState.RequestingPermission;
                bool permissionResolved = false;
                bool permissionGranted = false;
                PermissionCallbacks callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ =>
                {
                    permissionGranted = true;
                    permissionResolved = true;
                };
                callbacks.PermissionDenied += _ => permissionResolved = true;
                callbacks.PermissionDeniedAndDontAskAgain += _ => permissionResolved = true;
                Permission.RequestUserPermission(Permission.Microphone, callbacks);

                float permissionTimeout = Time.realtimeSinceStartup + 30f;
                while (!permissionResolved && Time.realtimeSinceStartup < permissionTimeout)
                    yield return null;

                if (!permissionGranted)
                {
                    State = VoiceCaptureState.PermissionDenied;
                    yield break;
                }
            }
#endif

            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                State = VoiceCaptureState.MicrophoneUnavailable;
                yield break;
            }

            microphoneDevice = Microphone.devices[0];

            try
            {
                microphoneClip = Microphone.Start(
                    microphoneDevice,
                    true,
                    Mathf.Max(10, recordingBufferSeconds),
                    Mathf.Max(8000, sampleRate));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("MR Intro could not start the microphone: " + exception.Message);
                State = VoiceCaptureState.MicrophoneUnavailable;
                yield break;
            }

            float startupTimeout = Time.realtimeSinceStartup + 5f;
            while (Microphone.GetPosition(microphoneDevice) <= 0 && Time.realtimeSinceStartup < startupTimeout)
                yield return null;

            if (microphoneClip == null || Microphone.GetPosition(microphoneDevice) <= 0)
            {
                State = VoiceCaptureState.MicrophoneUnavailable;
                yield break;
            }

            microphoneReady = true;
            calibrationStartedAt = Time.unscaledTime;
            State = VoiceCaptureState.Calibrating;
        }

        private void Update()
        {
            if (!captureStarted || State == VoiceCaptureState.Complete)
                return;

            bool simulatedSpeech = IsEditorSimulationPressed();
            float rawLevel = microphoneReady ? ReadMicrophoneLevel() : 0f;
            if (simulatedSpeech)
                rawLevel = Mathf.Max(rawLevel, 0.16f);

            CurrentLevel = Mathf.Lerp(CurrentLevel, rawLevel, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));

            if (microphoneReady && State == VoiceCaptureState.Calibrating)
            {
                noiseFloor = Mathf.Lerp(noiseFloor, rawLevel, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
                SpeechThreshold = Mathf.Clamp(noiseFloor * 3.2f + 0.003f, minimumSpeechThreshold, 0.12f);

                if (Time.unscaledTime - calibrationStartedAt < calibrationSeconds)
                    return;

                State = VoiceCaptureState.WaitingForSpeech;
            }

            // Editor simulation remains usable even when the machine has no microphone.
            if (!microphoneReady && !simulatedSpeech && !HasDetectedSpeech)
                return;

            bool aboveThreshold = simulatedSpeech || rawLevel >= SpeechThreshold;
            int microphonePosition = microphoneReady ? Mathf.Max(0, Microphone.GetPosition(microphoneDevice)) : 0;

            if (!HasDetectedSpeech)
            {
                if (!aboveThreshold)
                {
                    speechAttack = 0f;
                    if (microphoneReady)
                    {
                        noiseFloor = Mathf.Lerp(noiseFloor, rawLevel, 1f - Mathf.Exp(-0.45f * Time.unscaledDeltaTime));
                        SpeechThreshold = Mathf.Clamp(noiseFloor * 3.2f + 0.003f, minimumSpeechThreshold, 0.12f);
                    }
                    return;
                }

                speechAttack += Time.unscaledDeltaTime;
                if (speechAttack < speechAttackSeconds)
                    return;

                HasDetectedSpeech = true;
                speechStartSample = microphonePosition;
                lastVoiceSample = microphonePosition;
                lastVoiceAt = Time.unscaledTime;
                State = VoiceCaptureState.Listening;
                SpeechBegan?.Invoke();
                return;
            }

            if (aboveThreshold)
            {
                lastVoiceAt = Time.unscaledTime;
                lastVoiceSample = microphonePosition;
                SilenceRemaining = silenceBeforeTransition;
                State = VoiceCaptureState.Listening;
                return;
            }

            float silentFor = Time.unscaledTime - lastVoiceAt;
            SilenceRemaining = Mathf.Max(0f, silenceBeforeTransition - silentFor);
            State = VoiceCaptureState.SilenceCountdown;

            if (silentFor >= silenceBeforeTransition)
                CompleteUtterance();
        }

        private float ReadMicrophoneLevel()
        {
            if (microphoneClip == null)
                return 0f;

            int position = Microphone.GetPosition(microphoneDevice);
            if (position <= 0)
                return 0f;

            int start = position - analysisBuffer.Length;
            while (start < 0)
                start += microphoneClip.samples;

            if (!microphoneClip.GetData(analysisBuffer, start))
                return 0f;

            double sum = 0d;
            for (int i = 0; i < analysisBuffer.Length; i++)
                sum += analysisBuffer[i] * analysisBuffer[i];

            return Mathf.Sqrt((float)(sum / analysisBuffer.Length));
        }

        private void CompleteUtterance()
        {
            if (State == VoiceCaptureState.Complete)
                return;

            if (microphoneReady && microphoneClip != null)
                LastUtterance = CopyUtteranceFromCircularBuffer();

            State = VoiceCaptureState.Complete;
            StopCapture();
            UtteranceCaptured?.Invoke(LastUtterance);
        }

        private AudioClip CopyUtteranceFromCircularBuffer()
        {
            int sourceFrames = microphoneClip.samples;
            int channels = microphoneClip.channels;
            int preRoll = Mathf.RoundToInt(microphoneClip.frequency * 0.2f);
            int postRoll = Mathf.RoundToInt(microphoneClip.frequency * 0.25f);
            int start = WrapSample(speechStartSample - preRoll, sourceFrames);
            int end = WrapSample(lastVoiceSample + postRoll, sourceFrames);
            int frameCount = end >= start ? end - start : sourceFrames - start + end;
            frameCount = Mathf.Clamp(frameCount, 1, sourceFrames - 1);

            float[] utteranceData = new float[frameCount * channels];
            int firstFrames = Mathf.Min(frameCount, sourceFrames - start);
            float[] first = new float[firstFrames * channels];
            microphoneClip.GetData(first, start);
            Array.Copy(first, 0, utteranceData, 0, first.Length);

            int secondFrames = frameCount - firstFrames;
            if (secondFrames > 0)
            {
                float[] second = new float[secondFrames * channels];
                microphoneClip.GetData(second, 0);
                Array.Copy(second, 0, utteranceData, first.Length, second.Length);
            }

            AudioClip utterance = AudioClip.Create(
                "MR Intro - Captured Utterance",
                frameCount,
                channels,
                microphoneClip.frequency,
                false);
            utterance.SetData(utteranceData, 0);
            return utterance;
        }

        private static int WrapSample(int sample, int sampleCount)
        {
            if (sampleCount <= 0)
                return 0;

            sample %= sampleCount;
            return sample < 0 ? sample + sampleCount : sample;
        }

        private static bool IsEditorSimulationPressed()
        {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
#elif UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.Space);
#else
            return false;
#endif
        }

        private void OnDisable()
        {
            StopCapture();
        }
    }
}
