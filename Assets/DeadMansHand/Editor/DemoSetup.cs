using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeadMansHand
{
    [InitializeOnLoad]
    public static class DemoSetup
    {
        const string BattlePath = "Assets/DeadMansHand/Scenes/DemoBattle.unity";
        const string LabPath = "Assets/DeadMansHand/Scenes/PhysicsLab.unity";

        static DemoSetup() { EditorApplication.delayCall += EnsureBuildScenes; }

        static void EnsureBuildScenes()
        {
            if (!File.Exists(BattlePath) || !File.Exists(LabPath)) return;
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            foreach (var path in new[] { BattlePath, LabPath })
            {
                int index = scenes.FindIndex(s => s.path == path);
                if (index < 0) { scenes.Add(new EditorBuildSettingsScene(path, true)); changed = true; }
                else if (!scenes[index].enabled) { scenes[index].enabled = true; changed = true; }
            }
            if (changed) EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Dead Man's Hand/Open Demo")]
        public static void OpenDemo()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureBuildScenes();
            EditorSceneManager.OpenScene(BattlePath);
        }

        [MenuItem("Dead Man's Hand/Open Physics Lab")]
        public static void OpenLab()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureBuildScenes();
            EditorSceneManager.OpenScene(LabPath);
        }

        [MenuItem("Dead Man's Hand/Run Rule and Physics Checks")]
        public static void Verify()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before running checks.");
            RuleChecks.Run();
            PhysicsChecks.Run();
            Debug.Log("DEAD MAN'S HAND: all rule and physics checks passed.");
        }

        // Used only for the isolated verification project, never for replacing a user's scene.
        public static void PrepareAndBuild()
        {
            Directory.CreateDirectory("Assets/DeadMansHand/Scenes");
            MakeScene(BattlePath, false);
            MakeScene(LabPath, true);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Verify();
            PlayerSettings.productName = "Dead Mans Hand Demo";
            PlayerSettings.companyName = "DMH Student Demo";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BattlePath, true), new EditorBuildSettingsScene(LabPath, true) };
            Directory.CreateDirectory("Build");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { BattlePath, LabPath }, locationPathName = "Build/DeadMansHandDemo.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Demo build failed: " + report.summary.result);
            File.WriteAllText("verification.txt", "PASS: Rules + AI + physics. Windows build succeeded.");
        }

        static void MakeScene(string path, bool lab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera)); cam.tag = "MainCamera";
            cam.transform.position = new Vector3(0, 0, -10);
            var camera = cam.GetComponent<Camera>(); camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.03f, .06f, .06f);
            new GameObject(lab ? "Physics Lab Controller" : "Demo Controller").AddComponent<DemoTable>().physicsLab = lab;
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
