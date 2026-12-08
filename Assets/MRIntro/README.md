# MR Intro Prototype

Open `Assets/Scenes/SampleScene.unity` and press Play. The intro is added at runtime, so the scene's existing uncommitted edits and Coin assets are not overwritten.

## Flow

1. The existing OpenXR/Meta passthrough remains visible.
2. A head-following world-space chatbot window asks: **“What would you like to ask?”**
3. Microphone audio is captured locally. Voice activity starts the listening state.
4. Five continuous seconds of silence triggers the transition. Speaking again resets the five-second timer.
5. A stereo-safe procedural warp tunnel and whoosh play, passthrough is covered, and the player arrives in an empty black virtual space.

## Editor test

After the microphone calibration message disappears, hold `Space` to simulate speaking, then release it. The same five-second timer and transition will run even on a computer without a microphone.

## Notes for the next stage

- `MRIntroExperience.CapturedQuestion` exposes the trimmed in-memory `AudioClip` for a later speech-to-text/chatbot integration.
- The blank destination currently uses an opaque black camera clear and `cullingMask = 0`. When virtual content is ready, give that content its own layer and include it in the camera culling mask in `EnterBlankVirtualSpace()`.
- The runtime code is intentionally limited to a scene named `SampleScene` in `MRIntroBootstrap.cs`.
