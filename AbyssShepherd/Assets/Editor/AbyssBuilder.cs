using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Abyss.EditorTools
{
    /// <summary>Unity.exe -batchmode -quit -projectPath … -executeMethod Abyss.EditorTools.AbyssBuilder.BuildCLI</summary>
    public static class AbyssBuilder
    {
        public const string Folder = "After";
        const string ScenePath = "Assets/Scenes/Abyss.unity";
        [MenuItem("Abyss/Build Windows")] public static void BuildMenu() => Build();
        public static void BuildCLI() => EditorApplication.Exit(Build() ? 0 : 1);

        static void Mat(string name, Shader sh, Action<Material> f)
        {
            string p = "Assets/Resources/Materials/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            m.shader = sh; f(m); EditorUtility.SetDirty(m);
        }

        public static void Prepare()
        {
            Directory.CreateDirectory("Assets/Resources/Materials"); Directory.CreateDirectory("Assets/Scenes"); AssetDatabase.Refresh();
            Mat("AbyssLit", AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/Shaders/AbyssLit.shader"), m => m.enableInstancing = true);
            var add = Shader.Find("Legacy Shaders/Particles/Additive");
            foreach (var n in new[] { "SpriteAdditive", "ParticleAdd" }) Mat(n, add, m => m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f)));
            void Surf(string n, bool tri, Color c, float tile, float bump, float smooth, float caustic, float glow, float rim) => Mat("Surface_" + n, Shader.Find("Abyss/Terrain"), m =>
            { m.SetColor("_Color", c); m.SetFloat("_Tile", tile); m.SetFloat("_Bump", bump); m.SetFloat("_Smooth", smooth); m.SetFloat("_Caustic", caustic); m.SetFloat("_Glow", glow); m.SetFloat("_Rim", rim); m.SetFloat("_Tri", tri ? 1 : 0); if (tri) m.EnableKeyword("TRIPLANAR"); else m.DisableKeyword("TRIPLANAR"); });
            Surf("sand", false, new Color(0.85f, 0.95f, 0.9f), 0.09f, 0.8f, 0.15f, 0.38f, 0, 0); Surf("rock", true, new Color(1f, 1.05f, 1.1f), 0.11f, 1f, 0.2f, 0.16f, 0, 0); Surf("coral", true, Color.white, 0.25f, 0.8f, 0.3f, 0, 0.55f, 0.5f);
            PlayerSettings.companyName = "MPU 231-337"; PlayerSettings.productName = "Abyss Shepherd"; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true; PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.enableFrameTimingStats = true; PlayerSettings.SplashScreen.show = false; PlayerSettings.allowUnsafeCode = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // метод 18: из управляемых библиотек удаляется код, до которого нет обращений
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.High);
            var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset"));
            void I(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; } void B(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            I("m_FogStripping", 1); B("m_FogKeepExp2", true); B("m_FogKeepLinear", false); B("m_FogKeepExp", false); I("m_InstancingStripping", 2); so.ApplyModifiedPropertiesWithoutUndo();
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("Bootstrap").AddComponent<AbyssGame>(); EditorSceneManager.SaveScene(s, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }; AssetDatabase.SaveAssets();
        }

        static bool Build()
        {
            Prepare(); bool dev = Array.IndexOf(Environment.GetCommandLineArgs(), "-dev") >= 0;      // -dev: сборка для подключения Unity Profiler
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", Folder + (dev ? "_dev" : ""))); Directory.CreateDirectory(dir);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = Path.Combine(dir, "AbyssShepherd.exe"), target = BuildTarget.StandaloneWindows64, options = dev ? BuildOptions.Development : BuildOptions.CompressWithLz4HC });
            Debug.Log($"[AbyssBuilder] {r.summary.result}, {r.summary.totalSize / 1048576f:0} MB, errors {r.summary.totalErrors}");
            if (r.summary.result != BuildResult.Succeeded) return false;
            // в списке графических API только Direct3D 11: библиотеки Direct3D 12 игра не загружает
            var d12 = Path.Combine(dir, "D3D12"); if (!dev && Directory.Exists(d12)) Directory.Delete(d12, true);
            var lic = Path.Combine(dir, "Fonts_Licenses"); Directory.CreateDirectory(lic); foreach (var f in Directory.GetFiles("Assets/Fonts", "OFL_*.txt")) File.Copy(f, Path.Combine(lic, Path.GetFileName(f)), true);
            return true;
        }
    }
}
