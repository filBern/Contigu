#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Contigu.EditorTools
{
    /// <summary>
    /// Headless WebGL build of the game as players get it (see .github/workflows/webgl-pages.yml): the scenes of Build Settings, a release build (no Development
    /// build, and the workflow removes the CONTIGU_DEBUG define from Player Settings before this runs, so the QA bridge is not in it). Called with
    /// <c>-executeMethod Contigu.EditorTools.ReleaseWebGLBuild.Build</c>; the output folder comes from <c>-customBuildPath</c> (game-ci) or defaults to Builds/Release.
    /// </summary>
    public static class ReleaseWebGLBuild
    {
        public static void Build()
        {
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled) { scenes.Add(scene.path); }
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = ArgumentValue("-customBuildPath") ?? "Builds/Release",
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Console.WriteLine("ReleaseWebGLBuild: " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + options.locationPathName);
            if (!ok)
            {
                EditorApplication.Exit(1);
            }
        }

        private static string ArgumentValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) { return args[i + 1]; }
            }
            return null;
        }
    }
}
#endif
