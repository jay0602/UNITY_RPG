using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

[InitializeOnLoad]
internal static class CourtyardBuildCheck
{
    const string Key = "CourtyardBuildCheck.Pending";
    const string Scene = "Assets/Courtyard/Scenes/Courtyard.unity";
    const string CheckLog = "Temp/CourtyardBuildCheck.txt";
    static double deadline;

    static CourtyardBuildCheck()
    {
        EditorApplication.playModeStateChanged += OnPlayState;
    }

    [MenuItem("Courtyard/Verify ramps and build Windows")]
    static void Start()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(Scene);
        File.WriteAllText(CheckLog, "Opened courtyard.\n");
        SessionState.SetInt(Key, 1);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        int pending = SessionState.GetInt(Key, 0);
        if (pending == 1 && state == PlayModeStateChange.EnteredPlayMode)
        {
            deadline = EditorApplication.timeSinceStartup + 15;
            EditorApplication.update += Check;
        }
        if (pending == 2 && state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetInt(Key, 0);
            EditorApplication.delayCall += Build;
        }
    }

    static void Check()
    {
        var slime = UnityEngine.Object.FindFirstObjectByType<CourtSlime>();
        var agent = slime ? slime.GetComponent<NavMeshAgent>() : null;
        if ((!agent || !agent.isOnNavMesh) && EditorApplication.timeSinceStartup < deadline) return;
        EditorApplication.update -= Check;
        try
        {
            if (!agent || !agent.isOnNavMesh) throw new Exception("Slime is missing from the runtime NavMesh.");
            var player = slime.player;
            if (!player || !player.followCamera || !player.bladeTrail || !player.GetComponent<CharacterController>().enabled)
                throw new Exception("Player references failed to initialize.");
            var landings = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None);
            int count = 0;
            foreach (var landing in landings)
            {
                if (landing.name != "Summit landing") continue;
                string label = landing.transform.parent.name;
                Vector3 top = landing.bounds.center + Vector3.up * landing.bounds.extents.y;
                if (!NavMesh.SamplePosition(top, out var summit, .45f, agent.areaMask))
                    throw new Exception(label + " has no navigable summit.");
                var path = new NavMeshPath();
                foreach (bool uphill in new[] { true, false })
                {
                    Vector3 start = uphill ? agent.transform.position : summit.position;
                    Vector3 end = uphill ? summit.position : agent.transform.position;
                    if (!NavMesh.CalculatePath(start, end, agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete)
                        throw new Exception(label + " has an incomplete path, uphill=" + uphill);
                    File.AppendAllText(CheckLog, label + (uphill ? " up" : " down") + " complete; summit Y=" + summit.position.y + "\n");
                }
                count++;
            }
            if (count != 2) throw new Exception("Expected two landings; got " + count);
            SessionState.SetInt(Key, 2);
        }
        catch (Exception error)
        {
            SessionState.SetInt(Key, 0);
            File.AppendAllText(CheckLog, error.ToString());
            Debug.LogException(error);
        }
        EditorApplication.ExitPlaymode();
    }

    static void Build()
    {
        string destination = Path.GetFullPath("Builds/Windows/Courtyard.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        File.AppendAllText(CheckLog, "Building Windows x64.\n");
        var result = BuildPipeline.BuildPlayer(new[] { Scene }, destination, BuildTarget.StandaloneWindows64, BuildOptions.None);
        File.AppendAllText(CheckLog, "Build " + result.summary.result + ", errors=" + result.summary.totalErrors + "\n");
    }
}
