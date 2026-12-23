using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZooTycoon.Editor
{
    public static class WindowsBuild
    {
        [MenuItem("ZooTycoon/Build/Windows x64")]
        public static void Run()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                throw new BuildFailedException("Windows x64 빌드 프로필을 선택해 주세요.");
            }

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows"));
            Directory.CreateDirectory(folder);
            string product = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = "사업가 웜뱃";
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Main.unity" },
                    locationPathName = Path.Combine(folder, "Wombat.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new BuildFailedException($"Windows 빌드 실패 · 오류 {report.summary.totalErrors}건");
                }
                Debug.Log($"Windows x64 빌드 완료 · {report.summary.outputPath}");
            }
            finally
            {
                PlayerSettings.productName = product;
            }
        }
    }
}
