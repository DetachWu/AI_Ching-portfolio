using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AIChing.MRIntro
{
    /// <summary>
    /// A one-draw-call procedural tunnel that is comfortable in stereo rendering.
    /// It is attached to the tracked camera only while the transition is running.
    /// </summary>
    public sealed class WarpTunnelEffect : MonoBehaviour
    {
        private static readonly Color Cyan = new Color(0.1f, 0.9f, 1f, 1f);
        private static readonly Color Violet = new Color(0.62f, 0.3f, 1f, 1f);

        private readonly List<Vector3> vertices = new List<Vector3>(4096);
        private readonly List<Color> colors = new List<Color>(4096);
        private readonly List<int> triangles = new List<int>(6144);

        private GameObject effectRoot;
        private GameObject fadeRoot;
        private Mesh tunnelMesh;
        private Mesh fadeMesh;
        private Material tunnelMaterial;
        private Material fadeMaterial;
        private AudioClip whooshClip;
        private AudioSource whooshSource;
        private float elapsed;
        private float progress;
        private float duration = 3.8f;
        private bool initialized;

        public void Begin(float transitionDuration)
        {
            if (initialized)
                return;

            initialized = true;
            duration = Mathf.Max(1f, transitionDuration);
            CreateTunnelRenderer();
            CreateFadePlane();
            PlayWhoosh();
            SetProgress(0f);
        }

        public void SetProgress(float normalizedProgress)
        {
            progress = Mathf.Clamp01(normalizedProgress);

            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.91f, progress));
            if (fadeMaterial != null)
                fadeMaterial.SetColor("_Color", new Color(0f, 0f, 0f, fade));
        }

        private void LateUpdate()
        {
            if (!initialized || tunnelMesh == null)
                return;

            elapsed += Time.unscaledDeltaTime;
            BuildTunnelMesh();
        }

        private void CreateTunnelRenderer()
        {
            effectRoot = new GameObject("Warp Tunnel (Runtime)");
            effectRoot.transform.SetParent(transform, false);

            MeshFilter filter = effectRoot.AddComponent<MeshFilter>();
            MeshRenderer renderer = effectRoot.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            tunnelMesh = new Mesh
            {
                name = "MR Intro Warp Tunnel",
                indexFormat = IndexFormat.UInt16
            };
            tunnelMesh.MarkDynamic();
            filter.sharedMesh = tunnelMesh;

            Material template = Resources.Load<Material>("MRIntroWarp");
            if (template != null)
                tunnelMaterial = new Material(template);
            else
            {
                Shader shader = Shader.Find("AIChing/MRIntroWarp");
                if (shader != null)
                    tunnelMaterial = new Material(shader);
            }

            if (tunnelMaterial != null)
            {
                tunnelMaterial.name = "MR Intro Warp (Runtime)";
                renderer.sharedMaterial = tunnelMaterial;
            }
        }

        private void CreateFadePlane()
        {
            fadeRoot = new GameObject("Virtual Space Fade (Runtime)");
            fadeRoot.transform.SetParent(transform, false);
            fadeRoot.transform.localPosition = new Vector3(0f, 0f, 0.24f);
            fadeRoot.transform.localScale = new Vector3(1.4f, 1.4f, 1f);

            MeshFilter filter = fadeRoot.AddComponent<MeshFilter>();
            MeshRenderer renderer = fadeRoot.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            fadeMesh = new Mesh { name = "MR Intro Stereo Fade Quad" };
            fadeMesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3(1f, -1f, 0f),
                new Vector3(-1f, 1f, 0f),
                new Vector3(1f, 1f, 0f)
            };
            fadeMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            fadeMesh.bounds = new Bounds(Vector3.zero, new Vector3(3f, 3f, 0.1f));
            filter.sharedMesh = fadeMesh;

            Material template = Resources.Load<Material>("MRIntroFade");
            if (template != null)
                fadeMaterial = new Material(template);
            else
            {
                Shader shader = Shader.Find("AIChing/MRIntroFade");
                if (shader != null)
                    fadeMaterial = new Material(shader);
            }

            if (fadeMaterial != null)
            {
                fadeMaterial.name = "MR Intro Fade (Runtime)";
                renderer.sharedMaterial = fadeMaterial;
            }
        }

        private void BuildTunnelMesh()
        {
            vertices.Clear();
            colors.Clear();
            triangles.Clear();

            float appear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.22f, progress));
            float disappear = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 0.94f, progress));
            float intensity = appear * disappear;
            float speed = Mathf.Lerp(2.2f, 10f, Mathf.SmoothStep(0f, 1f, progress));

            const int ringCount = 18;
            const int ringSegments = 48;
            const float nearZ = 0.48f;
            const float tunnelDepth = 11.5f;

            for (int ring = 0; ring < ringCount; ring++)
            {
                float initialZ = ring * (tunnelDepth / ringCount);
                float z = nearZ + Mathf.Repeat(initialZ - elapsed * speed, tunnelDepth);
                float radius = z * 0.61f + 0.04f;
                float thickness = Mathf.Lerp(0.035f, 0.012f, z / (nearZ + tunnelDepth));
                Color ringColor = Color.Lerp(Cyan, Violet, Hash01(ring * 37 + 5));
                ringColor.a = intensity * Mathf.Lerp(0.72f, 0.16f, z / (nearZ + tunnelDepth));

                for (int segment = 0; segment < ringSegments; segment++)
                {
                    if (Hash01(ring * 101 + segment * 7) < 0.13f)
                        continue;

                    float angle0 = segment * Mathf.PI * 2f / ringSegments;
                    float angle1 = (segment + 0.78f) * Mathf.PI * 2f / ringSegments;
                    Vector3 direction0 = new Vector3(Mathf.Cos(angle0), Mathf.Sin(angle0), 0f);
                    Vector3 direction1 = new Vector3(Mathf.Cos(angle1), Mathf.Sin(angle1), 0f);
                    Vector3 center = new Vector3(0f, 0f, z);

                    AppendQuad(
                        center + direction0 * (radius - thickness),
                        center + direction0 * (radius + thickness),
                        center + direction1 * (radius - thickness),
                        center + direction1 * (radius + thickness),
                        ringColor,
                        ringColor);
                }
            }

            const int streakCount = 44;
            for (int streak = 0; streak < streakCount; streak++)
            {
                float angle = Hash01(streak * 53 + 19) * Mathf.PI * 2f;
                float initialZ = Hash01(streak * 97 + 31) * tunnelDepth;
                float streakSpeed = speed * Mathf.Lerp(0.8f, 1.35f, Hash01(streak * 11));
                float zNear = nearZ + Mathf.Repeat(initialZ - elapsed * streakSpeed, tunnelDepth);
                float length = Mathf.Lerp(0.7f, 2.4f, progress) * Mathf.Lerp(0.7f, 1.3f, Hash01(streak * 23));
                float zFar = Mathf.Min(nearZ + tunnelDepth, zNear + length);
                float angleWidth = 0.004f + 0.004f * Hash01(streak * 17);

                Vector3 nearLeft = ConePoint(angle - angleWidth, zNear);
                Vector3 nearRight = ConePoint(angle + angleWidth, zNear);
                Vector3 farLeft = ConePoint(angle - angleWidth, zFar);
                Vector3 farRight = ConePoint(angle + angleWidth, zFar);

                Color nearColor = Color.Lerp(Cyan, Violet, Hash01(streak * 29));
                nearColor.a = intensity * 0.8f;
                Color farColor = nearColor;
                farColor.a = 0.03f * intensity;
                AppendQuad(nearLeft, nearRight, farLeft, farRight, nearColor, farColor);
            }

            tunnelMesh.Clear(false);
            tunnelMesh.SetVertices(vertices);
            tunnelMesh.SetColors(colors);
            tunnelMesh.SetTriangles(triangles, 0, false);
            tunnelMesh.bounds = new Bounds(new Vector3(0f, 0f, 6f), new Vector3(18f, 18f, 13f));
        }

        private static Vector3 ConePoint(float angle, float z)
        {
            float radius = z * 0.61f + 0.04f;
            return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
        }

        private void AppendQuad(
            Vector3 nearLeft,
            Vector3 nearRight,
            Vector3 farLeft,
            Vector3 farRight,
            Color nearColor,
            Color farColor)
        {
            int index = vertices.Count;
            vertices.Add(nearLeft);
            vertices.Add(nearRight);
            vertices.Add(farLeft);
            vertices.Add(farRight);
            colors.Add(nearColor);
            colors.Add(nearColor);
            colors.Add(farColor);
            colors.Add(farColor);
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
            triangles.Add(index + 3);
            triangles.Add(index + 1);
        }

        private void PlayWhoosh()
        {
            const int outputRate = 24000;
            int sampleCount = Mathf.RoundToInt(duration * outputRate);
            float[] samples = new float[sampleCount];
            uint randomState = 0x9E3779B9u;
            float filteredNoise = 0f;
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)Mathf.Max(1, sampleCount - 1);
                randomState = randomState * 1664525u + 1013904223u;
                float noise = ((randomState >> 8) / 16777215f) * 2f - 1f;
                filteredNoise = Mathf.Lerp(filteredNoise, noise, 0.08f + t * 0.18f);
                float envelope = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.75f);
                float frequency = Mathf.Lerp(70f, 520f, t * t);
                phase += Mathf.PI * 2f * frequency / outputRate;
                samples[i] = (filteredNoise * 0.16f + Mathf.Sin(phase) * 0.045f) * envelope;
            }

            whooshClip = AudioClip.Create("MR Intro Warp Whoosh", sampleCount, 1, outputRate, false);
            whooshClip.SetData(samples, 0);
            whooshSource = gameObject.AddComponent<AudioSource>();
            whooshSource.playOnAwake = false;
            whooshSource.loop = false;
            whooshSource.spatialBlend = 0f;
            whooshSource.volume = 0.65f;
            whooshSource.clip = whooshClip;
            whooshSource.Play();
        }

        private static float Hash01(int value)
        {
            uint x = (uint)value;
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x & 0x00ffffffu) / 16777215f;
        }

        private void OnDestroy()
        {
            if (tunnelMesh != null)
                Destroy(tunnelMesh);
            if (fadeMesh != null)
                Destroy(fadeMesh);
            if (tunnelMaterial != null)
                Destroy(tunnelMaterial);
            if (fadeMaterial != null)
                Destroy(fadeMaterial);
            if (whooshClip != null)
                Destroy(whooshClip);
            if (effectRoot != null)
                Destroy(effectRoot);
            if (fadeRoot != null)
                Destroy(fadeRoot);
            if (whooshSource != null)
                Destroy(whooshSource);
        }
    }
}
