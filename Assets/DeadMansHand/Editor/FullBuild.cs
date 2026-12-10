using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeadMansHand.Full
{
    [InitializeOnLoad]
    public static class FullBuild
    {
        const string ScenePath = "Assets/DeadMansHand/Scenes/FullGame.unity";

        static FullBuild()
        {
            EditorApplication.delayCall += EnsureBrandAssets;
        }

        [MenuItem("Dead Man's Hand/Apply Icon & Logo Settings")]
        public static void ApplyBrandAssets()
        {
            ImportBrandArt();
            ApplyAppIcon();
            AssetDatabase.SaveAssets();
        }

        static void EnsureBrandAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            ImportBrandArt();
            ApplyAppIcon();
            ApplyMobileOrientation();
        }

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
            ImportBrandArt();
        }

        static void ImportBrandArt()
        {
            foreach (string file in new[] { "icon", "logo" })
            {
                string path = "Assets/DeadMansHand/Resources/ApprovedArt/" + file + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                int targetMax = file == "icon" ? 1024 : 2048;
                bool dirty =
                    importer.textureType != TextureImporterType.Default ||
                    importer.npotScale != TextureImporterNPOTScale.None ||
                    importer.maxTextureSize != targetMax ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.filterMode != FilterMode.Bilinear ||
                    importer.mipmapEnabled ||
                    !importer.alphaIsTransparency;
                if (!dirty) continue;
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = targetMax;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        static void ApplyAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/DeadMansHand/Resources/ApprovedArt/icon.png");
            if (icon == null) return;

            var anyCurrent = PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any);
            if (anyCurrent == null || anyCurrent.Length == 0 || anyCurrent[0] != icon)
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            int[] sizes = PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Application);
            int count = sizes != null && sizes.Length > 0 ? sizes.Length : 1;
            var standaloneCurrent = PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Application);
            bool matches = standaloneCurrent != null && standaloneCurrent.Length == count;
            if (matches)
            {
                for (int i = 0; i < count; i++)
                {
                    if (standaloneCurrent[i] != icon) { matches = false; break; }
                }
            }
            if (!matches)
            {
                var icons = new Texture2D[count];
                for (int i = 0; i < count; i++) icons[i] = icon;
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, icons, IconKind.Application);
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
            ApplyAppIcon();
            ApplyMobileOrientation();
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(ScenePath, true)};
            AssetDatabase.SaveAssets();
        }

        static void ApplyMobileOrientation()
        {
            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation)
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            if (PlayerSettings.allowedAutorotateToPortrait)
                PlayerSettings.allowedAutorotateToPortrait = false;
            if (PlayerSettings.allowedAutorotateToPortraitUpsideDown)
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            if (!PlayerSettings.allowedAutorotateToLandscapeLeft)
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            if (!PlayerSettings.allowedAutorotateToLandscapeRight)
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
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

    public sealed class MacIconPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneOSX || Application.platform != RuntimePlatform.OSXEditor)
                return;

            string appPath = report.summary.outputPath;
            if (!appPath.EndsWith(".app", StringComparison.OrdinalIgnoreCase) && Directory.Exists(appPath + ".app"))
                appPath += ".app";
            if (!Directory.Exists(appPath))
                return;

            string iconPng = Path.GetFullPath("Assets/DeadMansHand/Resources/ApprovedArt/icon.png");
            if (!File.Exists(iconPng))
                return;

            string resourcesDir = Path.Combine(appPath, "Contents", "Resources");
            string plistPath = Path.Combine(appPath, "Contents", "Info.plist");
            string icnsPath = Path.Combine(resourcesDir, "PlayerIcon.icns");
            string tempDir = Path.Combine(Path.GetTempPath(), "dmh-icns-" + Guid.NewGuid().ToString("N"));
            string iconsetDir = Path.Combine(tempDir, "PlayerIcon.iconset");

            try
            {
                Directory.CreateDirectory(iconsetDir);
                Directory.CreateDirectory(resourcesDir);

                var entries = new (string name, int size)[]
                {
                    ("icon_16x16.png", 16),
                    ("icon_16x16@2x.png", 32),
                    ("icon_32x32.png", 32),
                    ("icon_32x32@2x.png", 64),
                    ("icon_128x128.png", 128),
                    ("icon_128x128@2x.png", 256),
                    ("icon_256x256.png", 256),
                    ("icon_256x256@2x.png", 512),
                    ("icon_512x512.png", 512),
                    ("icon_512x512@2x.png", 1024),
                };

                foreach (var entry in entries)
                {
                    string outPng = Path.Combine(iconsetDir, entry.name);
                    RunTool("/usr/bin/sips", $"-z {entry.size} {entry.size} -s format png \"{iconPng}\" --out \"{outPng}\"");
                }

                RunTool("/usr/bin/iconutil", $"-c icns \"{iconsetDir}\" -o \"{icnsPath}\"");

                if (File.Exists(plistPath))
                {
                    if (!RunTool("/usr/libexec/PlistBuddy", $"-c \"Set :CFBundleIconFile PlayerIcon.icns\" \"{plistPath}\"", ignoreFailure: true))
                        RunTool("/usr/libexec/PlistBuddy", $"-c \"Add :CFBundleIconFile string PlayerIcon.icns\" \"{plistPath}\"", ignoreFailure: true);
                    RunTool("/usr/libexec/PlistBuddy", $"-c \"Delete :CFBundleIconName\" \"{plistPath}\"", ignoreFailure: true);
                }

                RunTool("/usr/bin/touch", $"\"{appPath}\"", ignoreFailure: true);
                const string lsregister = "/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister";
                if (File.Exists(lsregister))
                    RunTool(lsregister, $"-f \"{appPath}\"", ignoreFailure: true);

                UnityEngine.Debug.Log("Embedded macOS PlayerIcon.icns into " + appPath);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("MacIconPostprocessor failed: " + ex.Message);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        static bool RunTool(string fileName, string arguments, bool ignoreFailure = false)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var proc = Process.Start(psi))
            {
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                if (proc.ExitCode != 0)
                {
                    if (ignoreFailure) return false;
                    throw new Exception($"{fileName} exited with {proc.ExitCode}: {stderr}");
                }
                return true;
            }
        }
    }
}
