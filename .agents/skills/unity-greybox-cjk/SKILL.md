---
name: unity-greybox-cjk
description: Чеклист и паттерны для быстрой сборки 3D greybox-прототипа на примитивах в Unity (URP, mouse-only FPS, переключение слоёв [Р] ↔ [К], UI доска-словарик drag-and-drop на 14 пар и поддержка кириллицы + китайских иероглифов CJK в TextMeshPro).
---

# Сборка 3D Greybox-прототипа (URP + Mouse-Only + CJK/Кириллица)

## 1. 3D-сцена на примитивах (URP)
- Генерируй и пересобирай сцену `Assets/Scenes/Proto_Greybox.unity` через Editor-скрипт с `[MenuItem("Proto/Rebuild Greybox Scene")]` (или через `unity-mcp`), чтобы не править `.unity` вручную.
- Используй примитивы (`Cube`, `Cylinder`, `Sphere`, `Quad`) и материалы на базе шейдера `"Universal Render Pipeline/Lit"`.
- **Цветовое кодирование:**
  - слой Русский `[Р]` — холодная/синяя палитра;
  - слой Китайский `[К]` — тёплая/красно-золотая палитра;
  - интерактивные объекты и 4 станции мини-игр — контрастный акцент (жёлтый/зелёный) и обязательный `Collider`.
- **Управление только мышью (`InputSystem`):**
  - Обзор камеры от первого лица: удержание ПКМ или движение к краям экрана / клик по точкам фокуса станций (без обязательного WASD).
  - Взаимодействие с 3D-объектами: Raycast из камеры по `Mouse.current.position.ReadValue()` и нажатию ЛКМ к интерфейсу `IInteractable`.
  - Переключение слоёв `[Р] ↔ [К]`: кнопка на HUD и/или клик ПКМ / средняя кнопка.

## 2. Архитектура двух слоёв (`[Р]` ↔ `[К]`)
- Единый источник правды — менеджер слоёв (enum `LayerType { Russian, Chinese }`) с событием `OnLayerChanged`.
- Все 3D-объекты, материалы, текстовые метки и 4 мини-игры подписываются на `OnLayerChanged` в `OnEnable()` и отписываются в `OnDisable()`.
- Станции мини-игр переключают визуал и логику на месте без дублирования сцен.

## 3. UI и доска-словарик (Drag-and-Drop, 14 пар)
- `Canvas`: `Scale With Screen Size` (`1920x1080`, `Match = 0.5`).
- На `EventSystem` должен быть `InputSystemUIInputModule` (не legacy `StandaloneInputModule`).
- Базу из 14 пар («русское слово ↔ иероглиф») храни в `ScriptableObject` (`id`, `russianWord`, `chineseGlyph`, опционально `hint`).
- Drag-and-Drop на элементах словарика:
  - Реализуй `IBeginDragHandler`, `IDragHandler`, `IEndDragHandler` на перетаскиваемой карточке и `IDropHandler` на слоте приёма.
  - На время перетаскивания ставь `CanvasGroup.blocksRaycasts = false`, чтобы луч UI проходил сквозь карточку в слот под курсором, и возвращай `true` в `OnEndDrag`.

## 4. TextMeshPro: Кириллица + Китайский (CJK) — Чеклист
1. Убедись, что импортированы **TMP Essential Resources** (`Window > TextMeshPro > Import TMP Essential Resources`).
2. **Не используй** дефолтный `LiberationSans SDF` для китайского текста — в нём нет CJK-глифов, вместо иероглифов будут квадраты `□`.
3. Подготовь шрифт, поддерживающий одновременно кириллицу и упрощённый китайский (например, `NotoSansSC` или системный `msyh.ttc` / `Microsoft YaHei`, скопированный в `Assets/Proto/Fonts/`).
4. Создай `TMP_FontAsset` в режиме **Dynamic**:
   - `Atlas Population Mode = Dynamic`
   - `Multi Atlas Textures = true`
   - Размер атласа: `1024x1024` или `2048x2048`
   - Назначь его основным шрифтом прототипа или добавь в **Fallback Font Assets** в `TMP Settings`.
5. **Проверка в Play Mode:** отрендери все 14 пар (и русские слова, и иероглифы) на доске и на 3D-объектах, убедись, что в консоли Unity нет предупреждений `The character with Unicode value ... was not found` и на экране нет символов `□`.
