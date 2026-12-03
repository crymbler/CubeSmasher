# Аудит перед сборкой — Kvacker / CubeSmasher

Версия Unity: 2022.3.62f3, URP 14.0.12, таргет WebGL + шаблон `PROJECT:YandexGames`.

---

## 0. Что уже в GitHub

Запушено в `main` (`5b90ddb..0e08366`):

- `ab5ab7b` — централизация межстраничной рекламы (`InterstitialAds.cs`, кулдаун 60 с, проверка `isAdsRemoved` / `isTimerAdvCompleted` / `nowAdsShow`);
- `0e08366` — merge с `origin/main`. Разрешено: `BootScreen` взят из origin (новая версия под префабы без Rigidbody: `PrepareCube` вместо `StripGameplay`), `GaragePresenter`/`CarStatsText` — разница только в отступах. Дубликат `Assets/Editor/LightingSetupTool (4).cs` удалён, оставлен `LightingSetupTool.cs` с тем же GUID.

---

## 1. Блокеры — исправить до Build

### 1.1 Два скрипта без `.meta`
`Assets/Scripts/Infrastructure/InterstitialAds.cs` и `Assets/Scripts/UI/SplitCrunch.cs` лежат в репозитории без `.meta`.
Unity сгенерирует их при открытии проекта — после этого **закоммить оба `.meta`**, иначе GUID будет разным на разных машинах.

### 1.2 Битая ссылка на материал в конфиге скинов
```
Assets/Scripts/CosmeticConfig.asset:109
  - Id: dish_1  (Name: «Элитное блюдце», PurchaseId: premiumDish)
    Material: {guid: 3febeae92ada2d0468fae07bf2b6be56}   ← такого ассета в проекте нет
```
Единственная неразрешённая ссылка в игровых конфигах. Итог: премиум-тарелка отрисуется с null-материалом (розовый/дефолтный). Либо назначаем материал, либо обнуляем поле.

### 1.3 Чего ждать в Console на первом импорте
Остальные «missing GUID» — это ассеты пакетов (TMP, URP, YG2), они подтягиваются из `Library/PackageCache`, это не ошибка. Реальные битые ссылки в проекте — только 1.2.

### 1.4 `Click.mp3` мёртвый, а клик играет звуком прыжка
```
CubeScene.unity:
  _clickClip:     guid 686a8338… = Wood_jump2.wav.mp3
  _hammerHitClip: guid 686a8338… = Wood_jump2.wav.mp3   ← тот же клип
```
`Assets/References/Audio/Sounds/Click.mp3` не ссылается ни из одной сцены и ни из одного префаба. Не блокер, но клик по UI звучит «деревянным прыжком», а заготовленный клип лежит мёртвым грузом.

---

## 2. Player Settings (Project Settings → Player → Publishing Settings)

| Параметр | Сейчас в файле | Что делать |
|---|---|---|
| `webGLCompressionFormat` | `0` = **Brotli** | уже правильно, не трогать |
| `webGLDecompressionFallback` | `0` (выкл) | **включить для черновика.** Brotli требует, чтобы сервер отдавал `.br` с `Content-Encoding: br`. Если черновик Яндекса этого не сделает — получишь `unityFramework is not defined`. Fallback стоит ~200–400 КБ, но снимает риск |
| `webGLAnalyzeBuildSize` | `0` | **включить.** Пока не знаем точных цифр по билду — только по исходникам |
| `managedStrippingLevel` (WebGL) | `4` = **Minimal** | главный рычаг по коду. Перед переходом на `3` (High) нужен `link.xml` на YG2 + Localization + Newtonsoft, иначе поймаешь `MissingMethodException` в рантайме. Безопасный порядок: сначала `2` (Medium) → протестировать → потом `3` |
| `webGLExceptionSupport` | `2` = FullWithoutStacktrace | оставить. `1` даст ~5% по wasm, но любое исключение будет убивать игру |
| `webGLMemorySize` / `webGLInitialMemorySize` | 32 МБ, growth mode = geometric, cap 2048 | это не баг: память растёт по мере надобности. Оставить |
| `companyName` | `DefaultCompany` | поменять перед публикацией (сейчас в билд-инфо попадёт заглушка) |
| `il2cppCodeGeneration` | пусто (faster builds) | опционально: «optimize for size» даёт единицы процентов, но сборка в 2–3 раза дольше |
| `apiCompatibilityLevel` | `6` = .NET Standard 2.1 | ок |
| `stripEngineCode` | `1` | ок |

