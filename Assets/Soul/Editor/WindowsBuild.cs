using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Soul.Editor
{
    public static class WindowsBuild
    {
        [MenuItem("Soul/Build Windows")]
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Soul/Scenes/Course.unity" },
                locationPathName = "Builds/Windows-x64/SoulCourse.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException(report.summary.result.ToString());
        }
    }
}
