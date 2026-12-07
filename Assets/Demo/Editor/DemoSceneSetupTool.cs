using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 데모 스프라이트 시트를 슬라이스하고 UtilDemoRoot.prefab을 생성한 뒤
/// UtilDemoScene.unity에 미리 배치해 주는 에디터 도구.
/// - 메뉴: Tools/Util/Generate Demo Prefab & Populate Scene
/// - 최초 1회(UtilDemoRoot.prefab이 없을 때) 에디터 컴파일 완료 후 자동 실행된다.
/// </summary>
[InitializeOnLoad]
public static class DemoSceneSetupTool
{
    private const string DemoScenePath = "Assets/Demo/UtilDemoScene.unity";
    private const string PrefabDir = "Assets/Demo/Prefabs";
    private const string PrefabPath = "Assets/Demo/Prefabs/UtilDemoRoot.prefab";

    private const string CardSheetPath = "Assets/Demo/Resources/DemoArt/DemoCardSheet.png";
    private const string CoinPath = "Assets/Demo/Resources/DemoArt/DemoCoin.png";
    private const string SparkSheetPath = "Assets/Demo/Resources/DemoArt/DemoSparkSheet.png";
    private const string KoreanFontPath = "Assets/Demo/font/H2HDRM.TTF";
    private const string BlackHoleShaderPath = "Assets/Util/CaptureEffect/Shaders/ObjectBlackHoleSwirl.shader";
    private const string TornadoShaderPath = "Assets/Util/CaptureEffect/Shaders/ObjectTornadoSweep.shader";

    static DemoSceneSetupTool()
    {
        EditorApplication.delayCall += AutoBuildIfPrefabMissing;
    }

    private static void AutoBuildIfPrefabMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (File.Exists(PrefabPath)) return;

