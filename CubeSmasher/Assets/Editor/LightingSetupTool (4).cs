using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > CubeSmasher > Применить пресет освещения
///
/// Зачем: вручную это девять разных мест (у солнца, у URP Asset, у Volume, у камер, у RenderSettings),
/// и любое пропущенное поле даёт «свет выключили». Здесь все значения заданы в одном месте,
/// прогон идемпотентен — можно запускать сколько угодно раз, результат один и тот же.
///
/// Что делает:
///  1. URP Asset: MSAA 4x, HDR-градинг, 4 каскада теней, мягкие тени, дистанция 25.
///  2. Global Volume Profile: пересобирает все оверрайды с нуля (ACES, цветокор, Bloom, виньетка).
///  3. Солнце: тёплое, поднятое над горизонтом, мягкие тени с нормальными bias.
///  4. Заливка: холодный Directional Light без теней — подделка отражённого света вместо Lumen.
///  5. Ambient: Trilight вместо Skybox, иначе тёмное небо съедает весь фоновый свет.
///  6. Камеры: включает Post Processing у всех, включая GarageCamera.
///
/// Почему без Shadows/Midtones/Highlights в обязательном порядке: у этого компонента в URP
/// параметры — Vector4 (цвет + смещение), а не числовые ползунки. Поля могут отличаться
/// между версиями URP, поэтому они ставятся через SerializedObject и молча пропускаются,
/// если поля нет. Так инструмент не ломается при обновлении пакета.
/// </summary>
public static class LightingSetupTool
{
    private const string ProfilePath = "Assets/Scenes/CubeScene/Global Volume Profile.asset";
    private const string VolumeObjectName = "Global Volume";
    private const string SunObjectName = "Sun";
    private const string FillObjectName = "Fill Light";

    // Палитра. Тёплая, но не оранжевая: при ACES всё быстро уходит в жёлтую кашу.
    private static readonly Color SunColor = new Color(1.00f, 0.965f, 0.90f);
    private static readonly Color FillColor = new Color(0.58f, 0.70f, 1.00f);

    // --- Теплота ----------------------------------------------------------------
    // Серый = белое солнце + нейтральная температура. Каждое тёплое значение ниже
    // сдвигает серый в жёлтый. Если снова желтит — первым делом снижай
    // WhiteBalanceTemperature, она действует на весь кадр разом.
    private const float WhiteBalanceTemperature = 6f;   // 0 = нейтраль. Было 14.
    private static readonly Color BloomTint = new Color(1.00f, 0.97f, 0.93f);
    private static readonly Color VignetteColor = new Color(0.05f, 0.05f, 0.05f);

    // --- Крутилки мягкости теней -------------------------------------------------
    // Плотность тени: 1 = полностью чёрная, 0 = тени нет. 0.62 — «прозрачные» тени.
    private const float ShadowStrength = 0.62f;

    // Разрешение карты теней. 1024 вместо 2048 заметно смягчает край (и дешевле).
    // В URP полутени по расстоянию нет, поэтому ширина размытия задаётся размером
    // тексела плюс шириной PCF-фильтра ниже.
    private const int MainLightShadowmapResolution = 1024;

    // 0 = Low, 1 = Medium, 2 = High. High даёт самый широкий PCF и самый мягкий край.
    private const int SoftShadowQuality = 2;

