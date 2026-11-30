#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace Proto.Editor
{
    public static class ProtoGreyboxSceneBuilder
    {
        private const string ProtoRoot = "Assets/Proto";
        private const string FontsDir = ProtoRoot + "/Fonts";
        private const string DataDir = ProtoRoot + "/Data";
        private const string MaterialsDir = ProtoRoot + "/Materials";
        private const string MainScenePath = "Assets/Scenes/MainScene.unity";
        private const string ScenePath = "Assets/Scenes/Proto_Greybox.unity";

        private const string BaseFontFile = FontsDir + "/Arial_Base.ttf";
        private const string CjkSourceFontFile = FontsDir + "/CJK_Source.ttc";
        private const string BaseFontAssetPath = FontsDir + "/ProtoBase_SDF.asset";
        private const string CjkFallbackAssetPath = FontsDir + "/ProtoCJK_Fallback_SDF.asset";
        private const string DatabaseAssetPath = DataDir + "/CipherDatabase.asset";
        private const string MiniGameConfigAssetPath = DataDir + "/MiniGameConfig.asset";

        private const string CjkGlyphs14 = "月日山水火木风石鸟川云雨雪星";
        private const string BaseChars =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" +
            "абвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz" +
            "0123456789 .,;:!?-_—()[]{}«»/\\|+×=↔→←↑↓°•<>";

        [MenuItem("Proto/Rebuild Greybox Scene (M4)")]
        public static void RebuildGreyboxSceneM4()
        {
            EnsureTmpEssentialResources();

            EnsureFolder("Assets", "Proto");
            EnsureFolder(ProtoRoot, "Fonts");
            EnsureFolder(ProtoRoot, "Data");
            EnsureFolder(ProtoRoot, "Materials");
            EnsureFolder("Assets", "Scenes");

            CipherDatabase database = CreateOrUpdateDatabase();
            MiniGameConfig miniGameConfig = CreateOrUpdateMiniGameConfig();
            ProtoUiThemeConfig themeConfig = ProtoPipBoySpriteGenerator.EnsureThemeConfigAndAssets();
            TMP_FontAsset cjkFallback = CreateOrUpdateCjkFallbackFont();
            TMP_FontAsset baseFont = CreateOrUpdateBaseFont(cjkFallback);
            Dictionary<string, Material> mats = CreateMaterials(database);
            ProtoSatelliteMaterialTuner.ApplySatelliteMaterialSettings();

            if (!File.Exists(MainScenePath))
            {
                Debug.LogError($"[ProtoGreyboxSceneBuilder] Source scene not found at '{MainScenePath}'.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                AssetDatabase.DeleteAsset(ScenePath);
            }

            if (!AssetDatabase.CopyAsset(MainScenePath, ScenePath))
            {
                Debug.LogError($"[ProtoGreyboxSceneBuilder] Failed to copy '{MainScenePath}' to '{ScenePath}'.");
                return;
            }

            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Locate existing MainScene systems
            var realityManager = Object.FindAnyObjectByType<RealityManager>(FindObjectsInactive.Include);
            var assemblySystem = Object.FindAnyObjectByType<AssemblySystem>(FindObjectsInactive.Include);
            var interactionController = Object.FindAnyObjectByType<AssemblyInteractionController>(FindObjectsInactive.Include);
            var oldInteractionController = Object.FindAnyObjectByType<ObjectInteractionController>(FindObjectsInactive.Include);
            var cursorController = Object.FindAnyObjectByType<CursorController>(FindObjectsInactive.Include);
            var freeLookCamera = Object.FindAnyObjectByType<FreeLookCamera>(FindObjectsInactive.Include);
            Camera mainCam = freeLookCamera != null ? freeLookCamera.GetComponent<Camera>() : Camera.main;

            if (realityManager == null || assemblySystem == null || interactionController == null || mainCam == null)
            {
                Debug.LogError("[ProtoGreyboxSceneBuilder] MainScene is missing RealityManager, AssemblySystem, AssemblyInteractionController, or Main Camera.");
                return;
            }

            assemblySystem.gameObject.SetActive(true);
            assemblySystem.enabled = true;
            interactionController.gameObject.SetActive(true);
            interactionController.enabled = true;
            {
                var icSo = new SerializedObject(interactionController);
                SerializedProperty minDistProp = icSo.FindProperty("minDistance");
                if (minDistProp != null) minDistProp.floatValue = 1.8f;
                SerializedProperty centerDurProp = icSo.FindProperty("centerMoveDuration");
                if (centerDurProp != null) centerDurProp.floatValue = 0.12f;
                SerializedProperty relocDepthProp = icSo.FindProperty("doubleClickRelocationDepth");
                if (relocDepthProp != null) relocDepthProp.floatValue = 2.15f;
                SerializedProperty dispDistProp = icSo.FindProperty("displacedObjectDistance");
                if (dispDistProp != null) dispDistProp.floatValue = 3.5f;
                SerializedProperty impulseRelocProp = icSo.FindProperty("useImpulseRelocation");
                if (impulseRelocProp != null) impulseRelocProp.boolValue = true;
                SerializedProperty pushSpeedProp = icSo.FindProperty("doubleClickPushSpeed");
                if (pushSpeedProp != null) pushSpeedProp.floatValue = 3.2f;
                SerializedProperty pushAngProp = icSo.FindProperty("doubleClickPushAngularSpeed");
                if (pushAngProp != null) pushAngProp.floatValue = 1.1f;
                icSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interactionController);
            }
            if (oldInteractionController != null)
                oldInteractionController.enabled = false;

            // Remove/disable placeholder test satellite, background primitives, and test assembly parts from MainScene in this copied scene only
            DestroyIfExists("Satellite Parts");
            DestroyAllSceneObjectsNamed(scene, "Cube", "Sphere", "Moscow", "China");
            var satelliteAssembly = Object.FindAnyObjectByType<SatelliteAssembly>(FindObjectsInactive.Include);
            if (satelliteAssembly != null)
            {
                satelliteAssembly.gameObject.SetActive(false);
            }

            // Disable any stale AssemblyInitialConnections from MainScene; BuildFloatingParts will configure the active one
            foreach (AssemblyInitialConnections initConn in Object.FindObjectsByType<AssemblyInitialConnections>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                initConn.enabled = false;
                var so = new SerializedObject(initConn);
                SerializedProperty pairsProp = so.FindProperty("initialConnections");
                if (pairsProp != null)
                    pairsProp.ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(initConn);
            }

            // Clean up any previous Proto objects if re-running
            DestroyIfExists("ProtoSystems");
            DestroyIfExists("ProtoMusicManager");
            DestroyIfExists("ProtoLighting");
            DestroyIfExists("ShipCompartment");
            DestroyIfExists("FloatingParts");
            DestroyIfExists("ClueZones");
            DestroyIfExists("ProtoCanvas");
            DestroyIfExists("Assembly Success Audio");
            DestroyIfExists("Assembly Failure Audio");
            DestroyIfExists("Disconnection Success Audio");
            DestroyIfExists("Disconnection Attempt Audio");

            // 0. Apply space skybox to level and remove any broken Main Camera Skybox override
            Material spaceSkybox = ProtoMainMenuSceneBuilder.EnsureSpaceSkyboxMaterial();
            if (spaceSkybox != null)
            {
                RenderSettings.skybox = spaceSkybox;
            }
            mainCam.clearFlags = CameraClearFlags.Skybox;
            var camSkybox = mainCam.GetComponent<Skybox>();
            if (camSkybox != null)
            {
                Object.DestroyImmediate(camSkybox);
            }

            ConfigureLevelLighting(mainCam, realityManager, spaceSkybox);

            // Root persistent music manager (DontDestroyOnLoad requires a root GameObject)
            ProtoAudioConfig audioConfig = ProtoMainMenuSceneBuilder.EnsureAudioConfigAsset();
            var musicGo = new GameObject("ProtoMusicManager");
            var musicMgr = musicGo.AddComponent<ProtoMusicManager>();
            musicMgr.Configure(audioConfig);

            // v0.2-mini-alpha sound setup: dedicated event audio objects + camera collision audio
            EventAudioPlayer assemblySuccessAudio = CreateAudioObject(
                "Assembly Success Audio",
                EventAudioPlayer.PlaybackMode.OneShot,
                new[] { "Assets/Sounds/ConnectionTrulyOne.wav", "Assets/Sounds/ConnectionTrulyTwo.wav" },
                cooldown: 0.1f, randomPitch: true, randomVolume: true);
            EventAudioPlayer assemblyFailureAudio = CreateAudioObject(
                "Assembly Failure Audio",
                EventAudioPlayer.PlaybackMode.OneShot,
                new[] { "Assets/Sounds/Error.wav" },
                cooldown: 3f, randomPitch: false, randomVolume: false);
            EventAudioPlayer disconnectionSuccessAudio = CreateAudioObject(
                "Disconnection Success Audio",
                EventAudioPlayer.PlaybackMode.OneShot,
                new[] { "Assets/Sounds/ChpokHigh.wav", "Assets/Sounds/ChpokLow.wav", "Assets/Sounds/ChpokMid.wav" },
                cooldown: 0.1f, randomPitch: true, randomVolume: true);
            EventAudioPlayer disconnectionAttemptAudio = CreateAudioObject(
                "Disconnection Attempt Audio",
                EventAudioPlayer.PlaybackMode.Loop,
                new[] { "Assets/Sounds/Stretch.wav" },
                cooldown: 0.1f, randomPitch: true, randomVolume: true);
            EventAudioPlayer cameraCollisionAudio = ConfigureEventAudioPlayer(
                mainCam.gameObject,
                EventAudioPlayer.PlaybackMode.OneShot,
                new[] { "Assets/Sounds/GlassHigh.wav", "Assets/Sounds/GlassLow.wav", "Assets/Sounds/GlassMid.wav" },
                cooldown: 0.5f, randomPitch: true, randomVolume: true);

            {
                var icSo = new SerializedObject(interactionController);
                SerializedProperty scrollSensProp = icSo.FindProperty("scrollSensitivity");
                if (scrollSensProp != null) scrollSensProp.floatValue = 0.2f;
                SerializedProperty sepThreshProp = icSo.FindProperty("separationThreshold");
                if (sepThreshProp != null) sepThreshProp.floatValue = 1f;
                SerializedProperty sepImpProp = icSo.FindProperty("separationImpulse");
                if (sepImpProp != null) sepImpProp.floatValue = 10f;
                SerializedProperty disconnDelayProp = icSo.FindProperty("disconnectionDelay");
                if (disconnDelayProp != null) disconnDelayProp.floatValue = 0.05f;
                SerializedProperty vibPosProp = icSo.FindProperty("maxPullVibrationPosition");
                if (vibPosProp != null) vibPosProp.floatValue = 0.015f;
                SerializedProperty vibAngProp = icSo.FindProperty("maxPullVibrationAngle");
                if (vibAngProp != null) vibAngProp.floatValue = 10f;
                SerializedProperty vibFreqProp = icSo.FindProperty("pullVibrationFrequency");
                if (vibFreqProp != null) vibFreqProp.floatValue = 24f;
                SerializedProperty connOkProp = icSo.FindProperty("connectionSuccessAudio");
                if (connOkProp != null) connOkProp.objectReferenceValue = assemblySuccessAudio;
                SerializedProperty connFailProp = icSo.FindProperty("connectionFailureAudio");
                if (connFailProp != null) connFailProp.objectReferenceValue = assemblyFailureAudio;
                SerializedProperty disconnOkProp = icSo.FindProperty("disconnectionSuccessAudio");
                if (disconnOkProp != null) disconnOkProp.objectReferenceValue = disconnectionSuccessAudio;
                SerializedProperty disconnLoopProp = icSo.FindProperty("disconnectionAttemptLoopAudio");
                if (disconnLoopProp != null) disconnLoopProp.objectReferenceValue = disconnectionAttemptAudio;
                icSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interactionController);
            }

            // 1. ProtoSystems
            foreach (RealityTransitionEffect oldEffect in Object.FindObjectsByType<RealityTransitionEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(oldEffect);
            }
            {
                var rmSo = new SerializedObject(realityManager);
                SerializedProperty transitionProp = rmSo.FindProperty("transitionEffect");
                if (transitionProp != null)
                    transitionProp.objectReferenceValue = null;
                SerializedProperty keyboardSwitchProp = rmSo.FindProperty("enableKeyboardSwitch");
                if (keyboardSwitchProp != null)
                    keyboardSwitchProp.boolValue = true;
                rmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(realityManager);
            }

            var systemsRoot = new GameObject("ProtoSystems");
            var inputRouter = systemsRoot.AddComponent<ProtoInputRouter>();
            inputRouter.Configure(interactionController, freeLookCamera, cursorController);
            var shutterTransition = systemsRoot.AddComponent<ProtoCameraShutterTransition>();
            shutterTransition.Configure(realityManager);

            var socketHighlighter = assemblySystem.GetComponent<ProtoSocketHighlighter>();
            if (socketHighlighter == null)
                socketHighlighter = assemblySystem.gameObject.AddComponent<ProtoSocketHighlighter>();
            socketHighlighter.Configure(interactionController, assemblySystem);
            EditorUtility.SetDirty(socketHighlighter);

            // 2. 4 Floating Satellite Parts with AssemblyPart + AssemblyGroup + AssemblySocket + ZeroGravityObject + ObjectHighlight
            AllPartsPuzzleRefs puzzleRefs = BuildFloatingParts(mainCam, baseFont, mats, realityManager, assemblySystem, database, cameraCollisionAudio);

            // 3. Ensure EventSystem with InputSystemUIInputModule
            EnsureEventSystem();

            // 4. ProtoCanvas HUD + MiniGame Overlay + 4-Tab Robot Terminal (Dictionary renders above MiniGame)
            if (themeConfig == null || themeConfig.CompassDial == null || themeConfig.TerminalCrtMaterial == null)
                themeConfig = AssetDatabase.LoadAssetAtPath<ProtoUiThemeConfig>(ProtoPipBoySpriteGenerator.ThemeConfigPath);

            var themeTargets = new List<ProtoUiThemeTarget>();
            var crtOverlays = new List<ProtoPipBoyGlitchOverlay>();

            ProtoHudController hud = BuildHudCanvas(baseFont, realityManager, interactionController, inputRouter, database, themeConfig, themeTargets, crtOverlays, out ProtoPipBoyGlitchOverlay hudGlitch);
            var themeCtrl = hud.gameObject.AddComponent<ProtoUiThemeController>();

            MiniGameHostUI miniGameHost = BuildMiniGameOverlay(hud.transform, baseFont, mainCam, assemblySystem, mats, puzzleRefs, database, miniGameConfig, themeConfig, themeTargets);
            DictionaryBoardController dictBoard = BuildDictionaryOverlay(hud.transform, baseFont, realityManager, inputRouter, database, themeConfig, themeTargets);
            miniGameHost.Configure(
                realityManager,
                inputRouter,
                dictBoard,
                miniGameHost.gameObject,
                miniGameHost.GetComponent<Image>(),
                miniGameHost.transform.Find("MiniGameWindow").GetComponent<Image>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/Title").GetComponent<TextMeshProUGUI>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/LayerBadge/BadgeText").GetComponent<TextMeshProUGUI>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/LayerBadge").GetComponent<Image>(),
                null,
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/DictionaryButton").GetComponent<Button>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/ExitButton").GetComponent<Button>(),
                null,
                null,
                miniGameHost.GetComponentsInChildren<MiniGameBase>(true));
            miniGameHost.SetThemeController(themeCtrl);
            dictBoard.SetThemeAndGlitch(themeCtrl, hudGlitch);
            hud.SetDictionaryBoard(dictBoard);
            hud.SetMiniGameHost(miniGameHost);
            BuildVictoryOverlay(hud.transform, baseFont, hud, themeConfig, themeTargets);

            GameObject tutorialBanner = BuildTutorialBanner(
                hud.transform,
                baseFont,
                assemblySystem,
                interactionController,
                miniGameHost,
                dictBoard,
                hud.transform.Find("DictionaryButton")?.GetComponent<RectTransform>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/DictionaryButton")?.GetComponent<RectTransform>(),
                themeConfig,
                themeTargets);

            themeCtrl.Configure(realityManager, themeConfig, themeTargets, crtOverlays.ToArray());
            themeCtrl.ApplyReality(RealityType.A, false);

            // Keep TutorialBanner above MiniGameOverlay/DictionaryOverlay and Mode 1 / Mode 2 buttons above all overlays
            if (tutorialBanner != null) tutorialBanner.transform.SetAsLastSibling();
            Transform mode1T = hud.transform.Find("Mode1Button");
            if (mode1T != null) mode1T.SetAsLastSibling();
            Transform mode2T = hud.transform.Find("Mode2Button");
            if (mode2T != null) mode2T.SetAsLastSibling();
            Transform hudCrtT = hud.transform.Find("HudCrtOverlay");
            if (hudCrtT != null) hudCrtT.SetAsLastSibling();

            if (File.Exists("Assets/Scenes/Proto_MainMenu.unity"))
                EnsureSceneInBuildSettings("Assets/Scenes/Proto_MainMenu.unity");
            EnsureSceneInBuildSettings(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ProtoGreyboxSceneBuilder] M4 scene rebuilt from MainScene copy and saved at '{ScenePath}'.");
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    if (!scenes[i].enabled)
                    {
                        scenes[i].enabled = true;
                        EditorBuildSettings.scenes = scenes.ToArray();
                    }
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void DestroyIfExists(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            if (go != null)
                Object.DestroyImmediate(go);
        }

        private static void DestroyAllSceneObjectsNamed(Scene scene, params string[] targetNames)
        {
            if (!scene.IsValid() || targetNames == null || targetNames.Length == 0)
                return;

            var toDestroy = new List<GameObject>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int c = 0; c < children.Length; c++)
                {
                    GameObject candidate = children[c].gameObject;
                    for (int n = 0; n < targetNames.Length; n++)
                    {
                        if (string.Equals(candidate.name, targetNames[n], System.StringComparison.Ordinal))
                        {
                            toDestroy.Add(candidate);
                            break;
                        }
                    }
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                    Object.DestroyImmediate(toDestroy[i]);
            }
        }

        private static void ConfigureLevelLighting(Camera mainCam, RealityManager realityManager, Material spaceSkybox)
        {
            // Flat ambient mode ensures RenderSettings.ambientLight is applied instead of near-black space skybox GI.
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color ruAmbient = new Color(0.58f, 0.64f, 0.72f, 1f);
            Color cnAmbient = new Color(0.66f, 0.60f, 0.56f, 1f);
            RenderSettings.ambientLight = ruAmbient;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.fog = false;

            if (realityManager != null)
            {
                var rmSo = new SerializedObject(realityManager);
                ConfigureRealityProfile(rmSo.FindProperty("realityAProfile"), spaceSkybox, ruAmbient, 1.0f);
                ConfigureRealityProfile(rmSo.FindProperty("realityBProfile"), spaceSkybox, cnAmbient, 1.0f);
                rmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(realityManager);
            }

            GameObject keyLightGo = GameObject.Find("Directional Light");
            if (keyLightGo != null)
            {
                Object.DestroyImmediate(keyLightGo);
            }

            var lightingRoot = new GameObject("ProtoLighting");

            var fillGo = new GameObject("ProtoFillLight");
            fillGo.transform.SetParent(lightingRoot.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(-25f, 145f, 0f);
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.62f, 0.78f, 1.0f, 1f);
            fillLight.intensity = 0.45f;
            fillLight.shadows = LightShadows.None;

            var rimGo = new GameObject("ProtoRimLight");
            rimGo.transform.SetParent(lightingRoot.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(18f, 215f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.95f, 0.76f, 0.62f, 1f);
            rimLight.intensity = 0.35f;
            rimLight.shadows = LightShadows.None;

            if (mainCam != null)
            {
                Transform existingWorkLight = mainCam.transform.Find("ProtoCamWorkLight");
                if (existingWorkLight != null)
                    Object.DestroyImmediate(existingWorkLight.gameObject);
            }

            DynamicGI.UpdateEnvironment();
        }

        private static void ConfigureRealityProfile(
            SerializedProperty profileProp,
            Material skybox,
            Color ambientLight,
            float ambientIntensity)
        {
            if (profileProp == null)
                return;

            SerializedProperty skyboxProp = profileProp.FindPropertyRelative("skybox");
            if (skyboxProp != null && skybox != null)
                skyboxProp.objectReferenceValue = skybox;

            SerializedProperty ambientProp = profileProp.FindPropertyRelative("ambientLight");
            if (ambientProp != null)
                ambientProp.colorValue = ambientLight;

            SerializedProperty intensityProp = profileProp.FindPropertyRelative("ambientIntensity");
            if (intensityProp != null)
                intensityProp.floatValue = ambientIntensity;

            SerializedProperty fogProp = profileProp.FindPropertyRelative("fogEnabled");
            if (fogProp != null)
                fogProp.boolValue = false;
        }

        private static void EnsureEventSystem()
        {
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static void EnsureTmpEssentialResources()
        {
            if (TMP_Settings.instance != null)
                return;

            string pkgPath = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (File.Exists(pkgPath))
            {
                AssetDatabase.ImportPackage(pkgPath, false);
                AssetDatabase.Refresh();
            }
            else
            {
                Debug.LogWarning($"[ProtoGreyboxSceneBuilder] TMP Essential Resources package not found at '{pkgPath}'.");
            }
        }

        private static CipherDatabase CreateOrUpdateDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<CipherDatabase>(DatabaseAssetPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<CipherDatabase>();
                AssetDatabase.CreateAsset(db, DatabaseAssetPath);
            }

            db.PopulateDefaultGddEntries();
            EditorUtility.SetDirty(db);
            return db;
        }

        private static MiniGameConfig CreateOrUpdateMiniGameConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<MiniGameConfig>(MiniGameConfigAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<MiniGameConfig>();
                AssetDatabase.CreateAsset(cfg, MiniGameConfigAssetPath);
            }

            cfg.PopulateDefaultEntries();
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static TMP_FontAsset CreateOrUpdateCjkFallbackFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CjkFallbackAssetPath);
            if (existing != null)
                AssetDatabase.DeleteAsset(CjkFallbackAssetPath);

            Font sourceCjkFont = AssetDatabase.LoadAssetAtPath<Font>(CjkSourceFontFile);
            if (sourceCjkFont == null)
            {
                Debug.LogError($"[ProtoGreyboxSceneBuilder] CJK source font not found at '{CjkSourceFontFile}'.");
                return null;
            }

            TMP_FontAsset cjkAsset = TMP_FontAsset.CreateFontAsset(
                sourceCjkFont,
                64,
                8,
                GlyphRenderMode.SDFAA,
                512,
                512,
                AtlasPopulationMode.Dynamic,
                false);

            cjkAsset.name = "ProtoCJK_Fallback_SDF";
            bool allAdded = cjkAsset.TryAddCharacters(CjkGlyphs14, out string missing);
            if (!allAdded || !string.IsNullOrEmpty(missing))
                Debug.LogWarning($"[ProtoGreyboxSceneBuilder] Missing CJK glyphs: '{missing}'");
            else
                Debug.Log($"[ProtoGreyboxSceneBuilder] Pre-populated 14 CJK glyphs: {CjkGlyphs14}");

            cjkAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            SaveTmpFontSubAssets(cjkAsset, CjkFallbackAssetPath);
            return cjkAsset;
        }

        private static TMP_FontAsset CreateOrUpdateBaseFont(TMP_FontAsset cjkFallback)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BaseFontAssetPath);
            if (existing != null)
                AssetDatabase.DeleteAsset(BaseFontAssetPath);

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(BaseFontFile);
            if (sourceFont == null)
            {
                Debug.LogError($"[ProtoGreyboxSceneBuilder] Base font not found at '{BaseFontFile}'.");
                return null;
            }

            TMP_FontAsset baseAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                48,
                6,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            baseAsset.name = "ProtoBase_SDF";
            baseAsset.TryAddCharacters(BaseChars, out _);

            if (cjkFallback != null)
                baseAsset.fallbackFontAssetTable = new List<TMP_FontAsset> { cjkFallback };

            SaveTmpFontSubAssets(baseAsset, BaseFontAssetPath);
            return baseAsset;
        }

        private static void SaveTmpFontSubAssets(TMP_FontAsset fontAsset, string assetPath)
        {
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
            {
                fontAsset.atlasTextures[0].name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
        }

        private static Dictionary<string, Material> CreateMaterials(CipherDatabase database)
        {
            var dict = new Dictionary<string, Material>();
            dict["Part_1"] = CreateOrUpdateMat("Mat_Part1", new Color(0.22f, 0.74f, 0.97f, 1f));
            dict["Part_2"] = CreateOrUpdateMat("Mat_Part2", new Color(0.98f, 0.57f, 0.24f, 1f));
            dict["Part_3"] = CreateOrUpdateMat("Mat_Part3", new Color(0.65f, 0.55f, 0.98f, 1f));
            dict["Part_4"] = CreateOrUpdateMat("Mat_Part4", new Color(0.96f, 0.45f, 0.71f, 1f));
            dict["Part_Detail"] = CreateOrUpdateMat("Mat_PartDetail", new Color(0.88f, 0.91f, 0.95f, 1f));
            dict["Part_Repaired"] = CreateOrUpdateMat("Mat_PartRepaired", new Color(0.18f, 0.82f, 0.44f, 1f));
            dict["Socket_Marker"] = CreateOrUpdateMat("Mat_SocketMarker", new Color(0.20f, 0.88f, 0.96f, 1f));
            dict["Socket_Marker"].EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(dict["Socket_Marker"]);

            // Tactile 3D Keypad button materials
            dict["Btn_Idle"] = CreateOrUpdateMat("Mat_BtnIdle", new Color(0.18f, 0.32f, 0.54f, 1f));
            dict["Btn_Hover"] = CreateOrUpdateMat("Mat_BtnHover", new Color(0.30f, 0.62f, 0.96f, 1f));
            dict["Btn_Confirmed"] = CreateOrUpdateMat("Mat_BtnConfirmed", new Color(0.14f, 0.92f, 0.44f, 1f));
            dict["Btn_Confirmed"].EnableKeyword("_EMISSION");
            dict["Btn_Confirmed"].SetColor("_EmissionColor", new Color(0.10f, 0.78f, 0.36f, 1f));
            EditorUtility.SetDirty(dict["Btn_Confirmed"]);
            dict["Btn_Error"] = CreateOrUpdateMat("Mat_BtnError", new Color(0.92f, 0.22f, 0.22f, 1f));
            dict["Btn_HintActive"] = CreateOrUpdateMat("Mat_BtnHintActive", new Color(0.76f, 0.24f, 0.16f, 1f));
            dict["Btn_HintInactive"] = CreateOrUpdateMat("Mat_BtnHintInactive", new Color(0.14f, 0.12f, 0.16f, 1f));

            // 3D Satellite [CN] & [RU] materials (strictly separated, no cross-mixing)
            dict["CN_SolarL"] = LoadRequiredMat("Assets/3d/China/Materials/SolarLChina.mat", dict["Part_1"]);
            dict["CN_SolarR"] = LoadRequiredMat("Assets/3d/China/Materials/SolarRChina.mat", dict["Part_2"]);
            dict["CN_Antena"] = LoadRequiredMat("Assets/3d/China/Materials/Antena.mat", dict["Part_3"]);
            dict["CN_BigChina"] = LoadRequiredMat("Assets/3d/China/Materials/BigChina.mat", dict["Part_4"]);
            dict["CN_ChinaSmall"] = LoadRequiredMat("Assets/3d/China/Materials/ChinaSmall.mat", dict["Part_4"]);

            dict["RU_Lsolar"] = LoadRequiredMat("Assets/3d/Russia/Materials/Lsolar.mat", dict["Part_1"]);
            dict["RU_Rsolar"] = LoadRequiredMat("Assets/3d/Russia/Materials/Rsolar.mat", dict["Part_2"]);
            dict["RU_Antena"] = LoadRequiredMat("Assets/3d/Russia/Materials/Antena.mat", dict["Part_3"]);
            dict["RU_Big"] = LoadRequiredMat("Assets/3d/Russia/Materials/Big.mat", dict["Part_4"]);
            dict["RU_Small"] = LoadRequiredMat("Assets/3d/Russia/Materials/Small.mat", dict["Part_4"]);

            // Shared 3D puzzle rig materials
            dict["Puzzle_Board"] = CreateOrUpdateMat("Mat_PuzzleBoard", new Color(0.08f, 0.11f, 0.17f, 1f));
            dict["Puzzle_TileIdle"] = CreateOrUpdateMat("Mat_PuzzleTileIdle", new Color(0.12f, 0.15f, 0.22f, 1f));
            dict["Puzzle_White"] = CreateOrUpdateMat("Mat_PuzzleWhite", Color.white);
            dict["Puzzle_DrainBtn"] = CreateOrUpdateMat("Mat_PuzzleDrainBtn", new Color(0.35f, 0.24f, 0.28f, 1f));
            dict["Puzzle_RingOuter"] = CreateOrUpdateMat("Mat_PuzzleRingOuter", new Color(0.15f, 0.22f, 0.34f, 1f));
            dict["Puzzle_RingMid"] = CreateOrUpdateMat("Mat_PuzzleRingMid", new Color(0.20f, 0.29f, 0.44f, 1f));
            dict["Puzzle_RingInner"] = CreateOrUpdateMat("Mat_PuzzleRingInner", new Color(0.26f, 0.37f, 0.54f, 1f));

            Color yellowC = database != null && database.GetById("col_yellow") != null ? database.GetById("col_yellow").SwatchColor : new Color(0.95f, 0.80f, 0.20f, 1f);
            Color blueC = database != null && database.GetById("col_blue") != null ? database.GetById("col_blue").SwatchColor : new Color(0.24f, 0.56f, 0.96f, 1f);
            Color greenC = database != null && database.GetById("col_green") != null ? database.GetById("col_green").SwatchColor : new Color(0.22f, 0.82f, 0.45f, 1f);
            dict["Canister_Yellow"] = CreateOrUpdateMat("Mat_CanisterYellow", yellowC);
            dict["Canister_Blue"] = CreateOrUpdateMat("Mat_CanisterBlue", blueC);
            dict["Canister_Green"] = CreateOrUpdateMat("Mat_CanisterGreen", greenC);
            return dict;
        }

        private static Material LoadRequiredMat(string assetPath, Material fallback)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Debug.LogWarning($"[ProtoGreyboxSceneBuilder] Material not found at '{assetPath}', using fallback.");
                return fallback;
            }
            return mat;
        }

        private static Material CreateOrUpdateMat(string matName, Color color)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private struct Part1KeypadRefs
        {
            public Transform PartRoot;
            public Transform[] Transforms;
            public Renderer[] Renderers;
            public Collider[] Colliders;
            public TextMeshPro[] Labels;
            public float KeyRestZ;
            public float KeyHoverZ;
            public float KeyPressedZ;
        }

        private struct Part2DirectionsRefs
        {
            public Transform PartRoot;
            public Transform FocusFace;
            public GameObject HintBoardRoot;
            public TextMeshPro[] HintRowLabels;
            public GameObject InteractiveGridRoot;
            public Renderer CenterIndicatorRenderer;
            public Transform[] ArrowTransforms;
            public Renderer[] ArrowRenderers;
            public Collider[] ArrowColliders;
            public string[] ArrowDirectionIds;
            public float KeyRestZ;
            public float KeyHoverZ;
        }

        private struct Part3DiscsRefs
        {
            public Transform PartRoot;
            public Transform FocusFace;
            public Transform[] RingRotors;
            public Renderer[] RingRenderers;
            public Collider[] RingColliders;
            public Renderer[] RingNotchRenderers;
            public GameObject PerimeterRoot;
            public TextMeshPro[] PerimeterLabels;
        }

        private struct Part4FlasksRefs
        {
            public Transform PartRoot;
            public Transform FocusFace;
            public GameObject HintBoardRoot;
            public TextMeshPro[] HintFlaskLabels;
            public GameObject InteractiveRackRoot;
            public Collider[] CanisterColliders;
            public Renderer[] CanisterOutlineRenderers;
            public Collider[] FlaskColliders;
            public Transform[] FlaskLiquidPivots;
            public Renderer[] FlaskLiquidRenderers;
            public TextMeshPro[] FlaskLevelLabels;
            public Collider[] DrainButtonColliders;
        }

        private struct AllPartsPuzzleRefs
        {
            public Part1KeypadRefs Part1;
            public Part2DirectionsRefs Part2;
            public Part3DiscsRefs Part3;
            public Part4FlasksRefs Part4;
        }

        private static AllPartsPuzzleRefs BuildFloatingParts(
            Camera cam,
            TMP_FontAsset font,
            Dictionary<string, Material> mats,
            RealityManager realityManager,
            AssemblySystem assemblySystem,
            CipherDatabase database,
            EventAudioPlayer cameraCollisionAudio)
        {
            var partsRoot = new GameObject("FloatingParts");
            Transform camT = cam.transform;
            Vector3 fwd = camT.forward;
            Vector3 right = camT.right;
            Vector3 up = camT.up;
            Vector3 origin = camT.position;

            // Create all 4 parts at world origin first so FBX assembled centers and bounds are exact
            var p1 = CreateInteractablePartRoot(
                "Part_01_Sequence", 0,
                "Part 1: Sequence Grid", "Mini-game 1 (5×5 3D keypad on model)",
                Vector3.zero,
                partsRoot.transform);
            InstantiateDualRealityModel(
                p1.transform,
                new[] { "Assets/3d/Russia/Lsolar.fbx" },
                new[] { mats["RU_Lsolar"] },
                new[] { "Assets/3d/China/SolarLChina.fbx" },
                new[] { mats["CN_SolarL"] },
                realityManager,
                out Vector3 p1AssembledCenter,
                out Bounds p1Bounds,
                out Renderer[] p1Renderers);
            p1.GetComponent<ProtoPartMetadata>().ConfigureVisual(p1Renderers, mats["Part_Repaired"]);
            AddInsetBoxCollider(p1, p1Bounds);

            var p2 = CreateInteractablePartRoot(
                "Part_02_Directions", 1,
                "Part 2: Direction Grid", "Mini-game 2 (center color + arrows)",
                Vector3.zero,
                partsRoot.transform);
            InstantiateDualRealityModel(
                p2.transform,
                new[] { "Assets/3d/Russia/Rsolar.fbx" },
                new[] { mats["RU_Rsolar"] },
                new[] { "Assets/3d/China/SolarRChina.fbx" },
                new[] { mats["CN_SolarR"] },
                realityManager,
                out Vector3 p2AssembledCenter,
                out Bounds p2Bounds,
                out Renderer[] p2Renderers);
            p2.GetComponent<ProtoPartMetadata>().ConfigureVisual(p2Renderers, mats["Part_Repaired"]);
            AddInsetBoxCollider(p2, p2Bounds);

            var p3 = CreateInteractablePartRoot(
                "Part_03_Discs", 2,
                "Part 3: Concentric Discs", "Mini-game 3 (3 rotating rings)",
                Vector3.zero,
                partsRoot.transform);
            InstantiateDualRealityModel(
                p3.transform,
                new[] { "Assets/3d/Russia/Antena.fbx" },
                new[] { mats["RU_Antena"] },
                new[] { "Assets/3d/China/Antena.fbx" },
                new[] { mats["CN_Antena"] },
                realityManager,
                out Vector3 p3AssembledCenter,
                out Bounds p3Bounds,
                out Renderer[] p3Renderers);
            p3.GetComponent<ProtoPartMetadata>().ConfigureVisual(p3Renderers, mats["Part_Repaired"]);
            AddInsetBoxCollider(p3, p3Bounds);

            var p4 = CreateInteractablePartRoot(
                "Part_04_Flasks", 3,
                "Part 4: Three Flasks", "Mini-game 4 (liquids & 1–6 scale)",
                Vector3.zero,
                partsRoot.transform);
            InstantiateDualRealityModel(
                p4.transform,
                new[] { "Assets/3d/Russia/Big.fbx", "Assets/3d/Russia/Small.fbx" },
                new[] { mats["RU_Big"], mats["RU_Small"] },
                new[] { "Assets/3d/China/BigChina.fbx", "Assets/3d/China/ChinaSmall.fbx" },
                new[] { mats["CN_BigChina"], mats["CN_ChinaSmall"] },
                realityManager,
                out Vector3 p4AssembledCenter,
                out Bounds p4Bounds,
                out Renderer[] p4Renderers);
            p4.GetComponent<ProtoPartMetadata>().ConfigureVisual(p4Renderers, mats["Part_Repaired"]);
            AddInsetBoxCollider(p4, p4Bounds);

            ConfigurePartAudio(p1, assemblySystem, cameraCollisionAudio);
            ConfigurePartAudio(p2, assemblySystem, cameraCollisionAudio);
            ConfigurePartAudio(p3, assemblySystem, cameraCollisionAudio);
            ConfigurePartAudio(p4, assemblySystem, cameraCollisionAudio);

            // Position all 4 parts as one assembled satellite in front of the camera
            Vector3 satelliteAnchor = origin + fwd * 3.6f;
            Quaternion satRot = Quaternion.LookRotation(fwd, up);
            p4.transform.SetPositionAndRotation(satelliteAnchor, satRot);
            p1.transform.SetPositionAndRotation(satelliteAnchor + satRot * (p1AssembledCenter - p4AssembledCenter), satRot);
            p2.transform.SetPositionAndRotation(satelliteAnchor + satRot * (p2AssembledCenter - p4AssembledCenter), satRot);
            p3.transform.SetPositionAndRotation(satelliteAnchor + satRot * (p3AssembledCenter - p4AssembledCenter), satRot);

            // Mount 3D Puzzles on all 4 Satellite Parts
            Part1KeypadRefs p1Refs = BuildPart1Keypad3D(p1.transform, p1Bounds, font, mats);
            Part2DirectionsRefs p2Refs = BuildPart2Directions3D(p2.transform, p2Bounds, font, mats);
            Part3DiscsRefs p3Refs = BuildPart3Discs3D(p3.transform, p3Bounds, font, mats);
            Part4FlasksRefs p4Refs = BuildPart4Flasks3D(p4.transform, p4Bounds, font, mats);

            // Create exact mating AssemblySockets between Core (p4) and outer parts (p1, p2, p3)
            CreateMatingSocketPair(
                p4, p4AssembledCenter, p4Bounds,
                p1, p1AssembledCenter, p1Bounds,
                "Socket_To_Part_01_Sequence", "Socket_To_Core",
                "CoreWingL", "WingL",
                mats["Socket_Marker"],
                out AssemblySocket p4ToP1, out AssemblySocket p1ToCore);

            CreateMatingSocketPair(
                p4, p4AssembledCenter, p4Bounds,
                p2, p2AssembledCenter, p2Bounds,
                "Socket_To_Part_02_Directions", "Socket_To_Core",
                "CoreWingR", "WingR",
                mats["Socket_Marker"],
                out AssemblySocket p4ToP2, out AssemblySocket p2ToCore);

            CreateMatingSocketPair(
                p4, p4AssembledCenter, p4Bounds,
                p3, p3AssembledCenter, p3Bounds,
                "Socket_To_Part_03_Discs", "Socket_To_Core",
                "CoreAntenna", "Antenna",
                mats["Socket_Marker"],
                out AssemblySocket p4ToP3, out AssemblySocket p3ToCore);

            // Configure AssemblyInitialConnections so the satellite starts assembled at runtime
            ConfigureInitialConnections(
                assemblySystem,
                new (AssemblySocket, AssemblySocket)[]
                {
                    (p1ToCore, p4ToP1),
                    (p2ToCore, p4ToP2),
                    (p3ToCore, p4ToP3)
                });

            return new AllPartsPuzzleRefs
            {
                Part1 = p1Refs,
                Part2 = p2Refs,
                Part3 = p3Refs,
                Part4 = p4Refs
            };
        }

        private static Part1KeypadRefs BuildPart1Keypad3D(
            Transform partRoot,
            Bounds bounds,
            TMP_FontAsset font,
            Dictionary<string, Material> mats)
        {
            const float buttonDepth = 0.022f;
            const float keyRestZ = 0f;
            const float keyHoverZ = -0.010f;
            const float keyPressedZ = 0.012f;

            float keypadZ = bounds.min.z - buttonDepth * 0.5f - 0.006f;
            var keypadRoot = new GameObject("Keypad3D");
            keypadRoot.transform.SetParent(partRoot, false);
            keypadRoot.transform.localPosition = new Vector3(0f, 0f, keypadZ);

            var p1Refs = new Part1KeypadRefs
            {
                PartRoot = partRoot,
                Transforms = new Transform[25],
                Renderers = new Renderer[25],
                Colliders = new Collider[25],
                Labels = new TextMeshPro[25],
                KeyRestZ = keyRestZ,
                KeyHoverZ = keyHoverZ,
                KeyPressedZ = keyPressedZ
            };

            float gridSpan = Mathf.Min(bounds.size.x, bounds.size.y) * 0.84f;
            float spacing = gridSpan / 5f;
            float btnSize = spacing * 0.82f;
            for (int i = 0; i < 25; i++)
            {
                int row = i / 5;
                int col = i % 5;
                float x = (col - 2) * spacing;
                float y = (2 - row) * spacing;

                GameObject btnGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"Key_{row}_{col}",
                    keypadRoot.transform,
                    new Vector3(x, y, keyRestZ),
                    new Vector3(btnSize, btnSize, buttonDepth),
                    mats["Btn_Idle"],
                    removeCollider: false);

                Collider colComp = btnGo.GetComponent<Collider>();
                if (colComp != null)
                    colComp.enabled = false;

                p1Refs.Transforms[i] = btnGo.transform;
                p1Refs.Renderers[i] = btnGo.GetComponent<Renderer>();
                p1Refs.Colliders[i] = colComp;
                TextMeshPro btnTmp = CreateWorldTmpLabel("Label", btnGo.transform, font, string.Empty, 4.5f, new Vector3(0f, 0f, -0.54f), new Vector2(0.92f, 0.92f), Color.white);
                btnTmp.enableAutoSizing = true;
                btnTmp.fontSizeMin = 1.2f;
                btnTmp.fontSizeMax = 6.8f;
                btnTmp.fontStyle = FontStyles.Bold;
                btnTmp.textWrappingMode = TextWrappingModes.NoWrap;
                p1Refs.Labels[i] = btnTmp;
            }

            return p1Refs;
        }

        private static Part2DirectionsRefs BuildPart2Directions3D(
            Transform partRoot,
            Bounds bounds,
            TMP_FontAsset font,
            Dictionary<string, Material> mats)
        {
            const float buttonDepth = 0.012f;
            const float keyRestZ = 0f;
            const float keyHoverZ = -0.007f;

            float mountZ = bounds.min.z - buttonDepth * 0.5f - 0.008f;
            var dirRoot = new GameObject("Directions3D");
            dirRoot.transform.SetParent(partRoot, false);
            dirRoot.transform.localPosition = new Vector3(0f, 0f, mountZ);

            // [RU] Hint Board (projected directly onto the solar panel surface, no opaque backing slab)
            var hintRoot = new GameObject("HintBoard3D");
            hintRoot.transform.SetParent(dirRoot.transform, false);

            var hintLabels = new TextMeshPro[4];
            for (int i = 0; i < 4; i++)
            {
                float y = 0.12f - i * 0.08f;
                hintLabels[i] = CreateWorldTmpLabel(
                    $"HintRow_{i}",
                    hintRoot.transform,
                    font,
                    string.Empty,
                    0.48f,
                    new Vector3(0f, y, -0.008f),
                    new Vector2(0.64f, 0.075f),
                    Color.white);
            }
            hintRoot.SetActive(false);

            // [CN] Interactive 5x5 Grid (only the 5 embedded functional cells; solar panel remains visible)
            var gridRoot = new GameObject("InteractiveGrid3D");
            gridRoot.transform.SetParent(dirRoot.transform, false);

            float gridSpan = Mathf.Min(bounds.size.x, bounds.size.y) * 0.84f;
            float spacing = gridSpan / 5f;
            float cellSize = spacing * 0.76f;

            Renderer centerRend = null;
            var arrowTransforms = new Transform[4];
            var arrowRenderers = new Renderer[4];
            var arrowColliders = new Collider[4];
            string[] arrowDirIds = { "dir_up", "dir_down", "dir_left", "dir_right" };
            int[] arrowCells = { 7, 17, 11, 13 };
            string[] arrowGlyphs = { "↑", "↓", "←", "→" };

            for (int i = 0; i < 25; i++)
            {
                int row = i / 5;
                int col = i % 5;
                float x = (col - 2) * spacing;
                float y = (2 - row) * spacing;

                int arrowSlot = System.Array.IndexOf(arrowCells, i);
                if (arrowSlot >= 0)
                {
                    GameObject btnGo = CreateChildPrimitive(
                        PrimitiveType.Cube,
                        $"Arrow_{arrowDirIds[arrowSlot]}",
                        gridRoot.transform,
                        new Vector3(x, y, keyRestZ),
                        new Vector3(cellSize, cellSize, buttonDepth),
                        mats["Puzzle_White"],
                        removeCollider: false);

                    Collider colComp = btnGo.GetComponent<Collider>();
                    if (colComp != null)
                        colComp.enabled = false;

                    arrowTransforms[arrowSlot] = btnGo.transform;
                    arrowRenderers[arrowSlot] = btnGo.GetComponent<Renderer>();
                    arrowColliders[arrowSlot] = colComp;
                    TextMeshPro arrowTmp = CreateWorldTmpLabel("Label", btnGo.transform, font, arrowGlyphs[arrowSlot], 5.5f, new Vector3(0f, 0f, -0.54f), new Vector2(1.0f, 1.0f), Color.white);
                    arrowTmp.fontStyle = FontStyles.Bold;
                }
                else if (i == 12)
                {
                    GameObject centerGo = CreateChildPrimitive(
                        PrimitiveType.Cube,
                        "CenterIndicator",
                        gridRoot.transform,
                        new Vector3(x, y, keyRestZ),
                        new Vector3(cellSize, cellSize, buttonDepth),
                        mats["Puzzle_White"],
                        removeCollider: true);
                    centerRend = centerGo.GetComponent<Renderer>();
                }
            }

            return new Part2DirectionsRefs
            {
                PartRoot = partRoot,
                FocusFace = dirRoot.transform,
                HintBoardRoot = hintRoot,
                HintRowLabels = hintLabels,
                InteractiveGridRoot = gridRoot,
                CenterIndicatorRenderer = centerRend,
                ArrowTransforms = arrowTransforms,
                ArrowRenderers = arrowRenderers,
                ArrowColliders = arrowColliders,
                ArrowDirectionIds = arrowDirIds,
                KeyRestZ = keyRestZ,
                KeyHoverZ = keyHoverZ
            };
        }

        private static Part3DiscsRefs BuildPart3Discs3D(
            Transform partRoot,
            Bounds bounds,
            TMP_FontAsset font,
            Dictionary<string, Material> mats)
        {
            var discsRoot = new GameObject("Discs3D");
            discsRoot.transform.SetParent(partRoot, false);
            discsRoot.transform.localPosition = new Vector3(0f, bounds.min.y + 0.018f, 0f);
            discsRoot.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            float[] diameters = { 0.30f, 0.20f, 0.11f };
            float[] zOffsets = { 0f, -0.006f, -0.012f };
            string[] ringMatKeys = { "Puzzle_RingOuter", "Puzzle_RingMid", "Puzzle_RingInner" };

            var rotors = new Transform[3];
            var renderers = new Renderer[3];
            var colliders = new Collider[3];
            var notches = new Renderer[3];

            for (int i = 0; i < 3; i++)
            {
                var rotorGo = new GameObject($"RingRotor_{i}");
                rotorGo.transform.SetParent(discsRoot.transform, false);
                rotorGo.transform.localPosition = new Vector3(0f, 0f, zOffsets[i]);
                rotors[i] = rotorGo.transform;

                GameObject discGo = CreateChildPrimitive(
                    PrimitiveType.Cylinder,
                    $"Disc_{i}",
                    rotorGo.transform,
                    Vector3.zero,
                    new Vector3(diameters[i], 0.0025f, diameters[i]),
                    mats[ringMatKeys[i]],
                    removeCollider: true);
                discGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var meshCol = discGo.AddComponent<MeshCollider>();
                meshCol.convex = true;
                meshCol.enabled = false;

                renderers[i] = discGo.GetComponent<Renderer>();
                colliders[i] = meshCol;

                float radius = diameters[i] * 0.5f;
                GameObject notchGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"Notch_{i}",
                    rotorGo.transform,
                    new Vector3(0f, radius - 0.018f, -0.005f),
                    new Vector3(0.020f, 0.032f, 0.008f),
                    mats["Puzzle_White"],
                    removeCollider: true);
                notches[i] = notchGo.GetComponent<Renderer>();
            }

            // Center hub
            GameObject hubGo = CreateChildPrimitive(
                PrimitiveType.Cylinder,
                "CenterHub",
                discsRoot.transform,
                new Vector3(0f, 0f, -0.018f),
                new Vector3(0.036f, 0.003f, 0.036f),
                mats["Puzzle_Board"],
                removeCollider: true);
            hubGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 4 Perimeter cipher labels (no chunky cube plaques; shown only during Puzzle 3)
            var perimRoot = new GameObject("PerimeterLabels3D");
            perimRoot.transform.SetParent(discsRoot.transform, false);

            Vector3[] perimOffsets =
            {
                new Vector3(0f, 0.205f, -0.014f),
                new Vector3(0.205f, 0f, -0.014f),
                new Vector3(0f, -0.205f, -0.014f),
                new Vector3(-0.205f, 0f, -0.014f)
            };
            var perimLabels = new TextMeshPro[4];
            for (int p = 0; p < 4; p++)
            {
                perimLabels[p] = CreateWorldTmpLabel(
                    $"PerimLabel_{p}",
                    perimRoot.transform,
                    font,
                    string.Empty,
                    0.26f,
                    perimOffsets[p],
                    new Vector2(0.14f, 0.06f),
                    Color.white);
            }
            perimRoot.SetActive(false);

            return new Part3DiscsRefs
            {
                PartRoot = partRoot,
                FocusFace = discsRoot.transform,
                RingRotors = rotors,
                RingRenderers = renderers,
                RingColliders = colliders,
                RingNotchRenderers = notches,
                PerimeterRoot = perimRoot,
                PerimeterLabels = perimLabels
            };
        }

        private static Part4FlasksRefs BuildPart4Flasks3D(
            Transform partRoot,
            Bounds bounds,
            TMP_FontAsset font,
            Dictionary<string, Material> mats)
        {
            var flasksRoot = new GameObject("Flasks3D");
            flasksRoot.transform.SetParent(partRoot, false);
            flasksRoot.transform.localPosition = new Vector3(0f, -0.187f, 0f);

            var focusAnchor = new GameObject("FocusAnchor");
            focusAnchor.transform.SetParent(flasksRoot.transform, false);
            focusAnchor.transform.localPosition = new Vector3(0f, 0f, -0.165f);

            // [RU] Hint Board (floating sleek text directly in front of BigChina, no opaque slab)
            var hintRoot = new GameObject("HintBoard3D");
            hintRoot.transform.SetParent(flasksRoot.transform, false);

            var hintLabels = new TextMeshPro[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 0.11f - i * 0.11f;
                hintLabels[i] = CreateWorldTmpLabel(
                    $"HintFlask_{i}",
                    hintRoot.transform,
                    font,
                    string.Empty,
                    0.32f,
                    new Vector3(0f, y, -0.172f),
                    new Vector2(0.32f, 0.08f),
                    Color.black);
                hintLabels[i].fontStyle = FontStyles.Bold;
            }
            hintRoot.SetActive(false);

            // [CN] Interactive Rack (curved tangentially around BigChina's cylinder R = 0.158m, zero flat backing slab)
            var rackRoot = new GameObject("InteractiveRack3D");
            rackRoot.transform.SetParent(flasksRoot.transform, false);

            string[] canisterMatKeys = { "Canister_Yellow", "Canister_Blue", "Canister_Green" };
            var canisterCols = new Collider[3];
            var canisterOutlines = new Renderer[3];
            var flaskCols = new Collider[3];
            var liquidPivots = new Transform[3];
            var liquidRends = new Renderer[3];
            var levelLabels = new TextMeshPro[3];
            var drainCols = new Collider[3];

            const float cylinderRadius = 0.158f;
            float[] slotAnglesDeg = { -26f, 0f, 26f };

            for (int i = 0; i < 3; i++)
            {
                float angleDeg = slotAnglesDeg[i];
                float rad = angleDeg * Mathf.Deg2Rad;
                var slotGo = new GameObject($"FlaskSlot_{i}");
                slotGo.transform.SetParent(rackRoot.transform, false);
                slotGo.transform.localPosition = new Vector3(Mathf.Sin(rad) * cylinderRadius, 0f, -Mathf.Cos(rad) * cylinderRadius);
                slotGo.transform.localRotation = Quaternion.Euler(0f, -angleDeg, 0f);

                // Slim canister + selection outline
                GameObject frameGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"CanisterOutline_{i}",
                    slotGo.transform,
                    new Vector3(0f, 0.150f, 0.002f),
                    new Vector3(0.046f, 0.046f, 0.006f),
                    mats["Puzzle_White"],
                    removeCollider: true);
                canisterOutlines[i] = frameGo.GetComponent<Renderer>();

                GameObject canGo = CreateChildPrimitive(
                    PrimitiveType.Cylinder,
                    $"Canister_{i}",
                    slotGo.transform,
                    new Vector3(0f, 0.150f, -0.004f),
                    new Vector3(0.036f, 0.005f, 0.036f),
                    mats[canisterMatKeys[i]],
                    removeCollider: true);
                canGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var canBox = canGo.AddComponent<BoxCollider>();
                canBox.size = new Vector3(1.35f, 2.0f, 1.35f);
                canBox.enabled = false;
                canisterCols[i] = canBox;

                // Flush flask gauge channel + clickable collider
                GameObject flaskGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"Flask_{i}",
                    slotGo.transform,
                    new Vector3(0f, 0f, 0.002f),
                    new Vector3(0.038f, 0.21f, 0.008f),
                    mats["Puzzle_TileIdle"],
                    removeCollider: false);
                var fCol = flaskGo.GetComponent<BoxCollider>();
                fCol.size = new Vector3(1.35f, 1.05f, 3.5f);
                fCol.enabled = false;
                flaskCols[i] = fCol;

                // Bottom-anchored liquid bar
                var pivotGo = new GameObject($"LiquidPivot_{i}");
                pivotGo.transform.SetParent(slotGo.transform, false);
                pivotGo.transform.localPosition = new Vector3(0f, -0.10f, -0.004f);
                liquidPivots[i] = pivotGo.transform;

                GameObject liqGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"LiquidBar_{i}",
                    pivotGo.transform,
                    new Vector3(0f, 0.10f, 0f),
                    new Vector3(0.028f, 0.20f, 0.008f),
                    mats["Puzzle_White"],
                    removeCollider: true);
                liquidRends[i] = liqGo.GetComponent<Renderer>();

                levelLabels[i] = CreateWorldTmpLabel(
                    $"LevelLabel_{i}",
                    slotGo.transform,
                    font,
                    "0/6",
                    0.24f,
                    new Vector3(0f, -0.125f, -0.008f),
                    new Vector2(0.07f, 0.03f),
                    Color.black);
                levelLabels[i].fontStyle = FontStyles.Bold;

                GameObject drainGo = CreateChildPrimitive(
                    PrimitiveType.Cube,
                    $"DrainBtn_{i}",
                    slotGo.transform,
                    new Vector3(0f, -0.165f, -0.003f),
                    new Vector3(0.038f, 0.026f, 0.010f),
                    mats["Puzzle_DrainBtn"],
                    removeCollider: false);
                Collider dCol = drainGo.GetComponent<Collider>();
                if (dCol != null)
                    dCol.enabled = false;
                drainCols[i] = dCol;
                TextMeshPro drainTmp = CreateWorldTmpLabel("Label", drainGo.transform, font, "−", 5.5f, new Vector3(0f, 0f, -0.58f), new Vector2(1.0f, 1.0f), Color.white);
                drainTmp.fontStyle = FontStyles.Bold;
            }

            return new Part4FlasksRefs
            {
                PartRoot = partRoot,
                FocusFace = focusAnchor.transform,
                HintBoardRoot = hintRoot,
                HintFlaskLabels = hintLabels,
                InteractiveRackRoot = rackRoot,
                CanisterColliders = canisterCols,
                CanisterOutlineRenderers = canisterOutlines,
                FlaskColliders = flaskCols,
                FlaskLiquidPivots = liquidPivots,
                FlaskLiquidRenderers = liquidRends,
                FlaskLevelLabels = levelLabels,
                DrainButtonColliders = drainCols
            };
        }

        private static TextMeshPro CreateWorldTmpLabel(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float fontSize,
            Vector3 localPos,
            Vector2 sizeDelta,
            Color color)
        {
            var lblGo = new GameObject(name, typeof(TextMeshPro));
            lblGo.transform.SetParent(parent, false);
            lblGo.transform.localPosition = localPos;
            var lblRt = lblGo.GetComponent<RectTransform>();
            lblRt.sizeDelta = sizeDelta;

            var tmp = lblGo.GetComponent<TextMeshPro>();
            if (font != null)
                tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            return tmp;
        }

        private static void InstantiateDualRealityModel(
            Transform partRoot,
            string[] ruFbxPaths,
            Material[] ruMats,
            string[] cnFbxPaths,
            Material[] cnMats,
            RealityManager realityManager,
            out Vector3 assembledCenter,
            out Bounds centeredLocalBounds,
            out Renderer[] allRenderers)
        {
            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(partRoot, false);
            visualGo.transform.localPosition = Vector3.zero;

            var visualRu = new GameObject("Visual_RU");
            visualRu.transform.SetParent(visualGo.transform, false);

            var visualCn = new GameObject("Visual_CN");
            visualCn.transform.SetParent(visualGo.transform, false);

            var renderersList = new List<Renderer>();
            InstantiateRealityBranch(visualRu.transform, ruFbxPaths, ruMats, renderersList, out Bounds ruBounds, out bool hasRuBounds);
            InstantiateRealityBranch(visualCn.transform, cnFbxPaths, cnMats, renderersList, out Bounds cnBounds, out bool hasCnBounds);

            if (hasRuBounds && hasCnBounds)
            {
                Vector3 ruSize = ruBounds.size;
                Vector3 cnSize = cnBounds.size;
                float rx = cnSize.x > 0.0001f ? ruSize.x / cnSize.x : 1f;
                float ry = cnSize.y > 0.0001f ? ruSize.y / cnSize.y : 1f;
                float rz = cnSize.z > 0.0001f ? ruSize.z / cnSize.z : 1f;

                if (rx > 2f || rx < 0.5f || ry > 2f || ry < 0.5f || rz > 2f || rz < 0.5f)
                {
                    Debug.LogWarning(
                        $"[ProtoGreyboxSceneBuilder] Scale/orientation mismatch on '{partRoot.name}': RU size={ruSize}, CN size={cnSize}, ratio=({rx:F2}, {ry:F2}, {rz:F2}), RU center={ruBounds.center}, CN center={cnBounds.center}.");
                }
                else
                {
                    Debug.Log(
                        $"[ProtoGreyboxSceneBuilder] Bounds check '{partRoot.name}': RU size={ruSize}, CN size={cnSize}, RU center={ruBounds.center}, CN center={cnBounds.center}.");
                }
            }

            Vector3 cnCenter = hasCnBounds ? cnBounds.center : (hasRuBounds ? ruBounds.center : Vector3.zero);
            Vector3 ruCenter = hasRuBounds ? ruBounds.center : cnCenter;

            visualCn.transform.localPosition = -cnCenter;
            visualRu.transform.localPosition = -ruCenter;

            if (realityManager != null)
            {
                var layerVis = visualGo.AddComponent<ProtoLayerVisual>();
                layerVis.ConfigureRoots(realityManager, visualRu, visualCn);
            }

            visualRu.SetActive(true);
            visualCn.SetActive(false);

            assembledCenter = cnCenter;
            Bounds baseBounds = hasCnBounds ? cnBounds : ruBounds;
            bool hasAnyBounds = hasCnBounds || hasRuBounds;
            centeredLocalBounds = hasAnyBounds
                ? new Bounds(Vector3.zero, baseBounds.size)
                : new Bounds(Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f));
            allRenderers = renderersList.ToArray();
        }

        private static void InstantiateRealityBranch(
            Transform branchRoot,
            string[] fbxPaths,
            Material[] mats,
            List<Renderer> renderersList,
            out Bounds combined,
            out bool hasBounds)
        {
            combined = new Bounds(Vector3.zero, Vector3.zero);
            hasBounds = false;

            for (int i = 0; i < fbxPaths.Length; i++)
            {
                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPaths[i]);
                if (fbxAsset == null)
                {
                    Debug.LogError($"[ProtoGreyboxSceneBuilder] FBX asset not found at '{fbxPaths[i]}'.");
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(fbxAsset, branchRoot) as GameObject;
                if (instance == null)
                    instance = Object.Instantiate(fbxAsset, branchRoot);

                foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(col);

                Material mat = mats != null && i < mats.Length ? mats[i] : null;
                MeshRenderer[] meshRenderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < meshRenderers.Length; r++)
                {
                    MeshRenderer rend = meshRenderers[r];
                    if (rend == null)
                        continue;

                    if (mat != null)
                        ApplyMaterialToAllSlots(rend, mat);

                    renderersList.Add(rend);
                    if (!hasBounds)
                    {
                        combined = rend.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(rend.bounds);
                    }
                }
            }
        }

        private static void ApplyMaterialToAllSlots(Renderer rend, Material mat)
        {
            int count = Mathf.Max(1, rend.sharedMaterials.Length);
            if (count == 1)
            {
                rend.sharedMaterial = mat;
                return;
            }

            var arr = new Material[count];
            for (int i = 0; i < count; i++)
                arr[i] = mat;
            rend.sharedMaterials = arr;
        }

        private static void AddInsetBoxCollider(GameObject partRoot, Bounds centeredLocalBounds)
        {
            var box = partRoot.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            Vector3 size = centeredLocalBounds.size;
            box.size = new Vector3(
                Mathf.Max(0.03f, size.x - 0.05f),
                Mathf.Max(0.03f, size.y - 0.05f),
                Mathf.Max(0.03f, size.z - 0.01f));
        }

        private static void CreateMatingSocketPair(
            GameObject corePart,
            Vector3 coreAssembledCenter,
            Bounds coreBounds,
            GameObject outerPart,
            Vector3 outerAssembledCenter,
            Bounds outerBounds,
            string coreSocketName,
            string outerSocketName,
            string coreSocketType,
            string outerSocketType,
            Material markerMat,
            out AssemblySocket coreSocket,
            out AssemblySocket outerSocket)
        {
            Vector3 delta = outerAssembledCenter - coreAssembledCenter;
            Vector3 dir;
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) && Mathf.Abs(delta.x) >= Mathf.Abs(delta.z))
                dir = delta.x >= 0f ? Vector3.right : Vector3.left;
            else if (Mathf.Abs(delta.y) >= Mathf.Abs(delta.z))
                dir = delta.y >= 0f ? Vector3.up : Vector3.down;
            else
                dir = delta.z >= 0f ? Vector3.forward : Vector3.back;

            Vector3 upHint = Mathf.Abs(dir.y) > 0.5f ? Vector3.forward : Vector3.up;

            // Compute the seam point in assembled-satellite space along the dominant axis
            Vector3 seamAssembled = outerAssembledCenter;
            if (Mathf.Abs(dir.x) > 0.5f)
            {
                float coreFace = coreAssembledCenter.x + dir.x * coreBounds.extents.x;
                float outerFace = outerAssembledCenter.x - dir.x * outerBounds.extents.x;
                seamAssembled.x = 0.5f * (coreFace + outerFace);
            }
            else if (Mathf.Abs(dir.y) > 0.5f)
            {
                float coreFace = coreAssembledCenter.y + dir.y * coreBounds.extents.y;
                float outerFace = outerAssembledCenter.y - dir.y * outerBounds.extents.y;
                seamAssembled.y = 0.5f * (coreFace + outerFace);
                seamAssembled.x = 0.5f * (coreAssembledCenter.x + outerAssembledCenter.x);
                seamAssembled.z = 0.5f * (coreAssembledCenter.z + outerAssembledCenter.z);
            }
            else
            {
                float coreFace = coreAssembledCenter.z + dir.z * coreBounds.extents.z;
                float outerFace = outerAssembledCenter.z - dir.z * outerBounds.extents.z;
                seamAssembled.z = 0.5f * (coreFace + outerFace);
            }

            Vector3 coreLocalPos = seamAssembled - coreAssembledCenter;
            Vector3 outerLocalPos = seamAssembled - outerAssembledCenter;

            coreSocket = AddAssemblySocket(corePart.transform, coreSocketName, coreLocalPos, dir, upHint, coreSocketType, outerSocketType, markerMat);
            outerSocket = AddAssemblySocket(outerPart.transform, outerSocketName, outerLocalPos, -dir, upHint, outerSocketType, coreSocketType, markerMat);
        }

        private static void ConfigureInitialConnections(
            AssemblySystem assemblySystem,
            (AssemblySocket socketA, AssemblySocket socketB)[] pairs)
        {
            AssemblyInitialConnections initConn = assemblySystem.GetComponent<AssemblyInitialConnections>();
            if (initConn == null)
                initConn = Object.FindAnyObjectByType<AssemblyInitialConnections>(FindObjectsInactive.Include);
            if (initConn == null)
                initConn = assemblySystem.gameObject.AddComponent<AssemblyInitialConnections>();

            initConn.gameObject.SetActive(true);
            initConn.enabled = true;

            var so = new SerializedObject(initConn);
            SerializedProperty sysProp = so.FindProperty("assemblySystem");
            if (sysProp != null)
                sysProp.objectReferenceValue = assemblySystem;

            SerializedProperty pairsProp = so.FindProperty("initialConnections");
            if (pairsProp != null)
            {
                pairsProp.ClearArray();
                pairsProp.arraySize = pairs.Length;
                for (int i = 0; i < pairs.Length; i++)
                {
                    SerializedProperty elem = pairsProp.GetArrayElementAtIndex(i);
                    SerializedProperty aProp = elem.FindPropertyRelative("socketA");
                    SerializedProperty bProp = elem.FindPropertyRelative("socketB");
                    if (aProp != null) aProp.objectReferenceValue = pairs[i].socketA;
                    if (bProp != null) bProp.objectReferenceValue = pairs[i].socketB;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(initConn);
        }


        private static EventAudioPlayer CreateAudioObject(
            string objectName,
            EventAudioPlayer.PlaybackMode mode,
            string[] clipPaths,
            float cooldown,
            bool randomPitch,
            bool randomVolume)
        {
            var go = new GameObject(objectName);
            return ConfigureEventAudioPlayer(go, mode, clipPaths, cooldown, randomPitch, randomVolume);
        }

        private static EventAudioPlayer ConfigureEventAudioPlayer(
            GameObject go,
            EventAudioPlayer.PlaybackMode mode,
            string[] clipPaths,
            float cooldown,
            bool randomPitch,
            bool randomVolume)
        {
            var player = go.GetComponent<EventAudioPlayer>();
            if (player == null)
                player = go.AddComponent<EventAudioPlayer>();

            var so = new SerializedObject(player);
            so.FindProperty("mode").enumValueIndex = (int)mode;
            SerializedProperty soundsProp = so.FindProperty("sounds");
            soundsProp.ClearArray();
            for (int i = 0; i < clipPaths.Length; i++)
            {
                soundsProp.InsertArrayElementAtIndex(i);
                SerializedProperty elem = soundsProp.GetArrayElementAtIndex(i);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPaths[i]);
                if (clip == null)
                    Debug.LogWarning($"[ProtoGreyboxSceneBuilder] AudioClip not found at '{clipPaths[i]}'.");
                elem.FindPropertyRelative("clip").objectReferenceValue = clip;
                elem.FindPropertyRelative("weight").floatValue = 1f;
            }
            so.FindProperty("cooldown").floatValue = cooldown;
            so.FindProperty("useUnscaledTime").boolValue = false;
            so.FindProperty("randomPitch").boolValue = randomPitch;
            so.FindProperty("pitchMin").floatValue = 0.95f;
            so.FindProperty("pitchMax").floatValue = 1.05f;
            so.FindProperty("randomVolume").boolValue = randomVolume;
            so.FindProperty("volumeMin").floatValue = 0.9f;
            so.FindProperty("volumeMax").floatValue = 1f;
            so.FindProperty("variationInterval").floatValue = 1.5f;
            so.FindProperty("variationSmoothing").floatValue = 1f;
            so.FindProperty("loopPitchRange").vector2Value = new Vector2(0.95f, 1.05f);
            so.FindProperty("loopVolumeRange").vector2Value = new Vector2(0.9f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(player);
            return player;
        }

        private static void ConfigurePartAudio(
            GameObject partGo,
            AssemblySystem assemblySystem,
            EventAudioPlayer cameraCollisionAudio)
        {
            var zgo = partGo.GetComponent<ZeroGravityObject>();
            if (zgo != null)
            {
                var zgoSo = new SerializedObject(zgo);
                zgoSo.FindProperty("cameraRepulsionAudio").objectReferenceValue = cameraCollisionAudio;
                zgoSo.FindProperty("cameraAudioMaxPenetration").floatValue = 0.05f;
                zgoSo.FindProperty("cameraAudioVolumeCurve").animationCurveValue = AnimationCurve.Linear(0f, 0.15f, 1f, 1f);
                zgoSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(zgo);
            }

            ConfigureEventAudioPlayer(
                partGo,
                EventAudioPlayer.PlaybackMode.OneShot,
                new[] { "Assets/Sounds/CrashOne.wav", "Assets/Sounds/CrashTwo.wav", "Assets/Sounds/CrashThree.wav" },
                cooldown: 0.25f,
                randomPitch: true,
                randomVolume: true);

            var trigger = partGo.GetComponent<CollisionAudioTrigger>();
            if (trigger == null)
                trigger = partGo.AddComponent<CollisionAudioTrigger>();

            var trigSo = new SerializedObject(trigger);
            trigSo.FindProperty("assemblySystem").objectReferenceValue = assemblySystem;
            trigSo.FindProperty("minImpactImpulse").floatValue = 0f;
            trigSo.FindProperty("maxImpactImpulse").floatValue = 5f;
            trigSo.FindProperty("impactVolumeCurve").animationCurveValue = AnimationCurve.Linear(0f, 0.15f, 1f, 1f);
            trigSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(trigger);
        }

        private static GameObject CreateInteractablePartRoot(
            string name,
            int index,
            string title,
            string subtitle,
            Vector3 position,
            Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.mass = 2f;

            var zgo = go.AddComponent<ZeroGravityObject>();
            zgo.ConfigureSpherePhysics(
                newLinearDamping: 0.12f,
                newAngularDamping: 0.10f,
                newMaxLinearSpeed: 5.5f,
                newOuterSphereRadius: 9.0f,
                newOuterSphereSpring: 6.5f,
                newMinCameraDistance: 1.35f,
                newPlayerBounceRestitution: 0.75f,
                newOrbitTangentialSpeed: 0f,
                newOrbitAssistStrength: 0f,
                newEnableRandomWander: true,
                newWanderAcceleration: 0.22f,
                newWanderIntervalMin: 5f,
                newWanderIntervalMax: 11f,
                newWanderChangeChance: 0.55f);
            EditorUtility.SetDirty(zgo);

            var part = go.AddComponent<AssemblyPart>();
            var partSo = new SerializedObject(part);
            SerializedProperty partIdProp = partSo.FindProperty("partId");
            if (partIdProp != null)
                partIdProp.stringValue = name;
            partSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(part);

            go.AddComponent<AssemblyGroup>();
            go.AddComponent<ObjectHighlight>();

            var meta = go.AddComponent<ProtoPartMetadata>();
            meta.Configure(index, title, subtitle);

            return go;
        }

        private static AssemblySocket AddAssemblySocket(
            Transform parent,
            string socketName,
            Vector3 localPos,
            Vector3 localForward,
            Vector3 localUp,
            string socketType,
            string acceptedSocketType,
            Material markerMat)
        {
            var socketGo = new GameObject(socketName);
            socketGo.transform.SetParent(parent, false);
            socketGo.transform.localPosition = localPos;
            socketGo.transform.localRotation = Quaternion.LookRotation(localForward, localUp);

            var socket = socketGo.AddComponent<AssemblySocket>();
            var so = new SerializedObject(socket);
            SerializedProperty socketTypeProp = so.FindProperty("socketType");
            if (socketTypeProp != null)
                socketTypeProp.stringValue = socketType;
            SerializedProperty acceptsProp = so.FindProperty("acceptsSocketTypes");
            if (acceptsProp != null)
            {
                acceptsProp.arraySize = 1;
                acceptsProp.GetArrayElementAtIndex(0).stringValue = acceptedSocketType;
            }
            SerializedProperty snapDistProp = so.FindProperty("snapDistance");
            if (snapDistProp != null)
                snapDistProp.floatValue = 0.5f;
            SerializedProperty maxAngleProp = so.FindProperty("maxAngleError");
            if (maxAngleProp != null)
                maxAngleProp.floatValue = 50f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(socket);

            var marker = CreateChildPrimitive(
                PrimitiveType.Cylinder,
                "Marker",
                socketGo.transform,
                Vector3.zero,
                new Vector3(0.10f, 0.015f, 0.10f),
                markerMat,
                removeCollider: true);
            marker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            return socket;
        }

        private static GameObject CreateChildPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool removeCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            if (removeCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null)
                    Object.DestroyImmediate(col);
            }

            return go;
        }

        private static ProtoHudController BuildHudCanvas(
            TMP_FontAsset font,
            RealityManager realityManager,
            AssemblyInteractionController interactionController,
            ProtoInputRouter inputRouter,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            List<ProtoPipBoyGlitchOverlay> crtOverlays,
            out ProtoPipBoyGlitchOverlay hudGlitch)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var canvasGo = new GameObject("ProtoCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            var hud = canvasGo.AddComponent<ProtoHudController>();

            // Full-screen CRT overlay over camera & UI (non-blocking)
            hudGlitch = null;
            if (theme != null && theme.TerminalCrtMaterial != null)
            {
                var hudCrtGo = CreatePanel("HudCrtOverlay", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, ru.crtTint);
                var hudCrtImg = hudCrtGo.GetComponent<Image>();
                hudCrtImg.material = theme.TerminalCrtMaterial;
                hudCrtImg.raycastTarget = false;
                hudGlitch = hudCrtGo.AddComponent<ProtoPipBoyGlitchOverlay>();
                crtOverlays.Add(hudGlitch);
            }

            // Top-left panel: Game Title + Progress + Layer Badge + Signal Icon
            var topLeft = CreatePipPanel("TopLeftHUD", canvasGo.transform, theme, themeTargets, ProtoUiThemeRole.PanelFill, ProtoUiThemeRole.PanelFrame, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(400f, 126f));
            var sysTitle = CreateTmpText("GameTitleText", topLeft.transform, font, "CONNECTION LOST // UNIT-01", 16, TextAlignmentOptions.Left, new Vector2(18f, -12f), new Vector2(310f, 24f), new Vector2(0f, 1f));
            sysTitle.color = ru.textAccent;
            AddThemeTarget(themeTargets, sysTitle.gameObject, ProtoUiThemeRole.TextAccent, null, sysTitle);

            if (theme != null && theme.SignalBars != null)
            {
                var sigGo = CreatePanel("SignalIcon", topLeft.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -12f), new Vector2(40f, 20f), ru.textAccent);
                var sigImg = sigGo.GetComponent<Image>();
                sigImg.sprite = theme.SignalBars;
                sigImg.type = Image.Type.Simple;
                sigImg.raycastTarget = false;
                AddThemeTarget(themeTargets, sigGo, ProtoUiThemeRole.TextAccent, sigImg);
            }

            var progressText = CreateTmpText("ProgressText", topLeft.transform, font, "PARTS REPAIRED: 0 / 4", 24, TextAlignmentOptions.Left, new Vector2(18f, -44f), new Vector2(360f, 34f), new Vector2(0f, 1f));
            progressText.fontStyle = FontStyles.Bold;
            progressText.color = ru.textPrimary;
            AddThemeTarget(themeTargets, progressText.gameObject, ProtoUiThemeRole.TextPrimary, null, progressText);

            var badgeText = CreateTmpText("LayerBadgeText", topLeft.transform, font, "LINK: [RU] // ORBITAL", 20, TextAlignmentOptions.Left, new Vector2(18f, -84f), new Vector2(360f, 30f), new Vector2(0f, 1f));
            badgeText.color = ru.textSecondary;
            AddThemeTarget(themeTargets, badgeText.gameObject, ProtoUiThemeRole.TextSecondary, null, badgeText);

            // Top-right button: Robot Terminal/Dictionary
            var dictBtn = CreatePipButton("DictionaryButton", canvasGo.transform, font, theme, themeTargets, "[ TERMINAL / DICT ]", 21, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(280f, 60f), false, out _, out _);

            // Bottom-left and bottom-right mode buttons
            var mode1Btn = CreatePipButton("Mode1Button", canvasGo.transform, font, theme, themeTargets, "[RU] ORBITAL", 22, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(236f, 58f), false, out Image mode1Img, out TextMeshProUGUI mode1Lbl);
            var mode1Colors = mode1Btn.colors;
            mode1Colors.disabledColor = Color.white;
            mode1Btn.colors = mode1Colors;

            var mode2Btn = CreatePipButton("Mode2Button", canvasGo.transform, font, theme, themeTargets, "[CN] TIANGONG", 22, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(236f, 58f), false, out Image mode2Img, out TextMeshProUGUI mode2Lbl);
            var mode2Colors = mode2Btn.colors;
            mode2Colors.disabledColor = Color.white;
            mode2Btn.colors = mode2Colors;

            // Bottom-center Action Bar (shown when a part is double-clicked / centered)
            var actionBar = CreatePipPanel("PartActionBar", canvasGo.transform, theme, themeTargets, ProtoUiThemeRole.WindowFill, ProtoUiThemeRole.PanelFrame, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(800f, 126f));
            var actionTitle = CreateTmpText("PartActionTitle", actionBar.transform, font, "Part", 24, TextAlignmentOptions.Left, new Vector2(22f, -12f), new Vector2(490f, 34f), new Vector2(0f, 1f));
            actionTitle.fontStyle = FontStyles.Bold;
            actionTitle.color = ru.textPrimary;
            AddThemeTarget(themeTargets, actionTitle.gameObject, ProtoUiThemeRole.TextPrimary, null, actionTitle);

            var actionSub = CreateTmpText("PartActionSubtitle", actionBar.transform, font, "Description", 18, TextAlignmentOptions.Left, new Vector2(22f, -46f), new Vector2(490f, 26f), new Vector2(0f, 1f));
            actionSub.color = ru.textAccent;
            AddThemeTarget(themeTargets, actionSub.gameObject, ProtoUiThemeRole.TextAccent, null, actionSub);

            var hintText = CreateTmpText("PartControlsHint", actionBar.transform, font, "2xLMB center | LMB drag | Alt+LMB snap | Ctrl+LMB detach | RMB rotate", 15, TextAlignmentOptions.Left, new Vector2(22f, -84f), new Vector2(510f, 24f), new Vector2(0f, 1f));
            hintText.color = ru.textSecondary;
            AddThemeTarget(themeTargets, hintText.gameObject, ProtoUiThemeRole.TextSecondary, null, hintText);

            var repairBtn = CreatePipButton("RepairButton", actionBar.transform, font, theme, themeTargets, "REPAIR", 22, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-132f, 0f), new Vector2(150f, 50f), false, out _, out _);
            var hideBtn = CreatePipButton("HideActionBarButton", actionBar.transform, font, theme, themeTargets, "HIDE", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(100f, 50f), true, out _, out _);

            // Toast
            var toast = CreatePipPanel("ToastPopup", canvasGo.transform, theme, themeTargets, ProtoUiThemeRole.WindowFill, ProtoUiThemeRole.PanelFrame, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(600f, 58f));
            var toastLbl = CreateTmpText("ToastText", toast.transform, font, "", 21, TextAlignmentOptions.Center, Vector2.zero, new Vector2(560f, 38f), new Vector2(0.5f, 0.5f));
            toastLbl.color = ru.textPrimary;
            AddThemeTarget(themeTargets, toastLbl.gameObject, ProtoUiThemeRole.TextPrimary, null, toastLbl);

            hud.Configure(
                realityManager,
                interactionController,
                inputRouter,
                database,
                progressText,
                badgeText,
                mode1Btn,
                mode1Img,
                mode1Lbl,
                mode2Btn,
                mode2Img,
                mode2Lbl,
                dictBtn,
                null,
                actionBar,
                actionTitle,
                actionSub,
                repairBtn,
                hideBtn,
                toast,
                toastLbl);

            return hud;
        }

        private static MiniGameHostUI BuildMiniGameOverlay(
            Transform canvasTransform,
            TMP_FontAsset font,
            Camera mainCam,
            AssemblySystem assemblySystem,
            Dictionary<string, Material> mats,
            AllPartsPuzzleRefs puzzleRefs,
            CipherDatabase database,
            MiniGameConfig miniGameConfig,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var overlayGo = CreatePanel(
                "MiniGameOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.03f, 0.03f, 0.78f));

            var host = overlayGo.AddComponent<MiniGameHostUI>();

            var window = CreatePanel(
                "MiniGameWindow",
                overlayGo.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1380f, 900f),
                ru.windowFill);

            // Header bar
            var header = CreatePipPanel(
                "HeaderBar",
                window.transform,
                theme,
                themeTargets,
                ProtoUiThemeRole.PanelFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(-36f, 70f));

            var titleTmp = CreateTmpText("Title", header.transform, font, "DIAGNOSTIC MODULE", 23, TextAlignmentOptions.Left, new Vector2(20f, -15f), new Vector2(440f, 40f), new Vector2(0f, 1f));
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.color = ru.textPrimary;
            AddThemeTarget(themeTargets, titleTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, titleTmp);

            var badgeGo = CreatePipPanel("LayerBadge", header.transform, theme, themeTargets, ProtoUiThemeRole.BadgeFill, ProtoUiThemeRole.PanelFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 44f));
            var badgeText = CreateTmpText("BadgeText", badgeGo.transform, font, "LAYER: [RU]", 19, TextAlignmentOptions.Center, Vector2.zero, new Vector2(220f, 38f), new Vector2(0.5f, 0.5f));
            badgeText.color = ru.textPrimary;
            AddThemeTarget(themeTargets, badgeText.gameObject, ProtoUiThemeRole.TextPrimary, null, badgeText);

            CreatePipButton("DictionaryButton", header.transform, font, theme, themeTargets, "TERMINAL", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-154f, 0f), new Vector2(138f, 46f), false, out _, out _);
            CreatePipButton("ExitButton", header.transform, font, theme, themeTargets, "EXIT", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(126f, 46f), true, out _, out _);

            // Puzzle 1: Diegetic 3D Keypad on Part_01_Sequence (transparent UI container so 3D cube in center is clickable)
            TextMeshProUGUI p1Instr = CreateWorldPuzzleInstructionOverlay("Puzzle_01_Sequence", window.transform, font, theme, themeTargets, out GameObject p1Root);

            var p1Comp = p1Root.AddComponent<MiniGame1Sequence>();
            p1Comp.ConfigureBase(database, miniGameConfig, font);
            Part1KeypadRefs p1Refs = puzzleRefs.Part1;
            p1Comp.Configure3D(
                p1Refs.PartRoot,
                assemblySystem,
                mainCam,
                p1Refs.Transforms,
                p1Refs.Renderers,
                p1Refs.Colliders,
                p1Refs.Labels,
                p1Instr,
                mats["Btn_Idle"],
                mats["Btn_Hover"],
                mats["Btn_Confirmed"],
                mats["Btn_Error"],
                mats["Btn_HintActive"],
                mats["Btn_HintInactive"],
                p1Refs.KeyRestZ,
                p1Refs.KeyHoverZ,
                p1Refs.KeyPressedZ);

            // Puzzle 2: Diegetic 3D Direction Grid on Part_02_Directions
            TextMeshProUGUI p2Instr = CreateWorldPuzzleInstructionOverlay("Puzzle_02_Directions", window.transform, font, theme, themeTargets, out GameObject p2Root);
            var p2Comp = p2Root.AddComponent<MiniGame2Directions>();
            p2Comp.ConfigureBase(database, miniGameConfig, font);
            Part2DirectionsRefs p2Refs = puzzleRefs.Part2;
            p2Comp.Configure3D(
                p2Refs.PartRoot,
                p2Refs.FocusFace,
                assemblySystem,
                mainCam,
                p2Refs.HintBoardRoot,
                p2Refs.HintRowLabels,
                p2Refs.InteractiveGridRoot,
                p2Refs.CenterIndicatorRenderer,
                p2Refs.ArrowTransforms,
                p2Refs.ArrowRenderers,
                p2Refs.ArrowColliders,
                p2Refs.ArrowDirectionIds,
                p2Instr,
                p2Refs.KeyRestZ,
                p2Refs.KeyHoverZ);

            // Puzzle 3: Diegetic 3D Concentric Discs on Part_03_Discs
            TextMeshProUGUI p3Instr = CreateWorldPuzzleInstructionOverlay("Puzzle_03_Discs", window.transform, font, theme, themeTargets, out GameObject p3Root);
            var p3Comp = p3Root.AddComponent<MiniGame3Discs>();
            p3Comp.ConfigureBase(database, miniGameConfig, font);
            Part3DiscsRefs p3Refs = puzzleRefs.Part3;
            p3Comp.Configure3D(
                p3Refs.PartRoot,
                p3Refs.FocusFace,
                assemblySystem,
                mainCam,
                p3Refs.RingRotors,
                p3Refs.RingRenderers,
                p3Refs.RingColliders,
                p3Refs.RingNotchRenderers,
                p3Refs.PerimeterLabels,
                p3Instr,
                p3Refs.PerimeterRoot);

            // Puzzle 4: Diegetic 3D Three Flasks on Part_04_Flasks
            TextMeshProUGUI p4Instr = CreateWorldPuzzleInstructionOverlay("Puzzle_04_Flasks", window.transform, font, theme, themeTargets, out GameObject p4Root);
            var p4Comp = p4Root.AddComponent<MiniGame4Flasks>();
            p4Comp.ConfigureBase(database, miniGameConfig, font);
            Part4FlasksRefs p4Refs = puzzleRefs.Part4;
            p4Comp.Configure3D(
                p4Refs.PartRoot,
                p4Refs.FocusFace,
                assemblySystem,
                mainCam,
                p4Refs.HintBoardRoot,
                p4Refs.HintFlaskLabels,
                p4Refs.InteractiveRackRoot,
                p4Refs.CanisterColliders,
                p4Refs.CanisterOutlineRenderers,
                p4Refs.FlaskColliders,
                p4Refs.FlaskLiquidPivots,
                p4Refs.FlaskLiquidRenderers,
                p4Refs.FlaskLevelLabels,
                p4Refs.DrainButtonColliders,
                p4Instr);

            return host;
        }

        private static TextMeshProUGUI CreateWorldPuzzleInstructionOverlay(
            string objectName,
            Transform windowTransform,
            TMP_FontAsset font,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            out GameObject rootGo)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            rootGo = CreatePanel(objectName, windowTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            rootGo.GetComponent<Image>().raycastTarget = false;
            var rt = rootGo.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(18f, 80f);
            rt.offsetMax = new Vector2(-18f, -96f);

            var instrBanner = CreatePipPanel("InstructionBanner", rootGo.transform, theme, themeTargets, ProtoUiThemeRole.PanelFill, ProtoUiThemeRole.PanelFrame, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1140f, 50f), raycastTarget: false);
            var instrTmp = CreateTmpText("InstructionText", instrBanner.transform, font, "", 20, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1100f, 40f), new Vector2(0.5f, 0.5f));
            instrTmp.color = ru.textPrimary;
            AddThemeTarget(themeTargets, instrTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, instrTmp);
            return instrTmp;
        }

        private static void BuildVictoryOverlay(
            Transform canvasTransform,
            TMP_FontAsset font,
            ProtoHudController hud,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var overlayGo = CreatePanel(
                "VictoryOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.03f, 0.03f, 0.85f));

            var card = CreatePipPanel(
                "VictoryCard",
                overlayGo.transform,
                theme,
                themeTargets,
                ProtoUiThemeRole.WindowFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(820f, 380f));

            var title = CreateTmpText("Title", card.transform, font, "CONNECTION RESTORED! (4 / 4)", 34, TextAlignmentOptions.Center, new Vector2(0f, 84f), new Vector2(760f, 54f), new Vector2(0.5f, 0.5f));
            title.fontStyle = FontStyles.Bold;
            title.color = ru.textAccent;
            AddThemeTarget(themeTargets, title.gameObject, ProtoUiThemeRole.TextAccent, null, title);

            var sub = CreateTmpText("Subtitle", card.transform, font, "All 4 orbital modules repaired. Signal re-established.", 22, TextAlignmentOptions.Center, new Vector2(0f, 18f), new Vector2(740f, 44f), new Vector2(0.5f, 0.5f));
            sub.color = ru.textPrimary;
            AddThemeTarget(themeTargets, sub.gameObject, ProtoUiThemeRole.TextPrimary, null, sub);

            var restartBtn = CreatePipButton("RestartButton", card.transform, font, theme, themeTargets, "RESTART", 22, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -92f), new Vector2(250f, 58f), false, out _, out _);
            var mainMenuBtn = CreatePipButton("MainMenuButton", card.transform, font, theme, themeTargets, "MAIN MENU", 22, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150f, -92f), new Vector2(260f, 58f), false, out _, out _);

            hud.SetVictoryOverlay(overlayGo, restartBtn, mainMenuBtn);
        }

        private static GameObject BuildTutorialBanner(
            Transform canvasTransform,
            TMP_FontAsset font,
            AssemblySystem assemblySystem,
            AssemblyInteractionController interactionController,
            MiniGameHostUI miniGameHost,
            DictionaryBoardController dictBoard,
            RectTransform hudDictBtnRect,
            RectTransform miniGameDictBtnRect,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var banner = CreatePipPanel(
                "TutorialBanner",
                canvasTransform,
                theme,
                themeTargets,
                ProtoUiThemeRole.WindowFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -8f),
                new Vector2(760f, 86f));

            var title = CreateTmpText("StepTitle", banner.transform, font, "CONTROLS", 16, TextAlignmentOptions.Left, new Vector2(18f, -8f), new Vector2(520f, 22f), new Vector2(0f, 1f));
            title.fontStyle = FontStyles.Bold;
            title.color = ru.textAccent;
            AddThemeTarget(themeTargets, title.gameObject, ProtoUiThemeRole.TextAccent, null, title);

            var body = CreateTmpText("StepBody", banner.transform, font, "", 17, TextAlignmentOptions.Left, new Vector2(18f, -32f), new Vector2(530f, 48f), new Vector2(0f, 1f));
            body.textWrappingMode = TextWrappingModes.Normal;
            body.color = ru.textPrimary;
            AddThemeTarget(themeTargets, body.gameObject, ProtoUiThemeRole.TextPrimary, null, body);

            var nextBtn = CreatePipButton("NextButton", banner.transform, font, theme, themeTargets, "NEXT", 17, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(90f, 44f), false, out _, out _);
            var skipBtn = CreatePipButton("SkipButton", banner.transform, font, theme, themeTargets, "SKIP", 17, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(86f, 44f), true, out _, out _);

            var tutorial = canvasTransform.gameObject.AddComponent<ProtoTutorialController>();
            tutorial.Configure(
                assemblySystem,
                interactionController,
                miniGameHost,
                dictBoard,
                banner,
                title,
                body,
                nextBtn,
                skipBtn,
                hudDictBtnRect,
                miniGameDictBtnRect);

            return banner;
        }

        private static DictionaryBoardController BuildDictionaryOverlay(
            Transform canvasTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            ProtoInputRouter inputRouter,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            // Full-screen dimmed backdrop
            var overlayGo = CreatePanel(
                "DictionaryOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.01f, 0.03f, 0.03f, 0.80f));

            var controller = overlayGo.AddComponent<DictionaryBoardController>();

            // Centered Pip-Boy robot terminal window (1780 x 960)
            var window = CreatePipPanel(
                "RobotDictionaryWindow",
                overlayGo.transform,
                theme,
                themeTargets,
                ProtoUiThemeRole.WindowFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1780f, 960f));

            // Header bar
            var header = CreatePipPanel(
                "HeaderBar",
                window.transform,
                theme,
                themeTargets,
                ProtoUiThemeRole.PanelFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(-36f, 68f));

            var titleTmp = CreateTmpText("Title", header.transform, font, "CONNECTION LOST // ROBOT TERMINAL", 24, TextAlignmentOptions.Left, new Vector2(22f, -14f), new Vector2(540f, 40f), new Vector2(0f, 1f));
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.color = ru.textPrimary;
            AddThemeTarget(themeTargets, titleTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, titleTmp);

            var badgeGo = CreatePipPanel("RobotModeBadge", header.transform, theme, themeTargets, ProtoUiThemeRole.BadgeFill, ProtoUiThemeRole.PanelFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 44f));
            var badgeBg = badgeGo.GetComponent<Image>();
            var badgeText = CreateTmpText("BadgeText", badgeGo.transform, font, "OS: RU-ORBITAL [RU]", 19, TextAlignmentOptions.Center, Vector2.zero, new Vector2(346f, 38f), new Vector2(0.5f, 0.5f));
            badgeText.color = ru.textPrimary;
            AddThemeTarget(themeTargets, badgeText.gameObject, ProtoUiThemeRole.TextPrimary, null, badgeText);

            var mainMenuBtn = CreatePipButton("MainMenuButton", header.transform, font, theme, themeTargets, "MAIN MENU", 19, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-168f, 0f), new Vector2(160f, 46f), false, out _, out _);
            var closeBtn = CreatePipButton("CloseBoardButton", header.transform, font, theme, themeTargets, "CLOSE", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(138f, 46f), true, out _, out _);

            // Tab bar directly below header (open-bottom Pip-Boy folder tabs)
            var tabBar = CreatePanel(
                "TabBar",
                window.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -90f),
                new Vector2(-36f, 52f),
                new Color(0f, 0f, 0f, 0f));

            var tabBarLayout = tabBar.AddComponent<HorizontalLayoutGroup>();
            tabBarLayout.padding = new RectOffset(4, 4, 4, 0);
            tabBarLayout.spacing = 10f;
            tabBarLayout.childAlignment = TextAnchor.LowerLeft;
            tabBarLayout.childControlWidth = true;
            tabBarLayout.childControlHeight = true;
            tabBarLayout.childForceExpandWidth = true;
            tabBarLayout.childForceExpandHeight = true;

            string[] tabTitles = { "DICTIONARY", "COMPASS", "WIRING", "INDICATORS" };
            var tabButtons = new Button[4];
            var tabImages = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                tabButtons[i] = CreatePipTabButton(
                    $"TabBtn_{i}",
                    tabBar.transform,
                    font,
                    theme,
                    themeTargets,
                    tabTitles[i],
                    20,
                    out tabImages[i]);
            }

            // Tab 0: Dictionary (reference-style 3 columns without category headers + bottom 14-tile shelf)
            var tab0 = CreateTabContentRoot("Tab_Dictionary", window.transform);
            var columnsArea = new GameObject("ColumnsArea", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            columnsArea.transform.SetParent(tab0.transform, false);
            var colAreaRt = columnsArea.GetComponent<RectTransform>();
            colAreaRt.anchorMin = new Vector2(0f, 1f);
            colAreaRt.anchorMax = new Vector2(1f, 1f);
            colAreaRt.pivot = new Vector2(0.5f, 1f);
            colAreaRt.anchoredPosition = Vector2.zero;
            colAreaRt.sizeDelta = new Vector2(0f, 560f);

            var colLayout = columnsArea.GetComponent<HorizontalLayoutGroup>();
            colLayout.spacing = 18f;
            colLayout.childAlignment = TextAnchor.UpperCenter;
            colLayout.childControlWidth = true;
            colLayout.childControlHeight = true;
            colLayout.childForceExpandWidth = true;
            colLayout.childForceExpandHeight = true;

            Transform col1 = CreateDictionaryColumn("Column_1", columnsArea.transform, theme, themeTargets);
            Transform col2 = CreateDictionaryColumn("Column_2", columnsArea.transform, theme, themeTargets);
            Transform col3 = CreateDictionaryColumn("Column_3", columnsArea.transform, theme, themeTargets);

            var trayPanel = CreatePipPanel(
                "TileTray",
                tab0.transform,
                theme,
                themeTargets,
                ProtoUiThemeRole.PanelFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                new Vector2(0f, 196f));

            var trayDropZone = trayPanel.AddComponent<CipherTrayDropZone>();
            trayDropZone.Configure(controller);

            var trayHint = CreateTmpText("TrayHint", trayPanel.transform, font, "CIPHERS TRAY (14 TILES) — drag cipher tiles into slots; drag row panels above to rearrange", 18, TextAlignmentOptions.Left, new Vector2(18f, -12f), new Vector2(1100f, 28f), new Vector2(0f, 1f));
            trayHint.color = ru.textSecondary;
            AddThemeTarget(themeTargets, trayHint.gameObject, ProtoUiThemeRole.TextSecondary, null, trayHint);

            var trayContentGo = new GameObject("TrayContent", typeof(RectTransform), typeof(GridLayoutGroup));
            trayContentGo.transform.SetParent(trayPanel.transform, false);
            var trayContentRt = trayContentGo.GetComponent<RectTransform>();
            trayContentRt.anchorMin = Vector2.zero;
            trayContentRt.anchorMax = Vector2.one;
            trayContentRt.offsetMin = new Vector2(16f, 20f);
            trayContentRt.offsetMax = new Vector2(-16f, -52f);

            var grid = trayContentGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(114f, 58f);
            grid.spacing = new Vector2(8f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 14;
            grid.childAlignment = TextAnchor.MiddleCenter;

            // Tab 1: Compass Diagnostic
            GameObject tab1 = BuildCompassTab(window.transform, font, realityManager, database, theme, themeTargets);

            // Tab 2: Wiring Diagnostic
            GameObject tab2 = BuildWiringTab(window.transform, font, realityManager, database, theme, themeTargets);

            // Tab 3: Indicators 1-6 Diagnostic
            GameObject tab3 = BuildIndicatorsTab(window.transform, font, realityManager, database, theme, themeTargets);

            // DragLayer as top-most sibling inside DictionaryOverlay
            var dragLayerGo = new GameObject("DragLayer", typeof(RectTransform));
            dragLayerGo.transform.SetParent(overlayGo.transform, false);
            var dragLayerRt = dragLayerGo.GetComponent<RectTransform>();
            dragLayerRt.anchorMin = Vector2.zero;
            dragLayerRt.anchorMax = Vector2.one;
            dragLayerRt.offsetMin = Vector2.zero;
            dragLayerRt.offsetMax = Vector2.zero;

            controller.Configure(
                realityManager,
                inputRouter,
                database,
                font,
                overlayGo,
                dragLayerRt,
                trayContentRt,
                col1,
                col2,
                col3,
                tabButtons,
                tabImages,
                new[] { tab0, tab1, tab2, tab3 },
                badgeText,
                badgeBg,
                closeBtn,
                mainMenuBtn);

            return controller;
        }

        private static GameObject CreateTabContentRoot(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(18f, 18f);
            rt.offsetMax = new Vector2(-18f, -154f);
            return go;
        }

        private static Transform CreateDictionaryColumn(
            string name,
            Transform parent,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            var colGo = CreatePipPanel(
                name,
                parent,
                theme,
                themeTargets,
                ProtoUiThemeRole.PanelFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            var vLayout = colGo.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(16, 16, 20, 20);
            vLayout.spacing = 14f;
            vLayout.childAlignment = TextAnchor.UpperCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = false;
            vLayout.childForceExpandWidth = true;
            vLayout.childForceExpandHeight = false;

            return colGo.transform;
        }

        private static GameObject BuildCompassTab(
            Transform windowTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var tab = CreateTabContentRoot("Tab_Compass", windowTransform);
            var bg = CreatePipPanel("CompassPanel", tab.transform, theme, themeTargets, ProtoUiThemeRole.PanelFill, ProtoUiThemeRole.PanelFrame, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var header = CreateTmpText("Header", bg.transform, font, "DIRECTIONS", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(700f, 40f), new Vector2(0.5f, 1f));
            header.fontStyle = FontStyles.Bold;
            header.color = ru.textAccent;
            AddThemeTarget(themeTargets, header.gameObject, ProtoUiThemeRole.TextAccent, null, header);

            // Procedural Radar Compass Dial sprite (replaces primitive crosshair bars)
            var dialGo = CreatePanel("CompassDial", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(380f, 380f), ru.compassTint);
            var dialImg = dialGo.GetComponent<Image>();
            if (theme != null && theme.CompassDial != null)
            {
                dialImg.sprite = theme.CompassDial;
                dialImg.type = Image.Type.Simple;
            }
            dialImg.raycastTarget = false;
            AddThemeTarget(themeTargets, dialGo, ProtoUiThemeRole.CompassDial, dialImg);

            // 4 Cipher labels (only active in their exclusive layer)
            CreateUiCipherBox("Box_Up", bg.transform, font, realityManager, database, theme, themeTargets, "dir_up", new Vector2(0f, 224f));
            CreateUiCipherBox("Box_Down", bg.transform, font, realityManager, database, theme, themeTargets, "dir_down", new Vector2(0f, -248f));
            CreateUiCipherBox("Box_Left", bg.transform, font, realityManager, database, theme, themeTargets, "dir_left", new Vector2(-360f, -12f));
            CreateUiCipherBox("Box_Right", bg.transform, font, realityManager, database, theme, themeTargets, "dir_right", new Vector2(360f, -12f));

            return tab;
        }

        private static GameObject BuildWiringTab(
            Transform windowTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var tab = CreateTabContentRoot("Tab_Wiring", windowTransform);
            var bg = CreatePipPanel("WiringPanel", tab.transform, theme, themeTargets, ProtoUiThemeRole.PanelFill, ProtoUiThemeRole.PanelFrame, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var header = CreateTmpText("Header", bg.transform, font, "WIRING DIAGNOSTIC (CABLE COLORS)", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(760f, 40f), new Vector2(0.5f, 1f));
            header.fontStyle = FontStyles.Bold;
            header.color = ru.textAccent;
            AddThemeTarget(themeTargets, header.gameObject, ProtoUiThemeRole.TextAccent, null, header);

            string[] colorIds = { "col_yellow", "col_blue", "col_green", "col_red" };
            for (int i = 0; i < colorIds.Length; i++)
            {
                CipherEntry entry = database.GetById(colorIds[i]);
                float y = 160f - i * 124f;

                var termL = CreatePanel($"TermL_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, y), new Vector2(56f, 56f), ru.textSecondary);
                var termLImg = termL.GetComponent<Image>();
                if (theme != null && theme.CableTerminal != null)
                {
                    termLImg.sprite = theme.CableTerminal;
                    termLImg.type = Image.Type.Simple;
                }
                termLImg.raycastTarget = false;
                AddThemeTarget(themeTargets, termL, ProtoUiThemeRole.TextSecondary, termLImg);

                // Braided cable conduit — keep exact SwatchColor (do NOT register with ProtoUiThemeTarget!)
                var cable = CreatePanel($"Cable_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-130f, y), new Vector2(612f, 32f), entry != null ? entry.SwatchColor : Color.white);
                var cableImg = cable.GetComponent<Image>();
                if (theme != null && theme.CableSegment != null)
                {
                    cableImg.sprite = theme.CableSegment;
                    cableImg.type = Image.Type.Sliced;
                }
                cableImg.raycastTarget = false;

                var termR = CreatePanel($"TermR_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, y), new Vector2(56f, 56f), ru.textSecondary);
                var termRImg = termR.GetComponent<Image>();
                if (theme != null && theme.CableTerminal != null)
                {
                    termRImg.sprite = theme.CableTerminal;
                    termRImg.type = Image.Type.Simple;
                }
                termRImg.raycastTarget = false;
                AddThemeTarget(themeTargets, termR, ProtoUiThemeRole.TextSecondary, termRImg);

                CreateUiCipherBox($"Box_{colorIds[i]}", bg.transform, font, realityManager, database, theme, themeTargets, colorIds[i], new Vector2(390f, y));
            }

            return tab;
        }

        private static GameObject BuildIndicatorsTab(
            Transform windowTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var tab = CreateTabContentRoot("Tab_Indicators", windowTransform);
            var bg = CreatePipPanel("IndicatorsPanel", tab.transform, theme, themeTargets, ProtoUiThemeRole.PanelFill, ProtoUiThemeRole.PanelFrame, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var header = CreateTmpText("Header", bg.transform, font, "CHARGE INDICATORS (NUMBERS 1–6)", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(700f, 40f), new Vector2(0.5f, 1f));
            header.fontStyle = FontStyles.Bold;
            header.color = ru.textAccent;
            AddThemeTarget(themeTargets, header.gameObject, ProtoUiThemeRole.TextAccent, null, header);

            for (int n = 1; n <= 6; n++)
            {
                float y = 205f - (n - 1) * 92f;
                string cipherId = $"num_{n}";

                for (int p = 0; p < 6; p++)
                {
                    bool lit = p < n;
                    float x = -390f + p * 84f;
                    var pipGo = CreatePanel(
                        $"Pip_{n}_{p + 1}",
                        bg.transform,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(x, y),
                        lit ? new Vector2(56f, 56f) : new Vector2(40f, 40f),
                        lit ? ru.ledLit : ru.ledDim);

                    var pipImg = pipGo.GetComponent<Image>();
                    if (theme != null)
                    {
                        pipImg.sprite = lit ? theme.LedLit : theme.LedDim;
                        pipImg.type = Image.Type.Simple;
                    }
                    pipImg.raycastTarget = false;
                    AddThemeTarget(themeTargets, pipGo, lit ? ProtoUiThemeRole.LedLit : ProtoUiThemeRole.LedDim, pipImg);
                }

                CreateUiCipherBox($"Box_{cipherId}", bg.transform, font, realityManager, database, theme, themeTargets, cipherId, new Vector2(280f, y));
            }

            return tab;
        }

        private static void CreateUiCipherBox(
            string name,
            Transform parent,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            string cipherId,
            Vector2 anchoredPos)
        {
            var box = CreatePipPanel(
                name,
                parent,
                theme,
                themeTargets,
                ProtoUiThemeRole.SlotFill,
                ProtoUiThemeRole.PanelFrame,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                anchoredPos,
                new Vector2(220f, 70f),
                raycastTarget: false);

            var tmp = CreateTmpText("CipherText", box.transform, font, string.Empty, 28, TextAlignmentOptions.Center, Vector2.zero, new Vector2(204f, 60f), new Vector2(0.5f, 0.5f));
            var label = box.AddComponent<ProtoCipherLabel>();
            label.Configure(realityManager, database, cipherId, tmp, 28f, 40f);
        }

        private static GameObject CreatePipPanel(
            string name,
            Transform parent,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            ProtoUiThemeRole fillRole,
            ProtoUiThemeRole frameRole,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            bool raycastTarget = true)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();
            Color fillCol = fillRole == ProtoUiThemeRole.WindowFill ? ru.windowFill :
                            fillRole == ProtoUiThemeRole.BadgeFill ? ru.badgeFill :
                            fillRole == ProtoUiThemeRole.SlotFill ? ru.slotFill : ru.panelFill;

            var go = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size, fillCol);
            var img = go.GetComponent<Image>();
            img.raycastTarget = raycastTarget;
            if (theme != null && theme.PanelFill != null)
            {
                img.sprite = theme.PanelFill;
                img.type = Image.Type.Sliced;
            }
            AddThemeTarget(themeTargets, go, fillRole, img);

            if (theme != null && theme.PanelFrameRu != null)
            {
                var frameGo = CreatePanel("Frame", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, ru.panelFrame);
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = theme.PanelFrameRu;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = false;
                AddThemeTarget(themeTargets, frameGo, frameRole, frameImg, null, theme.PanelFrameRu, theme.PanelFrameCn);
            }

            return go;
        }

        private static Button CreatePipButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            string label,
            float fontSize,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            bool isDanger,
            out Image image,
            out TextMeshProUGUI labelTmp)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();
            Color fillCol = isDanger ? ru.dangerFill : ru.buttonFill;
            Color frameCol = isDanger ? ru.dangerFrame : ru.buttonFrame;

            var go = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size, fillCol);
            image = go.GetComponent<Image>();
            if (theme != null && theme.ButtonFill != null)
            {
                image.sprite = theme.ButtonFill;
                image.type = Image.Type.Sliced;
            }
            AddThemeTarget(themeTargets, go, isDanger ? ProtoUiThemeRole.DangerFill : ProtoUiThemeRole.ButtonFill, image);

            if (theme != null && theme.ButtonFrameRu != null)
            {
                var frameGo = CreatePanel("Frame", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, frameCol);
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = theme.ButtonFrameRu;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = false;
                AddThemeTarget(
                    themeTargets,
                    frameGo,
                    isDanger ? ProtoUiThemeRole.DangerFrame : ProtoUiThemeRole.ButtonFrame,
                    frameImg,
                    null,
                    theme.ButtonFrameRu,
                    theme.ButtonFrameCn);
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = image;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;

            labelTmp = CreateTmpText("Label", go.transform, font, label, fontSize, TextAlignmentOptions.Center, Vector2.zero, size, new Vector2(0.5f, 0.5f));
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = ru.textPrimary;
            AddThemeTarget(themeTargets, labelTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, labelTmp);
            return btn;
        }

        private static Button CreatePipTabButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            string label,
            float fontSize,
            out Image image)
        {
            ProtoUiThemePalette ru = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            var go = CreatePanel(name, parent, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 44f), ru.tabInactiveFill);
            image = go.GetComponent<Image>();
            if (theme != null && theme.TabFill != null)
            {
                image.sprite = theme.TabFill;
                image.type = Image.Type.Sliced;
            }

            if (theme != null && theme.TabFrame != null)
            {
                var frameGo = CreatePanel("Frame", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, ru.tabFrame);
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = theme.TabFrame;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = false;
                AddThemeTarget(themeTargets, frameGo, ProtoUiThemeRole.TabFrame, frameImg);
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = image;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.20f, 1.20f, 1.20f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            var labelTmp = CreateTmpText("Label", go.transform, font, label, fontSize, TextAlignmentOptions.Center, Vector2.zero, new Vector2(260f, 40f), new Vector2(0.5f, 0.5f));
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = ru.textPrimary;
            AddThemeTarget(themeTargets, labelTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, labelTmp);
            return btn;
        }

        private static void AddThemeTarget(
            List<ProtoUiThemeTarget> list,
            GameObject go,
            ProtoUiThemeRole role,
            Image img = null,
            TextMeshProUGUI text = null,
            Sprite ruSprite = null,
            Sprite cnSprite = null)
        {
            if (list == null || go == null)
                return;

            var target = go.AddComponent<ProtoUiThemeTarget>();
            target.Configure(role, img, text, ruSprite, cnSprite);
            list.Add(target);
        }

        private static GameObject CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgColor;
            return go;
        }

        private static TextMeshProUGUI CreateTmpText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float fontSize,
            TextAlignmentOptions alignment,
            Vector2 anchoredPos,
            Vector2 size,
            Vector2 anchorAndPivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorAndPivot;
            rt.anchorMax = anchorAndPivot;
            rt.pivot = anchorAndPivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string label,
            float fontSize,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            out Image image,
            out TextMeshProUGUI labelTmp)
        {
            var go = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size, bgColor);
            image = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = image;

            labelTmp = CreateTmpText("Label", go.transform, font, label, fontSize, TextAlignmentOptions.Center, Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return btn;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
#endif
