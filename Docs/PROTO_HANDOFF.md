# Handoff: Connection Lost — Прототип («Один космос — две истории»)

## 1. Окружение, сцены и правила
- **Git-ветка:** `v0.4-beta` (head `da5df2e`).
- **Build Settings:** `0` — `Assets/Scenes/Proto_MainMenu.unity` (главное меню), `1` — `Assets/Scenes/Proto_Greybox.unity` (игровой уровень), `2` — `Assets/Scenes/MainScene.unity`.
- **Стек:** Unity `6000.6.4f1`, URP `17.6.0` (`Universal Render Pipeline/Lit`), новый `UnityEngine.InputSystem` (`1.20.0`, mouse-only), `com.unity.ugui 2.6.0` (TMP).
- **Ограничения (`GEMINI.md`):** запрещены ручные правки `.meta` и `.unity`/`.prefab` YAML; весь код и ассеты прототипа изолированы в `Assets/Proto/` и сценах `Proto_MainMenu.unity` / `Proto_Greybox.unity` (не ломать `MainScene.unity`). Для пересборки сцен использовать Editor-генераторы (`Proto > ...`) или `unity-mcp`.

## 2. Текущее состояние систем и дизайна
- **Название и язык UI:** игра называется **Connection Lost**. Весь интерфейс (меню, HUD, терминал, мини-игры, кнопки, подсказки) — на **английском** (`[RU]` ↔ `[CN]`); русский и китайский используются **только в шифрах** (7 RU: `ЛУНА`, `ВОДА`, `ОГОНЬ`, `ЛЕС`, `РЕКА`, `ДОЖДЬ`, `ЗВЕЗДА`; 7 CN: `日`, `山`, `风`, `石`, `鸟`, `云`, `雪`).
- **Pip-Boy CRT UI и динамическая тема `[RU]` ↔ `[CN]`:**
  - Шейдер `Proto/PipBoyCrtOverlay` + единый материал `Assets/Proto/Materials/Mat_PipBoyCrtOverlay.mat` на полноэкранном `HudCrtOverlay` (поверх камеры/HUD в `Proto_Greybox.unity`) и `PipBoyCrtOverlay` в `Proto_MainMenu.unity` добавляют CRT-сканлайны (`0.22`), полосу развёртки (`0.14`), виньетку (`0.44`) и глитч-вспышки (`ProtoPipBoyGlitchOverlay`) при открытии словаря (`0.26s / 0.90`), переключении вкладок (`0.24s / 0.95`), смене слоя (`0.30s / 0.80`) и переключении музыки в меню (`0.16s / 0.55`). Отдельный `Mat_PipBoyHudCrtOverlay.mat` и дублирующий `TerminalCrtOverlay` удалены.
  - `ProtoUiThemeController` + `ProtoUiThemeTarget` переключают тему всего UI при смене слоя: `[RU]` — холодный изумрудно-бирюзовый фосфор (`#38F2A6`) и индустриальные скошенные рамки (`OS: RU-ORBITAL [RU]`); `[CN]` — янтарно-золотой/красный фосфор (`#FFB338`) и ступенчатые геометрические рамки (`OS: CN-TIANGONG [CN]`). Цвета кабелей и цветных плашек в головоломках не изменяются темой.
  - Плоские UI-примитивы заменены на 18 процедурных 9-slice/векторных спрайтов в `Assets/Proto/UI/Sprites/` (загрузка через `LoadSpriteRobust` в `ProtoPipBoySpriteGenerator.cs`; в `ProtoMainMenuSceneBuilder.cs` конфиг темы грузится после `NewScene`, чтобы `Frame` и `PipBoyCrtOverlay` не сбрасывались).
