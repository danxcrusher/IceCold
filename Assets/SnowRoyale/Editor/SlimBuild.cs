using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Leaves code out of the finished game that comes with a package but that the game never uses. The AI package
    /// (com.unity.ai.inference) brings a whole library of windows and buttons, and a part of it cannot be built for the
    /// web. Remove this file if the game ever uses that package.
    /// </summary>
    public sealed class SlimBuild : IFilterBuildAssemblies, IPreprocessBuildWithReport
    {
        static readonly string[] Unused = { "Unity.AppUI", "Unity.InferenceEngine", "Unity.Sentis" };
        static readonly string[] UnusedPackages = { "Packages/com.unity.dt.app-ui/", "Packages/com.unity.ai.inference/" };

        public int callbackOrder => 0;

        public string[] OnFilterAssemblies(BuildOptions options, string[] assemblies) =>
            assemblies.Where(path => !Unused.Any(name =>
                System.IO.Path.GetFileName(path).StartsWith(name, StringComparison.Ordinal))).ToArray();

        public void OnPreprocessBuild(BuildReport report)
        {
            foreach (PluginImporter plugin in PluginImporter.GetAllImporters())
                if (UnusedPackages.Any(plugin.assetPath.StartsWith)) plugin.SetIncludeInBuildDelegate(_ => false);
        }
    }
}