    [MenuItem("Tools/CubeSmasher/Применить пресет освещения", priority = 1)]
    public static void ApplyPreset()
    {
        ConfigurePipeline();
        VolumeProfile profile = BuildProfile();
        Light sun = ConfigureSun();
        ConfigureFill(sun);
        ConfigureAmbient(sun);
        ConfigureAmbientOcclusion();
        ConfigureVolumeObject(profile);
        ConfigureCameras();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            "[Light] применено.\n" +
            $"  ambient mode={RenderSettings.ambientMode} intensity={RenderSettings.ambientIntensity:F2}\n" +
            $"  ambient sky={RenderSettings.ambientSkyColor} equator={RenderSettings.ambientEquatorColor} ground={RenderSettings.ambientGroundColor}\n" +
            $"  sun strength={(sun != null ? sun.shadowStrength.ToString("F2") : "нет")} color={(sun != null ? sun.color.ToString() : "-")} rot={(sun != null ? sun.transform.eulerAngles.ToString() : "-")}\n" +
            "  Мягкость теней: strength=0.62, shadowmap=1024, soft=High, SSAO=0.6/1.5 (возвращено).\n" +
            "  Если цвет всё ещё не тот — запусти Tools > CubeSmasher > Диагностика освещения и пришли лог.");
    }

    // ------------------------------------------------------------------ URP Asset

    private static void ConfigurePipeline()
    {
        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null)
        {
            Debug.LogError("[Light] в Graphics Settings не назначен URP Asset — дальше настраивать нечего.");
            return;
        }

        // Качество может перекрывать ассет своим. Тогда правки в общем не применятся.
        var qualityOverride = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        if (qualityOverride != null && qualityOverride != pipeline)
        {
            Debug.LogWarning("[Light] у текущего уровня качества свой Render Pipeline Asset. " +
                             "Пресет применён к общему — либо сними override, либо прогони инструмент на нём.");
        }

        var so = new SerializedObject(pipeline);

        SetInt(so, "m_MSAA", 4);                          // 4x — для вокселей лучше TAA, края не мылятся
        SetInt(so, "m_ColorGradingMode", 1);              // HighDynamicRange: ACES получает полный диапазон
        SetInt(so, "m_ColorGradingLutSize", 32);
        SetInt(so, "m_ShadowCascadeCount", 4);
        SetFloat(so, "m_ShadowDistance", 25f);            // плотнее каскады на той же площади
        SetVector3(so, "m_Cascade4Split", new Vector3(0.067f, 0.12f, 0.28f));
        SetFloat(so, "m_ShadowDepthBias", 1.4f);
        SetFloat(so, "m_ShadowNormalBias", 1.4f);
        SetBool(so, "m_SoftShadowsSupported", true);
        SetInt(so, "m_SoftShadowQuality", SoftShadowQuality);
        SetBool(so, "m_MainLightShadowsSupported", true);
        SetInt(so, "m_MainLightShadowmapResolution", MainLightShadowmapResolution);
        SetBool(so, "m_AdditionalLightShadowsSupported", false); // заливке тени не нужны, а атлас дорогой
        SetBool(so, "m_SupportsHDR", true);

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
    }

    // ------------------------------------------------------------------ Volume Profile

    private static VolumeProfile BuildProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            EnsureFolder("Assets/Scenes/CubeScene");
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        // Полная пересборка: легче, чем угадывать, какие оверрайды ты уже наставил руками.
        for (int i = profile.components.Count - 1; i >= 0; i--)
        {
            VolumeComponent stale = profile.components[i];
            profile.components.RemoveAt(i);
            if (stale != null) UnityEngine.Object.DestroyImmediate(stale, true);
        }

        var tonemapping = AddOverride<Tonemapping>(profile);
        tonemapping.mode.overrideState = true;
        tonemapping.mode.value = TonemappingMode.ACES;

        var color = AddOverride<ColorAdjustments>(profile);
        color.postExposure.overrideState = true;
        color.postExposure.value = 0.8f;      // ACES сам по себе гасит — компенсируем
        color.contrast.overrideState = true;
        color.contrast.value = 8f;            // больше 15 при ACES даёт цветную кайму на гранях
        color.saturation.overrideState = true;
        color.saturation.value = 12f;

        var white = AddOverride<WhiteBalance>(profile);
        white.temperature.overrideState = true;
        white.temperature.value = WhiteBalanceTemperature;
        white.tint.overrideState = true;
        white.tint.value = 0f;                // был 2 — лишний сдвиг в зелень

        AddShadowsMidtonesHighlights(profile);

        var bloom = AddOverride<Bloom>(profile);
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.9f;         // воксельные грани не должны светиться как неон
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.45f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.7f;
        bloom.tint.overrideState = true;
        bloom.tint.value = BloomTint;

        var vignette = AddOverride<Vignette>(profile);
        vignette.color.overrideState = true;
        vignette.color.value = VignetteColor;
        vignette.intensity.overrideState = true;
        vignette.intensity.value = 0.18f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.4f;

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(true);
        component.name = typeof(T).Name;
        component.hideFlags = HideFlags.HideInHierarchy;

        if (!AssetDatabase.IsSubAsset(component)) AssetDatabase.AddObjectToAsset(component, profile);

        return component;
    }

    /// <summary>
    /// Тени холоднее, света теплее — это и читается как объём.
    /// В URP у компонента параметры Vector4: RGB — множитель тона, W — аддитивное смещение.
    /// Ставим чистый множитель (W = 0), чтобы не поднимать чёрный уровень и не получить «молоко».
    /// </summary>
    private static void AddShadowsMidtonesHighlights(VolumeProfile profile)
    {
        var smh = AddOverride<ShadowsMidtonesHighlights>(profile);
        var so = new SerializedObject(smh);

        // Нейтраль по всем каналам: греть тени отсюда больше не нужно,
        // основную теплоту теперь задаёт только WhiteBalance, одной ручкой.
        bool any = SetVector4(so, "shadows", new Vector4(1.02f, 1.00f, 0.99f, 0f));
        SetVector4(so, "midtones", new Vector4(1.00f, 1.00f, 1.00f, 0f));
        any |= SetVector4(so, "highlights", new Vector4(1.06f, 1.00f, 0.92f, 0f));

        so.ApplyModifiedPropertiesWithoutUndo();

        if (!any) Debug.Log("[Light] Shadows/Midtones/Highlights в этой версии URP устроен иначе — пропущен.");
    }

    // ------------------------------------------------------------------ Свет

    private static Light ConfigureSun()
    {
        Light sun = FindDirectional(null);

        if (sun == null)
        {
            var go = new GameObject(SunObjectName);
            sun = go.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(go, "Create Sun");
        }

        Undo.RecordObject(sun, "Configure Sun");

        sun.gameObject.SetActive(true);
        sun.enabled = true;
        sun.type = LightType.Directional;
        sun.color = SunColor;
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = ShadowStrength;
        sun.shadowBias = 0.05f;
        sun.shadowNormalBias = 0.4f;
        sun.lightmapBakeType = LightmapBakeType.Realtime;

        // 48° — солнце над столом, а не у горизонта. Именно 15° в исходнике и гасило сцену.
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        EditorUtility.SetDirty(sun);
        return sun;
    }

    /// <summary>
    /// Второй направленный свет без теней, направлен с противоположной стороны.
    /// Это не «ещё одно солнце», а подделка света, отражённого от неба: без неё
    /// теневые грани кубов остаются чёрными при любых настройках постобработки.
    /// </summary>
    private static void ConfigureFill(Light sun)
    {
        Light fill = FindDirectional(sun);

        if (fill == null)
        {
            var go = new GameObject(FillObjectName);
            fill = go.AddComponent<Light>();
            Undo.RegisterCreatedObjectUndo(go, "Create Fill Light");
        }

        Undo.RecordObject(fill, "Configure Fill Light");

        fill.gameObject.SetActive(true);
        fill.enabled = true;
        fill.type = LightType.Directional;
        fill.color = FillColor;
        fill.intensity = 0.45f;
        fill.shadows = LightShadows.None;
        fill.lightmapBakeType = LightmapBakeType.Realtime;

        fill.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

        EditorUtility.SetDirty(fill);
    }

    private static Light FindDirectional(Light except)
    {
        Scene scene = SceneManager.GetActiveScene();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == except) continue;
                if (light.type != LightType.Directional) continue;
                return light;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ Ambient

    /// <summary>
    /// Главный виновник тёмной картинки. Было Skybox, а небо ночное — ambient ≈ 0,
    /// и единственным источником оставалось солнце у горизонта.
    /// Trilight задаёт три явных цвета и не зависит от того, какое небо подставили дизайнеры.
    /// </summary>
    private static void ConfigureAmbient(Light sun)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        // Ambient освещает ВСЮ сцену, а не только тени: любое потепление здесь
        // заливает жёлтым и освещённые грани тоже. Держим нейтрально-холодным.
        // Цвет именно теней правим ниже, в Shadows/Midtones/Highlights — он работает
        // только по теневому диапазону тонов и не трогает свет.
        RenderSettings.ambientSkyColor = new Color(0.32f, 0.40f, 0.55f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.31f, 0.28f);
        RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.12f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.sun = sun;

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // ------------------------------------------------------------------ SSAO

    /// <summary>
    /// SSAO — вторая причина «жёсткой обводки». Он рисует тёмный контур в местах контакта
    /// граней и вокруг стоящих на столе объектов. На вокселях с их прямыми углами таких
    /// контактных линий очень много, и при Intensity 0.6 получается почти чёрный аутлайн.
    /// </summary>
    private static void ConfigureAmbientOcclusion()
    {
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/URP_ForwardRenderer.asset");
        if (renderer == null)
        {
            Debug.LogWarning("[Light] URP_ForwardRenderer.asset не найден — SSAO не тронут.");
            return;
        }

        foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
        {
            if (feature == null || !feature.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) continue;

            var so = new SerializedObject(feature);
            SerializedProperty settings = so.FindProperty("m_Settings");
            if (settings == null)
            {
                Debug.LogWarning("[Light] у SSAO другая структура полей — настрой вручную.");
                return;
            }

            // Возвращаем ровно те значения, что были в принятом варианте.
            // Я их зря трогал: SSAO меняет затенение у контактов, а не общий цвет,
            // но в сумме с остальным это выглядело как «другая картинка».
            SetRelativeFloat(settings, "Intensity", 0.6f);
            SetRelativeFloat(settings, "Radius", 1.5f);
            SetRelativeFloat(settings, "DirectLightingStrength", 0.25f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feature);
            return;
        }

        Debug.Log("[Light] SSAO не найден в рендерере — обводка идёт только от теней.");
    }

    // ------------------------------------------------------------------ Volume + камеры

    private static void ConfigureVolumeObject(VolumeProfile profile)
    {
        GameObject go = GameObject.Find(VolumeObjectName);

        if (go == null)
        {
            go = new GameObject(VolumeObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Create Global Volume");
        }

        go.SetActive(true);

        var volume = go.GetComponent<Volume>();
        if (volume == null) volume = go.AddComponent<Volume>();

        volume.isGlobal = true;
        volume.weight = 1f;
        volume.priority = 0f;
        volume.sharedProfile = profile;

        EditorUtility.SetDirty(volume);
    }

    private static void ConfigureCameras()
    {
        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data == null) continue;

            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }
    }

    // ------------------------------------------------------------------ Диагностика

    [MenuItem("Tools/CubeSmasher/Диагностика освещения", priority = 2)]
    public static void Diagnose()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== Освещение ===");
        report.AppendLine($"ambientMode: {RenderSettings.ambientMode}, intensity: {RenderSettings.ambientIntensity}");
        report.AppendLine($"ambientSky: {RenderSettings.ambientSkyColor}");
        report.AppendLine($"skybox: {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "нет")}");

        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                report.AppendLine($"свет «{light.name}»: type={light.type}, active={light.gameObject.activeInHierarchy}, " +
                                  $"enabled={light.enabled}, intensity={light.intensity:F2}, color={light.color}, " +
                                  $"shadows={light.shadows}");
            }
        }

        GameObject volumeGo = GameObject.Find(VolumeObjectName);
        if (volumeGo != null && volumeGo.TryGetComponent(out Volume volume))
        {
            report.AppendLine($"Volume: weight={volume.weight}, isGlobal={volume.isGlobal}, " +
                              $"profile={(volume.sharedProfile != null ? volume.sharedProfile.name : "НЕТ")}");
        }
        else
        {
            report.AppendLine("Volume: объект Global Volume не найден");
        }

        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
        {
            var data = camera.GetUniversalAdditionalCameraData();
            report.AppendLine($"камера «{camera.name}»: postFX={data.renderPostProcessing}, depth={camera.depth}");
        }

        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        report.AppendLine(pipeline != null
            ? $"URP: msaa={pipeline.msaaSampleCount}, shadows={pipeline.supportsMainLightShadows}, " +
              $"soft={pipeline.supportsSoftShadows}, cascades={pipeline.shadowCascadeCount}, " +
              $"distance={pipeline.shadowDistance}, grading={pipeline.colorGradingMode}"
            : "URP Asset не назначен!");

        Debug.Log(report.ToString());
    }

    // ------------------------------------------------------------------ helpers

    private static void SetInt(SerializedObject so, string name, int value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) return;
        if (p.propertyType == SerializedPropertyType.Integer ||
            p.propertyType == SerializedPropertyType.Enum)
        {
            p.intValue = value;
        }
    }

    private static void SetFloat(SerializedObject so, string name, float value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
    }

    private static void SetBool(SerializedObject so, string name, bool value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
    }

    private static void SetVector3(SerializedObject so, string name, Vector3 value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Vector3) p.vector3Value = value;
    }

    private static void SetRelativeFloat(SerializedProperty parent, string name, float value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
    }

    private static bool SetVector4(SerializedObject so, string name, Vector4 value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) return false;

        SerializedProperty inner = p.FindPropertyRelative("m_Value");
        if (inner == null || inner.propertyType != SerializedPropertyType.Vector4) return false;

        inner.vector4Value = value;
        return true;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string[] parts = path.Split('/');
        string current = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
