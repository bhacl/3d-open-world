using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace TownPrototype.EditorTools
{
    public sealed class TownBuildOutput : IPostprocessBuildWithReport
    {
        const string FontLicense = "Assets/TownPrototype/Resources/TownPrototype/Fonts/Noto-Sans-CJK-LICENSE.txt";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var output = report.summary.outputPath;
            if (report.summary.platform == BuildTarget.WebGL)
            {
                ConfigureWebOutput(output);
                return;
            }

            if (report.summary.platform == BuildTarget.StandaloneWindows64 || report.summary.platform == BuildTarget.StandaloneWindows)
                CopyFontLicense(Path.GetDirectoryName(output));
        }

        public static void ConfigureWebOutput(string folder)
        {
            string entryPoint = Path.Combine(folder, "index.html");
            if (File.Exists(entryPoint))
            {
                var html = File.ReadAllText(entryPoint);
                var updated = html
                    .Replace("// config.autoSyncPersistentDataPath = true;", "config.autoSyncPersistentDataPath = true;")
                    .Replace("if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)) {",
                        "if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || window.matchMedia('(pointer: coarse)').matches) {")
                    .Replace("// config.devicePixelRatio = 1;", "config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 1.5);");
                if (updated != html) File.WriteAllText(entryPoint, updated);
            }
            CopyFontLicense(folder);
        }

        static void CopyFontLicense(string outputDirectory)
        {
            if (string.IsNullOrEmpty(outputDirectory)) return;
            string notices = Path.Combine(outputDirectory, "ThirdPartyNotices");
            Directory.CreateDirectory(notices);
            File.Copy(FontLicense, Path.Combine(notices, Path.GetFileName(FontLicense)), overwrite: true);
        }
    }
}
