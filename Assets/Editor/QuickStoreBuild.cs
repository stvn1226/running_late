using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class QuickStoreBuild
{
    public static void Build()
    {
        try
        {
            string platform = Need("RL_PLATFORM");
            string version = Need("RL_VERSION");
            string number = Need("RL_BUILD_NUMBER");
            string output = Path.GetFullPath(Need("RL_OUTPUT"));
            if (!int.TryParse(number, out int code) || code < 1)
                throw new Exception("RL_BUILD_NUMBER must be a positive integer.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new Exception("No enabled build scenes.");
            PlayerSettings.bundleVersion = version;
            BuildTarget target;
            if (platform == "android")
            {
                target = BuildTarget.Android;
                PlayerSettings.Android.bundleVersionCode = code;
                EditorUserBuildSettings.buildAppBundle = true;
                var ids = AssetDatabase.FindAssets("t:BuildCredentials");
                if (ids.Length != 1) throw new Exception("Expected exactly one existing BuildCredentials asset.");
                var credentials = AssetDatabase.LoadAssetAtPath<BuildCredentials>(AssetDatabase.GUIDToAssetPath(ids[0]));
                if (credentials == null || !credentials.KeystoreExists() || string.IsNullOrEmpty(credentials.keystorePassword) || string.IsNullOrEmpty(credentials.keyAliasName) || string.IsNullOrEmpty(credentials.keyAliasPassword))
                    throw new Exception("Existing Android signing configuration is incomplete or the keystore is unavailable.");
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = credentials.GetKeystoreFullPath();
                PlayerSettings.Android.keystorePass = credentials.keystorePassword;
                PlayerSettings.Android.keyaliasName = credentials.keyAliasName;
                PlayerSettings.Android.keyaliasPass = credentials.keyAliasPassword;
                Directory.CreateDirectory(Path.GetDirectoryName(output));
            }
            else if (platform == "ios")
            {
                target = BuildTarget.iOS;
                PlayerSettings.iOS.buildNumber = number;
                Directory.CreateDirectory(output);
            }
            else throw new Exception("Unknown platform.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = output, target = target, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Unity build result: " + report.summary.result);
            Console.WriteLine("UNITY_BUILD_SUCCEEDED " + output);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("UNITY_BUILD_FAILED: " + e.Message);
            EditorApplication.Exit(1);
        }
    }
    private static string Need(string key) { var value = Environment.GetEnvironmentVariable(key); if (string.IsNullOrWhiteSpace(value)) throw new Exception(key + " is required."); return value; }
}
