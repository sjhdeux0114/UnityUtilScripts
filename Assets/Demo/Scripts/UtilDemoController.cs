using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UnityUtilScripts 패키지의 핵심 기능들을 한 화면에서 바로 테스트할 수 있는 인터랙티브 데모 컨트롤러.
/// 프리팹(Assets/Demo/Prefabs/UtilDemoRoot.prefab)에 모든 UI/카드/컴포넌트가 미리 구성되어 있어
/// 씬을 열기만 해도 구성을 한눈에 확인할 수 있다.
/// </summary>
public class UtilDemoController : MonoBehaviour
{
    [Header("WebGL 빌드 포함용 쉐이더 및 한글 폰트")]
    [SerializeField] private Shader blackHoleShader;
    [SerializeField] private Shader tornadoShader;
    [SerializeField] private Font koreanFont;

    [Header("데모 스프라이트 에셋")]
    [SerializeField] private Sprite[] cardSprites;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private Sprite[] sparkSprites;

    [Header("스테이지 카드 & 컴포넌트")]
    [SerializeField] private GameObject[] demoCards;
    [SerializeField] private Image[] cardImages;
    [SerializeField] private ZoomOn[] cardZooms;
    [SerializeField] private HitFlash[] cardFlashes;

    [Header("이펙트 컴포넌트")]
    [SerializeField] private ObjectCaptureRig captureRig;
    [SerializeField] private ObjectBlackHoleEffect blackHoleEffect;
    [SerializeField] private ObjectTornadoEffect tornadoEffect;
    [SerializeField] private FlyToTargetUI flyToTarget;

    [Header("HUD & 대화창 UI")]
    [SerializeField] private RectTransform goldHudRect;
    [SerializeField] private NumberRoller scoreRoller;
    [SerializeField] private Text bigGoldText;
    [SerializeField] private TypewriterText typewriter;
    [SerializeField] private Image cooldownFill;
    [SerializeField] private Image sparkAnimImage;

    [Header("컨트롤 버튼")]
    [SerializeField] private Button btnBlackHole;
    [SerializeField] private Button btnTornado;
    [SerializeField] private Button btnZoomOn;
    [SerializeField] private Button btnImpact;
    [SerializeField] private Button btnCoins;
    [SerializeField] private Button btnTypewriter;
    [SerializeField] private Button btnToast;
    [SerializeField] private Button btnSave;
    [SerializeField] private Button btnLoad;
    [SerializeField] private Button btnFadeShuffle;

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

    private CooldownTimer demoCooldown = new CooldownTimer(3.0f, startReady: false);
    private BigInt64 bigGold = new BigInt64(9500);
    private long totalScore = 1200;
    private int dialogueIndex;
    private float sparkTimer;
    private int sparkFrame;

    private readonly string[] sampleDialogues =
    {
        "안녕하세요! <color=#7DD3FC>UnityUtilScripts v1.4</color> 인터랙티브 데모입니다.",
        "아래 버튼으로 <color=#FDE047>BlackHole / Tornado / ZoomOn / BigInt64</color> 등을 바로 테스트해 보세요!",
        "버튼을 다시 누르면 <color=#86EFAC>TypewriterText.Skip()</color>으로 즉시 전체 출력됩니다."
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
        if (koreanFont != null)
            ToastMessage.SetFallbackFont(koreanFont);

        BindButtons();

        if (scoreRoller != null) scoreRoller.SetImmediate(totalScore);
        RefreshBigGoldDisplay();
        if (typewriter != null) typewriter.Play(sampleDialogues[0]);
    }

    private void Update()
    {
        // CooldownTimer 실시간 데모 (3초 주기 자동 리셋)
        demoCooldown.TickAndAutoReset(Time.deltaTime);
        if (cooldownFill != null)
            cooldownFill.fillAmount = demoCooldown.Progress;

        // 4프레임 스파크 스프라이트 시트 애니메이션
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

    private void BindButtons()
    {
        Bind(btnBlackHole, OnClickBlackHole);
        Bind(btnTornado, OnClickTornado);
        Bind(btnZoomOn, OnClickZoomOn);
        Bind(btnImpact, OnClickImpact);
        Bind(btnCoins, OnClickCoinsAndBigInt);
        Bind(btnTypewriter, OnClickTypewriter);
        Bind(btnToast, OnClickToast);
        Bind(btnSave, OnClickSave);
        Bind(btnLoad, OnClickLoad);
        Bind(btnFadeShuffle, OnClickFadeShuffle);
    }

    private static void Bind(Button btn, Action handler)
    {
        if (btn == null) return;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => handler?.Invoke());
    }

    // ====== 버튼 핸들러 ======