        GenerateDemoPrefabAndScene();
    }

    [MenuItem("Tools/Util/Generate Demo Prefab & Populate Scene")]
    public static void GenerateDemoPrefabAndScene()
    {
        // 1. 스프라이트 시트 슬라이스 임포트 설정
        EnsureSpriteSheet(CardSheetPath, 5, "DemoCard");
        EnsureSingleSprite(CoinPath);
        EnsureSpriteSheet(SparkSheetPath, 4, "DemoSpark");
        AssetDatabase.Refresh();

        Sprite[] cardSprites = LoadOrderedSprites(CardSheetPath);
        Sprite coinSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CoinPath);
        Sprite[] sparkSprites = LoadOrderedSprites(SparkSheetPath);
        Font koreanFont = AssetDatabase.LoadAssetAtPath<Font>(KoreanFontPath);
        Shader bhShader = AssetDatabase.LoadAssetAtPath<Shader>(BlackHoleShaderPath);
        Shader tnShader = AssetDatabase.LoadAssetAtPath<Shader>(TornadoShaderPath);

        // 2. UtilDemoRoot 하이어라키 구축
        GameObject root = new GameObject("UtilDemoRoot");
        UtilDemoController controller = root.AddComponent<UtilDemoController>();

        ObjectCaptureRig rig = root.AddComponent<ObjectCaptureRig>();
        ObjectBlackHoleEffect bh = root.AddComponent<ObjectBlackHoleEffect>();
        ObjectTornadoEffect tn = root.AddComponent<ObjectTornadoEffect>();
        FlyToTargetUI fly = root.AddComponent<FlyToTargetUI>();

        // 2-1. WorldSpace 카드 스테이지 (에디터 씬 뷰에서 바로 5장 확인 가능)
        GameObject cardStageObj = new GameObject("CardStage_WorldCanvas");
        cardStageObj.transform.SetParent(root.transform, false);
        Canvas cardStageCanvas = cardStageObj.AddComponent<Canvas>();
        cardStageCanvas.renderMode = RenderMode.WorldSpace;
        RectTransform stageRt = cardStageCanvas.GetComponent<RectTransform>();
        stageRt.position = new Vector3(0f, 0.45f, 0f);
        stageRt.sizeDelta = new Vector2(1100f, 320f);
        stageRt.localScale = Vector3.one * 0.0115f;

        GameObject[] demoCards = new GameObject[5];
        Image[] cardImages = new Image[5];
        ZoomOn[] cardZooms = new ZoomOn[5];
        HitFlash[] cardFlashes = new HitFlash[5];

        float spacing = 195f;
        for (int i = 0; i < 5; i++)
        {
            GameObject cardObj = new GameObject($"DemoCard_{i}");
            cardObj.transform.SetParent(cardStageObj.transform, false);

            Image img = cardObj.AddComponent<Image>();
            if (i < cardSprites.Length) img.sprite = cardSprites[i];
            img.preserveAspect = true;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(160f, 224f);
            rt.anchoredPosition = new Vector2((i - 2) * spacing, 0f);

            ZoomOn z = cardObj.AddComponent<ZoomOn>();
            z.OnTime = 0.65f;
            z.scaleEase = ZoomEaseType.EaseOutElasticHold;
            z.Curve = ZoomOn.BuildEaseCurve(ZoomEaseType.EaseOutElasticHold);
            z.bNoColor = true;
            z.b_SavePos = false;

            HitFlash hf = cardObj.AddComponent<HitFlash>();

            demoCards[i] = cardObj;
            cardImages[i] = img;
            cardZooms[i] = z;
            cardFlashes[i] = hf;
        }

        // 2-2. UI Overlay Canvas (상단 HUD, 대화창, 하단 10개 버튼)
        GameObject canvasObj = new GameObject("DemoCanvas");
        canvasObj.transform.SetParent(root.transform, false);
        Canvas mainCanvas = canvasObj.AddComponent<Canvas>();
        mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        mainCanvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject safeRoot = new GameObject("SafeAreaRoot");
        safeRoot.transform.SetParent(canvasObj.transform, false);
        RectTransform safeRt = safeRoot.AddComponent<RectTransform>();
        safeRt.SetStretchFull();
        safeRoot.AddComponent<SafeAreaFitter>();

        // 상단 헤더 바
        RectTransform topBar = CreatePanel(safeRoot.transform, "TopBar",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 76f), new Color(0.09f, 0.12f, 0.20f, 0.94f));

        CreateText(topBar, "Title", "UnityUtilScripts v1.4 Demo", 22, FontStyle.Bold,
            new Color(0.49f, 0.83f, 0.99f), TextAnchor.MiddleLeft,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(400f, 44f), koreanFont);

        GameObject sparkObj = new GameObject("SparkSpriteAnim");
        sparkObj.transform.SetParent(topBar, false);
        Image sparkAnimImage = sparkObj.AddComponent<Image>();
        if (sparkSprites.Length > 0) sparkAnimImage.sprite = sparkSprites[0];
        RectTransform sparkRt = sparkAnimImage.rectTransform;
        sparkRt.anchorMin = sparkRt.anchorMax = new Vector2(0.42f, 0.5f);
        sparkRt.sizeDelta = new Vector2(46f, 46f);

        RectTransform cdBg = CreatePanel(topBar, "CooldownBarBg",
            new Vector2(0.55f, 0.5f), new Vector2(0.55f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(150f, 22f), new Color(0.18f, 0.22f, 0.32f, 1f));
        GameObject cdFillObj = new GameObject("Fill");
        cdFillObj.transform.SetParent(cdBg, false);
        Image cooldownFill = cdFillObj.AddComponent<Image>();
        cooldownFill.color = new Color(0.22f, 0.82f, 0.65f, 1f);
        cooldownFill.type = Image.Type.Filled;
        cooldownFill.fillMethod = Image.FillMethod.Horizontal;
        cooldownFill.rectTransform.SetStretchFull();
        CreateText(cdBg, "CdLabel", "CooldownTimer", 12, FontStyle.Bold, Color.white,
            TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 20f), koreanFont);

        Text scoreTxt = CreateText(topBar, "ScoreText", "1,200", 20, FontStyle.Bold,
            Color.white, TextAnchor.MiddleRight,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-280f, 0f), new Vector2(220f, 40f), koreanFont);
        NumberRoller scoreRoller = scoreTxt.gameObject.AddComponent<NumberRoller>();

        RectTransform goldHudRect = CreatePanel(topBar, "GoldHud",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-20f, 0f), new Vector2(230f, 48f), new Color(0.18f, 0.15f, 0.08f, 0.95f));
        if (coinSprite != null)
        {
            GameObject coinIconObj = new GameObject("CoinIcon");
            coinIconObj.transform.SetParent(goldHudRect, false);
            Image coinImg = coinIconObj.AddComponent<Image>();
            coinImg.sprite = coinSprite;
            RectTransform cRt = coinImg.rectTransform;
            cRt.anchorMin = cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(26f, 0f);
            cRt.sizeDelta = new Vector2(34f, 34f);
        }
        Text bigGoldText = CreateText(goldHudRect, "BigGoldText", "9,500", 22, FontStyle.Bold,
            new Color(1f, 0.88f, 0.35f), TextAnchor.MiddleRight,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(170f, 40f), koreanFont);

        // 대화창
        RectTransform dialogBox = CreatePanel(safeRoot.transform, "DialogueBox",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 152f), new Vector2(960f, 64f), new Color(0.08f, 0.11f, 0.18f, 0.92f));
        Text dialogTxt = CreateText(dialogBox, "DialogueText", "안녕하세요! UnityUtilScripts v1.4 인터랙티브 데모입니다.", 20, FontStyle.Normal,
            Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 52f), koreanFont);
        TypewriterText typewriter = dialogTxt.gameObject.AddComponent<TypewriterText>();

        // 하단 버튼 그리드
        RectTransform btnPanel = CreatePanel(safeRoot.transform, "ControlButtons",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 16f), new Vector2(1180f, 124f), new Color(0.07f, 0.09f, 0.15f, 0.88f));

        GridLayoutGroup grid = btnPanel.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(220f, 48f);
        grid.spacing = new Vector2(12f, 10f);
        grid.padding = new RectOffset(16, 16, 10, 10);
        grid.childAlignment = TextAnchor.MiddleCenter;

        Button btnBlackHole = CreateDemoButton(btnPanel, "BlackHole Swap", new Color(0.45f, 0.22f, 0.78f), koreanFont);
        Button btnTornado = CreateDemoButton(btnPanel, "Tornado Sweep", new Color(0.14f, 0.55f, 0.72f), koreanFont);
        Button btnZoomOn = CreateDemoButton(btnPanel, "ZoomOn ElasticHold", new Color(0.16f, 0.62f, 0.45f), koreanFont);
        Button btnImpact = CreateDemoButton(btnPanel, "HitFlash + Shake", new Color(0.78f, 0.25f, 0.30f), koreanFont);
        Button btnCoins = CreateDemoButton(btnPanel, "Coins + BigInt64", new Color(0.78f, 0.56f, 0.14f), koreanFont);
        Button btnTypewriter = CreateDemoButton(btnPanel, "Typewriter Next", new Color(0.24f, 0.42f, 0.72f), koreanFont);
        Button btnToast = CreateDemoButton(btnPanel, "Toast Message", new Color(0.35f, 0.38f, 0.50f), koreanFont);
        Button btnSave = CreateDemoButton(btnPanel, "Save (JSON)", new Color(0.20f, 0.52f, 0.42f), koreanFont);
        Button btnLoad = CreateDemoButton(btnPanel, "Load (JSON)", new Color(0.25f, 0.46f, 0.58f), koreanFont);
        Button btnFadeShuffle = CreateDemoButton(btnPanel, "SceneFader Shuffle", new Color(0.42f, 0.30f, 0.55f), koreanFont);

        // 3. 직렬화 필드 연결 (ObjectCaptureRig / BlackHole / Tornado / UtilDemoController)
        SetSerializedArray(rig, "targets", demoCards);
        SetSerializedRef(bh, "captureRig", rig);
        SetSerializedRef(bh, "blackHoleShader", bhShader);
        SetSerializedRef(tn, "captureRig", rig);
        SetSerializedRef(tn, "tornadoShader", tnShader);

        for (int i = 0; i < bh.EjectSettings.perTargetTimings.Length; i++)
            bh.EjectSettings.perTargetTimings[i].Complete_Bomb = true;
        for (int i = 0; i < tn.DropDownSettings.perTargetTimings.Length; i++)
            tn.DropDownSettings.perTargetTimings[i].Complete_Bomb = true;

        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("blackHoleShader").objectReferenceValue = bhShader;
        so.FindProperty("tornadoShader").objectReferenceValue = tnShader;
        so.FindProperty("koreanFont").objectReferenceValue = koreanFont;
        AssignObjectArray(so.FindProperty("cardSprites"), cardSprites);
        so.FindProperty("coinSprite").objectReferenceValue = coinSprite;
        AssignObjectArray(so.FindProperty("sparkSprites"), sparkSprites);
        AssignObjectArray(so.FindProperty("demoCards"), demoCards);
        AssignObjectArray(so.FindProperty("cardImages"), cardImages);
        AssignObjectArray(so.FindProperty("cardZooms"), cardZooms);
        AssignObjectArray(so.FindProperty("cardFlashes"), cardFlashes);
        so.FindProperty("captureRig").objectReferenceValue = rig;
        so.FindProperty("blackHoleEffect").objectReferenceValue = bh;
        so.FindProperty("tornadoEffect").objectReferenceValue = tn;
        so.FindProperty("flyToTarget").objectReferenceValue = fly;
        so.FindProperty("goldHudRect").objectReferenceValue = goldHudRect;
        so.FindProperty("scoreRoller").objectReferenceValue = scoreRoller;
        so.FindProperty("bigGoldText").objectReferenceValue = bigGoldText;
        so.FindProperty("typewriter").objectReferenceValue = typewriter;
        so.FindProperty("cooldownFill").objectReferenceValue = cooldownFill;
        so.FindProperty("sparkAnimImage").objectReferenceValue = sparkAnimImage;
        so.FindProperty("btnBlackHole").objectReferenceValue = btnBlackHole;
        so.FindProperty("btnTornado").objectReferenceValue = btnTornado;
        so.FindProperty("btnZoomOn").objectReferenceValue = btnZoomOn;
        so.FindProperty("btnImpact").objectReferenceValue = btnImpact;
        so.FindProperty("btnCoins").objectReferenceValue = btnCoins;
        so.FindProperty("btnTypewriter").objectReferenceValue = btnTypewriter;
        so.FindProperty("btnToast").objectReferenceValue = btnToast;
        so.FindProperty("btnSave").objectReferenceValue = btnSave;
        so.FindProperty("btnLoad").objectReferenceValue = btnLoad;
        so.FindProperty("btnFadeShuffle").objectReferenceValue = btnFadeShuffle;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 4. Prefab 저장
        Directory.CreateDirectory(PrefabDir);
        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        // 5. UtilDemoScene.unity에 Prefab 인스턴스 + EventSystem 배치 후 저장
        Scene demoScene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);

        // 기존 임시 UtilDemoManager / UtilDemoRoot 제거
        foreach (GameObject go in demoScene.GetRootGameObjects())
        {
            if (go.name == "UtilDemoManager" || go.name == "UtilDemoRoot")
                Object.DestroyImmediate(go);
        }

        // 카메라 배경색 세팅
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.06f, 0.08f, 0.14f, 1f);
        }

        // EventSystem 보장