`link.xml` в проекте сейчас **нет вообще**.

---

## 3. Вес билда — по убыванию отдачи

### 3.1 Небо — 6 текстур по 2048² (самая крупная позиция)
```
Assets/Wispy Sky/Textures/SkyBox02b0001…0006.tif   — 6 × 13 МБ = 78 МБ исходников
maxTextureSize: 2048, textureType: Default, compressionQuality: 50
```
Материал `WispySkyboxMobileMat2.mat` назначен как skybox в **обеих** сценах → все шесть фейсов попадают в билд. Каждый фейс ~2,7 МБ (DXT1 + мипы), плюс вариант ETC2 для мобильных браузеров → **порядка 16–32 МБ только на небо**.

Что делать: `maxTextureSize` → **1024** (даёт ~4× экономии, для стилизованного неба на 1080p незаметно), при желании 512. Исходники при этом остаются 2048 — качество в редакторе не пострадает.

Отдельно: сами `.tif` — несжатый RGB 2048×2048, отсюда 13 МБ на файл. Конвертация в PNG/DDS срежет **~70 МБ из репозитория** и ничего не изменит в билде (импорт и так ужимает до maxTextureSize).

### 3.2 Машины в гараже — 666 704 вершины
```
Assets/Prefabs/Voxel/Cars/cars copy_split/*.asset   — 17 мешей, 39 МБ текстом
m0: 40 896 верт. / m13: 30 172 → суммарно 666 704
каналы: только position + normal (24 байта на вершину) → ~16 МБ + индексы ~2 МБ
m_IsReadable: 1 у всех
```
Все 17 префабов реально используются — `GarageConfig` ссылается на каждый. Это вторая по величине позиция (~18 МБ).

Что можно сделать, по возрастанию сложности:
1. **Выключить Read/Write** (`m_IsReadable: 0`). Кода, который читает `.vertices`/`.triangles`, в проекте нет — проверил весь `Assets/Scripts`. Экономия ~16 МБ оперативной памяти, вес билда не меняется.
2. **Сварка вершин.** Воксельный импорт пишет по 24 вершины на куб и не удаляет внутренние грани. Weld/децимация даёт 30–50% по вершинам.
3. **Addressables.** Гаража нужна одна машина за раз; остальные 16 — кандидат на подгрузку. Даёт самые крупные цифры, но требует решения, куда хостить бандлы (для Яндекс.Игр это не тривиально) — на первую сборку не брать.

### 3.3 Шрифты
```
Assets/TextMesh Pro/Resources/…/LiberationSans SDF.asset            2,2 МБ   ← в Resources, всегда в билде
Assets/TextMesh Pro/Resources/…/LiberationSans SDF - Fallback.asset 668 КБ   ← в Resources, всегда в билде
Assets/References/Rubik-VariableFont_wght SDF.asset                  2,3 МБ   ← 9 ссылок, используется
Assets/References/ofont.ru_Franklin Gothic Medium SDF.asset          2,4 МБ   ← 0 ссылок
```
- `LiberationSans` — дефолт TMP: оставить, если на нём хоть что-то отрисовано (13 ссылок — используется).
- **Франклин не используется ни в одной сцене и ни в одном префабе.** Его имя есть только в `Assets/Editor/ReplaceTMPFont.cs` как «старый шрифт для миграции». Если миграция на Rubik уже сделана — удалять шрифт и тул вместе (в билд он и так не попадает, лежит вне `Resources`, но 2,4 МБ в репозитории).
- Если хочется урезать `LiberationSans`: он нужен TMP как `m_defaultFontAsset`. Удалять только со сменой дефолта в TMP Settings на Rubik.

### 3.4 Пакеты — лишнее из `manifest.json`
```
com.unity.services.multiplay      1.3.1   — не используется, тянет облачные SDK
com.unity.services.multiplayer    2.2.3   — NGO + Transport, не используется
com.unity.visualscripting         1.9.4   — 0 ссылок в коде
com.unity.timeline                1.7.7   — 0 ссылок (Playables/Timeline)
com.unity.feature.2d              2.0.1   — проект 3D
com.unity.collab-proxy            2.8.1   — editor-only, нужен только для версионирования из Editor
```
Удалять через Package Manager (не правкой файла), чтобы `packages-lock.json` обновился. Первые три влияют и на вес, и на время сборки.

