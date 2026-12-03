using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeadMansHand.Full
{
    public static class FullBuild
    {
        const string ScenePath = "Assets/DeadMansHand/Scenes/FullGame.unity";
        [MenuItem("Dead Man's Hand/Open Full Game")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dead Man's Hand/Verify Full Game")]
        public static void Verify()
        {
            MatchChecks.Run();
            PresentationChecks.Run();
            Directory.CreateDirectory("QA/FullGame");
            File.WriteAllText("QA/FullGame/rules-passed.txt", "PASS: MatchChecks and PresentationChecks; " + DateTime.UtcNow.ToString("O"));
        }

        [MenuItem("Dead Man's Hand/Build Windows Full Game")]
        public static void Windows()
        {
            ImportOriginalArt();
            Prepare();
            Verify();
            Build(BuildTarget.StandaloneWindows64, "Build/DeadMansHand/DeadMansHand.exe");
        }

        [MenuItem("Dead Man's Hand/Build macOS Full Game")]
        public static void Mac()
        {
            ImportOriginalArt();
            Prepare();
            Verify();
            Build(BuildTarget.StandaloneOSX, "Build/macOS/DeadMansHand.app");
        }

        static void ImportOriginalArt()
        {
            foreach(string file in new[]{"CardAtlas","Room"})
            {
                string path="Assets/DeadMansHand/Resources/ApprovedArt/"+file+".png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null)throw new Exception("Original artwork missing: "+path);
                importer.textureType=TextureImporterType.Default;importer.npotScale=TextureImporterNPOTScale.None;
                importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
                importer.SaveAndReimport();
            }
        }

        static void Prepare()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cam.tag = "MainCamera";
                cam.transform.position = new Vector3(0, 0, -10);
                cam.GetComponent<Camera>().orthographic = true;
                cam.GetComponent<Camera>().backgroundColor = new Color(.04f, .08f, .09f);
                new GameObject("Full Match Controller").AddComponent<MatchTable>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            PlayerSettings.productName = "Dead Man's Hand";
            PlayerSettings.companyName = "DMH Team 19";
            PlayerSettings.bundleVersion = "2.1.0";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(ScenePath, true)};
            AssetDatabase.SaveAssets();
        }

        static void Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes = new[]{ScenePath}, locationPathName = path, target = target, options = BuildOptions.None});
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Build failed: " + report.summary.result);
            Directory.CreateDirectory("QA/FullGame");
            File.WriteAllText("QA/FullGame/build-" + target + ".txt", "PASS " + DateTime.UtcNow.ToString("O") + "\n" + report.summary.totalSize + " bytes");
        }
    }
}
