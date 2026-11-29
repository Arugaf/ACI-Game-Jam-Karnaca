#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
            TMP_FontAsset cjkFallback = CreateOrUpdateCjkFallbackFont();
            TMP_FontAsset baseFont = CreateOrUpdateBaseFont(cjkFallback);
            Dictionary<string, Material> mats = CreateMaterials(database);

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

            // Remove/disable placeholder test satellite and test assembly parts from MainScene in this copied scene only
            DestroyIfExists("Satellite Parts");
            var satelliteAssembly = Object.FindAnyObjectByType<SatelliteAssembly>(FindObjectsInactive.Include);
            if (satelliteAssembly != null)
            {
                satelliteAssembly.gameObject.SetActive(false);
            }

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
            DestroyIfExists("ShipCompartment");
            DestroyIfExists("FloatingParts");
            DestroyIfExists("ClueZones");
            DestroyIfExists("ProtoCanvas");

            // 1. ProtoSystems
            var systemsRoot = new GameObject("ProtoSystems");
            var inputRouter = systemsRoot.AddComponent<ProtoInputRouter>();
            inputRouter.Configure(interactionController, freeLookCamera, cursorController);

            // 2. 4 Floating Satellite Parts with AssemblyPart + AssemblyGroup + AssemblySocket + ZeroGravityObject + ObjectHighlight
            Part1KeypadRefs p1Refs = BuildFloatingParts(mainCam, baseFont, mats);

            // 3. Ensure EventSystem with InputSystemUIInputModule
            EnsureEventSystem();

            // 4. ProtoCanvas HUD + MiniGame Overlay + 4-Tab Robot Terminal (Dictionary renders above MiniGame)
            ProtoHudController hud = BuildHudCanvas(baseFont, realityManager, interactionController, inputRouter, database);
            MiniGameHostUI miniGameHost = BuildMiniGameOverlay(hud.transform, baseFont, mainCam, assemblySystem, mats, p1Refs, database, miniGameConfig);
            DictionaryBoardController dictBoard = BuildDictionaryOverlay(hud.transform, baseFont, realityManager, inputRouter, database);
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
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/SwitchLayerButton").GetComponent<Button>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/SwitchLayerButton/Label").GetComponent<TextMeshProUGUI>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/SwitchLayerButton").GetComponent<Image>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/ExplainButton").GetComponent<Button>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/DictionaryButton").GetComponent<Button>(),
                miniGameHost.transform.Find("MiniGameWindow/HeaderBar/ExitButton").GetComponent<Button>(),
                miniGameHost.transform.Find("MiniGameWindow/ExplainBanner").gameObject,
                miniGameHost.transform.Find("MiniGameWindow/ExplainBanner/ExplainText").GetComponent<TextMeshProUGUI>(),
                miniGameHost.GetComponentsInChildren<MiniGameBase>(true));
            hud.SetDictionaryBoard(dictBoard);
            hud.SetMiniGameHost(miniGameHost);
            BuildVictoryOverlay(hud.transform, baseFont, hud);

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

            // Tactile 3D Keypad button materials
            dict["Btn_Idle"] = CreateOrUpdateMat("Mat_BtnIdle", new Color(0.18f, 0.32f, 0.54f, 1f));
            dict["Btn_Hover"] = CreateOrUpdateMat("Mat_BtnHover", new Color(0.30f, 0.62f, 0.96f, 1f));
            dict["Btn_Confirmed"] = CreateOrUpdateMat("Mat_BtnConfirmed", new Color(0.16f, 0.78f, 0.40f, 1f));
            dict["Btn_Error"] = CreateOrUpdateMat("Mat_BtnError", new Color(0.92f, 0.22f, 0.22f, 1f));
            dict["Btn_HintActive"] = CreateOrUpdateMat("Mat_BtnHintActive", new Color(0.76f, 0.24f, 0.16f, 1f));
            dict["Btn_HintInactive"] = CreateOrUpdateMat("Mat_BtnHintInactive", new Color(0.14f, 0.12f, 0.16f, 1f));
            return dict;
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
        }

        private static Part1KeypadRefs BuildFloatingParts(Camera cam, TMP_FontAsset font, Dictionary<string, Material> mats)
        {
            var partsRoot = new GameObject("FloatingParts");
            Transform camT = cam.transform;
            Vector3 fwd = camT.forward;
            Vector3 right = camT.right;
            Vector3 up = camT.up;
            Vector3 origin = camT.position;

            // Part 1: Cube with 25 physical 3D tactile keypad buttons on -Z face
            var p1 = CreateInteractablePartRoot(
                "Part_01_Sequence", 0,
                "Part 1: Sequence Grid", "Mini-game 1 (5×5 3D keypad on model)",
                origin + fwd * 3.4f - right * 2.1f - up * 0.1f,
                partsRoot.transform);
            var p1Body = CreateChildPrimitive(PrimitiveType.Cube, "Body", p1.transform, Vector3.zero, new Vector3(0.80f, 0.80f, 0.24f), mats["Part_1"]);
            p1.GetComponent<ProtoPartMetadata>().ConfigureVisual(p1Body.GetComponent<Renderer>(), mats["Part_Repaired"]);
            AddAssemblySocket(p1.transform, "Socket_Right", new Vector3(0.425f, 0f, 0f), Vector3.right, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p1.transform, "Socket_Back", new Vector3(0f, 0f, 0.145f), Vector3.forward, Vector3.up, mats["Socket_Marker"]);

            var keypadRoot = new GameObject("Keypad3D");
            keypadRoot.transform.SetParent(p1.transform, false);

            var p1Refs = new Part1KeypadRefs
            {
                PartRoot = p1.transform,
                Transforms = new Transform[25],
                Renderers = new Renderer[25],
                Colliders = new Collider[25],
                Labels = new TextMeshPro[25]
            };

            const float spacing = 0.138f;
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
                    new Vector3(x, y, -0.138f),
                    new Vector3(0.115f, 0.115f, 0.045f),
                    mats["Btn_Idle"],
                    removeCollider: false);

                p1Refs.Transforms[i] = btnGo.transform;
                p1Refs.Renderers[i] = btnGo.GetComponent<Renderer>();
                p1Refs.Colliders[i] = btnGo.GetComponent<Collider>();

                var lblGo = new GameObject("Label", typeof(TextMeshPro));
                lblGo.transform.SetParent(btnGo.transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 0f, -0.54f);
                var lblRt = lblGo.GetComponent<RectTransform>();
                lblRt.sizeDelta = new Vector2(1.0f, 1.0f);

                var tmp = lblGo.GetComponent<TextMeshPro>();
                if (font != null)
                    tmp.font = font;
                tmp.text = string.Empty;
                tmp.fontSize = 0.55f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                p1Refs.Labels[i] = tmp;
            }

            // Part 2: Cube + directional pegs
            var p2 = CreateInteractablePartRoot(
                "Part_02_Directions", 1,
                "Part 2: Direction Grid", "Mini-game 2 (center color + arrows)",
                origin + fwd * 3.8f - right * 0.72f + up * 0.22f,
                partsRoot.transform);
            var p2Body = CreateChildPrimitive(PrimitiveType.Cube, "Core", p2.transform, Vector3.zero, new Vector3(0.55f, 0.55f, 0.55f), mats["Part_2"]);
            p2.GetComponent<ProtoPartMetadata>().ConfigureVisual(p2Body.GetComponent<Renderer>(), mats["Part_Repaired"]);
            CreateChildPrimitive(PrimitiveType.Cylinder, "PegUp", p2.transform, new Vector3(0f, 0.38f, 0f), new Vector3(0.14f, 0.16f, 0.14f), mats["Part_Detail"], removeCollider: true);
            CreateChildPrimitive(PrimitiveType.Cylinder, "PegRight", p2.transform, new Vector3(0.38f, 0f, 0f), new Vector3(0.14f, 0.16f, 0.14f), mats["Part_Detail"], removeCollider: true);
            AddAssemblySocket(p2.transform, "Socket_Left", new Vector3(-0.30f, 0f, 0f), Vector3.left, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p2.transform, "Socket_Back", new Vector3(0f, 0f, 0.30f), Vector3.forward, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p2.transform, "Socket_Bottom", new Vector3(0f, -0.30f, 0f), Vector3.down, Vector3.forward, mats["Socket_Marker"]);

            // Part 3: 3 concentric stacked cylinders
            var p3 = CreateInteractablePartRoot(
                "Part_03_Discs", 2,
                "Part 3: Concentric Discs", "Mini-game 3 (3 rotating rings)",
                origin + fwd * 3.8f + right * 0.72f + up * 0.22f,
                partsRoot.transform);
            var p3Body = CreateChildPrimitive(PrimitiveType.Cylinder, "RingOuter", p3.transform, new Vector3(0f, -0.08f, 0f), new Vector3(0.82f, 0.06f, 0.82f), mats["Part_3"]);
            p3.GetComponent<ProtoPartMetadata>().ConfigureVisual(p3Body.GetComponent<Renderer>(), mats["Part_Repaired"]);
            CreateChildPrimitive(PrimitiveType.Cylinder, "RingMid", p3.transform, new Vector3(0f, 0f, 0f), new Vector3(0.58f, 0.08f, 0.58f), mats["Part_Detail"], removeCollider: true);
            CreateChildPrimitive(PrimitiveType.Cylinder, "RingInner", p3.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.34f, 0.10f, 0.34f), mats["Part_3"], removeCollider: true);
            AddAssemblySocket(p3.transform, "Socket_Left", new Vector3(-0.435f, -0.08f, 0f), Vector3.left, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p3.transform, "Socket_Right", new Vector3(0.435f, -0.08f, 0f), Vector3.right, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p3.transform, "Socket_Bottom", new Vector3(0f, -0.165f, 0f), Vector3.down, Vector3.forward, mats["Socket_Marker"]);

            // Part 4: Base + 3 capsules (flasks)
            var p4 = CreateInteractablePartRoot(
                "Part_04_Flasks", 3,
                "Part 4: Three Flasks", "Mini-game 4 (liquids & 1–6 scale)",
                origin + fwd * 3.4f + right * 2.1f - up * 0.1f,
                partsRoot.transform);
            var p4Body = CreateChildPrimitive(PrimitiveType.Cube, "Tray", p4.transform, new Vector3(0f, -0.22f, 0f), new Vector3(0.85f, 0.14f, 0.42f), mats["Part_4"]);
            p4.GetComponent<ProtoPartMetadata>().ConfigureVisual(p4Body.GetComponent<Renderer>(), mats["Part_Repaired"]);
            CreateChildPrimitive(PrimitiveType.Capsule, "Flask1", p4.transform, new Vector3(-0.26f, 0.1f, 0f), new Vector3(0.18f, 0.25f, 0.18f), mats["Part_Detail"], removeCollider: true);
            CreateChildPrimitive(PrimitiveType.Capsule, "Flask2", p4.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.18f, 0.25f, 0.18f), mats["Part_Detail"], removeCollider: true);
            CreateChildPrimitive(PrimitiveType.Capsule, "Flask3", p4.transform, new Vector3(0.26f, 0.1f, 0f), new Vector3(0.18f, 0.25f, 0.18f), mats["Part_Detail"], removeCollider: true);
            AddAssemblySocket(p4.transform, "Socket_Left", new Vector3(-0.45f, -0.22f, 0f), Vector3.left, Vector3.up, mats["Socket_Marker"]);
            AddAssemblySocket(p4.transform, "Socket_Bottom", new Vector3(0f, -0.315f, 0f), Vector3.down, Vector3.forward, mats["Socket_Marker"]);

            return p1Refs;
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
                newOuterSphereRadius: 5.2f,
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
            Material markerMat)
        {
            var socketGo = new GameObject(socketName);
            socketGo.transform.SetParent(parent, false);
            socketGo.transform.localPosition = localPos;
            socketGo.transform.localRotation = Quaternion.LookRotation(localForward, localUp);

            var socket = socketGo.AddComponent<AssemblySocket>();
            var so = new SerializedObject(socket);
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
            CipherDatabase database)
        {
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

            // Top-left panel: Progress + Layer Badge
            var topLeft = CreatePanel("TopLeftHUD", canvasGo.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 104f), new Color(0.06f, 0.09f, 0.14f, 0.85f));
            var progressText = CreateTmpText("ProgressText", topLeft.transform, font, "Parts: 0 / 4", 28, TextAlignmentOptions.Left, new Vector2(18f, -14f), new Vector2(320f, 38f), new Vector2(0f, 1f));
            var badgeText = CreateTmpText("LayerBadgeText", topLeft.transform, font, "Mode: [RU]", 24, TextAlignmentOptions.Left, new Vector2(18f, -54f), new Vector2(320f, 36f), new Vector2(0f, 1f));

            // Top-right buttons: Layer Toggle + Robot Terminal/Dictionary
            var toggleBtn = CreateButton("LayerToggleButton", canvasGo.transform, font, "Layer: [RU] -> [CN]", 24, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(260f, 58f), new Color(0.15f, 0.42f, 0.78f, 1f), out Image toggleImg, out TextMeshProUGUI toggleLbl);
            var dictBtn = CreateButton("DictionaryButton", canvasGo.transform, font, "Terminal / Dictionary", 22, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-298f, -24f), new Vector2(260f, 58f), new Color(0.22f, 0.27f, 0.36f, 1f), out _, out _);

            // Bottom-left CJK verification strip
            var cjkStrip = CreatePanel("CJKVerificationStrip", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(680f, 54f), new Color(0.06f, 0.09f, 0.14f, 0.82f));
            var cjkPreview = CreateTmpText("CJKPreviewText", cjkStrip.transform, font, "Ciphers [CN]: " + CjkGlyphs14, 24, TextAlignmentOptions.Left, new Vector2(16f, -8f), new Vector2(648f, 38f), new Vector2(0f, 1f));

            // Bottom-center Action Bar (shown when a part is double-clicked / centered)
            var actionBar = CreatePanel("PartActionBar", canvasGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(780f, 118f), new Color(0.08f, 0.11f, 0.17f, 0.94f));
            var actionTitle = CreateTmpText("PartActionTitle", actionBar.transform, font, "Part", 24, TextAlignmentOptions.Left, new Vector2(20f, -12f), new Vector2(500f, 34f), new Vector2(0f, 1f));
            var actionSub = CreateTmpText("PartActionSubtitle", actionBar.transform, font, "Description", 18, TextAlignmentOptions.Left, new Vector2(20f, -46f), new Vector2(500f, 26f), new Vector2(0f, 1f));
            actionSub.color = new Color(0.75f, 0.82f, 0.92f, 1f);
            var hintText = CreateTmpText("PartControlsHint", actionBar.transform, font, "2xLMB — center | LMB — drag | Alt+LMB — snap | Ctrl+LMB — detach | RMB — rotate", 15, TextAlignmentOptions.Left, new Vector2(20f, -78f), new Vector2(540f, 24f), new Vector2(0f, 1f));
            hintText.color = new Color(0.62f, 0.72f, 0.84f, 1f);

            var repairBtn = CreateButton("RepairButton", actionBar.transform, font, "Repair", 22, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-128f, 0f), new Vector2(150f, 48f), new Color(0.18f, 0.58f, 0.36f, 1f), out _, out _);
            var hideBtn = CreateButton("HideActionBarButton", actionBar.transform, font, "Hide", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(100f, 48f), new Color(0.32f, 0.35f, 0.42f, 1f), out _, out _);

            // Toast
            var toast = CreatePanel("ToastPopup", canvasGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(580f, 54f), new Color(0.12f, 0.16f, 0.24f, 0.95f));
            var toastLbl = CreateTmpText("ToastText", toast.transform, font, "", 22, TextAlignmentOptions.Center, new Vector2(0f, -10f), new Vector2(550f, 34f), new Vector2(0.5f, 1f));

            hud.Configure(
                realityManager,
                interactionController,
                inputRouter,
                database,
                progressText,
                badgeText,
                toggleBtn,
                toggleImg,
                toggleLbl,
                dictBtn,
                cjkPreview,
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
            Part1KeypadRefs p1Refs,
            CipherDatabase database,
            MiniGameConfig miniGameConfig)
        {
            var overlayGo = CreatePanel(
                "MiniGameOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.04f, 0.08f, 0.80f));

            var host = overlayGo.AddComponent<MiniGameHostUI>();

            var window = CreatePanel(
                "MiniGameWindow",
                overlayGo.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1380f, 900f),
                new Color(0.07f, 0.10f, 0.16f, 0.98f));

            // Header bar
            var header = CreatePanel(
                "HeaderBar",
                window.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(-36f, 68f),
                new Color(0.11f, 0.15f, 0.24f, 1f));

            CreateTmpText("Title", header.transform, font, "MINI-GAME", 23, TextAlignmentOptions.Left, new Vector2(18f, -14f), new Vector2(440f, 40f), new Vector2(0f, 1f));

            var badgeGo = CreatePanel("LayerBadge", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, 0f), new Vector2(230f, 44f), new Color(0.14f, 0.36f, 0.68f, 1f));
            CreateTmpText("BadgeText", badgeGo.transform, font, "Layer: [RU]", 19, TextAlignmentOptions.Center, Vector2.zero, new Vector2(220f, 38f), new Vector2(0.5f, 0.5f));

            CreateButton("SwitchLayerButton", header.transform, font, "Switch to [CN]", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-446f, 0f), new Vector2(210f, 46f), new Color(0.72f, 0.20f, 0.16f, 1f), out _, out _);
            CreateButton("ExplainButton", header.transform, font, "Explain", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-298f, 0f), new Vector2(138f, 46f), new Color(0.58f, 0.42f, 0.14f, 1f), out _, out _);
            CreateButton("DictionaryButton", header.transform, font, "Dictionary", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(138f, 46f), new Color(0.22f, 0.28f, 0.38f, 1f), out _, out _);
            CreateButton("ExitButton", header.transform, font, "Exit", 18, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(126f, 46f), new Color(0.45f, 0.22f, 0.24f, 1f), out _, out _);

            // Debug Explain Banner (hidden unless "Объяснить" is toggled)
            var explainBanner = CreatePanel(
                "ExplainBanner",
                window.transform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Vector2(-36f, 58f),
                new Color(0.18f, 0.14f, 0.06f, 0.94f));
            var explainTmp = CreateTmpText("ExplainText", explainBanner.transform, font, "", 18, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1300f, 48f), new Vector2(0.5f, 0.5f));
            explainTmp.color = new Color(1f, 0.90f, 0.55f, 1f);

            // Puzzle 1: Diegetic 3D Keypad on Part_01_Sequence (transparent UI container so 3D cube in center is clickable)
            var p1Root = CreatePanel("Puzzle_01_Sequence", window.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            p1Root.GetComponent<Image>().raycastTarget = false;
            var p1Rt = p1Root.GetComponent<RectTransform>();
            p1Rt.offsetMin = new Vector2(18f, 80f);
            p1Rt.offsetMax = new Vector2(-18f, -96f);

            var p1InstrBanner = CreatePanel("InstructionBanner", p1Root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1140f, 48f), new Color(0.07f, 0.10f, 0.16f, 0.88f));
            p1InstrBanner.GetComponent<Image>().raycastTarget = false;
            var p1Instr = CreateTmpText("InstructionText", p1InstrBanner.transform, font, "", 21, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1100f, 40f), new Vector2(0.5f, 0.5f));

            var p1Comp = p1Root.AddComponent<MiniGame1Sequence>();
            p1Comp.ConfigureBase(database, miniGameConfig, font);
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
                mats["Btn_HintInactive"]);

            // Puzzle 2: 5x5 Directions by Color
            var p2Root = CreatePanel("Puzzle_02_Directions", window.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.12f, 0.19f, 0.95f));
            var p2Rt = p2Root.GetComponent<RectTransform>();
            p2Rt.offsetMin = new Vector2(18f, 80f);
            p2Rt.offsetMax = new Vector2(-18f, -96f);

            var p2Instr = CreateTmpText("InstructionText", p2Root.transform, font, "", 22, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(1140f, 44f), new Vector2(0.5f, 1f));

            var hintRoot = CreatePanel("HintPanel", p2Root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(720f, 440f), new Color(0.06f, 0.09f, 0.15f, 0.96f));
            var hintListGo = new GameObject("HintList", typeof(RectTransform), typeof(VerticalLayoutGroup));
            hintListGo.transform.SetParent(hintRoot.transform, false);
            var hintListRt = hintListGo.GetComponent<RectTransform>();
            hintListRt.anchorMin = Vector2.zero;
            hintListRt.anchorMax = Vector2.one;
            hintListRt.offsetMin = new Vector2(30f, 30f);
            hintListRt.offsetMax = new Vector2(-30f, -30f);

            var hintLayout = hintListGo.GetComponent<VerticalLayoutGroup>();
            hintLayout.spacing = 18f;
            hintLayout.childAlignment = TextAnchor.MiddleCenter;
            hintLayout.childControlWidth = false;
            hintLayout.childControlHeight = false;

            var gridRoot = CreatePanel("InteractiveGridRoot", p2Root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(560f, 560f), new Color(0.06f, 0.09f, 0.15f, 0.96f));
            var p2GridGo = new GameObject("Grid5x5", typeof(RectTransform), typeof(GridLayoutGroup));
            p2GridGo.transform.SetParent(gridRoot.transform, false);
            var p2GridRt = p2GridGo.GetComponent<RectTransform>();
            p2GridRt.anchorMin = Vector2.zero;
            p2GridRt.anchorMax = Vector2.one;
            p2GridRt.offsetMin = new Vector2(10f, 10f);
            p2GridRt.offsetMax = new Vector2(-10f, -10f);

            var p2GridLayout = p2GridGo.GetComponent<GridLayoutGroup>();
            p2GridLayout.cellSize = new Vector2(96f, 96f);
            p2GridLayout.spacing = new Vector2(12f, 12f);
            p2GridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            p2GridLayout.constraintCount = 5;
            p2GridLayout.childAlignment = TextAnchor.MiddleCenter;

            var p2Comp = p2Root.AddComponent<MiniGame2Directions>();
            p2Comp.ConfigureBase(database, miniGameConfig, font);
            p2Comp.Configure(hintRoot, hintListGo.transform, gridRoot, p2GridRt, p2Instr);

            // Puzzle 3: 3 Concentric Discs
            BuildPuzzle3Discs(window.transform, font, database, miniGameConfig);

            // Puzzle 4: 3 Flasks with Liquids (1..6)
            BuildPuzzle4Flasks(window.transform, font, database, miniGameConfig);

            return host;
        }

        private static void BuildPuzzle3Discs(
            Transform windowTransform,
            TMP_FontAsset font,
            CipherDatabase database,
            MiniGameConfig miniGameConfig)
        {
            var p3Root = CreatePanel("Puzzle_03_Discs", windowTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.12f, 0.19f, 0.95f));
            var p3Rt = p3Root.GetComponent<RectTransform>();
            p3Rt.offsetMin = new Vector2(18f, 80f);
            p3Rt.offsetMax = new Vector2(-18f, -96f);

            var p3Instr = CreateTmpText("InstructionText", p3Root.transform, font, "", 21, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(1180f, 44f), new Vector2(0.5f, 1f));

            // Concentric rings area on the left-center
            var dialCenter = new Vector2(-160f, -24f);
            float[] ringSizes = { 460f, 320f, 180f };
            Color[] ringColors =
            {
                new Color(0.14f, 0.20f, 0.30f, 1f),
                new Color(0.18f, 0.25f, 0.38f, 1f),
                new Color(0.22f, 0.31f, 0.46f, 1f)
            };

            var rotors = new RectTransform[3];
            var notches = new Image[3];

            for (int i = 0; i < 3; i++)
            {
                var ringGo = CreatePanel(
                    $"Ring_{i}",
                    p3Root.transform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    dialCenter,
                    new Vector2(ringSizes[i], ringSizes[i]),
                    ringColors[i]);
                rotors[i] = ringGo.GetComponent<RectTransform>();

                var notchGo = CreatePanel(
                    $"Notch_{i}",
                    ringGo.transform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -6f),
                    new Vector2(30f, 44f),
                    Color.white);
                notches[i] = notchGo.GetComponent<Image>();
            }

            // Center hub
            CreatePanel("CenterHub", p3Root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialCenter, new Vector2(56f, 56f), new Color(0.08f, 0.11f, 0.18f, 1f));

            // 4 Perimeter cipher labels (Top=0, Right=1, Bottom=2, Left=3)
            Vector2[] perimOffsets =
            {
                new Vector2(0f, 272f),
                new Vector2(320f, 0f),
                new Vector2(0f, -272f),
                new Vector2(-320f, 0f)
            };
            var perimLabels = new TextMeshProUGUI[4];
            for (int p = 0; p < 4; p++)
            {
                var box = CreatePanel($"Perim_{p}", p3Root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialCenter + perimOffsets[p], new Vector2(146f, 56f), new Color(0.11f, 0.15f, 0.23f, 1f));
                perimLabels[p] = CreateTmpText("Label", box.transform, font, "", 24, TextAlignmentOptions.Center, Vector2.zero, new Vector2(138f, 48f), new Vector2(0.5f, 0.5f));
            }

            // 3 Rotate buttons on the right
            string[] btnNames = { "Outer Ring ↻", "Middle Ring ↻", "Inner Ring ↻" };
            var rotateBtns = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                rotateBtns[i] = CreateButton(
                    $"RotateRingBtn_{i}",
                    p3Root.transform,
                    font,
                    btnNames[i],
                    22,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(410f, 70f - i * 95f),
                    new Vector2(290f, 68f),
                    new Color(0.20f, 0.34f, 0.56f, 1f),
                    out _,
                    out _);
            }

            var p3Comp = p3Root.AddComponent<MiniGame3Discs>();
            p3Comp.ConfigureBase(database, miniGameConfig, font);
            p3Comp.Configure(p3Instr, rotors, notches, rotateBtns, perimLabels);
        }

        private static void BuildPuzzle4Flasks(
            Transform windowTransform,
            TMP_FontAsset font,
            CipherDatabase database,
            MiniGameConfig miniGameConfig)
        {
            var p4Root = CreatePanel("Puzzle_04_Flasks", windowTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.12f, 0.19f, 0.95f));
            var p4Rt = p4Root.GetComponent<RectTransform>();
            p4Rt.offsetMin = new Vector2(18f, 80f);
            p4Rt.offsetMax = new Vector2(-18f, -96f);

            var p4Instr = CreateTmpText("InstructionText", p4Root.transform, font, "", 21, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(1180f, 44f), new Vector2(0.5f, 1f));

            // Layer [Р] Hint panel (3 empty cracked flask requirement cards)
            var hintRoot = CreatePanel("HintPanel", p4Root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(960f, 420f), new Color(0.06f, 0.09f, 0.15f, 0.96f));
            var hintLabels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                var card = CreatePanel($"HintFlask_{i}", hintRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 300f, 0f), new Vector2(260f, 340f), new Color(0.12f, 0.17f, 0.27f, 1f));
                hintLabels[i] = CreateTmpText("HintText", card.transform, font, "", 28, TextAlignmentOptions.Center, Vector2.zero, new Vector2(240f, 310f), new Vector2(0.5f, 0.5f));
            }

            // Layer [К] Interactive canisters + flasks
            var interRoot = CreatePanel("InteractiveRoot", p4Root.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            interRoot.GetComponent<Image>().raycastTarget = false;

            var p4Comp = p4Root.AddComponent<MiniGame4Flasks>();
            p4Comp.ConfigureBase(database, miniGameConfig, font);

            // 3 Canisters on the left
            string[] canisterIds = { "col_yellow", "col_blue", "col_green" };
            string[] canisterTitles = { "Yellow", "Blue", "Green" };
            var canisterBtns = new Button[3];
            var canisterOutlines = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                CipherEntry cEntry = database.GetById(canisterIds[i]);
                Color cColor = cEntry != null ? cEntry.SwatchColor : Color.white;
                float y = 110f - i * 130f;

                var outlineGo = CreatePanel($"CanisterOutline_{i}", interRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, y), new Vector2(210f, 92f), Color.white);
                canisterOutlines[i] = outlineGo.GetComponent<Image>();

                canisterBtns[i] = CreateButton(
                    $"CanisterBtn_{i}",
                    outlineGo.transform,
                    font,
                    canisterTitles[i],
                    22,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    new Vector2(198f, 80f),
                    cColor,
                    out _,
                    out TextMeshProUGUI lblTmp);
                lblTmp.color = new Color(0.06f, 0.08f, 0.12f, 1f);
            }

            // 3 Clickable Flasks on the right-center
            var fillBars = new Image[3];
            var levelTexts = new TextMeshProUGUI[3];
            var drainBtns = new Button[3];

            for (int i = 0; i < 3; i++)
            {
                float x = -80f + i * 240f;
                var flaskBody = CreatePanel($"Flask_{i}", interRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -10f), new Vector2(150f, 292f), new Color(0.11f, 0.15f, 0.23f, 1f));
                flaskBody.AddComponent<FlaskClickTarget>().Configure(p4Comp, i);

                var fillGo = CreatePanel("FillBar", flaskBody.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(130f, 0f), Color.clear);
                var fillImg = fillGo.GetComponent<Image>();
                fillImg.raycastTarget = false;
                fillBars[i] = fillImg;

                // 6 scale tick marks
                for (int t = 1; t <= 6; t++)
                {
                    float tickY = 8f + (276f / 6f) * t;
                    var tick = CreatePanel($"Tick_{t}", flaskBody.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(6f, tickY), new Vector2(26f, 3f), new Color(0.75f, 0.82f, 0.94f, 0.65f));
                    tick.GetComponent<Image>().raycastTarget = false;
                }

                levelTexts[i] = CreateTmpText($"LevelText_{i}", interRoot.transform, font, "0 / 6", 22, TextAlignmentOptions.Center, new Vector2(x, -184f), new Vector2(120f, 36f), new Vector2(0.5f, 0.5f));
                drainBtns[i] = CreateButton($"DrainBtn_{i}", interRoot.transform, font, "−", 26, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -234f), new Vector2(110f, 44f), new Color(0.35f, 0.24f, 0.28f, 1f), out _, out _);
            }

            p4Comp.Configure(p4Instr, hintRoot, hintLabels, interRoot, canisterBtns, canisterOutlines, fillBars, levelTexts, drainBtns);
        }

        private static void BuildVictoryOverlay(Transform canvasTransform, TMP_FontAsset font, ProtoHudController hud)
        {
            var overlayGo = CreatePanel(
                "VictoryOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.05f, 0.08f, 0.85f));

            var card = CreatePanel(
                "VictoryCard",
                overlayGo.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(780f, 360f),
                new Color(0.08f, 0.14f, 0.20f, 0.98f));

            var title = CreateTmpText("Title", card.transform, font, "SATELLITE RESTORED! (4 / 4)", 34, TextAlignmentOptions.Center, new Vector2(0f, 76f), new Vector2(720f, 54f), new Vector2(0.5f, 0.5f));
            title.color = new Color(0.32f, 0.92f, 0.56f, 1f);

            var sub = CreateTmpText("Subtitle", card.transform, font, "All 4 parts repaired. Orbital mission complete.", 22, TextAlignmentOptions.Center, new Vector2(0f, 14f), new Vector2(700f, 44f), new Vector2(0.5f, 0.5f));
            sub.color = new Color(0.84f, 0.90f, 0.98f, 1f);

            var restartBtn = CreateButton("RestartButton", card.transform, font, "Restart", 22, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -92f), new Vector2(250f, 58f), new Color(0.18f, 0.54f, 0.36f, 1f), out _, out _);
            var continueBtn = CreateButton("ContinueButton", card.transform, font, "Continue Exploring", 22, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150f, -92f), new Vector2(260f, 58f), new Color(0.22f, 0.32f, 0.48f, 1f), out _, out _);

            hud.SetVictoryOverlay(overlayGo, restartBtn, continueBtn);
        }

        private static DictionaryBoardController BuildDictionaryOverlay(
            Transform canvasTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            ProtoInputRouter inputRouter,
            CipherDatabase database)
        {
            // Full-screen dimmed backdrop
            var overlayGo = CreatePanel(
                "DictionaryOverlay",
                canvasTransform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.04f, 0.08f, 0.78f));

            var controller = overlayGo.AddComponent<DictionaryBoardController>();

            // Centered robot terminal window (1780 x 960)
            var window = CreatePanel(
                "RobotDictionaryWindow",
                overlayGo.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1780f, 960f),
                new Color(0.07f, 0.10f, 0.16f, 0.98f));

            // Header bar
            var header = CreatePanel(
                "HeaderBar",
                window.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(-36f, 68f),
                new Color(0.11f, 0.15f, 0.24f, 1f));

            CreateTmpText("Title", header.transform, font, "ROBOT TERMINAL", 26, TextAlignmentOptions.Left, new Vector2(20f, -14f), new Vector2(400f, 40f), new Vector2(0f, 1f));

            var badgeGo = CreatePanel("RobotModeBadge", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), new Vector2(360f, 44f), new Color(0.14f, 0.36f, 0.68f, 1f));
            var badgeBg = badgeGo.GetComponent<Image>();
            var badgeText = CreateTmpText("BadgeText", badgeGo.transform, font, "Robot Mode: [RU]", 20, TextAlignmentOptions.Center, Vector2.zero, new Vector2(350f, 38f), new Vector2(0.5f, 0.5f));

            var switchBtn = CreateButton("SwitchLayerButton", header.transform, font, "Switch to [CN]", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-316f, 0f), new Vector2(240f, 46f), new Color(0.72f, 0.20f, 0.16f, 1f), out Image switchImg, out TextMeshProUGUI switchLbl);
            var resetBtn = CreateButton("ResetBoardButton", header.transform, font, "Reset", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-164f, 0f), new Vector2(140f, 46f), new Color(0.28f, 0.33f, 0.42f, 1f), out _, out _);
            var closeBtn = CreateButton("CloseBoardButton", header.transform, font, "Close", 20, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(138f, 46f), new Color(0.45f, 0.22f, 0.24f, 1f), out _, out _);

            // Tab bar directly below header
            var tabBar = CreatePanel(
                "TabBar",
                window.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -90f),
                new Vector2(-36f, 52f),
                new Color(0.09f, 0.12f, 0.19f, 1f));

            var tabBarLayout = tabBar.AddComponent<HorizontalLayoutGroup>();
            tabBarLayout.padding = new RectOffset(8, 8, 6, 6);
            tabBarLayout.spacing = 10f;
            tabBarLayout.childAlignment = TextAnchor.MiddleLeft;
            tabBarLayout.childControlWidth = true;
            tabBarLayout.childControlHeight = true;
            tabBarLayout.childForceExpandWidth = true;
            tabBarLayout.childForceExpandHeight = true;

            string[] tabTitles = { "Dictionary", "Compass", "Wiring", "Indicators" };
            var tabButtons = new Button[4];
            var tabImages = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                tabButtons[i] = CreateButton(
                    $"TabBtn_{i}",
                    tabBar.transform,
                    font,
                    tabTitles[i],
                    21,
                    Vector2.zero,
                    Vector2.zero,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    new Vector2(200f, 40f),
                    new Color(0.13f, 0.17f, 0.25f, 1f),
                    out tabImages[i],
                    out _);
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

            Transform col1 = CreateDictionaryColumn("Column_1", columnsArea.transform);
            Transform col2 = CreateDictionaryColumn("Column_2", columnsArea.transform);
            Transform col3 = CreateDictionaryColumn("Column_3", columnsArea.transform);

            var trayPanel = CreatePanel(
                "TileTray",
                tab0.transform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                new Vector2(0f, 196f),
                new Color(0.05f, 0.08f, 0.13f, 0.98f));

            var trayDropZone = trayPanel.AddComponent<CipherTrayDropZone>();
            trayDropZone.Configure(controller);

            CreateTmpText("TrayHint", trayPanel.transform, font, "CIPHERS TRAY (14 TILES) — drag cipher tiles into slots; drag row panels above to rearrange", 18, TextAlignmentOptions.Left, new Vector2(18f, -12f), new Vector2(1100f, 28f), new Vector2(0f, 1f))
                .color = new Color(0.68f, 0.78f, 0.90f, 1f);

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
            GameObject tab1 = BuildCompassTab(window.transform, font, realityManager, database);

            // Tab 2: Wiring Diagnostic
            GameObject tab2 = BuildWiringTab(window.transform, font, realityManager, database);

            // Tab 3: Indicators 1-6 Diagnostic
            GameObject tab3 = BuildIndicatorsTab(window.transform, font, realityManager, database);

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
                switchBtn,
                switchLbl,
                switchImg,
                resetBtn,
                closeBtn);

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

        private static Transform CreateDictionaryColumn(string name, Transform parent)
        {
            var colGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup));
            colGo.transform.SetParent(parent, false);
            colGo.GetComponent<Image>().color = new Color(0.09f, 0.13f, 0.20f, 0.95f);

            var vLayout = colGo.GetComponent<VerticalLayoutGroup>();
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
            CipherDatabase database)
        {
            var tab = CreateTabContentRoot("Tab_Compass", windowTransform);
            var bg = CreatePanel("CompassPanel", tab.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.13f, 0.20f, 0.95f));

            CreateTmpText("Header", bg.transform, font, "COMPASS DIAGNOSTIC (DIRECTIONS)", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(700f, 40f), new Vector2(0.5f, 1f));

            // Crosshair lines & central hub
            CreatePanel("AxisV", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(6f, 340f), new Color(0.32f, 0.42f, 0.58f, 1f));
            CreatePanel("AxisH", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(460f, 6f), new Color(0.32f, 0.42f, 0.58f, 1f));
            CreatePanel("Hub", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(36f, 36f), new Color(0.25f, 0.78f, 0.98f, 1f));

            // North highlight marker
            CreatePanel("NorthMarker", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(28f, 28f), new Color(0.25f, 0.78f, 0.98f, 1f));

            // Directional arrows
            CreateTmpText("ArrowUp", bg.transform, font, "↑", 40, TextAlignmentOptions.Center, new Vector2(0f, 96f), new Vector2(60f, 50f), new Vector2(0.5f, 0.5f));
            CreateTmpText("ArrowDown", bg.transform, font, "↓", 40, TextAlignmentOptions.Center, new Vector2(0f, -136f), new Vector2(60f, 50f), new Vector2(0.5f, 0.5f));
            CreateTmpText("ArrowLeft", bg.transform, font, "←", 40, TextAlignmentOptions.Center, new Vector2(-170f, -20f), new Vector2(60f, 50f), new Vector2(0.5f, 0.5f));
            CreateTmpText("ArrowRight", bg.transform, font, "→", 40, TextAlignmentOptions.Center, new Vector2(170f, -20f), new Vector2(60f, 50f), new Vector2(0.5f, 0.5f));

            // 4 Cipher labels (only active in their exclusive layer)
            CreateUiCipherBox("Box_Up", bg.transform, font, realityManager, database, "dir_up", new Vector2(0f, 224f));
            CreateUiCipherBox("Box_Down", bg.transform, font, realityManager, database, "dir_down", new Vector2(0f, -220f));
            CreateUiCipherBox("Box_Left", bg.transform, font, realityManager, database, "dir_left", new Vector2(-340f, -20f));
            CreateUiCipherBox("Box_Right", bg.transform, font, realityManager, database, "dir_right", new Vector2(340f, -20f));

            return tab;
        }

        private static GameObject BuildWiringTab(
            Transform windowTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database)
        {
            var tab = CreateTabContentRoot("Tab_Wiring", windowTransform);
            var bg = CreatePanel("WiringPanel", tab.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.13f, 0.20f, 0.95f));

            CreateTmpText("Header", bg.transform, font, "WIRING DIAGNOSTIC (CABLE COLORS)", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(760f, 40f), new Vector2(0.5f, 1f));

            string[] colorIds = { "col_yellow", "col_blue", "col_green", "col_red" };
            for (int i = 0; i < colorIds.Length; i++)
            {
                CipherEntry entry = database.GetById(colorIds[i]);
                float y = 160f - i * 124f;

                CreatePanel($"TermL_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, y), new Vector2(36f, 64f), new Color(0.75f, 0.80f, 0.88f, 1f));
                CreatePanel($"Cable_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-130f, y), new Vector2(620f, 34f), entry != null ? entry.SwatchColor : Color.white);
                CreatePanel($"TermR_{colorIds[i]}", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, y), new Vector2(36f, 64f), new Color(0.75f, 0.80f, 0.88f, 1f));

                CreateUiCipherBox($"Box_{colorIds[i]}", bg.transform, font, realityManager, database, colorIds[i], new Vector2(390f, y));
            }

            return tab;
        }

        private static GameObject BuildIndicatorsTab(
            Transform windowTransform,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database)
        {
            var tab = CreateTabContentRoot("Tab_Indicators", windowTransform);
            var bg = CreatePanel("IndicatorsPanel", tab.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.13f, 0.20f, 0.95f));

            CreateTmpText("Header", bg.transform, font, "CHARGE INDICATORS (NUMBERS 1–6)", 24, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(700f, 40f), new Vector2(0.5f, 1f));

            Color litColor = new Color(0.96f, 0.92f, 0.65f, 1f);
            Color dimColor = new Color(0.18f, 0.22f, 0.28f, 1f);

            for (int n = 1; n <= 6; n++)
            {
                float y = 205f - (n - 1) * 92f;
                string cipherId = $"num_{n}";

                for (int p = 0; p < 6; p++)
                {
                    bool lit = p < n;
                    float x = -390f + p * 84f;
                    CreatePanel(
                        $"Pip_{n}_{p + 1}",
                        bg.transform,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(x, y),
                        lit ? new Vector2(54f, 54f) : new Vector2(36f, 36f),
                        lit ? litColor : dimColor);
                }

                CreateUiCipherBox($"Box_{cipherId}", bg.transform, font, realityManager, database, cipherId, new Vector2(280f, y));
            }

            return tab;
        }

        private static void CreateUiCipherBox(
            string name,
            Transform parent,
            TMP_FontAsset font,
            RealityManager realityManager,
            CipherDatabase database,
            string cipherId,
            Vector2 anchoredPos)
        {
            var box = CreatePanel(
                name,
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                anchoredPos,
                new Vector2(220f, 70f),
                new Color(0.14f, 0.18f, 0.27f, 1f));

            var tmp = CreateTmpText("CipherText", box.transform, font, string.Empty, 28, TextAlignmentOptions.Center, Vector2.zero, new Vector2(204f, 60f), new Vector2(0.5f, 0.5f));
            var label = box.AddComponent<ProtoCipherLabel>();
            label.Configure(realityManager, database, cipherId, tmp, 28f, 40f);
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
