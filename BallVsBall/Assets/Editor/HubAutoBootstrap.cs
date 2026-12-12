using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class HubAutoBootstrap
{
    private const string AlwaysStartInHubPref = "BallVsBall_AlwaysStartInHub";
    private const string AutoBuildAttemptedKey = "BallVsBall_HubAutoBuildAttempted";
    private const string ToggleMenuPath = "BallVsBall/Always Start Play Mode in Hub";

    static HubAutoBootstrap()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        EditorApplication.delayCall += EnsureHubReadyAndStartScene;
    }

    private static bool AlwaysStartInHub
    {
        get => EditorPrefs.GetBool(AlwaysStartInHubPref, true);
        set => EditorPrefs.SetBool(AlwaysStartInHubPref, value);
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += EnsureHubReadyAndStartScene;
        }
        else if (state == PlayModeStateChange.ExitingEditMode)
        {
            ApplyPlayModeStartScene();
        }
    }

    private static void EnsureHubReadyAndStartScene()
    {
        if (Application.isBatchMode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        if (!HubSceneExists()
            && !EditorApplication.isPlayingOrWillChangePlaymode
            && !SessionState.GetBool(AutoBuildAttemptedKey, false))
        {
            SessionState.SetBool(AutoBuildAttemptedKey, true);
            HubSceneBuilder.BuildHubAndLinkArena(false);
        }

        ApplyPlayModeStartScene();
    }

    internal static void ApplyPlayModeStartScene()
    {
        if (!AlwaysStartInHub)
        {
            EditorSceneManager.playModeStartScene = null;
            return;
        }

        SceneAsset hubScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(HubSceneBuilder.HubScenePath);
        if (hubScene != null)
        {
            EditorSceneManager.playModeStartScene = hubScene;
        }
    }

    private static bool HubSceneExists()
    {
        return AssetDatabase.LoadAssetAtPath<SceneAsset>(HubSceneBuilder.HubScenePath) != null;
    }

    [MenuItem(ToggleMenuPath)]
    private static void ToggleAlwaysStartInHub()
    {
        AlwaysStartInHub = !AlwaysStartInHub;
        ApplyPlayModeStartScene();
    }

    [MenuItem(ToggleMenuPath, true)]
    private static bool ValidateToggleAlwaysStartInHub()
    {
        Menu.SetChecked(ToggleMenuPath, AlwaysStartInHub);
        return true;
    }
}