    public void OnClickBlackHole()
    {
        if (blackHoleEffect == null) return;
        if (blackHoleEffect.IsPlaying || (tornadoEffect != null && tornadoEffect.IsPlaying)) return;

        blackHoleEffect.PlaySwap(
            onSwapTargets: ShuffleCardVisuals,
            onComplete: () => ToastMessage.Show("BlackHole Swap 완료!", 1.2f));
    }

    public void OnClickTornado()
    {
        if (tornadoEffect == null) return;
        if (tornadoEffect.IsPlaying || (blackHoleEffect != null && blackHoleEffect.IsPlaying)) return;

        tornadoEffect.PlaySwap(
            onSwapTargets: ShuffleCardVisuals,
            onComplete: () => ToastMessage.Show("Tornado 3D 공전 완료!", 1.2f));
    }

    public void OnClickZoomOn()
    {
        if (cardZooms == null) return;
        for (int i = 0; i < cardZooms.Length; i++)
        {
            if (cardZooms[i] == null) continue;
            cardZooms[i].delay = i * 0.06f;
            cardZooms[i].PlayForward();
        }
    }

    public void OnClickImpact()
    {
        CameraShake.ShakeMain(0.45f, 0.3f);
        HitStop.Trigger(0.05f, 0.05f);
        if (cardFlashes != null)
        {
            for (int i = 0; i < cardFlashes.Length; i++)
                if (cardFlashes[i] != null) cardFlashes[i].Flash(Color.white, 0.08f, 2);
        }

        FloatingTextSpawner.SpawnAtScreen(
            new Vector2(Screen.width * 0.5f, Screen.height * 0.62f),
            "CRITICAL HIT!",
            new Color(1f, 0.35f, 0.35f),
            1.3f);
    }

    public void OnClickCoinsAndBigInt()
    {
        Vector2 startScreen = new Vector2(Screen.width * 0.5f, Screen.height * 0.52f);
        if (flyToTarget != null && goldHudRect != null)
        {
            flyToTarget.PlayFromScreen(
                startScreen,
                goldHudRect,
                count: 8,
                icon: coinSprite,
                onEachArrive: () => EventBus.Publish(new DemoScoreEvent { Delta = 250 }));
        }

        BigInt64 bonus = bigGold < 10000 ? new BigInt64(2500) : bigGold * 10;
        bigGold += bonus;
        RefreshBigGoldDisplay();

        FloatingTextSpawner.SpawnAtScreen(
            startScreen + new Vector2(0f, 30f),
            "+" + bonus.ToDisplayString(2),
            new Color(1f, 0.9f, 0.3f),
            1.15f);
    }

    public void OnClickTypewriter()
    {
        if (typewriter == null) return;
        if (typewriter.IsTyping)
        {
            typewriter.Skip();
            return;
        }
        dialogueIndex = (dialogueIndex + 1) % sampleDialogues.Length;
        typewriter.Play(sampleDialogues[dialogueIndex]);
    }

    public void OnClickToast()
    {
        ToastMessage.Show($"현재 골드: {bigGold.ToDisplayString(2)} / 점수: {totalScore.ToCommaString()}", 1.8f);
    }

    public void OnClickSave()
    {
        var save = new DemoSaveData { score = totalScore, bigGoldText = bigGold.ToDisplayString(2) };
        bool ok = JsonSaveSystem.Save("util_demo", save, obfuscate: true);
        ToastMessage.Show(ok ? "JSON 세이브 완료! (난독화 저장)" : "세이브 실패", 1.5f);
    }

    public void OnClickLoad()
    {
        if (JsonSaveSystem.TryLoad("util_demo", out DemoSaveData loaded, obfuscate: true))
        {
            totalScore = loaded.score;
            if (scoreRoller != null) scoreRoller.RollTo(totalScore, 0.5f);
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

    public void OnClickFadeShuffle()
    {
        SceneFader.FadeTransition(
            ShuffleCardVisuals,
            0.28f,
            Color.black,
            () => ToastMessage.Show("SceneFader 전환 완료!", 1.2f));
    }

    private void OnScoreEvent(DemoScoreEvent evt)
    {
        totalScore += evt.Delta;
        if (scoreRoller != null) scoreRoller.RollTo(totalScore, 0.4f);
    }

    private void ShuffleCardVisuals()
    {
        if (cardSprites == null || cardSprites.Length == 0 || cardImages == null) return;
        cardSprites.Shuffle();
        for (int i = 0; i < cardImages.Length; i++)
        {
            if (cardImages[i] != null)
                cardImages[i].sprite = cardSprites[i % cardSprites.Length];
        }
    }

    private void RefreshBigGoldDisplay()
    {
        if (bigGoldText != null)
            bigGoldText.text = bigGold.ToDisplayString(2);
    }
}
