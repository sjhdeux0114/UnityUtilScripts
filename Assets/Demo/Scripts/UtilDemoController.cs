using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UnityUtilScripts 패키지의 핵심 기능들을 한 화면에서 바로 테스트할 수 있는 인터랙티브 데모 컨트롤러.
/// WebGL 빌드 및 Unity Editor Play 모드 모두에서 별도 세팅 없이 즉시 동작하도록
/// DemoArt 스프라이트 시트(카드 5장, 코인, 스파크 시트)를 로드해 UI와 3D/2D 스테이지를 구성한다.
/// </summary>
public class UtilDemoController : MonoBehaviour
{
    [Header("WebGL 빌드 포함용 쉐이더 및 한글 폰트 참조")]
    [SerializeField] private Shader blackHoleShader;
    [SerializeField] private Shader tornadoShader;
    [SerializeField] private Font koreanFont;

    private TMP_FontAsset runtimeKoreanFontAsset;

    private struct DemoScoreEvent
    {
        public long Delta;
    }

    [Serializable]
    private class DemoSaveData
    {
        public long score;
        public string bigGoldText;
    }

    private Canvas mainCanvas;
    private Sprite[] cardSprites;
    private Sprite coinSprite;
    private Sprite[] sparkSprites;

    private GameObject[] demoCards;
    private Image[] cardImages;
    private ZoomOn[] cardZooms;
    private HitFlash[] cardFlashes;

    private ObjectCaptureRig captureRig;
    private ObjectBlackHoleEffect blackHoleEffect;
    private ObjectTornadoEffect tornadoEffect;
    private FlyToTargetUI flyToTarget;

    private RectTransform goldHudRect;
    private NumberRoller scoreRoller;
    private TextMeshProUGUI bigGoldText;
    private TypewriterText typewriter;
    private Image cooldownFill;
    private Image sparkAnimImage;

    private CooldownTimer demoCooldown = new CooldownTimer(3.0f, startReady: false);
    private BigInt64 bigGold = new BigInt64(9500);
    private long totalScore = 1200;
    private int dialogueIndex;
    private float sparkTimer;
    private int sparkFrame;

    private readonly string[] sampleDialogues =
    {
        "안녕하세요! <color=#7DD3FC>UnityUtilScripts v1.4.0</color> 인터랙티브 데모입니다.",
        "아래 버튼으로 <color=#FDE047>BlackHole / Tornado / ZoomOn / BigInt64</color> 등을 바로 테스트해 보세요!",
        "대화창을 다시 누르면 <color=#86EFAC>TypewriterText.Skip()</color>으로 즉시 전체 출력됩니다."
    };

    private void OnEnable()
    {
        EventBus.Subscribe<DemoScoreEvent>(OnScoreEvent);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<DemoScoreEvent>(OnScoreEvent);
    }

    private void Start()
    {
        SetupKoreanTmpFont();
        SetupCamera();
        EnsureEventSystem();
        LoadDemoArt();
        BuildDemoUI();
        SetupCaptureEffects();

        scoreRoller.SetImmediate(totalScore);
        RefreshBigGoldDisplay();
        typewriter.Play(sampleDialogues[0]);
    }

    private void OnDestroy()
    {
        if (runtimeKoreanFontAsset != null)
        {
            if (TMP_Settings.fallbackFontAssets != null)
                TMP_Settings.fallbackFontAssets.Remove(runtimeKoreanFontAsset);
            Destroy(runtimeKoreanFontAsset);
            runtimeKoreanFontAsset = null;
        }
    }

    private void SetupKoreanTmpFont()
    {
        if (koreanFont == null)
            return;

        runtimeKoreanFontAsset = TMP_FontAsset.CreateFontAsset(koreanFont);
        if (runtimeKoreanFontAsset == null)
            return;

        // ToastMessage, FloatingTextSpawner 등 모든 TMP_Text에서도 한글이 깨지지 않도록 전역 Fallback 등록
        if (TMP_Settings.fallbackFontAssets != null &&
            !TMP_Settings.fallbackFontAssets.Contains(runtimeKoreanFontAsset))
        {
            TMP_Settings.fallbackFontAssets.Insert(0, runtimeKoreanFontAsset);
        }
    }