#if UNITY_6000_0_OR_NEWER || UNITY_2023_1_OR_NEWER
        bool hasEventSystem = Object.FindFirstObjectByType<EventSystem>() != null;
#else
        bool hasEventSystem = Object.FindObjectOfType<EventSystem>() != null;
#endif
        if (!hasEventSystem)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, demoScene);
        Canvas stageCanvas = instance.transform.Find("CardStage_WorldCanvas")?.GetComponent<Canvas>();
        if (stageCanvas != null && mainCam != null)
            stageCanvas.worldCamera = mainCam;

        EditorSceneManager.MarkSceneDirty(demoScene);
        EditorSceneManager.SaveScene(demoScene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[DemoSceneSetupTool] 프리팹({PrefabPath}) 생성 및 데모 씬({DemoScenePath}) 배치 완료!");
    }

    private static void EnsureSpriteSheet(string assetPath, int cols, string namePrefix)
    {
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti == null) return;

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (tex != null)
        {
            int sliceW = tex.width / cols;
            int sliceH = tex.height;
            SpriteMetaData[] metas = new SpriteMetaData[cols];
            for (int i = 0; i < cols; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{namePrefix}_{i}",
                    rect = new Rect(i * sliceW, 0, sliceW, sliceH),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }
            ti.spritesheet = metas;
        }
        ti.SaveAndReimport();
    }

    private static void EnsureSingleSprite(string assetPath)
    {
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.SaveAndReimport();
    }

    private static Sprite[] LoadOrderedSprites(string assetPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(assetPath)
            .OfType<Sprite>()
            .OrderBy(s => s.name)
            .ToArray();
    }

    private static void SetSerializedRef(Object target, string propName, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetSerializedArray<T>(Object target, string propName, T[] values) where T : Object
    {
        SerializedObject so = new SerializedObject(target);
        AssignObjectArray(so.FindProperty(propName), values);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AssignObjectArray<T>(SerializedProperty prop, T[] values) where T : Object
    {
        if (prop == null) return;
        prop.arraySize = values != null ? values.Length : 0;
        for (int i = 0; i < prop.arraySize; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static RectTransform CreatePanel(
        Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return rt;
    }

    private static Text CreateText(
        Transform parent, string name, string content, int fontSize, FontStyle style,
        Color color, TextAnchor align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Font font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text txt = go.AddComponent<Text>();
        txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.supportRichText = true;
        txt.raycastTarget = false;
        RectTransform rt = txt.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(anchorMin.x, anchorMin.y);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return txt;
    }

    private static Button CreateDemoButton(Transform parent, string label, Color bgColor, Font font)
    {
        GameObject btnObj = new GameObject("Btn_" + label);
        btnObj.transform.SetParent(parent, false);
        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btnObj.AddComponent<ButtonFeedback>();

        CreateText(btnObj.transform, "Label", label, 16, FontStyle.Bold, Color.white,
            TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, font);
        return btn;
    }
}