Плюс две папки в `Packages/`, которых **нет в manifest** — они не компилируются, но лежат в репозитории:
```
Packages/com.singularitygroup.hotreload   11 МБ
Packages/com.merry-yellow.code-assist      4,1 МБ
```
Удалить обе (15 МБ). Hot Reload к тому же подменяет рантайм и любит ломать WebGL.

### 3.5 Музыка
```
Assets/References/Audio/Music/BackgroundMusic.mp3   4,1 МБ
loadType: 0 (DecompressOnLoad), preloadAudioData: 0, quality: 1.0 (максимум)
```
`DecompressOnLoad` для трека — это PCM целиком в памяти. В WebGL стриминг не работает, поэтому правильный вариант — **CompressedInMemory** (Vorbis в памяти в сжатом виде). `preloadAudioData: 0` уже стоит — хорошо, музыка не грузится на бут-скрине.

### 3.6 URP и качество
```
URP_GameSettings.asset:  m_SupportsHDR: 1, m_MSAA: 4, m_ShadowDistance: 25,
                         m_ShadowCascadeCount: 4, m_SoftShadowsSupported: 1,
                         m_MainLightShadowmapResolution: 1024, m_SupportsTerrainHoles: 1
QualitySettings: m_CurrentQuality: 5 → «Ultra» (pixelLightCount 4, shadowDistance 150)
```
На вес не влияет, на FPS в слабых браузерах — очень. Для стилизованного вокселя: `m_CurrentQuality` → 2 (Medium) или 3 (High), `m_MSAA` → 2 или off, `m_SupportsTerrainHoles` → off, HDR выключить, если в Global Volume нет блума.

---

## 4. Как получить точные цифры вместо оценок

`webGLAnalyzeBuildSize` сейчас выключен. Включи его (или после сборки открой `Build Report` в консоли) и пришли мне цифры по разделам — тогда я скажу, что именно резать, а не что «вероятно тяжёлое». Оценки выше посчитаны по исходникам, реальный `data` может отличаться в полтора-два раза.

---

## 5. Вес репозитория (не билда)

Сейчас: рабочая копия 164 МБ, `.git` 74 МБ.

| Что | Размер | Комментарий |
|---|---|---|
| `Assets/Wispy Sky/Textures/*.tif` | 78 МБ | несжатый RGB → PNG даст ~10 МБ |
| `Assets/Miventech/…/Documentation/*.pdf` | 8,3 МБ | два PDF мануала, в билд не идут |
| `Packages/…hotreload` + `…code-assist` | 15 МБ | удалить целиком |
| `Assets/References/**/*.ttf` | 3,9 МБ | 18 начертаний Rubik + Франклин, нужен один переменный |
| `Assets/TextMesh Pro/Documentation/*.pdf` | 680 КБ | |
| `Assets/PluginYourGames/Manual *.pdf` | 1,1 МБ | |
| `Assets/Prefabs/Voxel/*.vox` | 1,8 МБ | исходники вокселей, лучше вынести из `Assets` |
| `Assets/*.docx` (GDD, план рефакторинга) | 92 КБ | место им в `docs/` |

Итого без потерь для билда набирается **~110 МБ**.

---

## 6. Мелкая гигиена

- Дубли префабов плагина: `Assets/Prefabs/Leaderboard/*` vs `Assets/PluginYourGames/Modules/Leaderboards/Prefabs/*`, то же с `Payments` и `InterstitialAd/Timer Before Ads.prefab`. Живая версия — в сцене (`Assets/Prefabs/my hud.prefab`); при обновлении YG2 копии разъедутся.
- `Assets/Miventech` в рантайме не используется — только `Assets/Editor/ReplaceTMPFont.cs` его касается. Папку можно целиком держать вне `Assets` (импорт `.vox` → меш делается в редакторе).
- `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` + `Assets/References/*.ttf` — исходники, в билд не попадают, но лежат в Assets.

---

## 7. Порядок действий

1. Открыть проект, дать Unity догенерировать 2 `.meta`, закоммитить их.
2. Починить материал у `dish_1` в `CosmeticConfig`.
3. Включить `Analyze Build Size` + `Decompression Fallback`.
4. Собрать **как есть** и залить в черновик — это проверка работоспособности, не оптимизации. Убедиться, что YG2 инициализируется, реклама и покупки живы.
5. Снять Build Report, прислать сюда.
6. Дальше по эффекту: небо 2048→1024, Read/Write у мешей, вычистить пакеты, `CompressedInMemory` для музыки, stripping Medium → High.
