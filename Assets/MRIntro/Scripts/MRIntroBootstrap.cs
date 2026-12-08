using UnityEngine;
using UnityEngine.SceneManagement;

namespace AIChing.MRIntro
{
    /// <summary>
    /// Adds the intro without modifying the user's currently edited scene YAML.
    /// The experience is deliberately limited to SampleScene.
    /// </summary>
    public static class MRIntroBootstrap
    {
        private const string TargetSceneName = "SampleScene";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateExperience()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != TargetSceneName)
                return;

            if (Object.FindObjectOfType<MRIntroExperience>() != null)
                return;

            GameObject root = new GameObject("[MR Intro Experience]");
            root.AddComponent<MRIntroExperience>();
        }
    }
}
