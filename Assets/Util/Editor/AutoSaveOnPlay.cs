using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class AutoSaveOnPlay
{
    private const string PrefKey = "AutoSaveOnPlay_Enabled";
    private const string MenuPath = "Tools/Auto Save On Play";

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static AutoSaveOnPlay()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem(MenuPath)]
    private static void ToggleEnabled()
    {
        Enabled = !Enabled;
        Menu.SetChecked(MenuPath, Enabled);
        Debug.Log($"[AutoSaveOnPlay] {(Enabled ? "ON" : "OFF")}");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleEnabledValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode || !Enabled)
            return;

        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !scene.isDirty || string.IsNullOrEmpty(scene.path))
                continue;

            if (EditorSceneManager.SaveScene(scene))
            {
                Debug.Log($"[AutoSaveOnPlay] Saved scene: {scene.path}");
            }
        }
    }
}