- **Главное меню (`Proto_MainMenu.unity`):** 3D-диорама из 2 скрещённых станций (`RussianStation` и `ChineseStation` под `CrossedStationsRoot`, без солнца и `MenuReflectionProbe`, с мягкими `RimLight_RU`/`RimLight_CN` и `Flat` ambient), карточка `CONNECTION LOST` с кнопками `START MISSION`, `MUSIC: ON/OFF`, `EXIT` и сквозным `ProtoMusicManager` (`DontDestroyOnLoad`).
- **Игровой уровень (`Proto_Greybox.unity`, открытый космос):**
  - **Свет и материалы:** убраны солнце (`Directional Light`), `SpaceReflectionProbe` и `ProtoCamWorkLight`; на материалах спутника (`ProtoSatelliteMaterialTuner.cs`) и процедурных URP Lit материалах отключены блики и отражения (`_SPECULARHIGHLIGHTS_OFF`, `_ENVIRONMENTREFLECTIONS_OFF`, `Metallic 0.08–0.12`, `Smoothness 0.08–0.14`), поднят ровный `Flat` ambient + мягкие `ProtoFillLight`/`ProtoRimLight`.
  - **Слои `[RU]` ↔ `[CN]`:** `RealityManager` + `ProtoCameraShutterTransition` (эффект затвора при клике по нижним угловым кнопкам или прокрутке колеса мыши, когда объект не удерживается).
  - **3D-модели и сокеты:** на 4 деталях (`Part_01_Sequence`–`Part_04_Flasks`) через `ProtoLayerVisual` переключаются ветки `Visual_RU` (FBX/материалы из `Assets/3d/Russia/`) и `Visual_CN` (`Assets/3d/China/`). Строгая типизация сокетов (`WingL ↔ CoreWingL`, `WingR ↔ CoreWingR`, `Antenna ↔ CoreAntenna`), 2-этапная пульсирующая подсветка совместимых сокетов (`ProtoSocketHighlighter`) и запрет стыковки непочиненных деталей (`Error.wav`).
  - **Управление и физика:** ЛКМ — перетаскивание (+ колесо глубины), ПКМ — вращение вокруг геометрического центра группы (+ колесо), СКМ — обзор камеры, `Alt + ЛКМ` — стыковка, `Ctrl + ЛКМ` — отрыв с вибрацией и одиночной подсветкой детали, `2×ЛКМ` — центрирование перед камерой (открывает `PartActionBar` только для отсоединённой детали; повторный `2×ЛКМ` отбрасывает непочиненную деталь импульсом). Упругая сфера вокруг игрока (`ZeroGravityObject.usePlayerSphereBounds`), после починки автономный дрейф блокируется (`SetMotionLocked(true)`).
  - **HUD и терминал робота (`DictionaryOverlay`, 4 вкладки):** служебная полоса `CJKVerificationStrip` убрана с HUD; вкладки: `Dictionary` (3 колонки `5+5+4`, свободный drag-and-drop 14 плиток и перестановка строк `DictionaryRowDragUI`), `Compass` (заголовок `DIRECTIONS`, белые стрелки убраны, `CompassDial` `380×380` на `y = -12`, `ВОДА` опущена на `y = -248`), `Wiring`, `Indicators` (активные шифры слоя через `ProtoCipherLabel`).
  - **4 диегетические 3D-мини-игры на деталях:** в шапке `MiniGameHostUI` убраны кнопка `Explain` и `ExplainBanner`; в `MiniGameBase` добавлен сброс `rend.SetPropertyBlock(null, 0)` (фикс конфликта с `ObjectHighlight`) и `RaycastClosestInMap` на базе `Physics.RaycastNonAlloc`.
    - `MiniGame1Sequence`: 25 3D-кнопок с `enableAutoSizing` (`1.2–6.8`, `Bold`, `NoWrap`) для чётких CJK/RU символов, `keyPressedZ = 0.012f` и зелёная эмиссия `Mat_BtnConfirmed`.
    - `MiniGame2Directions`: выдвинутая панель `Directions3D`, крупный шрифт стрелок (`5.5f`, `Bold`), исправленный цвет центрального индикатора и клики по стрелкам.
    - `MiniGame3Discs`: восстановлены цвета меток на кольцах (`Notch_0/1/2`) и клики по кольцам.
    - `MiniGame4Flasks`: чёрный жирный шрифт уровня (`0 / 6`) и подсказок на слое `[RU]` в формате `1:  ОГОНЬ  |  РЕКА` (источники: `MiniGameConfig.asset` + `CipherDatabase.asset`), крупный знак `−` (`5.5f`).
  - **Скайбокс и звук:** `Proto/SpaceSkybox` (`Mat_SpaceSkybox.mat`), `ProtoMusicManager` (кроссфейд `RUSSIAN SPACE BLUES HP.wav` ↔ `CHINA SPACE BLUES HP.wav`), SFX (`EventAudioPlayer`, `CollisionAudioTrigger`).

