#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Proto.Editor
{
    public static class ProtoPipBoySpriteGenerator
    {
        public const string UiRoot = "Assets/Proto/UI";
        public const string SpritesDir = UiRoot + "/Sprites";
        public const string MaterialsDir = "Assets/Proto/Materials";
        public const string DataDir = "Assets/Proto/Data";
        public const string CrtShaderPath = "Assets/Proto/Shaders/PipBoyCrtOverlay.shader";
        public const string TerminalCrtMatPath = MaterialsDir + "/Mat_PipBoyCrtOverlay.mat";
        private const string LegacyHudCrtMatPath = MaterialsDir + "/Mat_PipBoyHudCrtOverlay.mat";
        public const string ThemeConfigPath = DataDir + "/ProtoUiThemeConfig.asset";

        private struct SpriteSpec
        {
            public string FileName;
            public Vector4 Border;
            public Func<Texture2D> Generator;
        }

        [MenuItem("Proto/Generate Pip-Boy UI Sprites")]
        public static void GenerateMenu()
        {
            EnsureThemeConfigAndAssets(true);
            Debug.Log("[ProtoPipBoySpriteGenerator] Pip-Boy UI sprites, CRT materials, and ProtoUiThemeConfig.asset generated.");
        }

        public static ProtoUiThemeConfig EnsureThemeConfigAndAssets(bool forceRegenerateSprites = false)
        {
            EnsureFolder("Assets", "Proto");
            EnsureFolder("Assets/Proto", "UI");
            EnsureFolder(UiRoot, "Sprites");
            EnsureFolder("Assets/Proto", "Materials");
            EnsureFolder("Assets/Proto", "Data");

            var specs = new List<SpriteSpec>
            {
                new SpriteSpec { FileName = "UI_PipPanel_Fill.png", Border = new Vector4(16, 16, 16, 16), Generator = GeneratePanelFill },
                new SpriteSpec { FileName = "UI_PipPanel_Frame_RU.png", Border = new Vector4(28, 28, 28, 28), Generator = GeneratePanelFrameRu },
                new SpriteSpec { FileName = "UI_PipPanel_Frame_CN.png", Border = new Vector4(28, 28, 28, 28), Generator = GeneratePanelFrameCn },
                new SpriteSpec { FileName = "UI_PipButton_Fill.png", Border = new Vector4(14, 14, 14, 14), Generator = GenerateButtonFill },
                new SpriteSpec { FileName = "UI_PipButton_Frame_RU.png", Border = new Vector4(14, 14, 14, 14), Generator = GenerateButtonFrameRu },
                new SpriteSpec { FileName = "UI_PipButton_Frame_CN.png", Border = new Vector4(14, 14, 14, 14), Generator = GenerateButtonFrameCn },
                new SpriteSpec { FileName = "UI_PipTab_Fill.png", Border = new Vector4(14, 14, 14, 14), Generator = GenerateTabFill },
                new SpriteSpec { FileName = "UI_PipTab_Frame.png", Border = new Vector4(14, 14, 14, 14), Generator = GenerateTabFrame },
                new SpriteSpec { FileName = "UI_PipSlot_Frame.png", Border = new Vector4(12, 12, 12, 12), Generator = GenerateSlotFrame },
                new SpriteSpec { FileName = "UI_PipTile_Plate.png", Border = new Vector4(12, 12, 12, 12), Generator = GenerateTilePlate },
                new SpriteSpec { FileName = "UI_PipDivider.png", Border = new Vector4(16, 0, 16, 0), Generator = GenerateDivider },
                new SpriteSpec { FileName = "UI_Compass_Dial.png", Border = Vector4.zero, Generator = GenerateCompassDial },
                new SpriteSpec { FileName = "UI_Cable_Segment.png", Border = new Vector4(16, 6, 16, 6), Generator = GenerateCableSegment },
                new SpriteSpec { FileName = "UI_Cable_Terminal.png", Border = Vector4.zero, Generator = GenerateCableTerminal },
                new SpriteSpec { FileName = "UI_Led_Pip_Lit.png", Border = Vector4.zero, Generator = GenerateLedPipLit },
                new SpriteSpec { FileName = "UI_Led_Pip_Dim.png", Border = Vector4.zero, Generator = GenerateLedPipDim },
                new SpriteSpec { FileName = "UI_Color_Swatch.png", Border = Vector4.zero, Generator = GenerateColorSwatch },
                new SpriteSpec { FileName = "UI_Signal_Bars.png", Border = Vector4.zero, Generator = GenerateSignalBars }
            };

            bool wroteAnySprite = false;
            foreach (SpriteSpec spec in specs)
            {
                string assetPath = $"{SpritesDir}/{spec.FileName}";
                bool existsOnDisk = File.Exists(assetPath);
                Sprite existingSprite = existsOnDisk && !forceRegenerateSprites ? LoadSpriteRobust(assetPath) : null;

                if (forceRegenerateSprites || !existsOnDisk || existingSprite == null)
                {
                    Texture2D tex = spec.Generator();
                    byte[] png = tex.EncodeToPNG();
                    UnityEngine.Object.DestroyImmediate(tex);
                    File.WriteAllBytes(assetPath, png);
                    wroteAnySprite = true;
                }
            }

            if (wroteAnySprite)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var loadedSprites = new Dictionary<string, Sprite>(specs.Count);
            foreach (SpriteSpec spec in specs)
            {
                string assetPath = $"{SpritesDir}/{spec.FileName}";
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null && (forceRegenerateSprites || importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != spec.Border))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spriteBorder = spec.Border;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }

                Sprite sprite = LoadSpriteRobust(assetPath);
                if (sprite == null)
                    Debug.LogError($"[ProtoPipBoySpriteGenerator] Failed to load Sprite at '{assetPath}'.");
                loadedSprites[spec.FileName] = sprite;
            }

            Material terminalCrtMat = EnsureCrtMaterial(TerminalCrtMatPath, 220f, 0.22f, 0.28f, 0.14f, 0.44f);
            if (AssetDatabase.LoadAssetAtPath<Material>(LegacyHudCrtMatPath) != null)
                AssetDatabase.DeleteAsset(LegacyHudCrtMatPath);

            ProtoUiThemeConfig cfg = AssetDatabase.LoadAssetAtPath<ProtoUiThemeConfig>(ThemeConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<ProtoUiThemeConfig>();
                AssetDatabase.CreateAsset(cfg, ThemeConfigPath);
            }

            cfg.Configure(
                loadedSprites["UI_PipPanel_Fill.png"],
                loadedSprites["UI_PipPanel_Frame_RU.png"],
                loadedSprites["UI_PipPanel_Frame_CN.png"],
                loadedSprites["UI_PipButton_Fill.png"],
                loadedSprites["UI_PipButton_Frame_RU.png"],
                loadedSprites["UI_PipButton_Frame_CN.png"],
                loadedSprites["UI_PipTab_Fill.png"],
                loadedSprites["UI_PipTab_Frame.png"],
                loadedSprites["UI_PipSlot_Frame.png"],
                loadedSprites["UI_PipTile_Plate.png"],
                loadedSprites["UI_PipDivider.png"],
                loadedSprites["UI_Compass_Dial.png"],
                loadedSprites["UI_Cable_Segment.png"],
                loadedSprites["UI_Cable_Terminal.png"],
                loadedSprites["UI_Led_Pip_Lit.png"],
                loadedSprites["UI_Led_Pip_Dim.png"],
                loadedSprites["UI_Color_Swatch.png"],
                loadedSprites["UI_Signal_Bars.png"],
                terminalCrtMat);

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            if (cfg.CompassDial == null || cfg.PanelFrameRu == null || cfg.TerminalCrtMaterial == null)
            {
                Debug.LogError($"[ProtoPipBoySpriteGenerator] Incomplete ProtoUiThemeConfig! CompassDial={cfg.CompassDial != null}, PanelFrameRu={cfg.PanelFrameRu != null}, TerminalCrt={cfg.TerminalCrtMaterial != null}");
            }

            return cfg;
        }

        private static Sprite LoadSpriteRobust(string assetPath)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite != null)
                return sprite;

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Sprite s)
                    return s;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite != null)
                return sprite;

            subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Sprite s)
                    return s;
            }

            return null;
        }

        private static Material EnsureCrtMaterial(
            string matPath,
            float scanlineDensity,
            float scanlineAlpha,
            float rollSpeed,
            float rollAlpha,
            float vignetteStrength)
        {
            Shader shader = Shader.Find("Proto/PipBoyCrtOverlay");
            if (shader == null)
                shader = AssetDatabase.LoadAssetAtPath<Shader>(CrtShaderPath);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", new Color(0.220f, 0.949f, 0.651f, 1f));
            mat.SetFloat("_ScanlineDensity", scanlineDensity);
            mat.SetFloat("_ScanlineAlpha", scanlineAlpha);
            mat.SetFloat("_RollSpeed", rollSpeed);
            mat.SetFloat("_RollAlpha", rollAlpha);
            mat.SetFloat("_VignetteStrength", vignetteStrength);
            mat.SetFloat("_GlitchIntensity", 0f);
            mat.SetFloat("_GlitchTime", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateBlankTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var clear = new Color32[w * h];
            tex.SetPixels32(clear);
            return tex;
        }

        private static void BlendPixel(Texture2D tex, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= tex.width || y >= tex.height || c.a <= 0f)
                return;

            Color dst = tex.GetPixel(x, y);
            float outA = c.a + dst.a * (1f - c.a);
            if (outA <= 0.0001f)
                return;

            Color outC = new Color(
                (c.r * c.a + dst.r * dst.a * (1f - c.a)) / outA,
                (c.g * c.a + dst.g * dst.a * (1f - c.a)) / outA,
                (c.b * c.a + dst.b * dst.a * (1f - c.a)) / outA,
                outA);
            tex.SetPixel(x, y, outC);
        }

        private static void FillRect(Texture2D tex, int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
            {
                for (int x = x0; x < x0 + w; x++)
                    BlendPixel(tex, x, y, c);
            }
        }

        private static bool InsideChamfer(int x, int y, int w, int h, int chamfer, int inset)
        {
            int lx = x - inset;
            int ly = y - inset;
            int rw = w - 1 - inset * 2;
            int rh = h - 1 - inset * 2;
            if (lx < 0 || ly < 0 || lx > rw || ly > rh)
                return false;

            if (lx + ly < chamfer) return false;
            if ((rw - lx) + ly < chamfer) return false;
            if (lx + (rh - ly) < chamfer) return false;
            if ((rw - lx) + (rh - ly) < chamfer) return false;
            return true;
        }

        private static Texture2D GeneratePanelFill()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            for (int y = 0; y < s; y++)
            {
                float grad = Mathf.Lerp(0.88f, 1.0f, (float)y / (s - 1));
                for (int x = 0; x < s; x++)
                {
                    if (InsideChamfer(x, y, s, s, 8, 2))
                        tex.SetPixel(x, y, new Color(grad, grad, grad, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GeneratePanelFrameRu()
        {
            const int s = 128;
            Texture2D tex = CreateBlankTex(s, s);
            Color borderCol = new Color(1f, 1f, 1f, 0.92f);
            Color bracketCol = new Color(1f, 1f, 1f, 1f);

            // Outer chamfered 2px border
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool outer = InsideChamfer(x, y, s, s, 10, 2);
                    bool inner = InsideChamfer(x, y, s, s, 9, 4);
                    if (outer && !inner)
                        tex.SetPixel(x, y, borderCol);
                }
            }

            // Heavy Soviet-industrial L-brackets at corners
            const int len = 22;
            const int th = 4;
            // Bottom-left
            FillRect(tex, 0, 0, len, th, bracketCol);
            FillRect(tex, 0, 0, th, len, bracketCol);
            // Bottom-right
            FillRect(tex, s - len, 0, len, th, bracketCol);
            FillRect(tex, s - th, 0, th, len, bracketCol);
            // Top-left
            FillRect(tex, 0, s - th, len, th, bracketCol);
            FillRect(tex, 0, s - len, th, len, bracketCol);
            // Top-right
            FillRect(tex, s - len, s - th, len, th, bracketCol);
            FillRect(tex, s - th, s - len, th, len, bracketCol);

            // Technical tick notches on edges
            FillRect(tex, s / 2 - 8, 0, 16, 3, borderCol);
            FillRect(tex, s / 2 - 8, s - 3, 16, 3, borderCol);

            tex.Apply();
            return tex;
        }

        private static Texture2D GeneratePanelFrameCn()
        {
            const int s = 128;
            Texture2D tex = CreateBlankTex(s, s);
            Color borderCol = new Color(1f, 1f, 1f, 0.88f);
            Color accentCol = new Color(1f, 1f, 1f, 1f);

            // Crisp rectangular double-stepped border
            FillRect(tex, 4, 4, s - 8, 2, borderCol);
            FillRect(tex, 4, s - 6, s - 8, 2, borderCol);
            FillRect(tex, 4, 4, 2, s - 8, borderCol);
            FillRect(tex, s - 6, 4, 2, s - 8, borderCol);

            // Chinese stepped lattice corner motifs (4 corners)
            DrawCnCorner(tex, 0, 0, 1, 1, accentCol);
            DrawCnCorner(tex, s - 1, 0, -1, 1, accentCol);
            DrawCnCorner(tex, 0, s - 1, 1, -1, accentCol);
            DrawCnCorner(tex, s - 1, s - 1, -1, -1, accentCol);

            tex.Apply();
            return tex;
        }

        private static void DrawCnCorner(Texture2D tex, int ox, int oy, int dx, int dy, Color c)
        {
            void PlotRect(int x0, int y0, int w, int h)
            {
                for (int iy = 0; iy < h; iy++)
                {
                    for (int ix = 0; ix < w; ix++)
                        BlendPixel(tex, ox + (x0 + ix) * dx, oy + (y0 + iy) * dy, c);
                }
            }

            // Outer L + inner stepped meander
            PlotRect(0, 0, 22, 3);
            PlotRect(0, 0, 3, 22);
            PlotRect(8, 8, 12, 2);
            PlotRect(8, 8, 2, 12);
            PlotRect(18, 3, 2, 7);
            PlotRect(3, 18, 7, 2);
        }

        private static Texture2D GenerateButtonFill()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            for (int y = 0; y < s; y++)
            {
                float t = (float)y / (s - 1);
                float shade = Mathf.Lerp(0.84f, 1.0f, t);
                if (y > s - 9) shade = Mathf.Min(1f, shade + 0.06f);
                for (int x = 0; x < s; x++)
                {
                    if (InsideChamfer(x, y, s, s, 6, 2))
                        tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateButtonFrameRu()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            Color c = Color.white;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (InsideChamfer(x, y, s, s, 6, 1) && !InsideChamfer(x, y, s, s, 5, 3))
                        tex.SetPixel(x, y, c);
                }
            }
            // Side bracket bars
            FillRect(tex, 0, 14, 3, s - 28, c);
            FillRect(tex, s - 3, 14, 3, s - 28, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateButtonFrameCn()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            Color c = Color.white;
            FillRect(tex, 2, 2, s - 4, 2, c);
            FillRect(tex, 2, s - 4, s - 4, 2, c);
            FillRect(tex, 2, 2, 2, s - 4, c);
            FillRect(tex, s - 4, 2, 2, s - 4, c);

            // Corner double accents
            FillRect(tex, 0, 0, 10, 3, c);
            FillRect(tex, 0, 0, 3, 10, c);
            FillRect(tex, s - 10, 0, 10, 3, c);
            FillRect(tex, s - 3, 0, 3, 10, c);
            FillRect(tex, 0, s - 3, 10, 3, c);
            FillRect(tex, 0, s - 10, 3, 10, c);
            FillRect(tex, s - 10, s - 3, 10, 3, c);
            FillRect(tex, s - 3, s - 10, 3, 10, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateTabFill()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            for (int y = 0; y < s; y++)
            {
                float shade = Mathf.Lerp(0.86f, 1.0f, (float)y / (s - 1));
                for (int x = 0; x < s; x++)
                {
                    int lx = x - 2;
                    int rw = s - 5;
                    int ly = y;
                    int rh = s - 3;
                    if (lx < 0 || lx > rw || ly > rh) continue;
                    if (lx + (rh - ly) < 7) continue;
                    if ((rw - lx) + (rh - ly) < 7) continue;
                    tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateTabFrame()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            Color c = Color.white;
            // Open-bottom Pip-Boy folder tab: thick top bar + sides
            FillRect(tex, 8, s - 4, s - 16, 3, c);
            FillRect(tex, 1, 0, 2, s - 9, c);
            FillRect(tex, s - 3, 0, 2, s - 9, c);
            // Diagonal top corners
            for (int i = 0; i < 8; i++)
            {
                FillRect(tex, 1 + i, s - 10 + i, 3, 2, c);
                FillRect(tex, s - 4 - i, s - 10 + i, 3, 2, c);
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateSlotFrame()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            Color c = new Color(1f, 1f, 1f, 0.95f);
            Color dash = new Color(1f, 1f, 1f, 0.45f);

            // Corner brackets
            const int b = 12;
            FillRect(tex, 1, 1, b, 2, c); FillRect(tex, 1, 1, 2, b, c);
            FillRect(tex, s - 1 - b, 1, b, 2, c); FillRect(tex, s - 3, 1, 2, b, c);
            FillRect(tex, 1, s - 3, b, 2, c); FillRect(tex, 1, s - 1 - b, 2, b, c);
            FillRect(tex, s - 1 - b, s - 3, b, 2, c); FillRect(tex, s - 3, s - 1 - b, 2, b, c);

            // Subtle dashed mid segments
            for (int x = 18; x < s - 18; x += 8)
            {
                FillRect(tex, x, 1, 4, 1, dash);
                FillRect(tex, x, s - 2, 4, 1, dash);
            }
            for (int y = 18; y < s - 18; y += 8)
            {
                FillRect(tex, 1, y, 1, 4, dash);
                FillRect(tex, s - 2, y, 1, 4, dash);
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateTilePlate()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            for (int y = 0; y < s; y++)
            {
                float t = (float)y / (s - 1);
                float shade = Mathf.Lerp(0.80f, 0.98f, t);
                for (int x = 0; x < s; x++)
                {
                    if (!InsideChamfer(x, y, s, s, 5, 1))
                        continue;

                    bool isRim = !InsideChamfer(x, y, s, s, 4, 3);
                    float v = isRim ? 1.0f : shade;
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateDivider()
        {
            const int w = 64;
            const int h = 8;
            Texture2D tex = CreateBlankTex(w, h);
            Color c = Color.white;
            FillRect(tex, 6, 3, w - 12, 2, c);
            // End caps
            FillRect(tex, 1, 2, 4, 4, c);
            FillRect(tex, w - 5, 2, 4, 4, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateCompassDial()
        {
            const int s = 512;
            Texture2D tex = CreateBlankTex(s, s);
            float cx = (s - 1) * 0.5f;
            float cy = (s - 1) * 0.5f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;

                    float alpha = 0f;

                    // Outer solid ring
                    alpha = Mathf.Max(alpha, RingMask(r, 232f, 3.2f) * 0.95f);
                    // Mid dashed ring
                    if (Mathf.Sin(angle * Mathf.Deg2Rad * 24f) > 0.1f)
                        alpha = Mathf.Max(alpha, RingMask(r, 178f, 2.2f) * 0.60f);
                    // Inner ring
                    alpha = Mathf.Max(alpha, RingMask(r, 98f, 2.2f) * 0.75f);
                    // Center hub ring
                    alpha = Mathf.Max(alpha, RingMask(r, 22f, 2.8f) * 0.95f);

                    // 24 radial ticks (every 15 deg)
                    float mod15 = Mathf.Abs(((angle + 7.5f) % 15f) - 7.5f);
                    float mod90 = Mathf.Abs(((angle + 45f) % 90f) - 45f);
                    bool isCardinal = mod90 < 1.1f;
                    if (isCardinal && r > 26f && r < 228f)
                        alpha = Mathf.Max(alpha, 0.55f);
                    else if (mod15 < 0.7f && r > 212f && r < 232f)
                        alpha = Mathf.Max(alpha, 0.85f);

                    // North chevron pointer (top, dy > 0, |dx| small)
                    if (dy > 184f && dy < 226f)
                    {
                        float halfW = (226f - dy) * 0.55f;
                        if (Mathf.Abs(dx) < halfW)
                            alpha = Mathf.Max(alpha, 0.98f);
                    }

                    if (alpha > 0.01f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }

            tex.Apply();
            return tex;
        }

        private static float RingMask(float r, float targetR, float halfWidth)
        {
            float d = Mathf.Abs(r - targetR);
            return Mathf.Clamp01(1f - Mathf.Max(0f, d - halfWidth * 0.4f) / halfWidth);
        }

        private static Texture2D GenerateCableSegment()
        {
            const int w = 128;
            const int h = 32;
            Texture2D tex = CreateBlankTex(w, h);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float cyl = Mathf.Sin(ny * Mathf.PI);
                float highlight = Mathf.Exp(-Mathf.Pow(ny - 0.68f, 2f) * 28f) * 0.28f;
                float edgeMask = (y < 2 || y >= h - 2) ? 0f : 1f;

                for (int x = 0; x < w; x++)
                {
                    if (edgeMask <= 0f)
                        continue;

                    float braid = 0.88f + 0.12f * Mathf.Sin((x + y * 1.4f) * 0.45f);
                    float v = Mathf.Clamp01((0.42f + 0.48f * cyl + highlight) * braid);
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateCableTerminal()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            Color body = new Color(0.75f, 0.75f, 0.75f, 1f);
            Color rim = new Color(1f, 1f, 1f, 1f);
            Color socket = new Color(0.28f, 0.28f, 0.28f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (!InsideChamfer(x, y, s, s, 8, 2))
                        continue;

                    bool isRim = !InsideChamfer(x, y, s, s, 7, 5);
                    tex.SetPixel(x, y, isRim ? rim : body);
                }
            }

            // Center socket recess
            FillRect(tex, 18, 18, 28, 28, socket);
            FillRect(tex, 24, 24, 16, 16, rim);

            // 4 corner rivets
            FillRect(tex, 9, 9, 5, 5, rim);
            FillRect(tex, s - 14, 9, 5, 5, rim);
            FillRect(tex, 9, s - 14, 5, 5, rim);
            FillRect(tex, s - 14, s - 14, 5, 5, rim);

            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateLedPipLit()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            float c = (s - 1) * 0.5f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d > 29f)
                        continue;

                    float bloom = Mathf.Clamp01(1f - (d - 16f) / 13f);
                    float core = d < 14f ? 1f : 0f;
                    float ring = RingMask(d, 20f, 2.2f);
                    float alpha = Mathf.Max(core, Mathf.Max(ring * 0.95f, bloom * 0.55f));
                    float lum = d < 10f ? 1f : 0.88f;
                    tex.SetPixel(x, y, new Color(lum, lum, lum, Mathf.Clamp01(alpha)));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateLedPipDim()
        {
            const int s = 64;
            Texture2D tex = CreateBlankTex(s, s);
            float c = (s - 1) * 0.5f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d > 23f)
                        continue;

                    float ring = RingMask(d, 19f, 2.4f);
                    float inner = d < 16f ? 0.55f : 0f;
                    float alpha = Mathf.Max(ring * 0.9f, inner);
                    tex.SetPixel(x, y, new Color(0.85f, 0.85f, 0.85f, alpha));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateColorSwatch()
        {
            const int s = 32;
            Texture2D tex = CreateBlankTex(s, s);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (InsideChamfer(x, y, s, s, 6, 1))
                        tex.SetPixel(x, y, Color.white);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateSignalBars()
        {
            const int w = 64;
            const int h = 32;
            Texture2D tex = CreateBlankTex(w, h);
            Color barCol = Color.white;

            int[] heights = { 6, 11, 16, 21, 26 };
            for (int i = 0; i < heights.Length; i++)
            {
                int bx = 6 + i * 10;
                int bh = heights[i];
                FillRect(tex, bx, 3, 6, bh, barCol);
            }

            // Diagonal slash indicating Connection Lost
            for (int x = 8; x < 56; x++)
            {
                int y = Mathf.RoundToInt(Mathf.Lerp(27f, 4f, (x - 8f) / 48f));
                FillRect(tex, x, y - 1, 2, 3, new Color(1f, 1f, 1f, 0.95f));
            }

            tex.Apply();
            return tex;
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
