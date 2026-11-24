using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ElementalBlacksmithStory.Core
{
    [InitializeOnLoad]
    public class BuildVersionProcessor : IPreprocessBuildWithReport
    {
        private const string OutputPath = "Assets/Scripts/Generated/BuildInfo.cs";
        public int callbackOrder => 0;

        static BuildVersionProcessor()
        {
            UpdateBuildInfo();
            EditorApplication.focusChanged -= OnEditorFocusChanged;
            EditorApplication.focusChanged += OnEditorFocusChanged;
        }

        private static void OnEditorFocusChanged(bool hasFocus)
        {
            if (hasFocus)
            {
                UpdateBuildInfo();
            }
        }

        private static void UpdateBuildInfo()
        {
            string buildNumber = Environment.GetEnvironmentVariable("BUILD_NUMBER");
            if (string.IsNullOrEmpty(buildNumber))
            {
                buildNumber = GetGitCommitCount();
            }
            WriteBuildInfo(buildNumber);
        }

        private static void WriteBuildInfo(string v)
        {
            string dir = Path.GetDirectoryName(OutputPath);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string code =
$@"namespace ElementalBlacksmithStory.Core
{{
    public static class BuildInfo
    {{
        public const string BuildNumber = ""{v}"";
    }}
}}
";
            if (File.Exists(OutputPath) && File.ReadAllText(OutputPath) == code)
            {
                return;
            }

            File.WriteAllText(OutputPath, code);
            AssetDatabase.Refresh();
        }
        private static string GetGitCommitCount()
        {
            try
            {
                var startInfo = new ProcessStartInfo("git", "rev-list --count HEAD")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var process = Process.Start(startInfo);
                string output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return process.ExitCode == 0 && !string.IsNullOrEmpty(output) ? output : "dev";
            }
            catch
            {
                return "dev";
            }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            UpdateBuildInfo();
        }
    }

}