#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JT.EditorTools
{
    /// <summary>
    /// 一键构建：Step1 工程设置 → Step2 资源导入/库/字体/URP → Step3 场景 → Step4 打包。
    /// 每一步都能单独用 -executeMethod 调用，可重复执行。
    /// </summary>
    public static class JTBuilder
    {
        const string Root = "Assets/JT";

        static void Log(string s) { Debug.Log("[JTBuilder] " + s); }

        // ═════════════════════ Step 1：工程设置 ═════════════════════
        [MenuItem("借瞳者/1 工程设置")]
        public static void Step1_Setup()
        {
            SetupTagsAndLayers();
            PlayerSettings.productName = "借瞳者";
            PlayerSettings.companyName = "JT Studio";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            AssetDatabase.SaveAssets();

            // TMP Essentials（异步导入；用回调结束进程）
            string pkg = "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";
            if (!Directory.Exists("Assets/TextMesh Pro") && File.Exists(pkg))
            {
                Log("导入 TMP Essentials …");
                AssetDatabase.importPackageCompleted += n => { Log("TMP 导入完成"); EditorApplication.Exit(0); };
                AssetDatabase.importPackageFailed += (n, e) => { Log("TMP 导入失败 " + e); EditorApplication.Exit(1); };
                AssetDatabase.ImportPackage(pkg, false);
                double t0 = EditorApplication.timeSinceStartup;
                EditorApplication.update += () => { if (EditorApplication.timeSinceStartup - t0 > 240) EditorApplication.Exit(2); };
            }
            else
            {
                Log("Step1 完成（TMP 已存在）");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
        }

        static void SetupTagsAndLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            string[] names = { "Ground", "OneWay", "Player", "Hazard", "Pickup", "Enemy", "Hittable", "BossHurt", "Trigger", "Fx" };
            for (int i = 0; i < names.Length; i++) layers.GetArrayElementAtIndex(8 + i).stringValue = names[i];
            var sl = tm.FindProperty("m_SortingLayers");
            string[] sorts = { "BG_Far", "BG_Mid", "BG_Near", "Behind", "Ground", "Props", "Enemy", "Player", "FX", "FG", "Fog" };
            sl.arraySize = 1 + sorts.Length;
            for (int i = 0; i < sorts.Length; i++)
            {
                var e = sl.GetArrayElementAtIndex(1 + i);
                e.FindPropertyRelative("name").stringValue = sorts[i];
                e.FindPropertyRelative("uniqueID").intValue = 1000 + i;
                e.FindPropertyRelative("locked").boolValue = false;
            }
            tm.ApplyModifiedProperties();
        }

        // ═════════════════════ Step 2：资源 ═════════════════════
        [MenuItem("借瞳者/2 导入资源与资源库")]
        public static void Step2_Assets()
        {
            try
            {
                ImportTextures();
                ImportAudio();
                BuildFonts();
                BuildLibraries();
                SetupUrp();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Log("Step2 完成");
            }
            catch (Exception e) { Debug.LogError("[JTBuilder] Step2 失败: " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void ImportTextures()
        {
            string idx = Root + "/Art/art_index.txt";
            if (!File.Exists(idx)) { Debug.LogError("缺少 art_index.txt"); return; }
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var line in File.ReadAllLines(idx))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var f = line.Split(';');
                    string path = Root + "/Art/" + f[0];
                    if (!File.Exists(path)) continue;
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue; }
                    float ppu = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture);
                    float px = float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture), py = float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);
                    var border = new Vector4(float.Parse(f[4]), float.Parse(f[5]), float.Parse(f[6]), float.Parse(f[7]));
                    string wrap = f[8], mesh = f[9], comp = f[10];
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = ppu;
                    ti.mipmapEnabled = false;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.wrapMode = wrap == "repeat" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    ti.alphaIsTransparency = true;
                    ti.sRGBTexture = true;
                    ti.maxTextureSize = 4096;
                    ti.textureCompression = comp == "high" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                    var s = new TextureImporterSettings();
                    ti.ReadTextureSettings(s);
                    s.spriteAlignment = (int)SpriteAlignment.Custom;
                    s.spritePivot = new Vector2(px, py);
                    s.spriteBorder = border;
                    s.spriteMeshType = mesh == "full" ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
                    s.spriteGenerateFallbackPhysicsShape = false;
                    ti.SetTextureSettings(s);
                    ti.spriteBorder = border;
                    ti.SaveAndReimport();
                    n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            Log("纹理设置 " + n + " 个");
        }

        static void ImportAudio()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Audio" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ai = AssetImporter.GetAtPath(p) as AudioImporter;
                if (ai == null) continue;
                var s = ai.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = p.Contains("/music/") || p.Contains("/amb/") ? 0.55f : 0.7f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.defaultSampleSettings = s;
                ai.forceToMono = false;
                ai.SaveAndReimport();
                n++;
            }
            Log("音频设置 " + n + " 个");
        }

        // ───── 字体 → TMP 动态字体资产 ─────
        static void BuildFonts()
        {
            Directory.CreateDirectory(Root + "/Resources/Fonts");
            var chars = new HashSet<char>();
            foreach (var f in Directory.GetFiles(Root + "/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (char c in File.ReadAllText(f)) if (c > 127) chars.Add(c);
            foreach (char c in "0123456789.,:;!?-+/%×·、。，！？：；“”‘’（）《》") chars.Add(c);
            string charStr = new string(chars.ToArray());
            MakeFont("JT_Body", "JTFont_Body", 56, 6, charStr);
            MakeFont("JT_Narrative", "JTFont_Narrative", 56, 6, charStr);
            MakeFont("JT_Brush", "JTFont_Brush", 72, 8, charStr, 4096);
        }

        static void MakeFont(string ttfName, string assetName, int sampling, int padding, string chars, int atlas = 2048)
        {
            string ttf = Root + "/Fonts/" + ttfName + ".ttf";
            string path = Root + "/Resources/Fonts/" + assetName + ".asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
            if (font == null) { Debug.LogError("缺少字体 " + ttf); return; }
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var fa = TMP_FontAsset.CreateFontAsset(font, sampling, padding, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, true);
            if (fa == null) { Debug.LogError("创建 TMP 字体失败 " + ttf); return; }
            fa.name = assetName;
            AssetDatabase.CreateAsset(fa, path);
            if (fa.material != null) { fa.material.name = assetName + " Material"; AssetDatabase.AddObjectToAsset(fa.material, fa); }
            if (fa.atlasTextures != null) for (int i = 0; i < fa.atlasTextures.Length; i++) { fa.atlasTextures[i].name = assetName + " Atlas " + i; AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa); }
            var atlas0 = fa.atlasTexture;   // 读一次属性以初始化 TMP 内部 m_AtlasTexture 引用；否则字符多到要开第二张图集时 TMP 内部会空引用
            fa.TryAddCharacters(chars, out string missing);
            // 多图集时新增的贴图也要挂到资产上
            if (fa.atlasTextures != null)
                for (int i = 0; i < fa.atlasTextures.Length; i++)
                    if (!AssetDatabase.Contains(fa.atlasTextures[i])) { fa.atlasTextures[i].name = assetName + " Atlas " + i; AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa); }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Log(assetName + " 已创建，缺字符数=" + (missing == null ? 0 : missing.Length) + "，图集数=" + (fa.atlasTextures != null ? fa.atlasTextures.Length : 0));
        }

        // ───── 资源库 ─────
        static void BuildLibraries()
        {
            Directory.CreateDirectory(Root + "/Resources");

            // 美术库
            var art = ScriptableObject.CreateInstance<ArtLibrary>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { Root + "/Art" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp == null) continue;
                art.names.Add(Path.GetFileNameWithoutExtension(p)); art.sprites.Add(sp);
            }
            SaveAsset(art, Root + "/Resources/JTArtLibrary.asset");

            // 音频库
            var au = ScriptableObject.CreateInstance<AudioLibrary>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Audio" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c == null) continue;
                au.names.Add(Path.GetFileNameWithoutExtension(p)); au.clips.Add(c);
            }
            SaveAsset(au, Root + "/Resources/JTAudioLibrary.asset");

            // 配置
            if (!File.Exists(Root + "/Resources/JTConfig.asset")) SaveAsset(ScriptableObject.CreateInstance<JTConfig>(), Root + "/Resources/JTConfig.asset");

            // 材质 + FX 库
            var sprMat = MakeMaterial(Root + "/Materials/Sprite_Default.mat", "Sprites/Default");
            var addMat = MakeMaterial(Root + "/Materials/FX_Additive.mat", "JT/SpriteAdditive");
            var flatMat = MakeMaterial(Root + "/Materials/FX_Flat.mat", "JT/SpriteFlat");
            var dissolveMat = MakeMaterial(Root + "/Materials/FX_Dissolve.mat", "JT/SpriteDissolve");
            MakeMaterial(Root + "/Materials/FX_FogReflect.mat", "JT/FogReflection");   // 雾墙模拟倒影（LevelKit.Fog 引用）
            // 过场动画的「墨染显影 / 墨幕溶解」UI 材质：放 Resources 以便 StoryScene 用 Resources.Load 取到并打进包体
            MakeMaterial(Root + "/Resources/UI_InkWipe.mat", "JT/UIInkWipe");
            var fx = ScriptableObject.CreateInstance<FXLibrary>();
            fx.matAlpha = sprMat; fx.matAdd = addMat; fx.matDissolve = dissolveMat;
            SaveAsset(fx, Root + "/Resources/JTFXLibrary.asset");
            Log("资源库完成：美术 " + art.names.Count + "，音频 " + au.names.Count);
        }

        public static Material MakeMaterial(string path, string shaderName)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shaderName);
            if (sh == null) { Debug.LogError("找不到 shader " + shaderName); return null; }
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            return m;
        }

        static void SaveAsset(UnityEngine.Object o, string path)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(o, path);
        }

        // ───── URP：水墨渲染特性 + 后处理 Volume ─────
        static void SetupUrp()
        {
            string rpath = "Assets/Settings/Renderer2D.asset";
            var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(rpath);
            if (data == null) { Debug.LogError("找不到 Renderer2D.asset"); return; }
            var so = new SerializedObject(data);
            var feats = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            // 已有则更新
            bool exists = false;
            for (int i = 0; i < feats.arraySize; i++)
                if (feats.GetArrayElementAtIndex(i).objectReferenceValue is InkEyeFeature) exists = true;
            if (!exists)
            {
                var feature = ScriptableObject.CreateInstance<InkEyeFeature>();
                feature.name = "JT Ink Eye";
                feature.shader = Shader.Find("Hidden/JT/InkEye");
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string guid, out long local);
                feats.arraySize++; feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = local;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(data);
            }
            else
            {
                for (int i = 0; i < feats.arraySize; i++)
                    if (feats.GetArrayElementAtIndex(i).objectReferenceValue is InkEyeFeature f) { f.shader = Shader.Find("Hidden/JT/InkEye"); EditorUtility.SetDirty(f); }
            }

            // Volume 配置
            string vp = Root + "/Resources/JTVolume.asset";
            if (File.Exists(vp)) AssetDatabase.DeleteAsset(vp);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, vp);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.72f); bloom.highQualityFiltering.Override(true);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.28f); vig.smoothness.Override(0.55f); vig.color.Override(new Color(0.02f, 0.03f, 0.06f));
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(-0.1f); ca.contrast.Override(10f); ca.saturation.Override(-6f);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.16f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            Log("URP 渲染特性与 Volume 完成");
        }

        // ═════════════════════ Step 4：打包 ═════════════════════
        [MenuItem("借瞳者/4 打包 Windows")]
        public static void Step4_BuildPlayer()
        {
            // 如果上一次打的是 WebGL，先切回 Windows 独立平台（BuildPlayer 要求活动平台一致）
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            string outDir = "Build";
            Directory.CreateDirectory(outDir);
            var opt = new BuildPlayerOptions { scenes = scenes, locationPathName = outDir + "/借瞳者.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None };
            var rep = BuildPipeline.BuildPlayer(opt);
            Log("打包结果: " + rep.summary.result + "  大小 " + (rep.summary.totalSize / 1048576) + " MB  错误 " + rep.summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        // ═════════════════════ Step 5：WebGL 网页版（试玩链接用）═════════════════════
        // 依据《Chapter 13 项目导出与分享》：切到 WebGL 平台 → IL2CPP → 不压缩（任何静态托管都能直接打开）→ 输出 Build/WebGL/index.html
        [MenuItem("借瞳者/5 打包 WebGL 网页版")]
        public static void Step5_WebGL()
        {
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                {
                    Log("切换到 WebGL 平台（首次重导入着色器，较慢）…");
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL) ||
                        EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                    {
                        Debug.LogError("[JTBuilder] 切换 WebGL 平台失败（WebGL Build Support 模块未安装？）");
                        if (Application.isBatchMode) EditorApplication.Exit(2);
                        return;
                    }
                }
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.WebGL, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.WebGL, Il2CppCompilerConfiguration.Release);
                // 不压缩：GitHub Pages / itch.io / Unity Play / 本地 python http.server 都能直接跑，不用配 Content-Encoding
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                PlayerSettings.WebGL.template = "PROJECT:JT";   // 自定义模板：铺满窗口 + 水墨题字载入页（Assets/WebGLTemplates/JT/index.html）
                PlayerSettings.runInBackground = true;
                AssetDatabase.SaveAssets();

                string outDir = "Build/WebGL";
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                Directory.CreateDirectory(outDir);
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var opt = new BuildPlayerOptions { scenes = scenes, locationPathName = outDir, target = BuildTarget.WebGL, options = BuildOptions.None };
                var rep = BuildPipeline.BuildPlayer(opt);
                Log("WebGL 打包结果: " + rep.summary.result + "  大小 " + (rep.summary.totalSize / 1048576) + " MB  错误 " + rep.summary.totalErrors);
                if (Application.isBatchMode) EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("[JTBuilder] WebGL 打包失败: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(3);
            }
        }
    }
}
#endif
