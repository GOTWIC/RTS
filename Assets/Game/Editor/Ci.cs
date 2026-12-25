using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rts.EditorTools
{
    /// <summary>Entry points for Tools/unity.sh. Run with -executeMethod.</summary>
    public static class Ci
    {
        /// <summary>Fails if the project does not import and compile, because then this never runs.</summary>
        public static void Check()
        {
            Debug.Log("CI: project compiles");
            EditorApplication.Exit(0);
        }

        [MenuItem("RTS/Build/Windows Player")]
        public static void BuildWindows() => Build("Builds/Windows/RTS.exe", BuildOptions.None);

        [MenuItem("RTS/Build/Windows Player (Development)")]
        public static void BuildWindowsDevelopment() => Build("Builds/WindowsDev/RTS.exe", BuildOptions.Development);

        private static void Build(string path, BuildOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options
            });

            BuildSummary summary = report.summary;
            Debug.Log($"CI: build {summary.result}, {summary.totalErrors} errors, {summary.totalSize / 1048576} MB, {summary.totalTime.TotalSeconds:0} s");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage message in step.messages)
                {
                    if (message.type == LogType.Error || message.type == LogType.Exception) { Debug.Log($"CI: {step.name}: {message.content}"); }
                }
            }

            if (Application.isBatchMode) { EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1); }
        }
    }
}