    private void Update()
    {
        // CooldownTimer 실시간 데모 (3초 주기 자동 리셋)
        if (demoCooldown.TickAndAutoReset(Time.deltaTime))
        {
            // 주기 완료
        }
        if (cooldownFill != null)
            cooldownFill.fillAmount = demoCooldown.Progress;

        // 4프레임 스파크 스프라이트 시트 재생 데모
        if (sparkAnimImage != null && sparkSprites != null && sparkSprites.Length > 0)
        {
            sparkTimer += Time.deltaTime;
            if (sparkTimer >= 0.12f)
            {
                sparkTimer = 0f;
                sparkFrame = (sparkFrame + 1) % sparkSprites.Length;
                sparkAnimImage.sprite = sparkSprites[sparkFrame];
            }
        }
    }

    private void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.14f, 1f);
        }
    }

    private void EnsureEventSystem()
    {
#if UNITY_6000_0_OR_NEWER || UNITY_2023_1_OR_NEWER
        if (FindFirstObjectByType<EventSystem>() != null) return;
#else
        if (FindObjectOfType<EventSystem>() != null) return;
#endif
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    private void LoadDemoArt()
    {
        Texture2D cardSheet = Resources.Load<Texture2D>("DemoArt/DemoCardSheet");
        cardSprites = new Sprite[5];
        if (cardSheet != null)
        {
            int w = cardSheet.width / 5;
            int h = cardSheet.height;
            for (int i = 0; i < 5; i++)
            {
                cardSprites[i] = Sprite.Create(
                    cardSheet,
                    new Rect(i * w, 0, w, h),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }

        Texture2D coinTex = Resources.Load<Texture2D>("DemoArt/DemoCoin");
        if (coinTex != null)
        {
            coinSprite = Sprite.Create(
                coinTex,
                new Rect(0, 0, coinTex.width, coinTex.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        Texture2D sparkSheet = Resources.Load<Texture2D>("DemoArt/DemoSparkSheet");
        sparkSprites = new Sprite[4];
        if (sparkSheet != null)
        {
            int sw = sparkSheet.width / 4;
            int sh = sparkSheet.height;
            for (int i = 0; i < 4; i++)
            {
                sparkSprites[i] = Sprite.Create(
                    sparkSheet,
                    new Rect(i * sw, 0, sw, sh),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }
        }
    }

    private void BuildDemoUI()
    {
        GameObject canvasObj = new GameObject("DemoCanvas");
        mainCanvas = canvasObj.AddComponent<Canvas>();
        mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        mainCanvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // SafeAreaFitter 적용 루트 패널
        GameObject safeRoot = new GameObject("SafeAreaRoot");
        safeRoot.transform.SetParent(canvasObj.transform, false);
        RectTransform safeRt = safeRoot.AddComponent<RectTransform>();
        safeRt.SetStretchFull();
        safeRoot.AddComponent<SafeAreaFitter>();

        // 1. 상단 헤더 바 (타이틀 + Score NumberRoller + BigInt64 Gold HUD + Spark + Cooldown)
        RectTransform topBar = CreatePanel(safeRoot.transform, "TopBar",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, 0f), new Vector2(0f, 76f), new Color(0.09f, 0.12f, 0.20f, 0.94f));

        CreateText(topBar, "Title", "UnityUtilScripts v1.4.0 Demo", 24, FontStyles.Bold,
            new Color(0.49f, 0.83f, 0.99f), TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(400f, 44f));

        // Spark 4프레임 스프라이트 시트 아이콘
        GameObject sparkObj = new GameObject("SparkSpriteAnim");
        sparkObj.transform.SetParent(topBar, false);
        sparkAnimImage = sparkObj.AddComponent<Image>();
        if (sparkSprites != null && sparkSprites.Length > 0) sparkAnimImage.sprite = sparkSprites[0];
        RectTransform sparkRt = sparkAnimImage.rectTransform;
        sparkRt.anchorMin = sparkRt.anchorMax = new Vector2(0.42f, 0.5f);
        sparkRt.sizeDelta = new Vector2(46f, 46f);

        // CooldownTimer 프로그레스 바
        RectTransform cdBg = CreatePanel(topBar, "CooldownBarBg",
            new Vector2(0.55f, 0.5f), new Vector2(0.55f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(150f, 22f), new Color(0.18f, 0.22f, 0.32f, 1f));
        GameObject cdFillObj = new GameObject("Fill");
        cdFillObj.transform.SetParent(cdBg, false);
        cooldownFill = cdFillObj.AddComponent<Image>();
        cooldownFill.color = new Color(0.22f, 0.82f, 0.65f, 1f);
        cooldownFill.type = Image.Type.Filled;
        cooldownFill.fillMethod = Image.FillMethod.Horizontal;
        cooldownFill.rectTransform.SetStretchFull();
        CreateText(cdBg, "CdLabel", "CooldownTimer", 12, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 20f));

        // Score (NumberRoller)
        TextMeshProUGUI scoreTxt = CreateText(topBar, "ScoreText", "Score: 1,200", 20, FontStyles.Bold,
            Color.white, TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-280f, 0f), new Vector2(220f, 40f));
        scoreRoller = scoreTxt.gameObject.AddComponent<NumberRoller>();

        // BigInt64 Gold HUD (FlyToTargetUI 도착 지점)
        goldHudRect = CreatePanel(topBar, "GoldHud",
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
        bigGoldText = CreateText(goldHudRect, "BigGoldText", "9,500", 22, FontStyles.Bold,
            new Color(1f, 0.88f, 0.35f), TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(170f, 40f));

        // 2. 중앙 카드 5장 스테이지 (UI Image 카드 — ObjectCaptureRig의 ScreenSpaceOverlay 캡처 데모!)
        demoCards = new GameObject[5];
        cardImages = new Image[5];
        cardZooms = new ZoomOn[5];
        cardFlashes = new HitFlash[5];

        float spacing = 175f;
        for (int i = 0; i < 5; i++)
        {
            GameObject cardObj = new GameObject($"DemoCard_{i}");
            cardObj.transform.SetParent(safeRoot.transform, false);

            Image img = cardObj.AddComponent<Image>();
            if (cardSprites != null && i < cardSprites.Length) img.sprite = cardSprites[i];
            img.preserveAspect = true;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.56f);
            rt.sizeDelta = new Vector2(150f, 210f);
            rt.anchoredPosition = new Vector2((i - 2) * spacing, 0f);

            ZoomOn z = cardObj.AddComponent<ZoomOn>();
            z.OnTime = 0.65f;
            z.SetScaleEase(ZoomEaseType.EaseOutElasticHold);
            z.bNoColor = true;
            z.b_SavePos = false;
            z.EnsureInit();

            HitFlash hf = cardObj.AddComponent<HitFlash>();

            demoCards[i] = cardObj;
            cardImages[i] = img;
            cardZooms[i] = z;
            cardFlashes[i] = hf;
        }

        // 3. 대화창 (TypewriterText 데모)
        RectTransform dialogBox = CreatePanel(safeRoot.transform, "DialogueBox",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 152f), new Vector2(960f, 64f), new Color(0.08f, 0.11f, 0.18f, 0.92f));
        TextMeshProUGUI dialogTxt = CreateText(dialogBox, "DialogueText", "", 20, FontStyles.Normal,
            Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 52f));
        typewriter = dialogTxt.gameObject.AddComponent<TypewriterText>();

        // 4. 하단 컨트롤 버튼 그리드 (2행 x 5열 = 10개 기능 테스트 버튼)
        RectTransform btnPanel = CreatePanel(safeRoot.transform, "ControlButtons",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 16f), new Vector2(1180f, 124f), new Color(0.07f, 0.09f, 0.15f, 0.88f));

        GridLayoutGroup grid = btnPanel.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(220f, 48f);
        grid.spacing = new Vector2(12f, 10f);
        grid.padding = new RectOffset(16, 16, 10, 10);
        grid.childAlignment = TextAnchor.MiddleCenter;

        CreateDemoButton(btnPanel, "BlackHole Swap", new Color(0.45f, 0.22f, 0.78f), OnClickBlackHole);
        CreateDemoButton(btnPanel, "Tornado Sweep", new Color(0.14f, 0.55f, 0.72f), OnClickTornado);
        CreateDemoButton(btnPanel, "ZoomOn ElasticHold", new Color(0.16f, 0.62f, 0.45f), OnClickZoomOn);
        CreateDemoButton(btnPanel, "HitFlash + Shake", new Color(0.78f, 0.25f, 0.30f), OnClickImpact);
        CreateDemoButton(btnPanel, "Coins + BigInt64", new Color(0.78f, 0.56f, 0.14f), OnClickCoinsAndBigInt);

        CreateDemoButton(btnPanel, "Typewriter Next", new Color(0.24f, 0.42f, 0.72f), OnClickTypewriter);
        CreateDemoButton(btnPanel, "Toast Message", new Color(0.35f, 0.38f, 0.50f), OnClickToast);
        CreateDemoButton(btnPanel, "Save (JSON)", new Color(0.20f, 0.52f, 0.42f), OnClickSave);
        CreateDemoButton(btnPanel, "Load (JSON)", new Color(0.25f, 0.46f, 0.58f), OnClickLoad);
        CreateDemoButton(btnPanel, "SceneFader Shuffle", new Color(0.42f, 0.30f, 0.55f), OnClickFadeShuffle);

        // FlyToTargetUI 컴포넌트 생성
        flyToTarget = gameObject.AddComponent<FlyToTargetUI>();
    }

    private void SetupCaptureEffects()
    {
        captureRig = gameObject.AddComponent<ObjectCaptureRig>();
        captureRig.SetTargets(demoCards);

        blackHoleEffect = gameObject.AddComponent<ObjectBlackHoleEffect>();
        blackHoleEffect.SetCaptureRig(captureRig);
        for (int i = 0; i < blackHoleEffect.EjectSettings.perTargetTimings.Length; i++)
            blackHoleEffect.EjectSettings.perTargetTimings[i].Complete_Bomb = true;

        tornadoEffect = gameObject.AddComponent<ObjectTornadoEffect>();
        tornadoEffect.SetCaptureRig(captureRig);
        for (int i = 0; i < tornadoEffect.DropDownSettings.perTargetTimings.Length; i++)
            tornadoEffect.DropDownSettings.perTargetTimings[i].Complete_Bomb = true;
    }

    // ====== 버튼 핸들러 ======

    private void OnClickBlackHole()
    {
        if (blackHoleEffect.IsPlaying || tornadoEffect.IsPlaying) return;
        blackHoleEffect.PlaySwap(
            onSwapTargets: ShuffleCardVisuals,
            onComplete: () => ToastMessage.Show("BlackHole Swap 완료!", 1.2f));
    }

    private void OnClickTornado()
    {
        if (blackHoleEffect.IsPlaying || tornadoEffect.IsPlaying) return;
        tornadoEffect.PlaySwap(
            onSwapTargets: ShuffleCardVisuals,
            onComplete: () => ToastMessage.Show("Tornado 3D 공전 완료!", 1.2f));
    }

    private void OnClickZoomOn()
    {
        for (int i = 0; i < cardZooms.Length; i++)
        {
            cardZooms[i].delay = i * 0.06f;
            cardZooms[i].PlayForward();
        }
    }

    private void OnClickImpact()
    {
        CameraShake.ShakeMain(0.45f, 0.3f);
        HitStop.Trigger(0.05f, 0.05f);
        for (int i = 0; i < cardFlashes.Length; i++)
            cardFlashes[i].Flash(Color.white, 0.08f, 2);

        FloatingTextSpawner.SpawnAtScreen(
            new Vector2(Screen.width * 0.5f, Screen.height * 0.62f),
            "CRITICAL HIT!",
            new Color(1f, 0.35f, 0.35f),
            1.3f);
    }

    private void OnClickCoinsAndBigInt()
    {
        Vector2 startScreen = new Vector2(Screen.width * 0.5f, Screen.height * 0.52f);
        flyToTarget.PlayFromScreen(
            startScreen,
            goldHudRect,
            count: 8,
            icon: coinSprite,
            onEachArrive: () => EventBus.Publish(new DemoScoreEvent { Delta = 250 }));

        // BigInt64 단위 상승 테스트 (10000 = 1A, 10000A = 1B ...)
        BigInt64 bonus = bigGold < 10000 ? new BigInt64(2500) : bigGold * 10;
        bigGold += bonus;
        RefreshBigGoldDisplay();

        FloatingTextSpawner.SpawnAtScreen(
            startScreen + new Vector2(0f, 30f),
            "+" + bonus.ToDisplayString(2),
            new Color(1f, 0.9f, 0.3f),
            1.15f);
    }

    private void OnClickTypewriter()
    {
        if (typewriter.IsTyping)
        {
            typewriter.Skip();
            return;
        }
        dialogueIndex = (dialogueIndex + 1) % sampleDialogues.Length;
        typewriter.Play(sampleDialogues[dialogueIndex]);
    }

    private void OnClickToast()
    {
        ToastMessage.Show($"현재 골드: {bigGold.ToDisplayString(2)} / 점수: {totalScore.ToCommaString()}", 1.8f);
    }

    private void OnClickSave()
    {
        var save = new DemoSaveData { score = totalScore, bigGoldText = bigGold.ToDisplayString(2) };
        bool ok = JsonSaveSystem.Save("util_demo", save, obfuscate: true);
        ToastMessage.Show(ok ? "JSON 세이브 완료! (난독화 저장)" : "세이브 실패", 1.5f);
    }

    private void OnClickLoad()
    {
        if (JsonSaveSystem.TryLoad("util_demo", out DemoSaveData loaded, obfuscate: true))
        {
            totalScore = loaded.score;
            scoreRoller.RollTo(totalScore, 0.5f);
            if (BigInt64.TryParse(loaded.bigGoldText, out BigInt64 parsed))
                bigGold = parsed;
            RefreshBigGoldDisplay();
            ToastMessage.Show($"불러오기 성공! ({loaded.bigGoldText})", 1.5f);
        }
        else
        {
            ToastMessage.Show("저장된 세이브가 없습니다. 먼저 Save를 눌러주세요.", 1.6f);
        }
    }

    private void OnClickFadeShuffle()
    {
        SceneFader.FadeTransition(() =>
        {
            ShuffleCardVisuals();
        }, 0.28f, Color.black, () => ToastMessage.Show("SceneFader 전환 완료!", 1.2f));
    }

    private void OnScoreEvent(DemoScoreEvent evt)
    {
        totalScore += evt.Delta;
        scoreRoller.RollTo(totalScore, 0.4f);
    }

    private void ShuffleCardVisuals()
    {
        if (cardSprites == null || cardSprites.Length == 0) return;
        cardSprites.Shuffle();
        for (int i = 0; i < cardImages.Length; i++)
            cardImages[i].sprite = cardSprites[i % cardSprites.Length];
    }

    private void RefreshBigGoldDisplay()
    {
        if (bigGoldText != null)
            bigGoldText.text = bigGold.ToDisplayString(2);
    }

    // ====== UI 빌더 헬퍼 ======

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

    private TextMeshProUGUI CreateText(
        Transform parent, string name, string content, float fontSize, FontStyles style,
        Color color, TextAlignmentOptions align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (runtimeKoreanFontAsset != null) tmp.font = runtimeKoreanFontAsset;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return tmp;
    }

    private void CreateDemoButton(Transform parent, string label, Color bgColor, Action onClick)
    {
        GameObject btnObj = new GameObject("Btn_" + label);
        btnObj.transform.SetParent(parent, false);

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());
        btnObj.AddComponent<ButtonFeedback>();

        CreateText(btnObj.transform, "Label", label, 16, FontStyles.Bold, Color.white,
            TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }
}
