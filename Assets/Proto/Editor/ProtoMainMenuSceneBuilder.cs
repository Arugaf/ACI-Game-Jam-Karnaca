#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Proto.Editor
{
    public static class ProtoMainMenuSceneBuilder
    {
        public const string MainMenuScenePath = "Assets/Scenes/Proto_MainMenu.unity";
        public const string GreyboxScenePath = "Assets/Scenes/Proto_Greybox.unity";

        private const string SkyboxShaderPath = "Assets/Proto/Shaders/SpaceSkybox.shader";
        private const string SkyboxMaterialPath = "Assets/Proto/Materials/Mat_SpaceSkybox.mat";
        private const string AudioConfigPath = "Assets/Proto/Data/ProtoAudioConfig.asset";
        private const string RussianTrackPath = "Assets/Sounds/RUSSIAN SPACE BLUES HP.wav";
        private const string ChineseTrackPath = "Assets/Sounds/CHINA SPACE BLUES HP.wav";
        private const string BaseFontAssetPath = "Assets/Proto/Fonts/ProtoBase_SDF.asset";

        [MenuItem("Proto/Rebuild Main Menu Scene")]
        public static void RebuildMainMenuScene()
        {
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Proto");
            EnsureFolder("Assets/Proto", "Data");
            EnsureFolder("Assets/Proto", "Materials");

            Material spaceSkybox = EnsureSpaceSkyboxMaterial();
            ProtoAudioConfig audioConfig = EnsureAudioConfigAsset();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Render settings: space skybox & deep space ambient
            RenderSettings.skybox = spaceSkybox;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.42f, 0.50f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0.8f, -6.5f);
            camGo.transform.rotation = Quaternion.Euler(4f, 8f, 0f);

            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var cameraRig = camGo.AddComponent<ProtoMenuCameraRig>();

            // Lighting
            BuildMenuLighting();

            // 3D Space Satellite Diorama
            BuildSpaceDiorama(cameraRig);

            // Persistent Music Manager (must be root GameObject for DontDestroyOnLoad)
            var musicGo = new GameObject("ProtoMusicManager");
            var musicMgr = musicGo.AddComponent<ProtoMusicManager>();
            musicMgr.Configure(audioConfig);

            // EventSystem
            EnsureEventSystem();

            // UI Canvas
            ProtoUiThemeConfig themeConfig = ProtoPipBoySpriteGenerator.EnsureThemeConfigAndAssets();
            TMP_FontAsset baseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BaseFontAssetPath);
            if (baseFont == null)
            {
                Debug.LogWarning($"[ProtoMainMenuSceneBuilder] Base font not found at '{BaseFontAssetPath}'. Run 'Proto/Rebuild Greybox Scene (M4)' first for Cyrillic TMP font.");
            }
            BuildMenuCanvas(baseFont, themeConfig);

            // Build settings: MainMenu at index 0, Proto_Greybox at index 1
            UpdateBuildSettingsOrder();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ProtoMainMenuSceneBuilder] Main Menu scene built and saved at '{MainMenuScenePath}'.");
        }

        public static Material EnsureSpaceSkyboxMaterial()
        {
            EnsureFolder("Assets", "Proto");
            EnsureFolder("Assets/Proto", "Materials");

            Shader shader = Shader.Find("Proto/SpaceSkybox");
            if (shader == null)
                shader = AssetDatabase.LoadAssetAtPath<Shader>(SkyboxShaderPath);

            if (shader == null)
            {
                Debug.LogError($"[ProtoMainMenuSceneBuilder] SpaceSkybox shader not found at '{SkyboxShaderPath}'.");
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SkyboxMaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_DeepSpaceColor", new Color(0.014f, 0.020f, 0.045f, 1f));
            mat.SetColor("_NebulaColorA", new Color(0.06f, 0.15f, 0.34f, 1f));
            mat.SetColor("_NebulaColorB", new Color(0.22f, 0.07f, 0.18f, 1f));
            mat.SetFloat("_NebulaIntensity", 0.55f);
            mat.SetFloat("_StarDensity", 85f);
            mat.SetFloat("_StarBrightness", 1.65f);
            mat.SetFloat("_RotationSpeed", 0.008f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static ProtoAudioConfig EnsureAudioConfigAsset()
        {
            EnsureFolder("Assets", "Proto");
            EnsureFolder("Assets/Proto", "Data");

            ProtoAudioConfig cfg = AssetDatabase.LoadAssetAtPath<ProtoAudioConfig>(AudioConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<ProtoAudioConfig>();
                AssetDatabase.CreateAsset(cfg, AudioConfigPath);
            }

            AudioClip ruClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RussianTrackPath);
            AudioClip cnClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ChineseTrackPath);

            if (ruClip == null)
                Debug.LogWarning($"[ProtoMainMenuSceneBuilder] Russian track not found at '{RussianTrackPath}'.");
            if (cnClip == null)
                Debug.LogWarning($"[ProtoMainMenuSceneBuilder] Chinese track not found at '{ChineseTrackPath}'.");

            cfg.Configure(ruClip, cnClip, 0.45f, 0.6f, "Proto_Greybox");
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void BuildMenuLighting()
        {
            var ruRimGo = new GameObject("RimLight_RU");
            ruRimGo.transform.position = new Vector3(-1.5f, 2.4f, -1.2f);
            var ruRim = ruRimGo.AddComponent<Light>();
            ruRim.type = LightType.Point;
            ruRim.color = new Color(0.22f, 0.55f, 1f, 1f);
            ruRim.intensity = 3.5f;
            ruRim.range = 14f;

            var cnRimGo = new GameObject("RimLight_CN");
            cnRimGo.transform.position = new Vector3(5.2f, -1.2f, 3.2f);
            var cnRim = cnRimGo.AddComponent<Light>();
            cnRim.type = LightType.Point;
            cnRim.color = new Color(1f, 0.35f, 0.20f, 1f);
            cnRim.intensity = 3.0f;
            cnRim.range = 14f;
        }

        private static void BuildSpaceDiorama(ProtoMenuCameraRig cameraRig)
        {
            var dioramaRoot = new GameObject("MenuSpaceDiorama");
            dioramaRoot.transform.position = new Vector3(2.0f, 0.2f, 1.5f);

            var crossedRoot = new GameObject("CrossedStationsRoot");
            crossedRoot.transform.SetParent(dioramaRoot.transform, false);

            const float targetStationSize = 3.5f;

            var russianParts = new (string fbxPath, string matPath)[]
            {
                ("Assets/3d/Russia/Big.fbx", "Assets/3d/Russia/Materials/Big.mat"),
                ("Assets/3d/Russia/Small.fbx", "Assets/3d/Russia/Materials/Small.mat"),
                ("Assets/3d/Russia/Lsolar.fbx", "Assets/3d/Russia/Materials/Lsolar.mat"),
                ("Assets/3d/Russia/Rsolar.fbx", "Assets/3d/Russia/Materials/Rsolar.mat"),
                ("Assets/3d/Russia/Antena.fbx", "Assets/3d/Russia/Materials/Antena.mat")
            };

            var chineseParts = new (string fbxPath, string matPath)[]
            {
                ("Assets/3d/China/BigChina.fbx", "Assets/3d/China/Materials/BigChina.mat"),
                ("Assets/3d/China/ChinaSmall.fbx", "Assets/3d/China/Materials/ChinaSmall.mat"),
                ("Assets/3d/China/SolarLChina.fbx", "Assets/3d/China/Materials/SolarLChina.mat"),
                ("Assets/3d/China/SolarRChina.fbx", "Assets/3d/China/Materials/SolarRChina.mat"),
                ("Assets/3d/China/Antena.fbx", "Assets/3d/China/Materials/Antena.mat")
            };

            GameObject russianStation = BuildStationFromParts("RussianStation", crossedRoot.transform, russianParts, targetStationSize);
            GameObject chineseStation = BuildStationFromParts("ChineseStation", crossedRoot.transform, chineseParts, targetStationSize);

            russianStation.transform.localRotation = Quaternion.Euler(10f, -18f, 32f);
            chineseStation.transform.localRotation = Quaternion.Euler(-10f, 18f, -32f);

            // Compute rotated bounds at origin to guarantee non-overlapping Z depth separation
            Bounds ruBounds = CalculateWorldBounds(russianStation);
            Bounds cnBounds = CalculateWorldBounds(chineseStation);
            float requiredHalfZ = (ruBounds.extents.z + cnBounds.extents.z) * 0.5f + 0.15f;
            float depthOffsetZ = Mathf.Max(0.55f, requiredHalfZ);

            russianStation.transform.localPosition = new Vector3(-0.15f, 0.05f, -depthOffsetZ);
            chineseStation.transform.localPosition = new Vector3(0.15f, -0.05f, depthOffsetZ);

            cameraRig.Configure(
                new Transform[] { crossedRoot.transform },
                new Vector3[] { new Vector3(1.2f, 4.5f, 0.6f) });
        }

        private static GameObject BuildStationFromParts(
            string stationName,
            Transform parent,
            (string fbxPath, string matPath)[] parts,
            float targetMaxSize)
        {
            var stationRoot = new GameObject(stationName);
            stationRoot.transform.SetParent(parent, false);

            var modelContainer = new GameObject("Models");
            modelContainer.transform.SetParent(stationRoot.transform, false);

            foreach ((string fbxPath, string matPath) in parts)
            {
                GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxPrefab == null)
                {
                    Debug.LogWarning($"[ProtoMainMenuSceneBuilder] FBX not found at '{fbxPath}'.");
                    continue;
                }

                GameObject partGo = Object.Instantiate(fbxPrefab, modelContainer.transform);
                partGo.name = fbxPrefab.name;

                foreach (Collider col in partGo.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(col);
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    Debug.LogWarning($"[ProtoMainMenuSceneBuilder] Material not found at '{matPath}'.");
                    continue;
                }

                foreach (MeshRenderer mr in partGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int slotCount = mr.sharedMaterials != null ? mr.sharedMaterials.Length : 1;
                    if (slotCount <= 1)
                    {
                        mr.sharedMaterial = mat;
                    }
                    else
                    {
                        var mats = new Material[slotCount];
                        for (int i = 0; i < slotCount; i++)
                            mats[i] = mat;
                        mr.sharedMaterials = mats;
                    }
                }
            }

            Bounds combinedBounds = CalculateWorldBounds(modelContainer);
            float maxDim = Mathf.Max(combinedBounds.size.x, Mathf.Max(combinedBounds.size.y, combinedBounds.size.z));
            if (maxDim > 0.0001f)
            {
                float scaleFactor = targetMaxSize / maxDim;
                Vector3 localCenter = stationRoot.transform.InverseTransformPoint(combinedBounds.center);
                modelContainer.transform.localScale = Vector3.one * scaleFactor;
                modelContainer.transform.localPosition = -localCenter * scaleFactor;
            }

            return stationRoot;
        }

        private static Bounds CalculateWorldBounds(GameObject root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.zero);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return bounds;
        }

        private static void BuildMenuCanvas(TMP_FontAsset baseFont, ProtoUiThemeConfig theme)
        {
            var canvasGo = new GameObject("MainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var themeTargets = new List<ProtoUiThemeTarget>();
            ProtoUiThemePalette ruPalette = theme != null ? theme.RussianPalette : ProtoUiThemeConfig.CreateDefaultRussianPalette();

            // Left-aligned Pip-Boy CRT terminal menu card
            var cardGo = CreatePanel(
                "MenuCard",
                canvasGo.transform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(110f, 0f),
                new Vector2(560f, 650f),
                ruPalette.windowFill);

            var cardImg = cardGo.GetComponent<Image>();
            if (theme != null && theme.PanelFill != null)
            {
                cardImg.sprite = theme.PanelFill;
                cardImg.type = Image.Type.Sliced;
            }
            AddThemeTarget(themeTargets, cardGo, ProtoUiThemeRole.WindowFill, cardImg);

            // Pip-Boy bezel frame overlay
            if (theme != null && theme.PanelFrameRu != null)
            {
                var frameGo = CreatePanel(
                    "Frame",
                    cardGo.transform,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    Vector2.zero,
                    ruPalette.panelFrame);
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = theme.PanelFrameRu;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = false;
                AddThemeTarget(themeTargets, frameGo, ProtoUiThemeRole.PanelFrame, frameImg, null, theme.PanelFrameRu, theme.PanelFrameCn);
            }

            // Top accent bar
            var accentGo = CreatePanel(
                "AccentBar",
                cardGo.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -6f),
                new Vector2(-24f, 4f),
                ruPalette.accentBar);
            var accentImg = accentGo.GetComponent<Image>();
            accentImg.raycastTarget = false;
            AddThemeTarget(themeTargets, accentGo, ProtoUiThemeRole.AccentBar, accentImg);

            // Signal-lost bars icon in top-right corner
            if (theme != null && theme.SignalBars != null)
            {
                var sigGo = CreatePanel(
                    "SignalLostIcon",
                    cardGo.transform,
                    new Vector2(1f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(-36f, -34f),
                    new Vector2(54f, 27f),
                    ruPalette.textAccent);
                var sigImg = sigGo.GetComponent<Image>();
                sigImg.sprite = theme.SignalBars;
                sigImg.type = Image.Type.Simple;
                sigImg.raycastTarget = false;
                AddThemeTarget(themeTargets, sigGo, ProtoUiThemeRole.TextAccent, sigImg);
            }

            // Tagline
            TextMeshProUGUI tagTmp = CreateTmpText(
                "Tagline",
                cardGo.transform,
                baseFont,
                "[RU] ↔ [CN]  //  ORBITAL RELAY",
                18f,
                TextAlignmentOptions.Left,
                new Vector2(44f, -38f),
                new Vector2(410f, 30f),
                new Vector2(0f, 1f));
            tagTmp.color = ruPalette.textAccent;
            AddThemeTarget(themeTargets, tagTmp.gameObject, ProtoUiThemeRole.TextAccent, null, tagTmp);

            // Title
            TextMeshProUGUI titleTmp = CreateTmpText(
                "Title",
                cardGo.transform,
                baseFont,
                "CONNECTION\nLOST",
                56f,
                TextAlignmentOptions.Left,
                new Vector2(44f, -80f),
                new Vector2(472f, 134f),
                new Vector2(0f, 1f));
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.color = ruPalette.textPrimary;
            AddThemeTarget(themeTargets, titleTmp.gameObject, ProtoUiThemeRole.TextPrimary, null, titleTmp);

            // Subtitle
            TextMeshProUGUI subtitleTmp = CreateTmpText(
                "Subtitle",
                cardGo.transform,
                baseFont,
                "ZERO-G SATELLITE DIAGNOSTICS",
                20f,
                TextAlignmentOptions.Left,
                new Vector2(44f, -222f),
                new Vector2(472f, 32f),
                new Vector2(0f, 1f));
            subtitleTmp.color = ruPalette.textSecondary;
            AddThemeTarget(themeTargets, subtitleTmp.gameObject, ProtoUiThemeRole.TextSecondary, null, subtitleTmp);

            // Divider rule
            var divGo = CreatePanel(
                "HeaderDivider",
                cardGo.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -264f),
                new Vector2(-88f, 8f),
                ruPalette.divider);
            var divImg = divGo.GetComponent<Image>();
            if (theme != null && theme.Divider != null)
            {
                divImg.sprite = theme.Divider;
                divImg.type = Image.Type.Sliced;
            }
            divImg.raycastTarget = false;
            AddThemeTarget(themeTargets, divGo, ProtoUiThemeRole.Divider, divImg);

            // 3 Pip-Boy Menu Buttons
            Button playBtn = CreateMenuButton(
                "PlayButton",
                cardGo.transform,
                baseFont,
                theme,
                themeTargets,
                "START MISSION",
                new Vector2(44f, -296f),
                new Vector2(472f, 76f),
                ruPalette.buttonFill,
                ruPalette.buttonFrame,
                ruPalette.textPrimary,
                false,
                out _,
                out _);

            Button musicBtn = CreateMenuButton(
                "MusicToggleButton",
                cardGo.transform,
                baseFont,
                theme,
                themeTargets,
                "MUSIC: ON",
                new Vector2(44f, -392f),
                new Vector2(472f, 70f),
                ruPalette.buttonFill,
                ruPalette.buttonFrame,
                ruPalette.textPrimary,
                false,
                out Image musicImg,
                out TextMeshProUGUI musicLbl);

            Button exitBtn = CreateMenuButton(
                "ExitButton",
                cardGo.transform,
                baseFont,
                theme,
                themeTargets,
                "EXIT",
                new Vector2(44f, -482f),
                new Vector2(472f, 70f),
                ruPalette.dangerFill,
                ruPalette.dangerFrame,
                ruPalette.textPrimary,
                true,
                out _,
                out _);

            // Footer telemetry line
            TextMeshProUGUI footerTmp = CreateTmpText(
                "FooterTelemetry",
                cardGo.transform,
                baseFont,
                "SIGNAL: LOST  //  PIP-OS v2.4",
                16f,
                TextAlignmentOptions.Left,
                new Vector2(44f, -582f),
                new Vector2(472f, 26f),
                new Vector2(0f, 1f));
            footerTmp.color = ruPalette.textSecondary;
            AddThemeTarget(themeTargets, footerTmp.gameObject, ProtoUiThemeRole.TextSecondary, null, footerTmp);

            // CRT scanline & glitch overlay on top of MenuCard
            ProtoPipBoyGlitchOverlay glitchOverlay = null;
            if (theme != null && theme.TerminalCrtMaterial != null)
            {
                var crtGo = CreatePanel(
                    "PipBoyCrtOverlay",
                    cardGo.transform,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    Vector2.zero,
                    ruPalette.crtTint);
                var crtImg = crtGo.GetComponent<Image>();
                crtImg.material = theme.TerminalCrtMaterial;
                crtImg.raycastTarget = false;
                glitchOverlay = crtGo.AddComponent<ProtoPipBoyGlitchOverlay>();
            }

            var themeCtrl = canvasGo.AddComponent<ProtoUiThemeController>();
            themeCtrl.Configure(
                null,
                theme,
                themeTargets,
                glitchOverlay != null ? new[] { glitchOverlay } : null);
            themeCtrl.ApplyReality(RealityType.A, false);

            var controller = canvasGo.AddComponent<ProtoMainMenuController>();
            controller.Configure("Proto_Greybox", playBtn, musicBtn, musicImg, musicLbl, exitBtn, glitchOverlay, themeCtrl);
        }

        private static Button CreateMenuButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            ProtoUiThemeConfig theme,
            List<ProtoUiThemeTarget> themeTargets,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            Color normalColor,
            Color frameColor,
            Color textColor,
            bool isDanger,
            out Image image,
            out TextMeshProUGUI labelTmp)
        {
            GameObject go = CreatePanel(
                name,
                parent,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                anchoredPos,
                size,
                normalColor);

            image = go.GetComponent<Image>();
            if (theme != null && theme.ButtonFill != null)
            {
                image.sprite = theme.ButtonFill;
                image.type = Image.Type.Sliced;
            }
            AddThemeTarget(themeTargets, go, isDanger ? ProtoUiThemeRole.DangerFill : ProtoUiThemeRole.ButtonFill, image);

            if (theme != null && theme.ButtonFrameRu != null)
            {
                var frameGo = CreatePanel(
                    "Frame",
                    go.transform,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    Vector2.zero,
                    frameColor);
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

            labelTmp = CreateTmpText(
                "Label",
                go.transform,
                font,
                label,
                26f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                size,
                new Vector2(0.5f, 0.5f));
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = textColor;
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

        private static void UpdateBuildSettingsOrder()
        {
            var remaining = new List<EditorBuildSettingsScene>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path != MainMenuScenePath && s.path != GreyboxScenePath)
                {
                    remaining.Add(s);
                }
            }

            var ordered = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(GreyboxScenePath, true)
            };
            ordered.AddRange(remaining);

            EditorBuildSettings.scenes = ordered.ToArray();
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