## 3. Карта ключевых файлов и Editor-генераторов
- **Данные и шрифты:** `Assets/Proto/Scripts/Data/` (`CipherDatabase`, `MiniGameConfig`, `ProtoAudioConfig`, `ProtoUiThemeConfig` + `.asset`), `Assets/Proto/Fonts/` (`ProtoBase_SDF.asset` + `ProtoCJK_Fallback_SDF.asset` с `月日山水火木风石鸟川云雨雪星`).
- **UI и тема:** `Assets/Proto/Shaders/PipBoyCrtOverlay.shader`, `Assets/Proto/Materials/Mat_PipBoyCrtOverlay.mat`, `Assets/Proto/Scripts/UI/` (`ProtoUiThemeController`, `ProtoUiThemeTarget`, `ProtoPipBoyGlitchOverlay`), `Assets/Proto/Scripts/Menu/` (`ProtoMainMenuController`, `ProtoMenuCameraRig`), `Assets/Proto/Scripts/Dictionary/` (`DictionaryBoardController`, `DictionaryRowDragUI`, `CipherTileUI`, `CipherSlotUI`, `CipherTrayDropZone`), `Assets/Proto/Scripts/Clues/ProtoCipherLabel.cs`.
- **Ядро и мини-игры:** `Assets/Proto/Scripts/Core/` (`ProtoHudController`, `ProtoInputRouter`, `ProtoLayerVisual`, `ProtoPartMetadata`, `ProtoSocketHighlighter`, `ProtoCameraShutterTransition`, `ProtoMusicManager`), `Assets/Proto/Scripts/MiniGames/` (`MiniGameBase`, `MiniGameHostUI`, `MiniGame1Sequence`–`MiniGame4Flasks`, `FlaskClickTarget`), `Assets/Scripts/` (`RealityManager`, `AssemblySystem`, `AssemblyInteractionController`, `ZeroGravityObject`, `CursorController`, `FreeLookCamera`).
- **Editor-меню (`Assets/Proto/Editor/`):**
  - `Proto > Rebuild Main Menu Scene` (`ProtoMainMenuSceneBuilder.cs`)
  - `Proto > Rebuild Greybox Scene (M4)` (`ProtoGreyboxSceneBuilder.cs`)
  - `Proto > Generate Pip-Boy UI Sprites` (`ProtoPipBoySpriteGenerator.cs`)
  - `Proto > Tune Satellite Metallic Materials` (`ProtoSatelliteMaterialTuner.cs`)

## 4. Следующие шаги (полировка и релиз)
1. **Play Mode проверка:** проверить в игре обновлённые 4 мини-игры, компас, матовые материалы без бликов и единый CRT-оверлей `Mat_PipBoyCrtOverlay.mat` (при необходимости подкрутить его слайдеры и `ProtoUiThemeConfig.asset`).
2. **Полировка:** убрать частое мерцание звёзд в `Assets/Proto/Shaders/SpaceSkybox.shader` (если актуально), добавить недостающий UI-фидбек (клики UI, победа).
3. **Финализация:** сборка финального билда (PC / WebGL) и коммит наработок.

---

### Промпт для нового чата
> Прочитай `Docs/PROTO_HANDOFF.md`, `Docs/GDD.md` и `.agents/skills/unity-greybox-cjk/SKILL.md`. Проект **Connection Lost** с единым Pip-Boy CRT оверлеем (`Mat_PipBoyCrtOverlay.mat`), динамической темой `[RU] ↔ [CN]`, матовым освещением без солнца/бликов, обновлённым компасом и исправленными 4 мини-играми собран в `Assets/Scenes/Proto_MainMenu.unity` и `Assets/Scenes/Proto_Greybox.unity`. Дальнейшая задача — [укажи: проверка в Play Mode / подстройка CRT-эффекта / полировка скайбокса и UI-звука / финальный билд].
