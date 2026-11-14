using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MirrorRun.EditorTools
{
    // One-click builds for itch.io. Output goes to /Builds (ignored by git).
    public static class MirrorRunBuild
    {
        const string Scene = "Assets/MirrorRun/Scenes/MirrorRun.unity";

        [MenuItem("Mirror Run/Build Windows")]
        public static string BuildWindows()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = "Builds/MirrorRun-Windows/MirrorRun.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            return Report("Windows", r);
        }

        [MenuItem("Mirror Run/Build WebGL (itch.io)")]
        public static string BuildWebGL()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;   // works on itch.io without server headers
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = "Builds/WebGL",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            return Report("WebGL", r);
        }

        static string Report(string name, BuildReport r)
        {
            var s = r.summary;
            string msg = $"{name}: {s.result}, {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime.TotalSeconds:0}s, errors={s.totalErrors}";
            Debug.Log("Mirror Run build -> " + msg);
            return msg;
        }
    }
}
