using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Net;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEngine.Networking;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Aura
{
    public sealed class AuraOverlayBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindObjectOfType<AuraOverlayBootstrap>() != null) return;
            var go = new GameObject("Aura Overlay");
            DontDestroyOnLoad(go);
            go.AddComponent<AuraOverlayBootstrap>();
        }

        private AuraOverlayController controller;

        private void Awake()
        {
            controller = gameObject.AddComponent<AuraOverlayController>();
        }
    }

    public sealed class AuraOverlayController : MonoBehaviour
    {
        private const string SaveKey = "Aura.Total";
        private const string DefaultChannelUrl = "https://www.twitch.tv/popout/lui_trix/chat?popout=";
        private const string TwitchWebSocketUrl = "wss://irc-ws.chat.twitch.tv:443";
        private const string TwitchClientId = "ew9j2rbmn2z50313b6nue0veqaw679";
        private const string RedirectUri = "http://localhost:3000";
        private const string AccessTokenKey = "Aura.Twitch.AccessToken";
        private const string LoginKey = "Aura.Twitch.Login";
        private const string ChannelKey = "Aura.Twitch.Channel";
        private const string AuraPhraseKey = "Aura.TriggerPhrase";
        private const string AuraRemovePhraseKey = "Aura.RemoveTriggerPhrase";

        private static readonly string[] RankAdjectives = { "Новичок", "Чатовый", "Эфирный", "Клипнутый", "Рейдовый", "Подписочный", "Донатный", "Мемный", "Неоновый", "Космический" };
        private static readonly string[] RankRealms = { "стрима", "Twitch", "чата", "эфира", "сабпоезда", "рейда", "клип-цеха", "донатной башни", "мемной империи", "онлайн-вселенной" };
        private static readonly string[] RankTitles = {
            "зритель", "чаттер", "первый фолловер", "охотник за клипами", "собиратель эмотов", "повелитель !команд", "мастер приветствий", "легенда чата", "мемный двигатель", "генератор хайпа",
            "король рейдов", "магистр подписок", "донатный магнат", "укротитель ботов", "защитник чата", "главный по LUL", "рыцарь Pog", "хранитель KEKW", "архивариус клипов", "режиссёр реакций",
            "мастер панчлайнов", "чемпион каток", "босс последнего уровня", "снайпер хэдшотов", "спидраннер очереди", "коллекционер побед", "повелитель лута", "разрушитель меты", "чемпион Just Chatting", "звезда IRL",
            "властелин микрофона", "повелитель вебки", "укротитель OBS", "инженер оверлеев", "повелитель битрейта", "заклинатель FPS", "охотник на лаги", "победитель дисконнектов", "укротитель задержки", "враг чёрного экрана",
            "капитан трансляции", "администратор хаоса", "директор цирка", "главный по приколам", "поставщик кринжа", "сертифицированный душнила", "профессиональный рофлер", "чемпион неловких пауз", "мастер внезапного крика", "эксперт по фейлам",
            "король неловких моментов", "барон бесконечных каток", "граф ночных эфиров", "герцог донатных алертов", "маркиз мемных вставок", "князь чатовых баек", "султан сабпоездов", "шериф модерации", "детектив спамеров", "адвокат lurker-ов",
            "посол сообщества", "мэр виртуального чата", "президент рейд-поездов", "премьер-министр хайпа", "генерал модераторов", "адмирал зрительского флота", "командир клип-отряда", "основатель мемной империи", "архитектор эфира", "создатель легенд",
            "икона Twitch", "лицо трансляции", "голос сообщества", "сердце чата", "душа рейда", "мотор сабпоезда", "батарейка стрима", "вечный онлайн", "неофициальный соведущий", "главный любимчик чата",
            "ходячий хайлайт", "машина контента", "фабрика мемов", "магнит зрителей", "притягиватель рейдов", "генератор сабов", "повелитель онлайна", "повелитель уведомлений", "легенда рекомендаций", "разрушитель Twitch-метрик",
            "бог чата", "бог клипов", "бог рейдов", "бог сабок", "бог донатов", "бог эмотов", "бог оверлеев", "бог эфира", "абсолютный стример", "финальный босс Twitch"
        };
        private static string GetAuraRankName(int rank)
        {
            int index = Mathf.Clamp(rank - 1, 0, 9999);
            int prefixIndex = index / 100;
            int titleIndex = index % 100;
            return RankAdjectives[prefixIndex / 10] + " " + RankRealms[prefixIndex % 10] + " — " + RankTitles[titleIndex];
        }
        private static string BuildAuraRankList()
        {
            var lines = new StringBuilder();
            lines.AppendLine("ОТРИЦАТЕЛЬНАЯ АУРА — 5 СТЕПЕНЕЙ СТРИМЕРСКОГО ПОЗОРА");
            lines.AppendLine("−1  🤡 Опозорившийся в чате");
            lines.AppendLine("−5  🥴 Посмешище чата");
            lines.AppendLine("−10 💀 Кринж эфира");
            lines.AppendLine("−25 🗑️ Позор стримерского сообщества");
            lines.AppendLine("−50 ☠️ Легендарный провал трансляции");
            lines.AppendLine();
            lines.AppendLine("ПОЛОЖИТЕЛЬНАЯ АУРА — 10 000 РАНГОВ СТРИМЕРА");
            for (int i = 1; i <= 10000; i++) lines.AppendLine(i.ToString("00000") + "  " + GetAuraRankName(i));
            return lines.ToString();
        }

        private readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();
        private ClientWebSocket socket;
        private CancellationTokenSource cancellation;
        private Task receiveTask;
        private Canvas canvas;
        private GameObject panel;
        private GameObject evolutionPanel;
        private InputField channelInput;
        private InputField auraPhraseInput;
        private InputField auraRemovePhraseInput;
        private string auraRemovePhrase = "-1000 аура";
        private Text auraNoticeText;
        private Text auraStageText;
        private Text auraProgressText;
        private Image auraProgressFill;
        private Coroutine auraProgressAnimation;
        private float displayedAuraProgress;
        private RectTransform auraCounterTransform;
        private Vector3 auraCounterRestScale = Vector3.one;
        private Coroutine auraAnimation;
        private string auraPhrase = "+1000 аура";
        private string accessToken;
        private string twitchLogin;
        private bool authInProgress;
        private Text statusText;
        private Text auraText;
        private Text chatText;
        private RectTransform chatRowsRoot;
        private ScrollRect chatScroll;
        private readonly Dictionary<string, Sprite> avatarCache = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, List<Image>> avatarTargets = new Dictionary<string, List<Image>>();
        private readonly HashSet<string> avatarRequests = new HashSet<string>();
        private readonly Dictionary<string, float> avatarRetryAfter = new Dictionary<string, float>();
        private Text achievementText;
        private ScrollRect rankScroll;
        private Text rankListText;
        private RectTransform rankListTextRect;
        private const int RankListLineCount = 10008;
        private const int RankListWindowLines = 24;
        private const float RankListLineHeight = 18f;
        private int aura;
        private bool isConnecting;
        private bool isConnected;
        private bool joinRequested;
        private string currentChannel = "lui_trix";

        private void Awake()
        {
            // Keep the Unity player loop alive while another application is focused.
            // This lets queued Twitch messages update the overlay and avatar requests
            // finish without requiring the user to switch back to the game.
            Application.runInBackground = true;
            Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Normal;
            Application.targetFrameRate = 30;

            aura = PlayerPrefs.GetInt(SaveKey, 0);
            BuildUi();
            RefreshAura();
            accessToken = PlayerPrefs.GetString(AccessTokenKey, "");
            twitchLogin = PlayerPrefs.GetString(LoginKey, "");
            auraPhrase = PlayerPrefs.GetString(AuraPhraseKey, "+1000 аура");
            auraRemovePhrase = PlayerPrefs.GetString(AuraRemovePhraseKey, "-1000 аура");
            SetStatus(string.IsNullOrEmpty(accessToken) ? "Нужно войти через Twitch" : "Twitch: " + twitchLogin + " (автоподключение…)");
            if (!string.IsNullOrEmpty(accessToken) && !string.IsNullOrEmpty(twitchLogin))
                Invoke(nameof(AutoStartChat), 1f);
        }

        private void AutoStartChat()
        {
            if (cancellation == null && !string.IsNullOrEmpty(accessToken) && !string.IsNullOrEmpty(twitchLogin))
                StartChat();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame && panel != null)
            {
                bool showPanels = !panel.activeSelf;
                panel.SetActive(showPanels);
                if (evolutionPanel != null) evolutionPanel.SetActive(showPanels);
            }

            while (mainThreadQueue.TryDequeue(out var action))
                action?.Invoke();
        }

        private void OnDestroy()
        {
            StopChat();
        }

        private void BuildUi()
        {
            EnsureEventSystem();
            var canvasObject = new GameObject("Aura Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            CreateBackdrop(canvasObject.transform);

            var topAuraPanel = MakePanel(canvasObject.transform, "Aura Counter Top", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(620, 112), new Color(0.055f, 0.035f, 0.13f, 0.96f));
            var topRect = topAuraPanel.GetComponent<RectTransform>(); topRect.pivot = new Vector2(0.5f, 1f);
            var topTitle = MakeText(topAuraPanel.transform, "✦  TWITCH AURA  ✦", 17, FontStyle.Bold, new Vector2(0, -8), new Vector2(580, 28), TextAnchor.MiddleCenter);
            topTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f); topTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f); topTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            topTitle.color = new Color(0.72f, 0.62f, 1f);
            auraText = MakeText(topAuraPanel.transform, "АУРА  0", 34, FontStyle.Bold, new Vector2(0, -38), new Vector2(580, 54), TextAnchor.MiddleCenter);
            auraText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); auraText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); auraText.rectTransform.pivot = new Vector2(0.5f, 0.5f); auraText.rectTransform.anchoredPosition = new Vector2(0, -7);
            auraCounterTransform = auraText.rectTransform;
            MakeButton(topAuraPanel.transform, "Сбросить до 0", new Vector2(0, -90), new Vector2(150, 26), ResetAura);
            var resetButton = topAuraPanel.transform.Find("Сбросить до 0");
            if (resetButton != null) { var rr = resetButton.GetComponent<RectTransform>(); rr.anchorMin = new Vector2(0.5f, 1f); rr.anchorMax = new Vector2(0.5f, 1f); rr.pivot = new Vector2(0.5f, 1f); }

            panel = MakePanel(canvasObject.transform, "Twitch Chat", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-285, -115), new Vector2(560, 650), new Color(0.035f, 0.045f, 0.075f, 0.97f));
            panel.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            var title = MakeText(panel.transform, "AURA  /  TWITCH CHAT", 25, FontStyle.Bold, new Vector2(16, -14), new Vector2(520, 42), TextAnchor.MiddleLeft);
            title.color = new Color(0.72f, 0.55f, 1f);

            MakeButton(panel.transform, "Войти через Twitch", new Vector2(16, -64), new Vector2(220, 36), BeginTwitchLogin);
            statusText = MakeText(panel.transform, "Не авторизован", 14, FontStyle.Normal, new Vector2(246, -64), new Vector2(298, 36), TextAnchor.MiddleLeft);
            channelInput = MakeInput(panel.transform, PlayerPrefs.GetString(ChannelKey, DefaultChannelUrl), new Vector2(16, -108), new Vector2(370, 42));
            MakeButton(panel.transform, "Подключить", new Vector2(396, -108), new Vector2(148, 42), StartChat);
            MakeText(panel.transform, "Фраза для +1 ауры", 14, FontStyle.Bold, new Vector2(16, -156), new Vector2(170, 36), TextAnchor.MiddleLeft);
            auraPhraseInput = MakeInput(panel.transform, PlayerPrefs.GetString(AuraPhraseKey, "+1000 аура"), new Vector2(178, -156), new Vector2(208, 36));
            auraPhrase = auraPhraseInput.text;
            auraPhraseInput.onValueChanged.AddListener(value => { auraPhrase = value; PlayerPrefs.SetString(AuraPhraseKey, value); });
            MakeText(panel.transform, "Фраза для −1 ауры", 13, FontStyle.Bold, new Vector2(16, -196), new Vector2(170, 30), TextAnchor.MiddleLeft);
            auraRemovePhraseInput = MakeInput(panel.transform, PlayerPrefs.GetString(AuraRemovePhraseKey, "-1000 аура"), new Vector2(178, -196), new Vector2(208, 34));
            auraRemovePhrase = auraRemovePhraseInput.text;
            auraRemovePhraseInput.onValueChanged.AddListener(value => { auraRemovePhrase = value; PlayerPrefs.SetString(AuraRemovePhraseKey, value); });
            MakeButton(panel.transform, "Стоп", new Vector2(396, -156), new Vector2(148, 36), StopChat);
            achievementText = MakeText(panel.transform, "", 16, FontStyle.Bold, new Vector2(16, -238), new Vector2(520, 26), TextAnchor.MiddleLeft);
            MakeText(panel.transform, "СООБЩЕНИЯ ЧАТА", 15, FontStyle.Bold, new Vector2(16, -268), new Vector2(520, 28), TextAnchor.MiddleLeft);
            var scrollObject = new GameObject("Chat Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
            scrollObject.transform.SetParent(panel.transform, false);
            var scrollRect = scrollObject.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0, 1); scrollRect.anchorMax = new Vector2(0, 1); scrollRect.pivot = new Vector2(0, 1);
            scrollRect.anchoredPosition = new Vector2(16, -302); scrollRect.sizeDelta = new Vector2(520, 318);
            scrollObject.GetComponent<Image>().color = new Color(0.08f, 0.085f, 0.12f, 1f);
            scrollObject.GetComponent<Mask>().showMaskGraphic = false;
            var contentObject = new GameObject("Messages", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(scrollObject.transform, false);
            chatRowsRoot = contentObject.GetComponent<RectTransform>();
            chatRowsRoot.anchorMin = new Vector2(0, 1); chatRowsRoot.anchorMax = new Vector2(1, 1); chatRowsRoot.pivot = new Vector2(0.5f, 1);
            chatRowsRoot.anchoredPosition = Vector2.zero; chatRowsRoot.sizeDelta = Vector2.zero;
            var layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 6, 6); layout.spacing = 5; layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            chatScroll = scrollObject.GetComponent<ScrollRect>();
            chatScroll.content = chatRowsRoot; chatScroll.viewport = scrollRect; chatScroll.horizontal = false; chatScroll.vertical = true; chatScroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(panel.transform, "F1 — скрыть/показать чат. Сбор ауры продолжится в фоне.", 12, FontStyle.Italic, new Vector2(16, -625), new Vector2(520, 20), TextAnchor.MiddleLeft);

            evolutionPanel = MakePanel(canvasObject.transform, "Aura Evolution", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(285, -115), new Vector2(520, 650), new Color(0.025f, 0.018f, 0.075f, 0.97f));
            evolutionPanel.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            var evolutionTitle = MakeText(evolutionPanel.transform, "ЭВОЛЮЦИЯ АУРЫ", 21, FontStyle.Bold, new Vector2(18, -16), new Vector2(484, 40), TextAnchor.MiddleCenter);
            evolutionTitle.color = new Color(0.78f, 0.58f, 1f);
            auraStageText = MakeText(evolutionPanel.transform, "🐾 Начинающий", 24, FontStyle.Bold, new Vector2(18, -90), new Vector2(484, 150), TextAnchor.MiddleCenter);
            MakeText(evolutionPanel.transform, "10 000 РАНГОВ · ТВОЙ ПРОГРЕСС", 14, FontStyle.Bold, new Vector2(18, -252), new Vector2(484, 26), TextAnchor.MiddleCenter);
            var progressBackground = new GameObject("Aura XP Bar Background", typeof(RectTransform), typeof(Image));
            progressBackground.transform.SetParent(evolutionPanel.transform, false);
            var progressBackgroundRect = progressBackground.GetComponent<RectTransform>();
            progressBackgroundRect.anchorMin = new Vector2(0, 1); progressBackgroundRect.anchorMax = new Vector2(0, 1); progressBackgroundRect.pivot = new Vector2(0, 1);
            progressBackgroundRect.anchoredPosition = new Vector2(34, -282); progressBackgroundRect.sizeDelta = new Vector2(452, 18);
            progressBackground.GetComponent<Image>().color = new Color(0.10f, 0.075f, 0.17f, 1f);
            var progressFillObject = new GameObject("Aura XP Bar Fill", typeof(RectTransform), typeof(Image));
            progressFillObject.transform.SetParent(progressBackground.transform, false);
            var progressFillRect = progressFillObject.GetComponent<RectTransform>();
            progressFillRect.anchorMin = Vector2.zero; progressFillRect.anchorMax = Vector2.one; progressFillRect.pivot = new Vector2(0.5f, 0.5f);
            progressFillRect.offsetMin = Vector2.zero; progressFillRect.offsetMax = Vector2.zero;
            auraProgressFill = progressFillObject.GetComponent<Image>();
            auraProgressFill.type = Image.Type.Filled; auraProgressFill.fillMethod = Image.FillMethod.Horizontal; auraProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            auraProgressFill.fillAmount = 0f; auraProgressFill.color = new Color(0.45f, 0.22f, 1f, 1f);
            auraProgressText = MakeText(evolutionPanel.transform, "0 / 10 XP до следующего ранга", 12, FontStyle.Bold, new Vector2(18, -304), new Vector2(484, 22), TextAnchor.MiddleCenter);
            var rankScrollObject = new GameObject("Aura Rank Scroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            rankScrollObject.transform.SetParent(evolutionPanel.transform, false);
            var rankViewport = rankScrollObject.GetComponent<RectTransform>();
            rankViewport.anchorMin = new Vector2(0, 1); rankViewport.anchorMax = new Vector2(0, 1); rankViewport.pivot = new Vector2(0, 1);
            rankViewport.anchoredPosition = new Vector2(18, -334); rankViewport.sizeDelta = new Vector2(484, 288);
            rankScrollObject.GetComponent<Image>().color = new Color(0.06f, 0.045f, 0.11f, 0.9f);
            rankScrollObject.GetComponent<Mask>().showMaskGraphic = false;
            var rankContent = new GameObject("Aura Rank List", typeof(RectTransform));
            rankContent.transform.SetParent(rankScrollObject.transform, false);
            var rankContentRect = rankContent.GetComponent<RectTransform>();
            rankContentRect.anchorMin = new Vector2(0, 1); rankContentRect.anchorMax = new Vector2(1, 1); rankContentRect.pivot = new Vector2(0.5f, 1);
            rankContentRect.anchoredPosition = Vector2.zero; rankContentRect.sizeDelta = new Vector2(0, RankListLineCount * RankListLineHeight);
            var rankTextObject = new GameObject("Visible Rank Lines", typeof(RectTransform), typeof(Text));
            rankTextObject.transform.SetParent(rankContent.transform, false);
            rankListTextRect = rankTextObject.GetComponent<RectTransform>();
            rankListTextRect.anchorMin = new Vector2(0, 1); rankListTextRect.anchorMax = new Vector2(1, 1); rankListTextRect.pivot = new Vector2(0.5f, 1);
            rankListTextRect.sizeDelta = new Vector2(0, RankListWindowLines * RankListLineHeight);
            rankListText = rankTextObject.GetComponent<Text>();
            rankListText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rankListText.fontSize = 13; rankListText.lineSpacing = 1.15f; rankListText.alignment = TextAnchor.UpperLeft;
            rankListText.color = new Color(0.88f, 0.84f, 1f); rankListText.horizontalOverflow = HorizontalWrapMode.Wrap;
            rankListText.verticalOverflow = VerticalWrapMode.Overflow; rankListText.supportRichText = false;
            rankScroll = rankScrollObject.GetComponent<ScrollRect>();
            rankScroll.content = rankContentRect; rankScroll.viewport = rankViewport; rankScroll.horizontal = false; rankScroll.vertical = true;
            rankScroll.movementType = ScrollRect.MovementType.Clamped;
            rankScroll.onValueChanged.AddListener(_ => RefreshRankListWindow());
            RefreshRankListWindow();

            auraNoticeText = MakeText(canvasObject.transform, "", 30, FontStyle.Bold, Vector2.zero, new Vector2(700, 70), TextAnchor.MiddleCenter);
            auraNoticeText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            auraNoticeText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            auraNoticeText.rectTransform.pivot = new Vector2(0.5f, 1f);
            auraNoticeText.rectTransform.anchoredPosition = new Vector2(0, -18);
            auraNoticeText.gameObject.SetActive(false);
        }

        private void CreateBackdrop(Transform parent)
        {
            var backgroundObject = new GameObject("Aura Nebula Background", typeof(RectTransform), typeof(Image));
            backgroundObject.transform.SetParent(parent, false);
            backgroundObject.transform.SetAsFirstSibling();
            var backgroundRect = backgroundObject.GetComponent<RectTransform>();
            backgroundRect.anchorMin = Vector2.zero; backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero; backgroundRect.offsetMax = Vector2.zero;
            var texture = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float nx = x / 255f, ny = y / 255f;
                float glow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.52f, 0.58f)) * 1.15f);
                float sideGlow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.12f, 0.22f)) * 1.5f);
                Color color = Color.Lerp(new Color(0.008f, 0.012f, 0.035f), new Color(0.075f, 0.025f, 0.16f), glow * 0.7f);
                color = Color.Lerp(color, new Color(0.02f, 0.12f, 0.2f), sideGlow * 0.28f);
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
            texture.Apply();
            backgroundObject.GetComponent<Image>().sprite = Sprite.Create(texture, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            backgroundObject.GetComponent<Image>().raycastTarget = false;
            var glowTexture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            glowTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float distance = Vector2.Distance(new Vector2(x / 127f, y / 127f), new Vector2(0.5f, 0.5f)) * 2f;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f) * 0.34f;
                glowTexture.SetPixel(x, y, new Color(0.48f, 0.22f, 1f, alpha));
            }
            glowTexture.Apply();
            Sprite glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
            AddBackdropGlow(parent, glowSprite, new Vector2(0.18f, 0.72f), new Vector2(560, 560));
            AddBackdropGlow(parent, glowSprite, new Vector2(0.82f, 0.28f), new Vector2(680, 680));
        }

        private void AddBackdropGlow(Transform parent, Sprite sprite, Vector2 anchor, Vector2 size)
        {
            var glow = new GameObject("Ambient Aura Glow", typeof(RectTransform), typeof(Image));
            glow.transform.SetParent(parent, false);
            var rect = glow.GetComponent<RectTransform>();
            rect.anchorMin = anchor; rect.anchorMax = anchor; rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            var image = glow.GetComponent<Image>(); image.sprite = sprite; image.color = Color.white; image.raycastTarget = false;
        }

        private void EnsureEventSystem()
        {
            var eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                var go = new GameObject("Aura EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(go);
                go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            else if (eventSystem.GetComponent<BaseInputModule>() == null)
            {
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        private GameObject MakePanel(Transform parent, string objectName, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 size, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = anchoredPosition; rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private Text MakeText(Transform parent, string value, int size, FontStyle style, Vector2 position, Vector2 dimensions, TextAnchor alignment)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = position; rt.sizeDelta = dimensions;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value; text.fontSize = size; text.fontStyle = style;
            text.alignment = alignment; text.color = Color.white;
            return text;
        }

        private InputField MakeInput(Transform parent, string value, Vector2 position, Vector2 dimensions)
        {
            var go = new GameObject("Channel URL", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = position; rt.sizeDelta = dimensions;
            go.GetComponent<Image>().color = new Color(0.14f, 0.15f, 0.2f, 1f);
            var input = go.GetComponent<InputField>();
            var text = MakeText(go.transform, value, 14, FontStyle.Normal, new Vector2(10, -5), new Vector2(dimensions.x - 20, dimensions.y - 10), TextAnchor.MiddleLeft);
            text.color = Color.white;
            input.textComponent = text;
            input.text = value;
            input.targetGraphic = go.GetComponent<Image>();
            return input;
        }

        private void MakeButton(Transform parent, string label, Vector2 position, Vector2 dimensions, Action callback)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = position; rt.sizeDelta = dimensions;
            go.GetComponent<Image>().color = new Color(0.34f, 0.20f, 0.62f, 1f);
            go.GetComponent<Button>().onClick.AddListener(() => callback());
            var text = MakeText(go.transform, label, 15, FontStyle.Bold, Vector2.zero, dimensions, TextAnchor.MiddleCenter);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero; text.rectTransform.offsetMax = Vector2.zero;
        }

        private async void StartChat()
        {
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(twitchLogin))
            {
                SetStatus("Сначала нажми «Войти через Twitch».");
                return;
            }

            if (!TryGetChannel(channelInput != null ? channelInput.text : DefaultChannelUrl, out currentChannel))
            {
                SetStatus("Не удалось определить канал. Вставь Twitch URL или имя канала.");
                return;
            }

            // Save the exact input, so the last selected channel is restored on next launch.
            PlayerPrefs.SetString(ChannelKey, channelInput != null ? channelInput.text.Trim() : DefaultChannelUrl);
            auraPhrase = auraPhraseInput != null ? auraPhraseInput.text.Trim() : auraPhrase;
            if (string.IsNullOrEmpty(auraPhrase)) auraPhrase = "+1000 аура";
            PlayerPrefs.SetString(AuraPhraseKey, auraPhrase);
            PlayerPrefs.Save();

            // Finish the previous receive loop before starting another socket.
            if (cancellation != null)
                await StopChatAsync(false);

            cancellation = new CancellationTokenSource();
            isConnecting = true;
            joinRequested = false;
            SetStatus("Подключение к #" + currentChannel + "…");
            receiveTask = ConnectAndReceive(cancellation.Token);
        }

        private bool TryGetChannel(string value, out string channel)
        {
            channel = (value ?? "").Trim().TrimStart('#');
            if (Uri.TryCreate(channel, UriKind.Absolute, out var uri) && (uri.Host.Equals("twitch.tv", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".twitch.tv", StringComparison.OrdinalIgnoreCase)))
            {
                var parts = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

                // Twitch popout chat URLs look like /popout/{channel}/chat.
                // The channel is the SECOND path segment, not "popout".
                if (parts.Length >= 2 && parts[0].Equals("popout", StringComparison.OrdinalIgnoreCase))
                    channel = parts[1];
                else
                    channel = parts.Length > 0 ? parts[0] : "";
            }

            channel = channel.Trim().TrimStart('#').ToLowerInvariant();
            if (channel.Length == 0) return false;
            foreach (char c in channel)
            {
                if (!(char.IsLetterOrDigit(c) || c == '_')) return false;
            }
            return true;
        }

        private async Task ConnectAndReceive(CancellationToken token)
        {
            try
            {
                socket = new ClientWebSocket();
                await socket.ConnectAsync(new Uri(TwitchWebSocketUrl), token);
                await SendLine("PASS oauth:" + accessToken, token);
                await SendLine("NICK " + twitchLogin, token);
                await SendLine("CAP REQ :twitch.tv/tags twitch.tv/commands", token);
                mainThreadQueue.Enqueue(() => SetStatus("Соединение установлено. Жду приветствие Twitch…"));

                var buffer = new byte[4096];
                var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
                var decoder = Encoding.UTF8.GetDecoder();
                var pending = new StringBuilder();
                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    int charCount = decoder.GetChars(buffer, 0, result.Count, chars, 0, false);
                    pending.Append(chars, 0, charCount);
                    var data = pending.ToString();
                    int newline;
                    while ((newline = data.IndexOf("\r\n", StringComparison.Ordinal)) >= 0)
                    {
                        var line = data.Substring(0, newline);
                        data = data.Substring(newline + 2);
                        await HandleIrcLine(line, token);
                    }
                    pending.Clear();
                    pending.Append(data);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                mainThreadQueue.Enqueue(() => SetStatus("Ошибка Twitch: " + ex.Message));
            }
            finally
            {
                mainThreadQueue.Enqueue(() => { isConnecting = false; isConnected = false; });
                try { socket?.Dispose(); } catch { }
                socket = null;
            }
        }

        private async Task SendLine(string line, CancellationToken token)
        {
            var bytes = Encoding.UTF8.GetBytes(line + "\r\n");
            await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        private async Task HandleIrcLine(string line, CancellationToken token)
        {
            if (line.StartsWith("PING", StringComparison.Ordinal))
            {
                var payload = line.Length > 5 ? line.Substring(5) : ":tmi.twitch.tv";
                await SendLine("PONG " + payload, token);
                return;
            }

            if (line.IndexOf(" 001 ", StringComparison.Ordinal) >= 0)
            {
                mainThreadQueue.Enqueue(() => SetStatus("Twitch авторизовал соединение. Вхожу в #" + currentChannel + "…"));
                if (!joinRequested)
                {
                    joinRequested = true;
                    await SendLine("JOIN #" + currentChannel, token);
                }
            }

            if (line.IndexOf(" JOIN #" + currentChannel, StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(() => { isConnecting = false; isConnected = true; SetStatus("Подключено к #" + currentChannel); });

            if (line.IndexOf(" NOTICE ", StringComparison.Ordinal) >= 0 || line.IndexOf("Login authentication failed", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf(" 4", StringComparison.Ordinal) >= 0 || line.IndexOf(" 5", StringComparison.Ordinal) >= 0)
                mainThreadQueue.Enqueue(() => { AppendChat("Twitch: " + line); SetStatus("Ответ Twitch: " + line); });

            if (line.IndexOf(" RECONNECT", StringComparison.Ordinal) >= 0)
                mainThreadQueue.Enqueue(() => SetStatus("Twitch просит переподключиться. Нажми Стоп, затем Старт."));

            var tags = ParseIrcTags(line);
            var marker = line.IndexOf(" PRIVMSG ", StringComparison.Ordinal);
            if (marker < 0) return;
            int prefixDelimiter = line.StartsWith("@", StringComparison.Ordinal)
                ? line.IndexOf(" :", StringComparison.Ordinal)
                : (line.StartsWith(":", StringComparison.Ordinal) ? 0 : -1);
            var userStart = prefixDelimiter >= 0 ? prefixDelimiter + (prefixDelimiter == 0 ? 1 : 2) : -1;
            var userEnd = userStart > 0 ? line.IndexOf('!', userStart) : -1;
            var bodyStart = line.IndexOf(" :", marker + 9, StringComparison.Ordinal);
            if (userStart < 0 || userEnd <= userStart || bodyStart < 0) return;
            var username = line.Substring(userStart, userEnd - userStart);
            var displayName = tags.ContainsKey("display-name") && !string.IsNullOrEmpty(tags["display-name"]) ? tags["display-name"] : username;
            var color = tags.ContainsKey("color") ? tags["color"] : "";
            var badges = tags.ContainsKey("badges") ? FormatBadges(tags["badges"]) : "";
            var message = line.Substring(bodyStart + 2);
            string userId = tags.ContainsKey("user-id") ? tags["user-id"] : "";
            mainThreadQueue.Enqueue(() => AddChatMessage(displayName, color, badges, message, userId));
            if (!string.IsNullOrEmpty(auraPhrase) && message.IndexOf(auraPhrase, StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(AddAura);
            else if (!string.IsNullOrEmpty(auraRemovePhrase) && message.IndexOf(auraRemovePhrase, StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(RemoveAura);
        }


        private async void BeginTwitchLogin()
        {
            if (authInProgress) return;
            authInProgress = true;
            SetStatus("Открываю Twitch для авторизации…");
            HttpListener listener = null;
            try
            {
                byte[] random = new byte[32];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(random);
                string verifier = Base64Url(random);
                byte[] hash;
                using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.ASCII.GetBytes(verifier));
                string challenge = Base64Url(hash);
                byte[] stateBytes = new byte[24];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(stateBytes);
                string state = Base64Url(stateBytes);
                string authUrl = "https://id.twitch.tv/oauth2/authorize?response_type=code&client_id=" + Uri.EscapeDataString(TwitchClientId)
                    + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri) + "&scope=chat%3Aread&state=" + Uri.EscapeDataString(state)
                    + "&code_challenge=" + Uri.EscapeDataString(challenge) + "&code_challenge_method=S256";
                listener = new HttpListener();
                listener.Prefixes.Add(RedirectUri + "/");
                listener.Start();
                Application.OpenURL(authUrl);
                var contextTask = listener.GetContextAsync();
                var completed = await Task.WhenAny(contextTask, Task.Delay(180000));
                if (completed != contextTask) throw new Exception("Время ожидания авторизации истекло.");
                var context = await contextTask;
                string code = context.Request.QueryString["code"];
                string returnedState = context.Request.QueryString["state"];
                string error = context.Request.QueryString["error"];
                byte[] response = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(error) ? "<html><body><h2>Aura: авторизация получена. Можно закрыть окно.</h2></body></html>" : "<html><body><h2>Ошибка авторизации Twitch.</h2></body></html>");
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.ContentLength64 = response.Length;
                await context.Response.OutputStream.WriteAsync(response, 0, response.Length);
                context.Response.Close();
                if (!string.IsNullOrEmpty(error)) throw new Exception("Twitch отклонил авторизацию: " + error);
                if (returnedState != state || string.IsNullOrEmpty(code)) throw new Exception("Проверка state не пройдена или Twitch не вернул code.");
                WWWForm form = new WWWForm();
                form.AddField("client_id", TwitchClientId);
                form.AddField("grant_type", "authorization_code");
                form.AddField("code", code);
                form.AddField("redirect_uri", RedirectUri);
                form.AddField("code_verifier", verifier);
                using (var request = UnityWebRequest.Post("https://id.twitch.tv/oauth2/token", form))
                {
                    await request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success) throw new Exception("Не удалось получить токен: " + request.error);
                    var tokenData = JsonUtility.FromJson<TwitchTokenResponse>(request.downloadHandler.text);
                    if (tokenData == null || string.IsNullOrEmpty(tokenData.access_token)) throw new Exception("Twitch вернул пустой токен.");
                    accessToken = tokenData.access_token;
                }
                using (var request = UnityWebRequest.Get("https://id.twitch.tv/oauth2/validate"))
                {
                    request.SetRequestHeader("Authorization", "OAuth " + accessToken);
                    await request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success) throw new Exception("Токен получен, но проверить его не удалось: " + request.error);
                    var validation = JsonUtility.FromJson<TwitchValidationResponse>(request.downloadHandler.text);
                    twitchLogin = validation != null ? validation.login : "";
                }
                if (string.IsNullOrEmpty(twitchLogin)) throw new Exception("Не удалось определить Twitch-логин.");
                PlayerPrefs.SetString(AccessTokenKey, accessToken);
                PlayerPrefs.SetString(LoginKey, twitchLogin);
                PlayerPrefs.Save();
                SetStatus("Вошёл как " + twitchLogin + ". Нажми Старт.");
            }
            catch (Exception ex) { SetStatus("Авторизация: " + ex.Message); }
            finally { authInProgress = false; if (listener != null) { try { listener.Stop(); listener.Close(); } catch { } } }
        }

        [Serializable] private class TwitchTokenResponse { public string access_token; public string refresh_token; public int expires_in; public string[] scope; public string token_type; }
        [Serializable] private class TwitchValidationResponse { public string login; public string client_id; public string[] scopes; }

        private static string Base64Url(byte[] bytes) { return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        private static Dictionary<string, string> ParseIrcTags(string line)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(line) || line[0] != '@') return result;
            int end = line.IndexOf(' ');
            if (end < 0) return result;
            foreach (var item in line.Substring(1, end - 1).Split(';'))
            {
                int equals = item.IndexOf('=');
                if (equals < 0) continue;
                result[item.Substring(0, equals)] = item.Substring(equals + 1).Replace("\\s", " ").Replace("\\:", ";").Replace("\\\\", "\\").Replace("\\r", "\r").Replace("\\n", "\n");
            }
            return result;
        }

        private static string FormatBadges(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var labels = new List<string>();
            foreach (var badge in value.Split(','))
            {
                var parts = badge.Split('/');
                if (parts.Length == 0) continue;
                string label = parts[0] == "broadcaster" ? "СТРИМЕР" : parts[0] == "moderator" ? "МОД" : parts[0] == "vip" ? "VIP" : parts[0] == "subscriber" ? "SUB" : parts[0] == "founder" ? "FOUNDER" : "";
                if (!string.IsNullOrEmpty(label)) labels.Add("[" + label + "]");
            }
            return string.Join(" ", labels.ToArray());
        }

        private static bool IsHexColor(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 7 || value[0] != '#') return false;
            for (int i = 1; i < value.Length; i++) if (!Uri.IsHexDigit(value[i])) return false;
            return true;
        }

        private static string EscapeRichText(string value)
        {
            return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }


        private void AddChatMessage(string displayName, string color, string badges, string message, string userId)
        {
            if (chatRowsRoot == null) return;
            var row = new GameObject("Chat Message", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(chatRowsRoot, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8; rowLayout.childAlignment = TextAnchor.MiddleLeft; rowLayout.childControlHeight = true; rowLayout.childControlWidth = true; rowLayout.childForceExpandHeight = false; rowLayout.childForceExpandWidth = false;
            row.GetComponent<LayoutElement>().minHeight = 42;
            var avatarObject = new GameObject("Avatar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            avatarObject.transform.SetParent(row.transform, false);
            var avatarLayout = avatarObject.GetComponent<LayoutElement>(); avatarLayout.minWidth = 34; avatarLayout.minHeight = 34; avatarLayout.preferredWidth = 34; avatarLayout.preferredHeight = 34;
            var avatarImage = avatarObject.GetComponent<Image>();
            avatarImage.color = new Color(0.24f, 0.16f, 0.38f, 1f);
            avatarImage.preserveAspect = true;
            if (!string.IsNullOrEmpty(userId) && avatarCache.ContainsKey(userId))
            {
                avatarImage.sprite = avatarCache[userId];
                avatarImage.color = Color.white;
            }
            else if (!string.IsNullOrEmpty(userId))
            {
                if (!avatarTargets.ContainsKey(userId)) avatarTargets[userId] = new List<Image>();
                avatarTargets[userId].Add(avatarImage);
            }
            var textObject = new GameObject("Message", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            textObject.transform.SetParent(row.transform, false);
            var messageText = textObject.GetComponent<Text>();
            messageText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); messageText.fontSize = 14; messageText.supportRichText = true;
            messageText.horizontalOverflow = HorizontalWrapMode.Wrap; messageText.verticalOverflow = VerticalWrapMode.Overflow;
            messageText.color = Color.white;
            string safeName = EscapeRichText(displayName), safeBody = EscapeRichText(message);
            string nameMarkup = IsHexColor(color) ? "<color=" + color + ">" + safeName + "</color>" : safeName;
            messageText.text = (string.IsNullOrEmpty(badges) ? "" : "<b>" + EscapeRichText(badges) + "</b> ") + "<b>" + nameMarkup + "</b>: " + safeBody;
            var textLayout = textObject.GetComponent<LayoutElement>(); textLayout.flexibleWidth = 1; textLayout.minWidth = 100;
            if (!string.IsNullOrEmpty(userId) && !avatarCache.ContainsKey(userId) && !avatarRequests.Contains(userId))
            {
                float retryAt;
                if (!avatarRetryAfter.TryGetValue(userId, out retryAt) || Time.unscaledTime >= retryAt)
                {
                    avatarRequests.Add(userId);
                    _ = LoadAvatar(userId, avatarImage);
                }
            }
            if (chatRowsRoot.childCount > 60) Destroy(chatRowsRoot.GetChild(0).gameObject);
            Canvas.ForceUpdateCanvases();
            chatScroll.verticalNormalizedPosition = 0f;
        }

        private async Task LoadAvatar(string userId, Image target)
        {
            try
            {
                using (var request = UnityWebRequest.Get("https://api.twitch.tv/helix/users?id=" + UnityWebRequest.EscapeURL(userId)))
                {
                    request.SetRequestHeader("Client-Id", TwitchClientId);
                    request.SetRequestHeader("Authorization", "Bearer " + accessToken);
                    await request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success) return;
                    var response = JsonUtility.FromJson<TwitchUsersResponse>(request.downloadHandler.text);
                    if (response == null || response.data == null || response.data.Length == 0 || string.IsNullOrEmpty(response.data[0].profile_image_url)) return;
                    using (var imageRequest = UnityWebRequestTexture.GetTexture(response.data[0].profile_image_url))
                    {
                        await imageRequest.SendWebRequest();
                        if (imageRequest.result != UnityWebRequest.Result.Success) return;
                        var texture = DownloadHandlerTexture.GetContent(imageRequest);
                        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                        avatarCache[userId] = sprite;
                        List<Image> waitingImages;
                        if (avatarTargets.TryGetValue(userId, out waitingImages))
                        {
                            foreach (var image in waitingImages)
                            {
                                if (image == null) continue;
                                image.sprite = sprite;
                                image.color = Color.white;
                            }
                            avatarTargets.Remove(userId);
                        }
                        else if (target != null)
                        {
                            target.sprite = sprite;
                            target.color = Color.white;
                        }
                    }
                }
            }
            catch (Exception ex) { Debug.LogWarning("Aura avatar load failed: " + ex.Message); }
            finally
            {
                avatarRequests.Remove(userId);
                if (!avatarCache.ContainsKey(userId))
                    avatarRetryAfter[userId] = Time.unscaledTime + 30f;
            }
        }

        [Serializable] private class TwitchUsersResponse { public TwitchUserData[] data; }
        [Serializable] private class TwitchUserData { public string profile_image_url; }

        private void AddAura()
        {
            aura += 1;
            PlayerPrefs.SetInt(SaveKey, aura);
            PlayerPrefs.Save();
            RefreshAura();
            ShowAuraNotice(true);
            if (aura > 0 && GetRankForXp(aura) > GetRankForXp(aura - 1))
            {
                achievementText.text = "Новый ранг: " + GetRankForXp(aura) + " · " + GetAuraRankName(GetRankForXp(aura));
                SetStatus("Новое достижение разблокировано!");
            }
        }

        private void ResetAura()
        {
            aura = 0;
            PlayerPrefs.SetInt(SaveKey, 0);
            PlayerPrefs.Save();
            RefreshAura();
            if (auraAnimation != null) StopCoroutine(auraAnimation);
            auraAnimation = null;
            if (auraNoticeText != null) auraNoticeText.gameObject.SetActive(false);
            if (auraCounterTransform != null) auraCounterTransform.localScale = auraCounterRestScale;
            SetStatus("Аура сброшена до 0.");
        }

        private void RemoveAura()
        {
            aura -= 1;
            PlayerPrefs.SetInt(SaveKey, aura);
            PlayerPrefs.Save();
            RefreshAura();
            ShowAuraNotice(false);
        }

        private void ShowAuraNotice(bool gained)
        {
            if (auraNoticeText == null) return;
            if (auraAnimation != null)
            {
                StopCoroutine(auraAnimation);
                if (auraCounterTransform != null) auraCounterTransform.localScale = auraCounterRestScale;
            }
            auraAnimation = StartCoroutine(AnimateAuraChange(gained));
        }

        private IEnumerator AnimateAuraChange(bool gained)
        {
            auraNoticeText.gameObject.SetActive(true);
            auraNoticeText.text = gained ? "▲ Ты получил ауру!" : "▼ Ты потерял ауру!";
            auraNoticeText.color = gained ? new Color(0.25f, 1f, 0.38f, 1f) : new Color(1f, 0.24f, 0.28f, 1f);
            var notice = auraNoticeText.rectTransform;
            var counter = auraCounterTransform;
            Vector3 counterBase = auraCounterRestScale;
            notice.localScale = Vector3.one * 0.65f;
            notice.anchoredPosition = new Vector2(0, -18);
            float elapsed = 0f;
            const float duration = 1.15f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float spring = 1f + Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * 0.28f;
                notice.localScale = Vector3.one * (0.65f + 0.35f * Mathf.Sin(Mathf.Clamp01(t * 1.8f) * Mathf.PI * 0.5f)) * spring;
                notice.anchoredPosition = new Vector2(0, -18 + (gained ? 54f : 22f) * t);
                auraNoticeText.color = new Color(auraNoticeText.color.r, auraNoticeText.color.g, auraNoticeText.color.b, 1f - t * t);
                if (counter != null)
                {
                    float attack = gained ? 1.18f : 1.10f;
                    float kick = Mathf.Sin(Mathf.Clamp01(t * 2.4f) * Mathf.PI * 0.5f);
                    float recoil = Mathf.Exp(-8f * Mathf.Clamp01((t - 0.35f) / 0.65f)) * Mathf.Cos(t * 20f);
                    float pulse = 1f + (attack - 1f) * kick + 0.035f * recoil;
                    counter.localScale = counterBase * pulse;
                }
                yield return null;
            }
            if (counter != null) counter.localScale = counterBase;
            auraNoticeText.gameObject.SetActive(false);
            auraAnimation = null;
        }

        private void AppendChat(string line)
        {
            if (chatText == null) return;
            var lines = (chatText.text + (chatText.text.Length == 0 ? "" : "\n") + line).Split('\n');
            var start = Math.Max(0, lines.Length - 14);
            chatText.text = string.Join("\n", lines, start, lines.Length - start);
        }

        private void RefreshRankListWindow()
        {
            if (rankScroll == null || rankListText == null || rankListTextRect == null) return;
            int maxStart = Mathf.Max(0, RankListLineCount - RankListWindowLines);
            int start = Mathf.Clamp(Mathf.RoundToInt((1f - rankScroll.verticalNormalizedPosition) * maxStart), 0, maxStart);
            var lines = new StringBuilder();
            int end = Mathf.Min(RankListLineCount, start + RankListWindowLines);
            for (int line = start; line < end; line++)
            {
                if (line == 0) lines.AppendLine("ОТРИЦАТЕЛЬНАЯ АУРА — 5 СТЕПЕНЕЙ СТРИМЕРСКОГО ПОЗОРА");
                else if (line >= 1 && line <= 5)
                {
                    string[] negativeRanks = { "−1  🤡 Опозорившийся в чате", "−5  🥴 Посмешище чата", "−10 💀 Кринж эфира", "−25 🗑️ Позор стримерского сообщества", "−50 ☠️ Легендарный провал трансляции" };
                    lines.AppendLine(negativeRanks[line - 1]);
                }
                else if (line == 6) lines.AppendLine();
                else if (line == 7) lines.AppendLine("ПОЛОЖИТЕЛЬНАЯ АУРА — 10 000 РАНГОВ СТРИМЕРА");
                else lines.AppendLine((line - 7).ToString("00000") + "  " + GetAuraRankName(line - 7));
            }
            rankListText.text = lines.ToString();
            rankListTextRect.anchoredPosition = new Vector2(0, -start * RankListLineHeight);
        }

        // Rank 1 starts at 0 XP. The next rank costs 10 XP more each time:
        // rank 2 = 10 total, rank 3 = 30 total, rank 4 = 60 total.
        private static long GetTotalXpForRank(int rank)
        {
            long safeRank = Mathf.Clamp(rank, 1, 10000);
            return 5L * safeRank * (safeRank - 1L);
        }

        private static int GetRankForXp(int xp)
        {
            if (xp <= 0) return 1;
            double rank = (1.0 + Math.Sqrt(1.0 + 0.8 * xp)) * 0.5;
            return Mathf.Clamp((int)Math.Floor(rank), 1, 10000);
        }

        private void AnimateAuraProgress(float target)
        {
            if (auraProgressFill == null) return;
            if (auraProgressAnimation != null) StopCoroutine(auraProgressAnimation);
            auraProgressAnimation = StartCoroutine(AnimateAuraProgressRoutine(target));
        }

        private IEnumerator AnimateAuraProgressRoutine(float target)
        {
            float start = displayedAuraProgress;
            float elapsed = 0f;
            const float duration = 0.45f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                displayedAuraProgress = Mathf.Lerp(start, target, eased);
                auraProgressFill.fillAmount = displayedAuraProgress;
                yield return null;
            }
            displayedAuraProgress = target;
            auraProgressFill.fillAmount = target;
            auraProgressAnimation = null;
        }

        private void RefreshAura()
        {
            if (auraText != null) auraText.text = "ОПЫТ АУРЫ: " + aura.ToString("N0") + " XP";
            auraCounterRestScale = Vector3.one * Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(Mathf.Abs(aura) / 150f));
            if (auraCounterTransform != null) auraCounterTransform.localScale = auraCounterRestScale;
            if (auraStageText == null) return;

            if (aura < 0)
            {
                if (aura <= -50) auraStageText.text = "☠️ Абсолютный позор\\nОтрицательная аура";
                else if (aura <= -25) auraStageText.text = "🗑️ Безнадёжный случай\\nОтрицательная аура";
                else if (aura <= -10) auraStageText.text = "💀 Ходячий кринж\\nОтрицательная аура";
                else if (aura <= -5) auraStageText.text = "🥴 Посмешище чата\\nОтрицательная аура";
                else auraStageText.text = "🤡 Опозорившийся\\nОтрицательная аура";
                if (auraProgressText != null) auraProgressText.text = "Вернись в плюс: " + aura + " XP";
                AnimateAuraProgress(0f);
                return;
            }

            int rank = GetRankForXp(aura);
            long currentRankXp = GetTotalXpForRank(rank);
            long nextRankXp = rank >= 10000 ? currentRankXp : GetTotalXpForRank(rank + 1);
            long earnedThisRank = aura - currentRankXp;
            long neededThisRank = Math.Max(1L, nextRankXp - currentRankXp);
            float progress = rank >= 10000 ? 1f : Mathf.Clamp01((float)earnedThisRank / neededThisRank);
            auraStageText.text = "✦ " + GetAuraRankName(rank) + " ✦\\nРАНГ " + rank.ToString("N0") + " / 10 000";
            if (auraProgressText != null)
                auraProgressText.text = rank >= 10000 ? "МАКСИМАЛЬНЫЙ РАНГ · " + aura.ToString("N0") + " XP" :
                    earnedThisRank.ToString("N0") + " / " + neededThisRank.ToString("N0") + " XP до ранга " + (rank + 1).ToString("N0");
            AnimateAuraProgress(progress);
        }

        private void SetStatus(string value)
        {
            if (statusText != null) statusText.text = value;
        }

        private void StopChat()
        {
            _ = StopChatAsync(true);
        }

        private async Task StopChatAsync(bool updateStatus)
        {
            var oldTask = receiveTask;
            var oldCancellation = cancellation;

            try { oldCancellation?.Cancel(); } catch { }
            try { socket?.Abort(); } catch { }

            if (oldTask != null)
            {
                try { await oldTask; }
                catch (Exception ex) { Debug.LogWarning("Aura chat shutdown: " + ex.Message); }
            }

            try { socket?.Dispose(); } catch { }
            if (cancellation == oldCancellation)
            {
                cancellation?.Dispose();
                cancellation = null;
            }

            receiveTask = null;
            isConnecting = false;
            isConnected = false;
            joinRequested = false;
            if (updateStatus) SetStatus("Отключено");
        }
    }
}