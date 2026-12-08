# AI Ching

What happens in the pause between asking a question and receiving an answer? This mixed-reality prototype draws on the I Ching to explore the expectations people bring to an AI oracle.

The visitor sees a question floating in their surroundings and speaks aloud. After five seconds of silence, a tunnel of light and sound takes them into darkness. Speaking again before the transition resets the timer.

```mermaid
flowchart LR
  A[Passthrough] --> B[Speak]
  B --> C[Pause]
  C -->|Voice resumes| B
  C -->|Five seconds| D[Warp tunnel]
  D --> E[Black virtual space]
```

## Try the interaction

1. Create a Mixed Reality template project in Unity **2022.3.62f3** with URP, TextMesh Pro, Unity UI and Input System enabled. Import TMP Essential Resources if prompted. Copy the contents of Assets from this repository into the project Assets folder.
2. Open a scene named exactly **SampleScene** with an active Main Camera and press Play. The introduction is created at runtime.
3. After calibration, hold Space to simulate speech, then release it and wait five seconds. Headset passthrough requires compatible OpenXR hardware and microphone permission for voice input.

## Implementation

- [VoiceActivityCapture](Assets/MRIntro/Scripts/VoiceActivityCapture.cs) detects speech activity locally and retains a trimmed audio clip in memory.
- [MRIntroExperience](Assets/MRIntro/Scripts/MRIntroExperience.cs) coordinates the prompt, silence timer and transition.
- [WarpTunnelEffect](Assets/MRIntro/Scripts/WarpTunnelEffect.cs) renders the procedural transition.

The playable introduction ends in darkness. Transcription and an AI-generated reading are future work. This source edition contains the complete introduction module. The host Unity template and exploratory Temple scene are omitted.

