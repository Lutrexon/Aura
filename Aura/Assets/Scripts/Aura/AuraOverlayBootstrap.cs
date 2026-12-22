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


    public sealed class AuraLabWindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public RectTransform target;
        public Canvas canvas;
        private Vector2 pointerOffset;
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (target == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(target, eventData.position, eventData.pressEventCamera, out pointerOffset);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (target == null) return;
            RectTransform parent = target.parent as RectTransform;
            Vector2 point;
            if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out point))
            {
                target.anchoredPosition = point - pointerOffset;
                target.SetAsLastSibling();
            }
        }
    }

    public sealed class AuraLabWindowResize : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public RectTransform target;
        public Canvas canvas;
        public Vector2 minSize = new Vector2(680, 480);
        private Vector2 startPointer;
        private Vector2 startSize;
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (target == null) return;
            startSize = target.sizeDelta;
            RectTransform parent = target.parent as RectTransform;
            if (parent != null) RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out startPointer);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (target == null) return;
            RectTransform parent = target.parent as RectTransform;
            Vector2 point;
            if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out point))
            {
                Vector2 delta = point - startPointer;
                target.sizeDelta = new Vector2(Mathf.Max(minSize.x, startSize.x + delta.x), Mathf.Max(minSize.y, startSize.y - delta.y));
            }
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
        private const string PersistentDataKey = "Aura.PersistentData.v1";

        private static readonly string[] RankAdjectives = { "Чатовый", "Эфирный", "Клипнутый", "Рейдовый", "Подписочный", "Донатный", "Мемный", "Неоновый", "Галактический", "Легендарный" };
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
            string[] early = {
                "Новичок — первый фолловер",
                "Чаттер",
                "Охотник за клипами",
                "Собиратель эмотов",
                "Повелитель !команд",
                "Мастер приветствий",
                "Завсегдатай эфира",
                "Голос чата",
                "Создатель мемов",
                "Зажигатель хайпа"
            };
            if (rank >= 1 && rank <= early.Length) return early[rank - 1];
            int index = Mathf.Clamp(rank - 1, 0, 9999);
            int prefixIndex = index / 100;
            int titleIndex = index % 100;
            return RankAdjectives[prefixIndex / 10] + " " + RankRealms[prefixIndex % 10] + " — " + RankTitles[titleIndex] + " · ступень " + rank.ToString("00000");
        }
        private static string BuildAuraRankList()
        {
            var lines = new StringBuilder();
            // Rank names are generated on demand; never build or display a spoiler list.
            return string.Empty;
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
        private Text auraStageText;
        private Text auraProgressText;
        private Image auraProgressFill;
        private float auraProgressTarget;
        private float auraProgressVelocity;
        private static readonly Color auraProgressStartColor = new Color(0.545f, 0.361f, 0.965f, 1f);
        private static readonly Color auraProgressEndColor = new Color(0.545f, 0.361f, 0.965f, 1f);
        private Sprite auraProgressSprite;
        private GameObject connectionTabContent;
        private GameObject phrasesChatTabContent;
        private GameObject topPhrasesTabContent;
        private GameObject topChattersTabContent;
        private Image topPhrasesTabImage;
        private Image topChattersTabImage;
        private Text topPhrasesText;
        private Text topChattersText;
        private RectTransform topPhrasesRowsRoot;
        private RectTransform topChattersRowsRoot;
        private readonly Dictionary<string, string> chatterUserIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> phraseCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> chatterCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> phraseDisplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Image connectionTabImage;
        private Image phrasesChatTabImage;
        private RectTransform auraCounterTransform;
        private Vector3 auraCounterRestScale = Vector3.one;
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
        private int aura;
        private bool isConnecting;
        private bool isConnected;
        private bool joinRequested;
        private string currentChannel = "lui_trix";
        private GameObject auraLabPanel;
        private GameObject auraLabBackdrop;
        private RectTransform auraLabWindowRect;
        private RectTransform auraLabContentRect;
        private RectTransform auraLabBodyRect;
        private bool auraLabMinimized;
        private Vector2 auraLabExpandedSize = new Vector2(980, 720);
        private readonly List<Image> auraLabTabImages = new List<Image>();
        private Text auraLabDetailText;
        private RectTransform auraLabDetailCardsRoot;
        private GameObject wordArenaPanel;
        private GameObject shameCornerPanel;
        private GameObject banwordCornerPanel;
        private RectTransform banwordCornerRowsRoot;
        private GameObject goodCornerPanel;
        private RectTransform goodCornerRowsRoot;
        private readonly Dictionary<string, int> goodCornerCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> goodCornerNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> goodCornerEvidence = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private RectTransform shameCornerRowsRoot;
        private readonly Dictionary<string, string> shameReasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> shameDisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> shameUserIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> shameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> shameCategories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> shameEvidence = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> shameSentiments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> shameFalsePositives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private GameObject shameDossierPanel;
        private GameObject resetConfirmationPanel;
        private readonly Dictionary<string, string> lastUserMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> repeatedUserMessages = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private GameObject wordArenaEntryButton;
        private Text wordArenaStatsText;
        private Image wordArenaAdvantageFill;
        private Coroutine wordArenaAnimation;
        private int positiveWordWins;
        private int negativeWordWins;
        private GameObject auraLabResizeHandle;
        private Text chatMoodText;
        private readonly List<string> recentChatMessages = new List<string>();
        private int moodPositive, moodNegative, moodSarcasm, moodBoredom, moodHype, moodQuestions, moodCommands, moodGreetings, moodEmotes, moodStreamerPositive, moodStreamerNegative, moodToxicity;
        private int moodMessageTotal;
        private int selectedLabPage;
        private static readonly string[] LabTitles = { "Пульс эфира", "Настроение", "Отношение к стримеру", "Сарказм-радар", "Детектор скуки", "Градус хайпа", "Токсичность", "Поддержка чата", "Вопросы зрителей", "Командный центр", "Эмоути-шторм", "Приветствия", "Позитивная волна", "Зона негатива", "Ритм общения", "Голосование чата", "Повторяющиеся темы", "Энергия сообщества", "Сигналы модерации", "Итог эфира" };
        private static readonly string[] ExtraLabTitles = { "Темп чата", "Вовлечённость", "Настроение по окну", "Тон общения", "Ирония и подколы", "Усталость аудитории", "Реакция на игру", "Реакция на ведущего", "Поддержка новичков", "Доброжелательность", "Конфликтность", "Спам-сигналы", "Скорость диалога", "Вопросы без ответа", "Эмоциональные пики", "Смех и развлечения", "Разочарование", "Похвала контента", "Критика контента", "Активность команд", "Эмоты и мемы", "Возвращение зрителей", "Разговорчивость", "Баланс участников", "Настроение последних сообщений", "Тренд позитива", "Тренд негатива", "Сводка модератора", "Качество выборки", "Как читать настроение" };
        private static readonly string[] ExtraLabDescriptions = {
            "Сопоставляет сообщения текущей сессии с последним окном из 120 сообщений.",
            "Вопросы, команды, эмоты и количество участников дают косвенные сигналы вовлечённости.",
            "Показывает сигналы в последних 120 сообщениях, если их достаточно для оценки.",
            "Сравнивает положительные и отрицательные маркеры, не присваивая людям ярлыки.",
            "Собирает фразы, которые могут указывать на иронию или подкол. Контекст важен.",
            "Отслеживает слова о скуке, ожидании и желании сменить занятие.",
            "Словарь реакций на игровой процесс: победы, фейлы и просьбы сменить игру.",
            "Отдельно считает прямые формулировки поддержки и критики стримера.",
            "Приветствия и позитивные слова могут указывать на дружелюбную атмосферу.",
            "Позитивные сигналы и благодарность — приблизительный показатель доброжелательности.",
            "Грубые слова и повторяющиеся негативные сигналы требуют ручной проверки.",
            "Команды, частые повторы и короткие однотипные сообщения могут быть сигналом спама.",
            "Считает сообщения и активных участников за сессию.",
            "Количество вопросов помогает увидеть, насколько чат пытается взаимодействовать.",
            "Капс, восклицания и эмоциональные слова считаются возможными всплесками.",
            "Слова смеха и популярные эмоты показывают игровые реакции аудитории.",
            "Негативные маркеры могут означать разочарование, но не всегда направлены на стримера.",
            "Сигналы похвалы и поддержки в сообщениях чата.",
            "Сигналы критики контента и просьбы изменить происходящее.",
            "Показывает, как часто зрители используют команды Twitch.",
            "Популярные названия эмотов и emoji в сообщениях.",
            "Считает приветствия и слова о возвращении в чат.",
            "Среднее число сообщений на участника — грубая оценка распределения активности.",
            "Сравнивает общее число участников с объёмом сообщений.",
            "Короткое окно последних сообщений помогает увидеть текущую динамику.",
            "Сравнивает число позитивных и негативных маркеров.",
            "Сравнивает негативные и позитивные маркеры, не делая выводов о мотивах.",
            "Сводит грубость, команды и сарказм в список сигналов для модератора.",
            "Маленькая выборка и сарказм могут заметно искажать результат.",
            "Как интерпретировать сигналы, что замечено в чате и чего алгоритм не знает."
        };
        private static readonly string[] LabDescriptions = {
            "Скорость и плотность общения: объём сообщений и активность чата.",
            "Общий эмоциональный фон по словарным сигналам; ирония учитывается отдельно.",
            "Баланс фраз поддержки и критики, явно направленных на ведущего.",
            "Маркеры иронии, насмешки и сарказма. Это вероятностный сигнал.",
            "Слова и фразы, сопровождающие скуку, ожидание или просьбы сменить активность.",
            "Эмоциональные всплески, восторг, капс и повторяющиеся восклицания.",
            "Грубые и агрессивные формулировки как повод присмотреться, не автоматический вердикт.",
            "Похвала, благодарность и слова поддержки в адрес стримера.",
            "Вопросы и сообщения с вопросительным знаком — индикатор вовлечённости.",
            "Частота команд и сообщений, начинающихся с !.",
            "Плотность эмотов и характерных реакций вроде KEKW, LUL и Pog.",
            "Приветствия и возвращения зрителей в чат.",
            "Добрые слова, благодарность и позитивные реакции.",
            "Негативные формулировки и жалобы, отдельно от конструктивной критики.",
            "Объём общения и сигналы активности в текущей сессии.",
            "Сводка реакций: одобрение, сомнение и неоднозначность.",
            "Повторяющиеся фразы помогают замечать мемы и темы.",
            "Разнообразие участников и баланс активности.",
            "Сочетание грубости, спама и повторов для ручного внимания модератора.",
            "Сводка настроения, отношения к ведущему, сарказма, скуки и активности."
        };


        [Serializable] private class SavedCounter { public string key; public string value; public int count; }
        [Serializable] private class SavedShame { public string key; public string name; public string userId; public string category; public string reason; public string sentiment; public bool falsePositive; public int count; public List<string> evidence = new List<string>(); }
        [Serializable] private class AuraPersistentData
        {
            public int aura, positiveWins, negativeWins;
            public int moodPositive, moodNegative, moodSarcasm, moodBoredom, moodHype, moodQuestions, moodCommands, moodGreetings, moodEmotes, moodStreamerPositive, moodStreamerNegative, moodToxicity, moodMessageTotal;
            public List<SavedCounter> phrases = new List<SavedCounter>();
            public List<SavedCounter> chatters = new List<SavedCounter>();
            public List<SavedShame> shame = new List<SavedShame>();
            public List<string> recentMessages = new List<string>();
        }

        private void SavePersistentData()
        {
            var data = new AuraPersistentData();
            data.aura = aura; data.positiveWins = positiveWordWins; data.negativeWins = negativeWordWins;
            data.moodPositive = moodPositive; data.moodNegative = moodNegative; data.moodSarcasm = moodSarcasm; data.moodBoredom = moodBoredom; data.moodHype = moodHype;
            data.moodQuestions = moodQuestions; data.moodCommands = moodCommands; data.moodGreetings = moodGreetings; data.moodEmotes = moodEmotes;
            data.moodStreamerPositive = moodStreamerPositive; data.moodStreamerNegative = moodStreamerNegative; data.moodToxicity = moodToxicity; data.moodMessageTotal = moodMessageTotal;
            foreach (var pair in phraseCounts) data.phrases.Add(new SavedCounter { key = pair.Key, value = phraseDisplay.ContainsKey(pair.Key) ? phraseDisplay[pair.Key] : pair.Key, count = pair.Value });
            foreach (var pair in chatterCounts) data.chatters.Add(new SavedCounter { key = pair.Key, value = chatterUserIds.ContainsKey(pair.Key) ? chatterUserIds[pair.Key] : "", count = pair.Value });
            foreach (var pair in shameReasons)
            {
                var item = new SavedShame { key = pair.Key, reason = pair.Value, count = shameCounts.ContainsKey(pair.Key) ? shameCounts[pair.Key] : 0 };
                shameDisplayNames.TryGetValue(pair.Key, out item.name); shameUserIds.TryGetValue(pair.Key, out item.userId); shameCategories.TryGetValue(pair.Key, out item.category); shameSentiments.TryGetValue(pair.Key, out item.sentiment); item.falsePositive = shameFalsePositives.Contains(pair.Key);
                List<string> evidence; if (shameEvidence.TryGetValue(pair.Key, out evidence)) item.evidence.AddRange(evidence);
                data.shame.Add(item);
            }
            data.recentMessages.AddRange(recentChatMessages);
            PlayerPrefs.SetString(PersistentDataKey, JsonUtility.ToJson(data));
            PlayerPrefs.SetInt(SaveKey, aura);
            PlayerPrefs.Save();
        }

        private void LoadPersistentData()
        {
            string json = PlayerPrefs.GetString(PersistentDataKey, "");
            if (string.IsNullOrEmpty(json)) { aura = PlayerPrefs.GetInt(SaveKey, 0); return; }
            try
            {
                var data = JsonUtility.FromJson<AuraPersistentData>(json);
                if (data == null) { aura = PlayerPrefs.GetInt(SaveKey, 0); return; }
                aura = data.aura; positiveWordWins = data.positiveWins; negativeWordWins = data.negativeWins;
                moodPositive = data.moodPositive; moodNegative = data.moodNegative; moodSarcasm = data.moodSarcasm; moodBoredom = data.moodBoredom; moodHype = data.moodHype;
                moodQuestions = data.moodQuestions; moodCommands = data.moodCommands; moodGreetings = data.moodGreetings; moodEmotes = data.moodEmotes;
                moodStreamerPositive = data.moodStreamerPositive; moodStreamerNegative = data.moodStreamerNegative; moodToxicity = data.moodToxicity; moodMessageTotal = data.moodMessageTotal;
                if (data.phrases != null) foreach (var item in data.phrases) { if (item == null || string.IsNullOrEmpty(item.key)) continue; phraseCounts[item.key] = item.count; phraseDisplay[item.key] = item.value ?? item.key; }
                if (data.chatters != null) foreach (var item in data.chatters) { if (item == null || string.IsNullOrEmpty(item.key)) continue; chatterCounts[item.key] = item.count; if (!string.IsNullOrEmpty(item.value)) chatterUserIds[item.key] = item.value; }
                bool removedBotDossiers = false;
                if (data.shame != null) foreach (var item in data.shame)
                {
                    if (item == null || string.IsNullOrEmpty(item.key)) continue;
                    string savedName = item.name ?? item.key;
                    if (savedName.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0 || item.key.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        removedBotDossiers = true;
                        continue;
                    }
                    if (item.falsePositive) continue;
                    shameReasons[item.key] = item.reason ?? "Нет описания"; shameCounts[item.key] = item.count; shameDisplayNames[item.key] = savedName; shameUserIds[item.key] = item.userId ?? ""; shameCategories[item.key] = item.category ?? ""; shameSentiments[item.key] = item.sentiment ?? "unknown"; shameEvidence[item.key] = item.evidence ?? new List<string>();
                }
                if (removedBotDossiers) SavePersistentData();
                recentChatMessages.Clear(); if (data.recentMessages != null) recentChatMessages.AddRange(data.recentMessages);
            }
            catch (Exception ex) { Debug.LogWarning("Aura save data could not be loaded: " + ex.Message); aura = PlayerPrefs.GetInt(SaveKey, 0); }
        }

        private void ClearShameCorner()
        {
            shameReasons.Clear(); shameDisplayNames.Clear(); shameUserIds.Clear(); shameCounts.Clear(); shameCategories.Clear(); shameEvidence.Clear(); shameSentiments.Clear(); shameFalsePositives.Clear();
            lastUserMessages.Clear(); repeatedUserMessages.Clear();
            SavePersistentData(); RefreshShameCorner();
            if (shameDossierPanel != null) { Destroy(shameDossierPanel); shameDossierPanel = null; }
            SetStatus("Угол позора очищен.");
        }

        private void ShowResetAllConfirmation()
        {
            if (resetConfirmationPanel != null) Destroy(resetConfirmationPanel);
            resetConfirmationPanel = MakePanel(shameCornerPanel.transform, "Confirm Reset", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480, 210), new Color(0.10f, 0.035f, 0.11f, 1f));
            MakeText(resetConfirmationPanel.transform, "ОЧИСТИТЬ ВСЕ ДАННЫЕ?", 19, FontStyle.Bold, new Vector2(20, -18), new Vector2(440, 36), TextAnchor.MiddleCenter);
            MakeText(resetConfirmationPanel.transform, "Аура, статистика, досье и прогресс будут сброшены.\nСсылка на канал и обе чат-фразы останутся. Twitch потребуется подключить заново.", 12, FontStyle.Normal, new Vector2(24, -60), new Vector2(432, 70), TextAnchor.MiddleCenter);
            MakeButton(resetConfirmationPanel.transform, "ОТМЕНА", new Vector2(36, 24), new Vector2(170, 40), () => { Destroy(resetConfirmationPanel); resetConfirmationPanel = null; });
            MakeButton(resetConfirmationPanel.transform, "ДА, ОЧИСТИТЬ", new Vector2(252, 24), new Vector2(190, 40), ResetAllData);
        }

        private void ResetAllData()
        {
            string channel = channelInput != null ? channelInput.text : PlayerPrefs.GetString(ChannelKey, DefaultChannelUrl);
            string positive = auraPhraseInput != null ? auraPhraseInput.text : PlayerPrefs.GetString(AuraPhraseKey, "+1000 аура");
            string negative = auraRemovePhraseInput != null ? auraRemovePhraseInput.text : PlayerPrefs.GetString(AuraRemovePhraseKey, "-1000 аура");
            _ = StopChatAsync(false);
            PlayerPrefs.DeleteAll();
            PlayerPrefs.SetString(ChannelKey, channel); PlayerPrefs.SetString(AuraPhraseKey, positive); PlayerPrefs.SetString(AuraRemovePhraseKey, negative);
            PlayerPrefs.SetInt(SaveKey, 0); PlayerPrefs.Save();
            aura = 0; positiveWordWins = 0; negativeWordWins = 0;
            phraseCounts.Clear(); phraseDisplay.Clear(); chatterCounts.Clear(); chatterUserIds.Clear();
            shameReasons.Clear(); shameDisplayNames.Clear(); shameUserIds.Clear(); shameCounts.Clear(); shameCategories.Clear(); shameEvidence.Clear(); shameSentiments.Clear(); shameFalsePositives.Clear(); lastUserMessages.Clear(); repeatedUserMessages.Clear();
            recentChatMessages.Clear(); moodPositive = moodNegative = moodSarcasm = moodBoredom = moodHype = moodQuestions = moodCommands = moodGreetings = moodEmotes = moodStreamerPositive = moodStreamerNegative = moodToxicity = moodMessageTotal = 0;
            accessToken = ""; twitchLogin = "";
            if (channelInput != null) channelInput.text = channel;
            if (resetConfirmationPanel != null) { Destroy(resetConfirmationPanel); resetConfirmationPanel = null; }
            if (shameDossierPanel != null) { Destroy(shameDossierPanel); shameDossierPanel = null; }
            RefreshAura(); RefreshWordArena(); RefreshChatStats(); RefreshShameCorner(); RefreshAuraLab();
            SetStatus("Все данные очищены. Настройки канала и фразы сохранены; войдите в Twitch заново.");
        }

        private void Awake()
        {
            // Keep the Unity player loop alive while another application is focused.
            // This lets queued Twitch messages update the overlay and avatar requests
            // finish without requiring the user to switch back to the game.
            Application.runInBackground = true;
            Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Normal;
            Application.targetFrameRate = 30;

            LoadPersistentData();
            BuildUi();
            RefreshAura(); RefreshChatStats(); RefreshShameCorner(); RefreshWordArena(); RefreshAuraLab();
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
                if (auraLabPanel != null && !showPanels) auraLabPanel.SetActive(false);
            }

            if (auraProgressFill != null)
            {
                // SmoothDamp keeps the bar fluid when it fills and when it resets on rank-up.
                float nextFill = Mathf.SmoothDamp(
                    auraProgressFill.fillAmount,
                    auraProgressTarget,
                    ref auraProgressVelocity,
                    0.16f,
                    Mathf.Infinity,
                    Time.unscaledDeltaTime
                );

                if (Mathf.Abs(nextFill - auraProgressTarget) < 0.001f)
                {
                    nextFill = auraProgressTarget;
                    auraProgressVelocity = 0f;
                }

                auraProgressFill.fillAmount = nextFill;
                auraProgressFill.color = new Color(0.545f, 0.361f, 0.965f, 1f);
                auraProgressFill.SetVerticesDirty();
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

            var topAuraPanel = MakePanel(canvasObject.transform, "Aura Counter Top", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(620, 112), new Color(0.039f, 0.039f, 0.071f, 0.98f));
            var topRect = topAuraPanel.GetComponent<RectTransform>(); topRect.pivot = new Vector2(0.5f, 1f);
            var topTitle = MakeText(topAuraPanel.transform, "✦  TWITCH AURA  ✦", 17, FontStyle.Bold, new Vector2(0, -8), new Vector2(580, 28), TextAnchor.MiddleCenter);
            topTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f); topTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f); topTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            topTitle.color = new Color(0.72f, 0.62f, 1f);
            auraText = MakeText(topAuraPanel.transform, "АУРА: 0 XP", 34, FontStyle.Bold, new Vector2(0, -38), new Vector2(580, 54), TextAnchor.MiddleCenter);
            auraText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); auraText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); auraText.rectTransform.pivot = new Vector2(0.5f, 0.5f); auraText.rectTransform.anchoredPosition = new Vector2(0, -7);
            auraCounterTransform = auraText.rectTransform;
            MakeButton(topAuraPanel.transform, "Сбросить до 0", new Vector2(0, -90), new Vector2(150, 26), ResetAura);
            var resetButton = topAuraPanel.transform.Find("Сбросить до 0");
            if (resetButton != null) { var rr = resetButton.GetComponent<RectTransform>(); rr.anchorMin = new Vector2(0.5f, 1f); rr.anchorMax = new Vector2(0.5f, 1f); rr.pivot = new Vector2(0.5f, 1f); }

            panel = MakePanel(canvasObject.transform, "Twitch Chat", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-285, -115), new Vector2(560, 650), new Color(0.051f, 0.039f, 0.102f, 0.98f));
            panel.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            var title = MakeText(panel.transform, "AURA  /  TWITCH CHAT", 25, FontStyle.Bold, new Vector2(16, -14), new Vector2(520, 42), TextAnchor.MiddleLeft);
            title.color = new Color(0.72f, 0.55f, 1f);

            // Four tabs: connection, chat/settings, frequent phrases and active chatters.
            MakeButton(panel.transform, "ПОДКЛ.", new Vector2(16, -58), new Vector2(126, 34), () => SetLeftTab(0));
            MakeButton(panel.transform, "ЧАТ", new Vector2(148, -58), new Vector2(126, 34), () => SetLeftTab(1));
            MakeButton(panel.transform, "ТОП ФРАЗ", new Vector2(280, -58), new Vector2(126, 34), () => SetLeftTab(2));
            MakeButton(panel.transform, "ТОП ЧАТТЕРЫ", new Vector2(412, -58), new Vector2(132, 34), () => SetLeftTab(3));
            connectionTabImage = panel.transform.Find("ПОДКЛ.").GetComponent<Image>();
            phrasesChatTabImage = panel.transform.Find("ЧАТ").GetComponent<Image>();
            topPhrasesTabImage = panel.transform.Find("ТОП ФРАЗ").GetComponent<Image>();
            topChattersTabImage = panel.transform.Find("ТОП ЧАТТЕРЫ").GetComponent<Image>();
            MakeButton(panel.transform, "✦ AURA LAB · 20", new Vector2(382, -14), new Vector2(160, 34), ToggleAuraLab);
            chatMoodText = MakeText(canvasObject.transform, "НАСТРОЕНИЕ ЧАТА · ожидаем сообщения…", 12, FontStyle.Bold, new Vector2(0, 18), new Vector2(1000, 34), TextAnchor.MiddleCenter);
            chatMoodText.rectTransform.anchorMin = new Vector2(0.5f, 0);
            chatMoodText.rectTransform.anchorMax = new Vector2(0.5f, 0);
            chatMoodText.rectTransform.pivot = new Vector2(0.5f, 0);
            chatMoodText.rectTransform.anchoredPosition = new Vector2(0, 18);
            chatMoodText.color = new Color(0.76f, 0.68f, 1f);
            BuildAuraLab(canvasObject.transform);
            BuildShameCorner(canvasObject.transform);

            connectionTabContent = new GameObject("Connection Tab Content", typeof(RectTransform));
            connectionTabContent.transform.SetParent(panel.transform, false);
            var connectionRoot = connectionTabContent.GetComponent<RectTransform>();
            connectionRoot.anchorMin = new Vector2(0, 1); connectionRoot.anchorMax = new Vector2(0, 1); connectionRoot.pivot = new Vector2(0, 1);
            connectionRoot.anchoredPosition = new Vector2(0, -104); connectionRoot.sizeDelta = new Vector2(560, 530);

            var connectionLabel = MakeText(connectionTabContent.transform, "ПОДКЛЮЧЕНИЕ К TWITCH", 11, FontStyle.Bold, new Vector2(16, -8), new Vector2(520, 18), TextAnchor.MiddleLeft);
            connectionLabel.color = new Color(0.65f, 0.53f, 0.9f, 1f);
            MakeButton(connectionTabContent.transform, "Войти через Twitch", new Vector2(16, -34), new Vector2(220, 38), BeginTwitchLogin);
            statusText = MakeText(connectionTabContent.transform, "Ответ Twitch: не получен", 12, FontStyle.Normal, new Vector2(246, -34), new Vector2(298, 38), TextAnchor.MiddleLeft);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusText.verticalOverflow = VerticalWrapMode.Truncate;
            statusText.resizeTextForBestFit = true; statusText.resizeTextMinSize = 9; statusText.resizeTextMaxSize = 12;
            channelInput = MakeInput(connectionTabContent.transform, PlayerPrefs.GetString(ChannelKey, DefaultChannelUrl), new Vector2(16, -86), new Vector2(370, 42));
            MakeButton(connectionTabContent.transform, "Подключить", new Vector2(396, -86), new Vector2(148, 42), StartChat);
            MakeButton(connectionTabContent.transform, "Стоп", new Vector2(396, -136), new Vector2(148, 36), StopChat);
            MakeText(connectionTabContent.transform, "Вставь URL popout-чата или имя канала.", 12, FontStyle.Italic, new Vector2(16, -142), new Vector2(360, 28), TextAnchor.MiddleLeft);

            phrasesChatTabContent = new GameObject("Phrases And Chat Tab Content", typeof(RectTransform));
            phrasesChatTabContent.transform.SetParent(panel.transform, false);
            var phrasesRoot = phrasesChatTabContent.GetComponent<RectTransform>();
            phrasesRoot.anchorMin = new Vector2(0, 1); phrasesRoot.anchorMax = new Vector2(0, 1); phrasesRoot.pivot = new Vector2(0, 1);
            phrasesRoot.anchoredPosition = new Vector2(0, -104); phrasesRoot.sizeDelta = new Vector2(560, 530);

            var phrasesLabel = MakeText(phrasesChatTabContent.transform, "ФРАЗЫ АУРЫ", 11, FontStyle.Bold, new Vector2(16, -8), new Vector2(520, 16), TextAnchor.MiddleLeft);
            phrasesLabel.color = new Color(0.65f, 0.53f, 0.9f, 1f);
            MakeText(phrasesChatTabContent.transform, "Фраза для +1 ауры", 13, FontStyle.Bold, new Vector2(16, -28), new Vector2(160, 34), TextAnchor.MiddleLeft);
            auraPhraseInput = MakeInput(phrasesChatTabContent.transform, PlayerPrefs.GetString(AuraPhraseKey, "+1000 аура"), new Vector2(178, -28), new Vector2(208, 34));
            auraPhrase = auraPhraseInput.text;
            auraPhraseInput.onValueChanged.AddListener(value => { auraPhrase = value; PlayerPrefs.SetString(AuraPhraseKey, value); RefreshWordArena(); });
            MakeText(phrasesChatTabContent.transform, "Фраза для −1 ауры", 13, FontStyle.Bold, new Vector2(16, -68), new Vector2(160, 34), TextAnchor.MiddleLeft);
            auraRemovePhraseInput = MakeInput(phrasesChatTabContent.transform, PlayerPrefs.GetString(AuraRemovePhraseKey, "-1000 аура"), new Vector2(178, -68), new Vector2(208, 34));
            auraRemovePhrase = auraRemovePhraseInput.text;
            auraRemovePhraseInput.onValueChanged.AddListener(value => { auraRemovePhrase = value; PlayerPrefs.SetString(AuraRemovePhraseKey, value); RefreshWordArena(); });
            var chatLabel = MakeText(phrasesChatTabContent.transform, "ЧАТ", 12, FontStyle.Bold, new Vector2(16, -112), new Vector2(520, 26), TextAnchor.MiddleLeft);
            chatLabel.color = new Color(0.72f, 0.58f, 1f);
            var scrollObject = new GameObject("Chat Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
            scrollObject.transform.SetParent(phrasesChatTabContent.transform, false);
            var scrollRect = scrollObject.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0, 1); scrollRect.anchorMax = new Vector2(0, 1); scrollRect.pivot = new Vector2(0, 1);
            scrollRect.anchoredPosition = new Vector2(16, -142); scrollRect.sizeDelta = new Vector2(520, 390);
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
            MakeText(phrasesChatTabContent.transform, "F1 — скрыть/показать панели. Сбор ауры продолжится в фоне.", 11, FontStyle.Italic, new Vector2(16, -542), new Vector2(520, 20), TextAnchor.MiddleLeft);
            wordArenaPanel = MakePanel(canvasObject.transform, "Word Battle Arena", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.035f, 0.025f, 0.075f, 1f));
            var arenaRect = wordArenaPanel.GetComponent<RectTransform>();
            arenaRect.anchorMin = Vector2.zero; arenaRect.anchorMax = Vector2.one; arenaRect.offsetMin = Vector2.zero; arenaRect.offsetMax = Vector2.zero;
            MakeButton(wordArenaPanel.transform, "←  НА ГЛАВНУЮ", new Vector2(28, -22), new Vector2(190, 42), () => wordArenaPanel.SetActive(false));
            var arenaTitle = MakeText(wordArenaPanel.transform, "⚔  АРЕНА БИТВЫ СЛОВ  ⚔", 30, FontStyle.Bold, new Vector2(0, -104), new Vector2(1100, 58), TextAnchor.MiddleCenter);
            arenaTitle.rectTransform.anchorMin = new Vector2(0.5f, 1); arenaTitle.rectTransform.anchorMax = new Vector2(0.5f, 1); arenaTitle.rectTransform.pivot = new Vector2(0.5f, 1);
            arenaTitle.color = new Color(0.88f, 0.72f, 1f);
            var arenaSubtitle = MakeText(wordArenaPanel.transform, "ДВА СЛОВА. ОДИН ЧАТ. КТО ЗАБЕРЁТ ПЕРЕВЕС?", 15, FontStyle.Bold, new Vector2(0, -166), new Vector2(1100, 30), TextAnchor.MiddleCenter);
            arenaSubtitle.rectTransform.anchorMin = new Vector2(0.5f, 1); arenaSubtitle.rectTransform.anchorMax = new Vector2(0.5f, 1); arenaSubtitle.rectTransform.pivot = new Vector2(0.5f, 1);
            arenaSubtitle.color = new Color(0.62f, 0.54f, 0.78f);
            var plusSideTitle = MakeText(wordArenaPanel.transform, "✦ СТОРОНА ПЛЮС", 20, FontStyle.Bold, new Vector2(-250, -250), new Vector2(440, 44), TextAnchor.MiddleCenter);
            plusSideTitle.rectTransform.anchorMin = new Vector2(0.5f, 1); plusSideTitle.rectTransform.anchorMax = new Vector2(0.5f, 1); plusSideTitle.rectTransform.pivot = new Vector2(0.5f, 1); plusSideTitle.color = new Color(0.35f, 0.9f, 0.62f);
            var minusSideTitle = MakeText(wordArenaPanel.transform, "☠ СТОРОНА МИНУС", 20, FontStyle.Bold, new Vector2(250, -250), new Vector2(440, 44), TextAnchor.MiddleCenter);
            minusSideTitle.rectTransform.anchorMin = new Vector2(0.5f, 1); minusSideTitle.rectTransform.anchorMax = new Vector2(0.5f, 1); minusSideTitle.rectTransform.pivot = new Vector2(0.5f, 1); minusSideTitle.color = new Color(1f, 0.35f, 0.48f);
            wordArenaStatsText = MakeText(wordArenaPanel.transform, "", 20, FontStyle.Bold, new Vector2(0, -315), new Vector2(1000, 220), TextAnchor.MiddleCenter);
            wordArenaStatsText.rectTransform.anchorMin = new Vector2(0.5f, 1); wordArenaStatsText.rectTransform.anchorMax = new Vector2(0.5f, 1); wordArenaStatsText.rectTransform.pivot = new Vector2(0.5f, 1);
            var arenaTrack = MakePanel(wordArenaPanel.transform, "Arena Advantage Track", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -570), new Vector2(920, 32), new Color(0.32f, 0.12f, 0.2f, 1f));
            var arenaTrackRect = arenaTrack.GetComponent<RectTransform>();
            arenaTrackRect.anchorMin = new Vector2(0.5f, 1); arenaTrackRect.anchorMax = new Vector2(0.5f, 1); arenaTrackRect.pivot = new Vector2(0.5f, 1); arenaTrackRect.anchoredPosition = new Vector2(0, -570); arenaTrackRect.sizeDelta = new Vector2(920, 32);
            var arenaFill = MakePanel(arenaTrack.transform, "Plus Advantage", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.25f, 0.82f, 0.52f, 1f));
            var arenaFillRect = arenaFill.GetComponent<RectTransform>();
            arenaFillRect.anchorMin = new Vector2(0, 0); arenaFillRect.anchorMax = new Vector2(0.5f, 1); arenaFillRect.offsetMin = Vector2.zero; arenaFillRect.offsetMax = Vector2.zero;
            wordArenaAdvantageFill = arenaFill.GetComponent<Image>();
            var arenaFootnote = MakeText(wordArenaPanel.transform, "Победы считаются по срабатываниям настроенных фраз в Twitch-чате. Статистика текущей сессии.", 14, FontStyle.Italic, new Vector2(0, -630), new Vector2(1000, 44), TextAnchor.MiddleCenter);
            arenaFootnote.rectTransform.anchorMin = new Vector2(0.5f, 1); arenaFootnote.rectTransform.anchorMax = new Vector2(0.5f, 1); arenaFootnote.rectTransform.pivot = new Vector2(0.5f, 1);
            wordArenaPanel.SetActive(false);

            topPhrasesTabContent = CreateStatsTab("Top Phrases Tab Content", "ТОП-10 ЧАСТЫХ ФРАЗ", out topPhrasesText);
            topChattersTabContent = CreateStatsTab("Top Chatters Tab Content", "ТОП-10 АКТИВНЫХ ЧАТТЕРОВ", out topChattersText);
            RefreshChatStats();
            SetLeftTab(0);

            evolutionPanel = MakePanel(canvasObject.transform, "Aura Evolution", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(285, -115), new Vector2(520, 650), new Color(0.051f, 0.039f, 0.102f, 0.98f));
            evolutionPanel.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            var evolutionTitle = MakeText(evolutionPanel.transform, "ЭВОЛЮЦИЯ АУРЫ", 21, FontStyle.Bold, new Vector2(18, -16), new Vector2(484, 40), TextAnchor.MiddleCenter);
            evolutionTitle.color = new Color(0.78f, 0.58f, 1f);
            wordArenaEntryButton = MakeButton(evolutionPanel.transform, "⚔  АРЕНА СЛОВ  →", new Vector2(34, -355), new Vector2(452, 42), () => { if (wordArenaPanel != null) { wordArenaPanel.SetActive(true); wordArenaPanel.transform.SetAsLastSibling(); RefreshWordArena(); } });
            MakeButton(evolutionPanel.transform, "☠  УГОЛ ПОЗОРА  →", new Vector2(34, -405), new Vector2(452, 42), ToggleShameCorner);
            auraStageText = MakeText(evolutionPanel.transform, "🐾 Начинающий", 24, FontStyle.Bold, new Vector2(18, -90), new Vector2(484, 150), TextAnchor.MiddleCenter);
MakeText(evolutionPanel.transform, "ПРОГРЕСС ДО СЛЕДУЮЩЕГО РАНГА", 12, FontStyle.Bold, new Vector2(18, -252), new Vector2(484, 26), TextAnchor.MiddleCenter);
            // Filled UI Images need an explicit sprite so Unity can generate the fill mesh.
            auraProgressSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
            auraProgressSprite.name = "Aura Progress White Sprite";

            var progressTrackObject = new GameObject("Aura XP Bar Track", typeof(RectTransform), typeof(Image));
            progressTrackObject.transform.SetParent(evolutionPanel.transform, false);
            var progressTrackRect = progressTrackObject.GetComponent<RectTransform>();
            progressTrackRect.anchorMin = new Vector2(0, 1);
            progressTrackRect.anchorMax = new Vector2(0, 1);
            progressTrackRect.pivot = new Vector2(0, 1);
            progressTrackRect.anchoredPosition = new Vector2(34, -282);
            progressTrackRect.sizeDelta = new Vector2(452, 18);
            var trackImage = progressTrackObject.GetComponent<Image>();
            trackImage.sprite = auraProgressSprite;
            trackImage.type = Image.Type.Simple;
            trackImage.color = new Color(0.102f, 0.086f, 0.188f, 1f); // #1a1630
            trackImage.raycastTarget = false;

            var progressFillObject = new GameObject("Aura XP Bar Fill", typeof(RectTransform), typeof(Image));
            progressFillObject.transform.SetParent(progressTrackObject.transform, false);
            var progressFillRect = progressFillObject.GetComponent<RectTransform>();
            progressFillRect.anchorMin = Vector2.zero;
            progressFillRect.anchorMax = Vector2.one;
            progressFillRect.pivot = new Vector2(0.5f, 0.5f);
            progressFillRect.offsetMin = Vector2.zero;
            progressFillRect.offsetMax = Vector2.zero;
            auraProgressFill = progressFillObject.GetComponent<Image>();
            auraProgressFill.sprite = auraProgressSprite;
            auraProgressFill.type = Image.Type.Filled;
            auraProgressFill.fillMethod = Image.FillMethod.Horizontal;
            auraProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            auraProgressFill.fillAmount = 0f;
            auraProgressFill.color = new Color(0.545f, 0.361f, 0.965f, 1f); // #8b5cf6
            auraProgressFill.raycastTarget = false;
            auraProgressText = MakeText(evolutionPanel.transform, "0 / 10 XP до следующего ранга", 12, FontStyle.Bold, new Vector2(18, -304), new Vector2(484, 22), TextAnchor.MiddleCenter);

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

        private GameObject MakeButton(Transform parent, string label, Vector2 position, Vector2 dimensions, Action callback)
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
            return go;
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
            RecordChatStats(displayName, message, userId);
            AnalyzeGoodCorner(displayName, message);
            AnalyzeBanwordCorner(displayName, message, userId);
            AnalyzeShameCorner(displayName, message, userId);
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
            positiveWordWins++;
            RefreshWordArena();
            SavePersistentData();
            RefreshAura();
            if (aura > 0 && GetRankForXp(aura) > GetRankForXp(aura - 1))
            {
                SetStatus("Новый ранг: " + GetAuraRankName(GetRankForXp(aura)));
            }
        }

        private void ResetAura()
        {
            aura = 0;
            SavePersistentData();
            RefreshAura();
            SetStatus("Аура сброшена до 0.");
        }

        private void RemoveAura()
        {
            aura -= 1;
            negativeWordWins++;
            RefreshWordArena();
            SavePersistentData();
            RefreshAura();
        }

        private void AppendChat(string line)
        {
            if (chatText == null) return;
            var lines = (chatText.text + (chatText.text.Length == 0 ? "" : "\n") + line).Split('\n');
            var start = Math.Max(0, lines.Length - 14);
            chatText.text = string.Join("\n", lines, start, lines.Length - start);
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

        private void RefreshAura()
        {
            if (auraText != null) auraText.text = "АУРА: " + aura.ToString("N0") + " XP";
            if (auraStageText == null) return;

            if (aura < 0)
            {
                if (aura <= -50) auraStageText.text = "☠️ Абсолютный позор\nОтрицательная аура";
                else if (aura <= -25) auraStageText.text = "🗑️ Безнадёжный случай\nОтрицательная аура";
                else if (aura <= -10) auraStageText.text = "💀 Ходячий кринж\nОтрицательная аура";
                else if (aura <= -5) auraStageText.text = "🥴 Посмешище чата\nОтрицательная аура";
                else auraStageText.text = "🤡 Опозорившийся\nОтрицательная аура";
                if (auraProgressText != null) auraProgressText.text = "Вернись в плюс: " + aura + " XP";
                if (auraProgressFill != null) auraProgressTarget = 0f;
                return;
            }

            int rank = GetRankForXp(aura);
            long currentRankXp = GetTotalXpForRank(rank);
            long nextRankXp = rank >= 10000 ? currentRankXp : GetTotalXpForRank(rank + 1);
            long earnedThisRank = aura - currentRankXp;
            long neededThisRank = Math.Max(1L, nextRankXp - currentRankXp);
            float progress = rank >= 10000 ? 1f : Mathf.Clamp01((float)earnedThisRank / neededThisRank);
            auraStageText.text = "✦ " + GetAuraRankName(rank) + " ✦\nРАНГ " + rank.ToString("N0") + " / 10 000";
            if (auraProgressText != null)
                auraProgressText.text = rank >= 10000 ? "МАКСИМАЛЬНЫЙ РАНГ · " + aura.ToString("N0") + " XP" :
                    earnedThisRank.ToString("N0") + " / " + neededThisRank.ToString("N0") + " XP набрано · осталось " + Math.Max(0L, nextRankXp - aura).ToString("N0") + " XP до ранга " + (rank + 1).ToString("N0");
            if (auraProgressFill != null) auraProgressTarget = progress;
        }

        private GameObject CreateStatsTab(string objectName, string heading, out Text contentText)
        {
            var rootObject = new GameObject(objectName, typeof(RectTransform));
            rootObject.transform.SetParent(panel.transform, false);
            var root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0, 1); root.anchorMax = new Vector2(0, 1); root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(0, -104); root.sizeDelta = new Vector2(560, 530);

            var headingText = MakeText(rootObject.transform, heading, 13, FontStyle.Bold, new Vector2(16, -12), new Vector2(520, 28), TextAnchor.MiddleLeft);
            headingText.color = new Color(0.72f, 0.58f, 1f);

            var scrollObject = new GameObject("Leaderboard Scroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollObject.transform.SetParent(rootObject.transform, false);
            var scrollRect = scrollObject.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0, 1); scrollRect.anchorMax = new Vector2(0, 1); scrollRect.pivot = new Vector2(0, 1);
            scrollRect.anchoredPosition = new Vector2(12, -48); scrollRect.sizeDelta = new Vector2(536, 466);
            scrollObject.GetComponent<Image>().color = new Color(0.055f, 0.043f, 0.095f, 0.9f);
            scrollObject.GetComponent<Mask>().showMaskGraphic = false;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollObject.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero; viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var content = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1); contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1); contentRect.anchoredPosition = Vector2.zero; contentRect.sizeDelta = Vector2.zero;
            var rowsLayout = content.GetComponent<VerticalLayoutGroup>();
            rowsLayout.padding = new RectOffset(8, 8, 8, 8); rowsLayout.spacing = 7;
            rowsLayout.childControlWidth = true; rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true; rowsLayout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.viewport = viewportRect; scroll.content = contentRect; scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            contentText = null; // Rows are individual UI objects, not a concatenated text block.
            if (objectName.IndexOf("Phrases", StringComparison.OrdinalIgnoreCase) >= 0)
                topPhrasesRowsRoot = contentRect;
            else
                topChattersRowsRoot = contentRect;

            rootObject.SetActive(false);
            return rootObject;
        }

        private void RecordChatStats(string displayName, string message, string userId)
        {
            string chatterKey = (displayName ?? "").Trim();
            if (!string.IsNullOrEmpty(chatterKey))
            {
                if (!IsBotNickname(chatterKey)) { int count; chatterCounts.TryGetValue(chatterKey, out count); chatterCounts[chatterKey] = count + 1; if (!string.IsNullOrEmpty(userId)) chatterUserIds[chatterKey] = userId; }
            }

            AnalyzeChatMood(message ?? "");
            string phrase = System.Text.RegularExpressions.Regex.Replace((message ?? "").Trim(), @"\s+", " ");
            if (phrase.Length > 0)
            {
                string key = phrase.ToLowerInvariant();
                int count;
                phraseCounts.TryGetValue(key, out count);
                phraseCounts[key] = count + 1;
                if (!phraseDisplay.ContainsKey(key)) phraseDisplay[key] = phrase;
            }
            RefreshChatStats();
            RefreshAuraLab();
            SavePersistentData();
        }

        private void RefreshChatStats()
        {
            RefreshPhraseRows();
            RefreshChatterRows();
        }

        private static List<KeyValuePair<string, int>> GetTopEntries(Dictionary<string, int> counts)
        {
            var entries = new List<KeyValuePair<string, int>>(counts);
            entries.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            if (entries.Count > 10) entries.RemoveRange(10, entries.Count - 10);
            return entries;
        }

        private static string MessageCount(int count)
        {
            int n = Math.Abs(count) % 100;
            int last = n % 10;
            string word = n >= 11 && n <= 14 ? "сообщений" : last == 1 ? "сообщение" : last >= 2 && last <= 4 ? "сообщения" : "сообщений";
            return count + " " + word;
        }

        private void ClearStatsRows(RectTransform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
        }

        private void RefreshPhraseRows()
        {
            if (topPhrasesRowsRoot == null) return;
            ClearStatsRows(topPhrasesRowsRoot);
            var entries = GetTopEntries(phraseCounts);
            if (entries.Count == 0) { CreateEmptyStatsRow(topPhrasesRowsRoot, "Пока нет данных. Статистика появится после сообщений в чате."); return; }

            for (int i = 0; i < entries.Count; i++)
            {
                string phrase = phraseDisplay.ContainsKey(entries[i].Key) ? phraseDisplay[entries[i].Key] : entries[i].Key;
                phrase = phrase.Replace("\r", " ").Replace("\n", " ");
                if (phrase.Length > 105) phrase = phrase.Substring(0, 102) + "…";
                var row = CreateStatsRow(topPhrasesRowsRoot, "Phrase #" + (i + 1), i, 54);
                var place = MakeText(row.transform, i == 0 ? "♛ #1" : "#" + (i + 1), 14, FontStyle.Bold, Vector2.zero, new Vector2(58, 42), TextAnchor.MiddleCenter);
                place.rectTransform.anchorMin = new Vector2(0, 0.5f); place.rectTransform.anchorMax = new Vector2(0, 0.5f); place.rectTransform.pivot = new Vector2(0, 0.5f); place.rectTransform.anchoredPosition = new Vector2(5, 0);
                place.color = i == 0 ? new Color(1f, 0.82f, 0.36f) : i == 1 ? new Color(0.78f, 0.82f, 0.94f) : i == 2 ? new Color(0.88f, 0.58f, 0.39f) : new Color(0.72f, 0.64f, 0.9f);
                var phraseText = MakeText(row.transform, phrase, 13, FontStyle.Normal, Vector2.zero, new Vector2(340, 42), TextAnchor.MiddleLeft);
                phraseText.rectTransform.anchorMin = new Vector2(0, 0); phraseText.rectTransform.anchorMax = new Vector2(1, 1);
                phraseText.rectTransform.offsetMin = new Vector2(68, 4); phraseText.rectTransform.offsetMax = new Vector2(-105, -4);
                phraseText.horizontalOverflow = HorizontalWrapMode.Wrap; phraseText.verticalOverflow = VerticalWrapMode.Truncate;
                phraseText.resizeTextForBestFit = true; phraseText.resizeTextMinSize = 10; phraseText.resizeTextMaxSize = 13;
                var count = MakeText(row.transform, MessageCount(entries[i].Value), 11, FontStyle.Bold, Vector2.zero, new Vector2(92, 40), TextAnchor.MiddleRight);
                count.rectTransform.anchorMin = new Vector2(1, 0.5f); count.rectTransform.anchorMax = new Vector2(1, 0.5f); count.rectTransform.pivot = new Vector2(1, 0.5f); count.rectTransform.anchoredPosition = new Vector2(-10, 0);
                count.color = new Color(0.78f, 0.7f, 1f);
            }
        }

        private void RefreshChatterRows()
        {
            if (topChattersRowsRoot == null) return;
            ClearStatsRows(topChattersRowsRoot);
            var humanCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in chatterCounts) if (!IsBotNickname(pair.Key)) humanCounts[pair.Key] = pair.Value;
            var entries = GetTopEntries(humanCounts);
            if (entries.Count == 0) { CreateEmptyStatsRow(topChattersRowsRoot, "Пока нет данных. Статистика появится после сообщений в чате."); return; }

            for (int i = 0; i < entries.Count; i++)
            {
                string userId;
                chatterUserIds.TryGetValue(entries[i].Key, out userId);
                float rowHeight = i == 0 ? 66f : 58f;
                float avatarSize = i == 0 ? 46f : 38f;
                var row = CreateStatsRow(topChattersRowsRoot, "Chatter #" + (i + 1), i, rowHeight);

                // Use a real horizontal layout so every child is centered on the same vertical axis.
                var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
                rowLayout.childAlignment = TextAnchor.MiddleLeft;
                rowLayout.padding = new RectOffset(6, 10, 0, 0);
                rowLayout.spacing = 6f;
                rowLayout.childControlWidth = true;
                rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = false;
                rowLayout.childForceExpandHeight = false;

                var place = MakeText(row.transform, i == 0 ? "♛ #1" : "#" + (i + 1), 13, FontStyle.Bold, Vector2.zero, new Vector2(54, 42), TextAnchor.MiddleCenter);
                var placeLayout = place.gameObject.AddComponent<LayoutElement>();
                placeLayout.minWidth = 54f;
                placeLayout.preferredWidth = 54f;
                placeLayout.minHeight = 42f;
                placeLayout.preferredHeight = 42f;
                place.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                place.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                place.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                place.color = i == 0 ? new Color(1f, 0.82f, 0.36f) : i == 1 ? new Color(0.78f, 0.82f, 0.94f) : i == 2 ? new Color(0.88f, 0.58f, 0.39f) : new Color(0.72f, 0.64f, 0.9f);

                var avatarObject = new GameObject("Avatar Slot", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                avatarObject.transform.SetParent(row.transform, false);
                var avatarRect = avatarObject.GetComponent<RectTransform>();
                avatarRect.anchorMin = new Vector2(0.5f, 0.5f);
                avatarRect.anchorMax = new Vector2(0.5f, 0.5f);
                avatarRect.pivot = new Vector2(0.5f, 0.5f);
                avatarRect.anchoredPosition = Vector2.zero;
                avatarRect.sizeDelta = new Vector2(avatarSize, avatarSize);
                var avatarLayout = avatarObject.GetComponent<LayoutElement>();
                avatarLayout.minWidth = avatarSize;
                avatarLayout.preferredWidth = avatarSize;
                avatarLayout.minHeight = avatarSize;
                avatarLayout.preferredHeight = avatarSize;
                var avatar = avatarObject.GetComponent<Image>();
                avatar.color = new Color(0.28f, 0.19f, 0.43f, 1f);
                avatar.preserveAspect = true;
                if (!string.IsNullOrEmpty(userId)) AttachAvatar(userId, avatar);

                var name = MakeText(row.transform, entries[i].Key, 14, FontStyle.Bold, Vector2.zero, new Vector2(210, 42), TextAnchor.MiddleLeft);
                var nameLayout = name.gameObject.AddComponent<LayoutElement>();
                nameLayout.minWidth = 40f;
                nameLayout.preferredWidth = 190f;
                nameLayout.flexibleWidth = 1f;
                nameLayout.minHeight = 42f;
                nameLayout.preferredHeight = 42f;
                name.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                name.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                name.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;

                var count = MakeText(row.transform, MessageCount(entries[i].Value), 11, FontStyle.Bold, Vector2.zero, new Vector2(100, 40), TextAnchor.MiddleRight);
                var countLayout = count.gameObject.AddComponent<LayoutElement>();
                countLayout.minWidth = 100f;
                countLayout.preferredWidth = 100f;
                countLayout.minHeight = 40f;
                countLayout.preferredHeight = 40f;
                count.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                count.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                count.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                count.color = new Color(0.78f, 0.7f, 1f);
            }
        }

        private GameObject CreateStatsRow(RectTransform parent, string rowName, int rankIndex, float height)
        {
            var row = new GameObject(rowName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = height;
            row.GetComponent<LayoutElement>().minHeight = height;
            var image = row.GetComponent<Image>();
            image.color = rankIndex == 0 ? new Color(0.25f, 0.17f, 0.34f, 1f) :
                rankIndex == 1 ? new Color(0.16f, 0.16f, 0.25f, 1f) :
                rankIndex == 2 ? new Color(0.22f, 0.14f, 0.12f, 1f) : new Color(0.105f, 0.08f, 0.16f, 1f);
            return row;
        }

        private void CreateEmptyStatsRow(RectTransform parent, string message)
        {
            var row = CreateStatsRow(parent, "Empty Stats", 3, 64);
            var label = MakeText(row.transform, message, 13, FontStyle.Italic, new Vector2(10, 0), new Vector2(500, 60), TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(12, 4); label.rectTransform.offsetMax = new Vector2(-12, -4);
            label.color = new Color(0.7f, 0.64f, 0.8f);
        }

        private void AttachAvatar(string userId, Image target)
        {
            if (string.IsNullOrEmpty(userId) || target == null) return;
            Sprite cached;
            if (avatarCache.TryGetValue(userId, out cached) && cached != null)
            {
                target.sprite = cached; target.color = Color.white; return;
            }
            if (!avatarTargets.ContainsKey(userId)) avatarTargets[userId] = new List<Image>();
            avatarTargets[userId].Add(target);
            float retryAt;
            if (!avatarRequests.Contains(userId) && (!avatarRetryAfter.TryGetValue(userId, out retryAt) || Time.unscaledTime >= retryAt))
            {
                avatarRequests.Add(userId);
                _ = LoadAvatar(userId, target);
            }
        }


        private static bool ContainsAny(string value, string[] words)
        {
            for (int i = 0; i < words.Length; i++)
                if (value.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private void AnalyzeChatMood(string message)
        {
            string value = (message ?? "").Trim();
            if (value.Length == 0) return;
            string lower = value.ToLowerInvariant();
            moodMessageTotal++;
            recentChatMessages.Add(value);
            if (recentChatMessages.Count > 120) recentChatMessages.RemoveAt(0);
            bool positive = ContainsAny(lower, new[] { "круто", "класс", "имба", "топ", "люблю", "спасибо", "молодец", "красава", "хорош", "nice", "great", "pog", "love", "супер", "легенда", "❤", "❤️", "💜" });
            bool negative = ContainsAny(lower, new[] { "плохо", "ужас", "отстой", "скучно", "надоел", "слаб", "позор", "кринж", "trash", "bad", "boring", "hate", "душно", "фу" });
            bool sarcasm = ContainsAny(lower, new[] { "ага, конечно", "ну да", "гениально", "очень смешно", "аплодисменты", "браво", "ясно-понятно", "sure", "yeah right", "клоун", "🤡", "))))", ")))))" });
            bool boredom = ContainsAny(lower, new[] { "скучно", "когда уже", "долго", "уснул", "сонно", "одно и то же", "смен", "другую игру", "boring", "sleep" });
            bool hype = ContainsAny(lower, new[] { "погнали", "вау", "оооо", "жесть", "изи", "победа", "го-го", "lets go", "let's go", "pog", "🔥", "!!!" }) || (value == value.ToUpperInvariant() && value.Length >= 5);
            bool streamerPositive = ContainsAny(lower, new[] { "стример топ", "ты лучший", "красава", "молодец", "люблю тебя", "хорош играешь", "спасибо за стрим", "легенда", "уважаю", "контент топ" });
            bool streamerNegative = ContainsAny(lower, new[] { "стример плох", "ты плох", "удали игру", "закрой стрим", "не умеешь", "играешь ужасно", "тупишь", "иди учись" });
            if (positive) moodPositive++;
            if (negative) moodNegative++;
            if (sarcasm) moodSarcasm++;
            if (boredom) moodBoredom++;
            if (hype) moodHype++;
            if (streamerPositive) moodStreamerPositive++;
            if (streamerNegative) moodStreamerNegative++;
            if (value.Contains("?") || value.Contains("？")) moodQuestions++;
            if (value.StartsWith("!")) moodCommands++;
            if (ContainsAny(lower, new[] { "kekw", "lul", "pog", "pepe", "omegalul", "😂", "🤣", "💀", "catjam", "monkas", "widepeepo" })) moodEmotes++;
            if (ContainsAny(lower, new[] { "привет", "здарова", "хай", "ку ", "hello", "hey", "добрый вечер", "вернулся" })) moodGreetings++;
            if (ContainsAny(lower, new[] { "тупой", "идиот", "заткнись", "сдохни", "убог", "мразь", "дебил", "fuck you", "сука", "мудак" })) moodToxicity++;
            RefreshChatMood();
        }

        private void RefreshChatMood()
        {
            if (chatMoodText == null) return;
            int scored = moodPositive + moodNegative;
            int balance = moodPositive - moodNegative;
            string mood = scored < 3 ? "ПОКА МАЛО ДАННЫХ" : balance >= 3 ? "ДОБРОЖЕЛАТЕЛЬНО" : balance <= -3 ? "НАПРЯЖЁННО" : "СМЕШАННО";
            string streamer = moodStreamerPositive + moodStreamerNegative == 0 ? "отношение к стримеру неясно" :
                moodStreamerPositive > moodStreamerNegative ? "стримера поддерживают" :
                moodStreamerNegative > moodStreamerPositive ? "есть критика стримера" : "отношение неоднозначное";
            chatMoodText.text = "✦ НАСТРОЕНИЕ АУДИТОРИИ: " + mood + "  ·  " + streamer + "  ·  ИРОНИЯ " + moodSarcasm + "  ·  СКУКА " + moodBoredom;
            chatMoodText.color = mood == "ДОБРОЖЕЛАТЕЛЬНО" ? new Color(0.35f, 0.9f, 0.65f) :
                mood == "НАПРЯЖЁННО" ? new Color(1f, 0.42f, 0.48f) : new Color(0.82f, 0.72f, 1f);
        }

        private void BuildAuraLab(Transform parent)
        {
            auraLabBackdrop = MakePanel(parent, "Aura Lab Backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.008f, 0.004f, 0.02f, 0.78f));
            var backdropRect = auraLabBackdrop.GetComponent<RectTransform>();
            backdropRect.offsetMin = Vector2.zero; backdropRect.offsetMax = Vector2.zero;
            auraLabBackdrop.SetActive(false);

            auraLabPanel = MakePanel(parent, "Aura Lab Window", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, auraLabExpandedSize, new Color(0.035f, 0.028f, 0.075f, 1f));
            auraLabWindowRect = auraLabPanel.GetComponent<RectTransform>();
            auraLabWindowRect.pivot = new Vector2(0.5f, 0.5f);
            var border = auraLabPanel.GetComponent<Image>();
            border.color = new Color(0.10f, 0.065f, 0.17f, 1f);

            var header = MakePanel(auraLabPanel.transform, "Aura Lab Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 62), new Color(0.12f, 0.075f, 0.22f, 1f));
            var headerRect = header.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1); headerRect.anchorMax = new Vector2(1, 1); headerRect.pivot = new Vector2(0, 1);
            headerRect.anchoredPosition = Vector2.zero; headerRect.sizeDelta = new Vector2(0, 62);
            var heading = MakeText(header.transform, "✦  AURA LAB  /  50 ИНСТРУМЕНТОВ", 21, FontStyle.Bold, new Vector2(20, -8), new Vector2(600, 42), TextAnchor.MiddleLeft);
            heading.color = new Color(0.86f, 0.73f, 1f);
            var headerControls = new GameObject("Header Controls", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerControls.transform.SetParent(header.transform, false);
            var controlsRect = headerControls.GetComponent<RectTransform>();
            controlsRect.anchorMin = new Vector2(1, 0.5f); controlsRect.anchorMax = new Vector2(1, 0.5f); controlsRect.pivot = new Vector2(1, 0.5f);
            controlsRect.anchoredPosition = new Vector2(-14, 0); controlsRect.sizeDelta = new Vector2(104, 42);
            var controlsLayout = headerControls.GetComponent<HorizontalLayoutGroup>();
            controlsLayout.spacing = 8; controlsLayout.childAlignment = TextAnchor.MiddleRight; controlsLayout.childControlWidth = false; controlsLayout.childControlHeight = false; controlsLayout.childForceExpandWidth = false; controlsLayout.childForceExpandHeight = false;
            MakeButton(headerControls.transform, "—", Vector2.zero, new Vector2(46, 34), () => SetAuraLabMinimized(!auraLabMinimized));
            MakeButton(headerControls.transform, "×", Vector2.zero, new Vector2(46, 34), ToggleAuraLab);
            var drag = auraLabPanel.AddComponent<AuraLabWindowDrag>();
            drag.target = auraLabWindowRect;
            drag.canvas = canvas;

            auraLabBodyRect = MakePanel(auraLabPanel.transform, "Aura Lab Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -72), new Vector2(0, 630), new Color(0, 0, 0, 0)).GetComponent<RectTransform>();
            auraLabBodyRect.anchorMin = Vector2.zero; auraLabBodyRect.anchorMax = Vector2.one;
            auraLabBodyRect.pivot = new Vector2(0.5f, 0.5f); auraLabBodyRect.offsetMin = new Vector2(12, 12); auraLabBodyRect.offsetMax = new Vector2(-12, -72);

            var navObject = new GameObject("Lab Navigation", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            navObject.transform.SetParent(auraLabBodyRect, false);
            var navRect = navObject.GetComponent<RectTransform>();
            navRect.anchorMin = new Vector2(0, 0); navRect.anchorMax = new Vector2(0, 1); navRect.pivot = new Vector2(0, 1);
            navRect.anchoredPosition = new Vector2(18, -8); navRect.sizeDelta = new Vector2(310, -16);
            navObject.GetComponent<Image>().color = new Color(0.055f, 0.04f, 0.095f, 1f);
            navObject.GetComponent<Mask>().showMaskGraphic = false;
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(navObject.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one; viewportRect.offsetMin = Vector2.zero; viewportRect.offsetMax = Vector2.zero;
            var contentObject = new GameObject("Lab Modules", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewport.transform, false);
            auraLabContentRect = contentObject.GetComponent<RectTransform>();
            auraLabContentRect.anchorMin = new Vector2(0, 1); auraLabContentRect.anchorMax = new Vector2(1, 1); auraLabContentRect.pivot = new Vector2(0.5f, 1);
            auraLabContentRect.anchoredPosition = Vector2.zero; auraLabContentRect.sizeDelta = Vector2.zero;
            var layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8); layout.spacing = 5; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = navObject.GetComponent<ScrollRect>();
            scroll.viewport = viewportRect; scroll.content = auraLabContentRect; scroll.horizontal = false; scroll.vertical = true;
            scroll.scrollSensitivity = 20f;
            scroll.decelerationRate = 0.08f;
            scroll.inertia = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            string[] labIcons = {
                "◉", "☺", "♥", "☯", "☾", "⚡", "⚠", "♡", "?", "⌘",
                "✦", "☀", "✚", "◆", "◷", "◉", "▤", "♧", "⚑", "★",
                "◴", "◎", "◌", "◈", "〝", "☕", "🎮", "🎙", "✋", "✿",
                "⚔", "⟳", "↔", "?", "✹", "♫", "☹", "✧", "✎", "⌨",
                "♜", "↩", "☷", "⚖", "💬", "↗", "↘", "🛡", "◉", "ⓘ"
            };
            string[] sectionNames = {
                "✦  ОБЗОР И НАСТРОЕНИЕ",
                "♡  ЭМОЦИИ И РЕАКЦИИ",
                "◈  АКТИВНОСТЬ СООБЩЕСТВА",
                "⚡  ПОВЕДЕНИЕ И ВОВЛЕЧЁННОСТЬ",
                "⌁  ТРЕНДЫ И МОДЕРАЦИЯ",
                "ⓘ  СПРАВКА"
            };
            for (int i = 0; i < 50; i++)
            {
                int index = i;
                if (i == 0 || i == 4 || i == 10 || i == 20 || i == 40 || i == 49)
                {
                    int sectionIndex = i == 0 ? 0 : i == 4 ? 1 : i == 10 ? 2 : i == 20 ? 3 : i == 40 ? 4 : 5;
                    var section = MakePanel(auraLabContentRect, "Lab Section " + sectionIndex, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(290, 30),
                        new Color(0.20f, 0.12f, 0.32f, 1f));
                    var sectionLayout = section.AddComponent<LayoutElement>();
                    sectionLayout.minHeight = 30; sectionLayout.preferredHeight = 30;
                    var sectionLabel = MakeText(section.transform, sectionNames[sectionIndex], 11, FontStyle.Bold,
                        new Vector2(10, -2), new Vector2(270, 26), TextAnchor.MiddleLeft);
                    sectionLabel.color = new Color(0.82f, 0.69f, 1f);
                }

                string itemTitle = i < 20 ? LabTitles[i] : ExtraLabTitles[i - 20];
                MakeButton(auraLabContentRect, labIcons[i] + "   " + (i + 1).ToString("00") + "   " + itemTitle,
                    Vector2.zero, new Vector2(290, 42), () => SelectLabPage(index));
                var item = auraLabContentRect.GetChild(auraLabContentRect.childCount - 1).gameObject;
                var itemImage = item.GetComponent<Image>();
                auraLabTabImages.Add(itemImage);
                var itemLayout = item.AddComponent<LayoutElement>();
                itemLayout.minHeight = 42; itemLayout.preferredHeight = 42;
                var label = item.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.fontSize = 13;
                    label.alignment = TextAnchor.MiddleLeft;
                    label.rectTransform.offsetMin = new Vector2(12, 0);
                    label.rectTransform.offsetMax = new Vector2(-8, 0);
                }
            }

            var detailCard = MakePanel(auraLabBodyRect, "Lab Detail Card", new Vector2(0, 0), new Vector2(1, 1), new Vector2(344, -8), new Vector2(-362, -16), new Color(0.065f, 0.05f, 0.12f, 1f));
            var detailRect = detailCard.GetComponent<RectTransform>();
            detailRect.anchorMin = new Vector2(0, 0); detailRect.anchorMax = new Vector2(1, 1); detailRect.pivot = new Vector2(0, 1);
            detailRect.anchoredPosition = new Vector2(344, -8); detailRect.sizeDelta = new Vector2(-362, -16);
            MakeText(detailCard.transform, "АНАЛИТИКА  /  LIVE", 11, FontStyle.Bold, new Vector2(18, -12), new Vector2(500, 24), TextAnchor.MiddleLeft).color = new Color(0.64f, 0.52f, 0.88f);
            var detailViewportObject = new GameObject("Detail Viewport", typeof(RectTransform), typeof(RectMask2D));
            detailViewportObject.transform.SetParent(detailCard.transform, false);
            var detailViewport = detailViewportObject.GetComponent<RectTransform>();
            detailViewport.anchorMin = Vector2.zero; detailViewport.anchorMax = Vector2.one;
            detailViewport.offsetMin = new Vector2(18, 14); detailViewport.offsetMax = new Vector2(-18, -48);
            var detailContentObject = new GameObject("Detail Cards", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            detailContentObject.transform.SetParent(detailViewportObject.transform, false);
            auraLabDetailCardsRoot = detailContentObject.GetComponent<RectTransform>();
            auraLabDetailCardsRoot.anchorMin = new Vector2(0, 1); auraLabDetailCardsRoot.anchorMax = new Vector2(1, 1);
            auraLabDetailCardsRoot.pivot = new Vector2(0.5f, 1); auraLabDetailCardsRoot.anchoredPosition = Vector2.zero; auraLabDetailCardsRoot.sizeDelta = Vector2.zero;
            var detailLayout = detailContentObject.GetComponent<VerticalLayoutGroup>();
            detailLayout.padding = new RectOffset(0, 0, 0, 8); detailLayout.spacing = 10;
            detailLayout.childControlWidth = true; detailLayout.childControlHeight = true; detailLayout.childForceExpandWidth = true; detailLayout.childForceExpandHeight = false;
            detailContentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var detailScroll = detailCard.AddComponent<ScrollRect>();
            detailScroll.viewport = detailViewport; detailScroll.content = auraLabDetailCardsRoot;
            detailScroll.horizontal = false; detailScroll.vertical = true; detailScroll.scrollSensitivity = 20f;
            detailScroll.inertia = true; detailScroll.decelerationRate = 0.08f; detailScroll.movementType = ScrollRect.MovementType.Clamped;

            auraLabResizeHandle = MakeButton(auraLabPanel.transform, "◢", new Vector2(936, -680), new Vector2(32, 30), () => { });
            var resizeHandle = auraLabResizeHandle;
            var resizeRect = resizeHandle.GetComponent<RectTransform>();
            resizeRect.anchorMin = new Vector2(1, 0); resizeRect.anchorMax = new Vector2(1, 0); resizeRect.pivot = new Vector2(1, 0);
            resizeRect.anchoredPosition = new Vector2(-12, 12);
            var resize = resizeHandle.AddComponent<AuraLabWindowResize>();
            resize.target = auraLabWindowRect;
            resize.canvas = canvas;
            resize.minSize = new Vector2(680, 480);
            auraLabPanel.SetActive(false);
            auraLabBackdrop.SetActive(false);
            SelectLabPage(0);
        }

        private void ToggleAuraLab()
        {
            if (auraLabPanel == null) return;
            bool show = !auraLabPanel.activeSelf;
            auraLabBackdrop.SetActive(show);
            auraLabPanel.SetActive(show);
            if (show)
            {
                auraLabBackdrop.transform.SetAsLastSibling();
                auraLabPanel.transform.SetAsLastSibling();
                RefreshAuraLab();
            }
        }

        private void SetAuraLabMinimized(bool minimized)
        {
            auraLabMinimized = minimized;
            if (auraLabBodyRect != null) auraLabBodyRect.gameObject.SetActive(!minimized);
            if (auraLabResizeHandle != null) auraLabResizeHandle.SetActive(!minimized);
            if (auraLabWindowRect != null)
            {
                auraLabWindowRect.sizeDelta = minimized ? new Vector2(auraLabExpandedSize.x, 62) : auraLabExpandedSize;
            }
        }

        private void RefreshWordArena()
        {
            int total = positiveWordWins + negativeWordWins;
            float plusShare = total == 0 ? 0.5f : (float)positiveWordWins / total;
            if (wordArenaAnimation != null) StopCoroutine(wordArenaAnimation);
            if (wordArenaAdvantageFill != null) wordArenaAnimation = StartCoroutine(AnimateWordArena(Mathf.Clamp(plusShare, 0.03f, 0.97f)));
            if (wordArenaStatsText != null)
            {
                string lead = positiveWordWins == negativeWordWins ? "НИЧЬЯ — АРЕНА НА РАВНЫХ" : positiveWordWins > negativeWordWins ? "ПЕРЕВЕС У СТОРОНЫ ПЛЮС ✦" : "ПЕРЕВЕС У СТОРОНЫ МИНУС ☠";
                wordArenaStatsText.text = lead + "\n\n+ ФРАЗА: " + (string.IsNullOrEmpty(auraPhrase) ? "не задана" : auraPhrase) + "\nПОБЕД: " + positiveWordWins +
                    "\n\n− ФРАЗА: " + (string.IsNullOrEmpty(auraRemovePhrase) ? "не задана" : auraRemovePhrase) + "\nПОБЕД: " + negativeWordWins +
                    "\n\nПЕРЕВЕС: " + Math.Abs(positiveWordWins - negativeWordWins);
            }
        }

        private IEnumerator AnimateWordArena(float target)
        {
            if (wordArenaAdvantageFill == null) yield break;
            var rect = wordArenaAdvantageFill.rectTransform;
            float start = rect.anchorMax.x;
            float elapsed = 0f;
            while (elapsed < 0.45f)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / 0.45f);
                t = t * t * (3f - 2f * t);
                rect.anchorMax = new Vector2(Mathf.Lerp(start, target, t), 1f);
                yield return null;
            }
            rect.anchorMax = new Vector2(target, 1f);
            wordArenaAnimation = null;
        }

        private void ApplyAuraLabTabStyle()
        {
            for (int i = 0; i < auraLabTabImages.Count; i++)
            {
                bool active = i == selectedLabPage;
                auraLabTabImages[i].color = active ? new Color(0.42f, 0.25f, 0.72f, 1f) :
                    (i % 2 == 0 ? new Color(0.105f, 0.08f, 0.17f, 1f) : new Color(0.13f, 0.095f, 0.2f, 1f));
                var label = auraLabTabImages[i].GetComponentInChildren<Text>();
                if (label != null) label.color = active ? Color.white : new Color(0.82f, 0.78f, 0.9f);
            }
        }

        private void SelectLabPage(int index)
        {
            selectedLabPage = Mathf.Clamp(index, 0, 49);
            ApplyAuraLabTabStyle();
            RefreshAuraLab();
        }

        private void RefreshAuraLab()
        {
            if (auraLabDetailCardsRoot == null) return;
            string title = selectedLabPage < 20 ? LabTitles[selectedLabPage] : ExtraLabTitles[selectedLabPage - 20];
            string mood = moodPositive + moodNegative < 3 ? "Недостаточно данных" : moodPositive > moodNegative ? "Позитивный перевес" : moodNegative > moodPositive ? "Негативный перевес" : "Баланс реакций";
            string streamer = moodStreamerPositive + moodStreamerNegative == 0 ? "Пока нет явных сигналов" : moodStreamerPositive > moodStreamerNegative ? "Поддержка преобладает" : moodStreamerNegative > moodStreamerPositive ? "Критика преобладает" : "Поровну";
            string description = selectedLabPage < 20 ? LabDescriptions[selectedLabPage] : ExtraLabDescriptions[selectedLabPage - 20];
            string detail = "";
            switch (selectedLabPage)
            {
                case 0: detail = "Сообщений за сессию: " + moodMessageTotal + "\nПоследних сообщений: " + recentChatMessages.Count + "\nУчастников: " + chatterCounts.Count + "\nСреднее на участника: " + (chatterCounts.Count == 0 ? 0 : moodMessageTotal / chatterCounts.Count); break;
                case 1: detail = "Общий тон: " + mood + "\nПозитивные сигналы: " + moodPositive + "\nНегативные сигналы: " + moodNegative + "\nБаланс: " + (moodPositive - moodNegative); break;
                case 2: detail = "Поддержка ведущего: " + moodStreamerPositive + "\nКритика ведущего: " + moodStreamerNegative + "\nВывод: " + streamer + "\nНейтральные сообщения не считаются оценкой отношения."; break;
                case 3: detail = "Сигналы сарказма: " + moodSarcasm + "\nДоля от сообщений: " + (moodMessageTotal == 0 ? 0 : moodSarcasm * 100 / moodMessageTotal) + "%\nРаспознавание по маркерам может ошибаться без контекста."; break;
                case 4: detail = "Маркеры скуки: " + moodBoredom + "\nДоля от сообщений: " + (moodMessageTotal == 0 ? 0 : moodBoredom * 100 / moodMessageTotal) + "%\nЭто слова-сигналы, а не доказательство скуки."; break;
                case 5: detail = "Всплески хайпа: " + moodHype + "\nВопросы: " + moodQuestions + "\nЭмоути-реакции: " + moodEmotes; break;
                case 6: detail = "Грубые формулировки: " + moodToxicity + "\nНегативные сообщения: " + moodNegative + "\nКонтекст важен: резкое слово не всегда травля."; break;
                case 7: detail = "Сигналы поддержки: " + moodStreamerPositive + "\nПозитивных сообщений: " + moodPositive; break;
                case 8: detail = "Сообщений с вопросами: " + moodQuestions + "\nВсего сообщений: " + moodMessageTotal; break;
                case 9: detail = "Сообщений-команд: " + moodCommands + "\nДоля: " + (moodMessageTotal == 0 ? 0 : moodCommands * 100 / moodMessageTotal) + "%"; break;
                case 10: detail = "Сообщений с маркерами эмотов: " + moodEmotes + "\nСигналы хайпа: " + moodHype; break;
                case 11: detail = "Приветствия и возвращения: " + moodGreetings + "\nАктивных участников: " + chatterCounts.Count; break;
                case 12: detail = "Позитивных сообщений: " + moodPositive + "\nПозитивная доля: " + (moodPositive + moodNegative == 0 ? 0 : moodPositive * 100 / (moodPositive + moodNegative)) + "%"; break;
                case 13: detail = "Негативных сообщений: " + moodNegative + "\nГрубых формулировок: " + moodToxicity + "\nКритика и токсичность не объединяются."; break;
                case 14: detail = "Всего сообщений: " + moodMessageTotal + "\nПоследнее окно: " + recentChatMessages.Count + "\nКоманды: " + moodCommands + "\nВопросы: " + moodQuestions; break;
                case 15: detail = "Одобрение: " + moodPositive + "\nСомнение/негатив: " + moodNegative + "\nИроничные сигналы: " + moodSarcasm + "\nЭто не настоящее голосование."; break;
                case 16: detail = "Уникальных полных фраз: " + phraseCounts.Count + "\nСмотри «ТОП ФРАЗ», чтобы увидеть повторяющиеся сообщения."; break;
                case 17: detail = "Участников: " + chatterCounts.Count + "\nСообщений: " + moodMessageTotal + "\nСреднее на участника: " + (chatterCounts.Count == 0 ? 0 : moodMessageTotal / chatterCounts.Count); break;
                case 18: detail = "Грубость: " + moodToxicity + "\nКоманды: " + moodCommands + "\nСарказм: " + moodSarcasm + "\nТолько сигналы для ручной проверки."; break;
                case 19: detail = "НАСТРОЕНИЕ: " + mood + "\nОТНОШЕНИЕ К СТРИМЕРУ: " + streamer + "\nСАРКАЗМ: " + moodSarcasm + "\nСКУКА: " + moodBoredom + "\nХАЙП: " + moodHype + "\nТОКСИЧНЫЕ МАРКЕРЫ: " + moodToxicity; break;
                case 49:
                    detail = "СЕЙЧАС ЗАМЕЧЕНО\nНастроение: " + mood + "\nОтношение к ведущему: " + streamer +
                        "\nПозитивные сигналы: " + moodPositive + "\nНегативные сигналы: " + moodNegative +
                        "\nВозможный сарказм: " + moodSarcasm + "\nМаркеры скуки: " + moodBoredom +
                        "\nХайп: " + moodHype + "\nГрубые формулировки: " + moodToxicity +
                        "\nАктивных участников: " + chatterCounts.Count + "\nСообщений за сессию: " + moodMessageTotal +
                        "\n\nКАК ЭТО ЧИТАТЬ\nЭто оценка текста, а не мыслей зрителей. Похвала может быть ироничной, критика может быть конструктивной, а короткая фраза без контекста неоднозначна. Чем больше сообщений в выборке, тем полезнее ориентир. Не используй эти цифры как автоматическое основание для бана или тайм-аута."; break;
                default:
                    int extraIndex = selectedLabPage - 20;
                    if (selectedLabPage == 20) detail = "Сообщений за сессию: " + moodMessageTotal + "\nПоследнее окно: " + recentChatMessages.Count + "\nУчастников: " + chatterCounts.Count;
                    else if (selectedLabPage == 21) detail = "Вопросы: " + moodQuestions + "\nКоманды: " + moodCommands + "\nЭмоути-реакции: " + moodEmotes + "\nУчастники: " + chatterCounts.Count;
                    else if (selectedLabPage == 22) detail = "Позитив: " + moodPositive + "\nНегатив: " + moodNegative + "\nСарказм: " + moodSarcasm + "\nПоследнее окно: " + recentChatMessages.Count;
                    else if (selectedLabPage == 23) detail = "Позитивные сигналы: " + moodPositive + "\nНегативные сигналы: " + moodNegative + "\nГрубые формулировки: " + moodToxicity;
                    else if (selectedLabPage == 24) detail = "Сарказм: " + moodSarcasm + "\nНасмешка может быть дружеской или враждебной — алгоритм не различает это надёжно.";
                    else if (selectedLabPage == 25) detail = "Маркеры скуки: " + moodBoredom + "\nВопросы: " + moodQuestions + "\nСмена активности в сообщениях может быть просьбой, а не признаком скуки.";
                    else if (selectedLabPage == 26) detail = "Хайп: " + moodHype + "\nПозитив: " + moodPositive + "\nНегатив: " + moodNegative;
                    else if (selectedLabPage == 27) detail = "Поддержка: " + moodStreamerPositive + "\nКритика: " + moodStreamerNegative + "\nОтношение: " + streamer;
                    else if (selectedLabPage == 28) detail = "Приветствия: " + moodGreetings + "\nУчастников: " + chatterCounts.Count;
                    else if (selectedLabPage == 29) detail = "Позитивные сигналы: " + moodPositive + "\nПозитивная доля: " + (moodPositive + moodNegative == 0 ? 0 : moodPositive * 100 / (moodPositive + moodNegative)) + "%";
                    else if (selectedLabPage == 30) detail = "Грубые сигналы: " + moodToxicity + "\nНегативные сигналы: " + moodNegative + "\nСарказм: " + moodSarcasm;
                    else if (selectedLabPage == 31) detail = "Команд: " + moodCommands + "\nСообщений: " + moodMessageTotal + "\nКоманды не обязательно являются спамом.";
                    else if (selectedLabPage == 32) detail = "Сообщений: " + moodMessageTotal + "\nПоследних в окне: " + recentChatMessages.Count;
                    else if (selectedLabPage == 33) detail = "Вопросов: " + moodQuestions + "\nОтветы автоматически не связываются с вопросами.";
                    else if (selectedLabPage == 34) detail = "Хайп: " + moodHype + "\nЭмоты: " + moodEmotes;
                    else if (selectedLabPage == 35) detail = "Эмоути-маркеры: " + moodEmotes + "\nПриветствия: " + moodGreetings;
                    else if (selectedLabPage == 36) detail = "Негатив: " + moodNegative + "\nКритика ведущего: " + moodStreamerNegative;
                    else if (selectedLabPage == 37) detail = "Поддержка ведущего: " + moodStreamerPositive + "\nПозитив: " + moodPositive;
                    else if (selectedLabPage == 38) detail = "Критика ведущего: " + moodStreamerNegative + "\nНегатив: " + moodNegative;
                    else if (selectedLabPage == 39) detail = "Команд: " + moodCommands + "\nВопросов: " + moodQuestions;
                    else if (selectedLabPage == 40) detail = "Эмоты: " + moodEmotes + "\nПовторяющиеся фразы: " + phraseCounts.Count;
                    else if (selectedLabPage == 41) detail = "Приветствия: " + moodGreetings + "\nАктивных участников: " + chatterCounts.Count;
                    else if (selectedLabPage == 42) detail = "Сообщений: " + moodMessageTotal + "\nСреднее на участника: " + (chatterCounts.Count == 0 ? 0 : moodMessageTotal / chatterCounts.Count);
                    else if (selectedLabPage == 43) detail = "Участников: " + chatterCounts.Count + "\nСообщений: " + moodMessageTotal + "\nТоп чаттеры — в отдельной вкладке.";
                    else if (selectedLabPage == 44) detail = "Последних сообщений: " + recentChatMessages.Count + "\nПоследний текст: " + (recentChatMessages.Count == 0 ? "пока пусто" : recentChatMessages[recentChatMessages.Count - 1]);
                    else if (selectedLabPage == 45) detail = "Позитив: " + moodPositive + "\nНегатив: " + moodNegative + "\nБаланс: " + (moodPositive - moodNegative);
                    else if (selectedLabPage == 46) detail = "Негатив: " + moodNegative + "\nПозитив: " + moodPositive + "\nБаланс: " + (moodNegative - moodPositive);
                    else if (selectedLabPage == 47) detail = "Грубые формулировки: " + moodToxicity + "\nКоманды: " + moodCommands + "\nСарказм: " + moodSarcasm + "\nПроверь контекст вручную.";
                    else detail = "Сообщений: " + moodMessageTotal + "\nАктивных участников: " + chatterCounts.Count + "\nПри малой выборке оценка нестабильна.";
                    break;
            }
            BuildAuraLabDetailCards(title, description, detail);
        }

        private void BuildAuraLabDetailCards(string title, string description, string detail)
        {
            if (auraLabDetailCardsRoot == null) return;
            for (int i = auraLabDetailCardsRoot.childCount - 1; i >= 0; i--) Destroy(auraLabDetailCardsRoot.GetChild(i).gameObject);
            CreateLabInfoCard(auraLabDetailCardsRoot, title.ToUpperInvariant(), "✦  AURA LAB  /  LIVE", new Color(0.48f, 0.30f, 0.78f, 1f), 34);
            CreateLabInfoCard(auraLabDetailCardsRoot, "О ЧЁМ ЭТОТ МОДУЛЬ", description, new Color(0.20f, 0.14f, 0.31f, 1f), 74);
            var lines = (detail ?? "Нет данных").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            RectTransform metricParent = auraLabDetailCardsRoot;
            if (selectedLabPage == 49)
            {
                var gridObject = new GameObject("Mood Metrics Grid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
                gridObject.transform.SetParent(auraLabDetailCardsRoot, false);
                metricParent = gridObject.GetComponent<RectTransform>();
                var grid = gridObject.GetComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(280, 82); grid.spacing = new Vector2(10, 10);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
                grid.childAlignment = TextAnchor.UpperCenter;
                gridObject.GetComponent<LayoutElement>().preferredHeight = Mathf.Ceil(lines.Length / 2f) * 92f;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                int separator = line.IndexOf(':');
                string metricTitle = separator > 0 ? line.Substring(0, separator).Trim() : (i == 0 ? "СИГНАЛ" : "ПОКАЗАТЕЛЬ");
                string metricValue = separator > 0 ? line.Substring(separator + 1).Trim() : line;
                CreateLabInfoCard(metricParent, metricTitle.ToUpperInvariant(), metricValue, new Color(0.105f, 0.08f, 0.17f, 1f), 82);
            }
            if (selectedLabPage == 49)
                CreateLabInfoCard(auraLabDetailCardsRoot, "КАК ЧИТАТЬ НАСТРОЕНИЕ", "Это оценка текста, а не мыслей зрителей. Похвала бывает ироничной, критика — конструктивной, короткая фраза без контекста неоднозначна. Не используй эти цифры как автоматическое основание для бана или тайм-аута.", new Color(0.28f, 0.20f, 0.42f, 1f), 104);
            CreateLabInfoCard(auraLabDetailCardsRoot, "СЕССИЯ", "Данные текущей сессии · сбрасываются при перезапуске.", new Color(0.15f, 0.105f, 0.23f, 1f), 54);
            Canvas.ForceUpdateCanvases();
        }

        private void CreateLabInfoCard(Transform parent, string heading, string body, Color background, float height)
        {
            var card = new GameObject("Lab Metric Card", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(parent, false);
            card.GetComponent<Image>().color = background;
            var element = card.GetComponent<LayoutElement>(); element.minHeight = height; element.preferredHeight = height;
            var title = MakeText(card.transform, heading, 12, FontStyle.Bold, new Vector2(14, -8), new Vector2(500, 22), TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = new Vector2(1, 1); title.rectTransform.offsetMin = new Vector2(14, -30); title.rectTransform.offsetMax = new Vector2(-14, -8);
            title.color = new Color(0.82f, 0.70f, 1f);
            var value = MakeText(card.transform, body, 14, FontStyle.Normal, new Vector2(14, -34), new Vector2(500, height - 40), TextAnchor.UpperLeft);
            value.rectTransform.anchorMin = new Vector2(0, 0); value.rectTransform.anchorMax = new Vector2(1, 1);
            value.rectTransform.offsetMin = new Vector2(14, 8); value.rectTransform.offsetMax = new Vector2(-14, -32);
            value.horizontalOverflow = HorizontalWrapMode.Wrap; value.verticalOverflow = VerticalWrapMode.Truncate;
        }


        private static bool IsBotNickname(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            return n.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("streamelements", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("moobot", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void BuildShameCorner(Transform parent)
        {
            shameCornerPanel = MakePanel(parent, "УГОЛ ПОЗОРА", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680), new Color(0.045f, 0.025f, 0.065f, 1f));
            var root = shameCornerPanel.GetComponent<RectTransform>();
            root.pivot = new Vector2(0.5f, 0.5f);
            var header = MakePanel(shameCornerPanel.transform, "Shame Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 76), new Color(0.20f, 0.055f, 0.12f, 1f));
            var heading = MakeText(header.transform, "☠  УГОЛ ПОЗОРА", 25, FontStyle.Bold, new Vector2(22, -8), new Vector2(560, 38), TextAnchor.MiddleLeft);
            heading.color = new Color(1f, 0.66f, 0.72f);
            MakeText(header.transform, "Лёгкие нарушения чата · шуточная доска · не бан-лист", 12, FontStyle.Italic, new Vector2(24, -43), new Vector2(650, 22), TextAnchor.MiddleLeft).color = new Color(0.82f, 0.68f, 0.74f);
            MakeButton(header.transform, "БАНВОРДЫ", new Vector2(560, -14), new Vector2(88, 38), ToggleBanwordCorner);
            MakeButton(header.transform, "ДОБРО", new Vector2(654, -14), new Vector2(76, 38), ToggleGoodCorner);
            MakeButton(header.transform, "ОЧИСТИТЬ", new Vector2(744, -14), new Vector2(62, 38), ClearShameCorner);
            MakeButton(header.transform, "СБРОС", new Vector2(810, -14), new Vector2(50, 38), ShowResetAllConfirmation);
            MakeButton(header.transform, "×", new Vector2(862, -12), new Vector2(30, 42), ToggleShameCorner);
            var listObject = new GameObject("Shame Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            listObject.transform.SetParent(shameCornerPanel.transform, false);
            var listRect = listObject.GetComponent<RectTransform>();
            listRect.anchorMin = Vector2.zero; listRect.anchorMax = Vector2.one; listRect.offsetMin = new Vector2(18, 18); listRect.offsetMax = new Vector2(-18, -92);
            listObject.GetComponent<Image>().color = new Color(0.07f, 0.045f, 0.09f, 1f);
            var viewport = listRect;
            var content = new GameObject("Shame Entries", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(listObject.transform, false);
            shameCornerRowsRoot = content.GetComponent<RectTransform>();
            shameCornerRowsRoot.anchorMin = new Vector2(0, 1); shameCornerRowsRoot.anchorMax = new Vector2(1, 1);
            shameCornerRowsRoot.pivot = new Vector2(0.5f, 1); shameCornerRowsRoot.anchoredPosition = Vector2.zero; shameCornerRowsRoot.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 8;
            layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = listObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = shameCornerRowsRoot; scroll.horizontal = false; scroll.vertical = true;
            scroll.scrollSensitivity = 24f; scroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(shameCornerPanel.transform, "Причины формируются по повторяющимся сигналам: ссылки, флуд, однотипные сообщения и провокации. Ошибочные срабатывания возможны.", 11, FontStyle.Italic, new Vector2(20, 14), new Vector2(850, 34), TextAnchor.MiddleLeft).color = new Color(0.70f, 0.62f, 0.73f);
            shameCornerPanel.SetActive(false);
            BuildGoodCorner(parent);
            BuildBanwordCorner(parent);
            RefreshShameCorner();
        }

        private static bool ContainsBanword(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string lower = value.ToLowerInvariant().Replace('ё', 'е');
            string[] roots = {
                "хуй", "хуя", "хуе", "хуи", "пизд", "еба", "ебу", "ебл", "ебн", "бля", "бляд",
                "мудак", "мудил", "долбо", "залуп", "шлюх", "гандон", "говн", "дерьм", "сук",
                "нахер", "нахуй", "похер", "похуй", "ублюд", "мраз", "сволоч",
                "fuck", "shit", "bitch", "cunt", "asshole", "motherf", "bastard",
                "dickhead", "dick", "cock", "pussy", "whore", "slut", "twat", "wanker", "prick",
                "puta", "puto", "mierda", "joder", "carajo", "foda",
                "merde", "putain", "connard", "scheiss", "arsch", "fotze", "hurensohn",
                "stronzo", "cazzo", "merda", "kanker", "tering"
            };
            string compact = System.Text.RegularExpressions.Regex.Replace(lower, @"[^\\p{L}\\p{N}]", "");
            for (int i = 0; i < roots.Length; i++)
            {
                if (compact.Contains(roots[i])) return true;
            }
            return false;
        }

        private void BuildBanwordCorner(Transform parent)
        {
            banwordCornerPanel = MakePanel(parent, "УГОЛ БАНВОРДОВ", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680), new Color(0.075f, 0.035f, 0.035f, 1f));
            var header = MakePanel(banwordCornerPanel.transform, "Banword Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 76), new Color(0.25f, 0.065f, 0.055f, 1f));
            MakeText(header.transform, "⚠  УГОЛ БАНВОРДОВ", 24, FontStyle.Bold, new Vector2(22, -8), new Vector2(650, 38), TextAnchor.MiddleLeft).color = new Color(1f, 0.68f, 0.58f);
            MakeText(header.transform, "Сообщения с обсценной лексикой · автоматическая фиксация для модерации", 12, FontStyle.Italic, new Vector2(24, -43), new Vector2(700, 22), TextAnchor.MiddleLeft).color = new Color(0.88f, 0.70f, 0.66f);
            MakeButton(header.transform, "×", new Vector2(830, -12), new Vector2(48, 42), ToggleBanwordCorner);
            var list = new GameObject("Banword Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)); list.transform.SetParent(banwordCornerPanel.transform, false);
            var rect = list.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(18, 18); rect.offsetMax = new Vector2(-18, -92);
            list.GetComponent<Image>().color = new Color(0.09f, 0.045f, 0.045f, 1f);
            var content = new GameObject("Banword Entries", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(list.transform, false);
            banwordCornerRowsRoot = content.GetComponent<RectTransform>(); banwordCornerRowsRoot.anchorMin = new Vector2(0, 1); banwordCornerRowsRoot.anchorMax = new Vector2(1, 1); banwordCornerRowsRoot.pivot = new Vector2(0.5f, 1); banwordCornerRowsRoot.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 8; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = list.GetComponent<ScrollRect>(); scroll.viewport = rect; scroll.content = banwordCornerRowsRoot; scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 24f; scroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(banwordCornerPanel.transform, "Открой карточку, чтобы увидеть досье и исходные сообщения. Автоматическая метка не заменяет решение модератора.", 11, FontStyle.Italic, new Vector2(20, 14), new Vector2(850, 34), TextAnchor.MiddleLeft).color = new Color(0.80f, 0.68f, 0.65f);
            banwordCornerPanel.SetActive(false); RefreshBanwordCorner();
        }
        private void ToggleBanwordCorner() { if (banwordCornerPanel == null) return; bool show = !banwordCornerPanel.activeSelf; banwordCornerPanel.SetActive(show); if (show) { banwordCornerPanel.transform.SetAsLastSibling(); RefreshBanwordCorner(); } }
        private void RefreshBanwordCorner()
        {
            if (banwordCornerRowsRoot == null) return; ClearStatsRows(banwordCornerRowsRoot);
            var keys = new List<string>(); foreach (var pair in shameCategories) if (pair.Value == "banword" && shameReasons.ContainsKey(pair.Key)) keys.Add(pair.Key);
            keys.Sort((a,b) => shameCounts[b].CompareTo(shameCounts[a]));
            if (keys.Count == 0) { CreateEmptyStatsRow(banwordCornerRowsRoot, "Пока нет сообщений с обнаруженными банвордами."); return; }
            for (int i=0;i<keys.Count;i++)
            {
                string key=keys[i], userId; shameUserIds.TryGetValue(key,out userId);
                var card=CreateStatsRow(banwordCornerRowsRoot,"Banword "+i,i,82);
                var avatarSlot=new GameObject("Banword Avatar",typeof(RectTransform),typeof(Image),typeof(LayoutElement),typeof(Button)); avatarSlot.transform.SetParent(card.transform,false);
                var al=avatarSlot.GetComponent<LayoutElement>(); al.minWidth=52; al.preferredWidth=52; al.minHeight=52; al.preferredHeight=52;
                var avatar=avatarSlot.GetComponent<Image>(); avatar.color=new Color(0.28f,0.12f,0.12f); if(!string.IsNullOrEmpty(userId)) AttachAvatar(userId,avatar);
                avatarSlot.GetComponent<Button>().onClick.AddListener(()=>OpenShameDossier(key));
                string nick; shameDisplayNames.TryGetValue(key,out nick);
                var name=MakeText(card.transform,(nick??key)+"  ·  "+shameCounts[key]+" срабатыв.",14,FontStyle.Bold,new Vector2(10,0),new Vector2(600,28),TextAnchor.MiddleLeft); name.color=new Color(1f,0.78f,0.72f);
                var reason=MakeText(card.transform,shameReasons[key],11,FontStyle.Normal,new Vector2(10,-30),new Vector2(700,36),TextAnchor.UpperLeft); reason.horizontalOverflow=HorizontalWrapMode.Wrap; reason.verticalOverflow=VerticalWrapMode.Truncate;
                var open=MakeButton(card.transform,"ДОСЬЕ",new Vector2(-12,0),new Vector2(86,36),()=>OpenShameDossier(key)); var rr=open.GetComponent<RectTransform>(); rr.anchorMin=new Vector2(1,0.5f); rr.anchorMax=new Vector2(1,0.5f); rr.pivot=new Vector2(1,0.5f);
            }
        }

        private void BuildGoodCorner(Transform parent)
        {
            goodCornerPanel = MakePanel(parent, "УГОЛ ДОБРА И ПОЗИТИВА", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680), new Color(0.035f, 0.065f, 0.075f, 1f));
            var header = MakePanel(goodCornerPanel.transform, "Good Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 76), new Color(0.055f, 0.20f, 0.15f, 1f));
            MakeText(header.transform, "♡  УГОЛ ДОБРА И ПОЗИТИВА", 24, FontStyle.Bold, new Vector2(22, -8), new Vector2(650, 38), TextAnchor.MiddleLeft).color = new Color(0.62f, 1f, 0.78f);
            MakeText(header.transform, "Благодарность, поддержка и добрые слова чата", 12, FontStyle.Italic, new Vector2(24, -43), new Vector2(650, 22), TextAnchor.MiddleLeft).color = new Color(0.70f, 0.88f, 0.78f);
            MakeButton(header.transform, "×", new Vector2(830, -12), new Vector2(48, 42), ToggleGoodCorner);
            var list = new GameObject("Good Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)); list.transform.SetParent(goodCornerPanel.transform, false);
            var rect = list.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(18, 18); rect.offsetMax = new Vector2(-18, -92);
            list.GetComponent<Image>().color = new Color(0.045f, 0.085f, 0.075f, 1f);
            var content = new GameObject("Good Entries", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(list.transform, false);
            goodCornerRowsRoot = content.GetComponent<RectTransform>(); goodCornerRowsRoot.anchorMin = new Vector2(0, 1); goodCornerRowsRoot.anchorMax = new Vector2(1, 1); goodCornerRowsRoot.pivot = new Vector2(0.5f, 1); goodCornerRowsRoot.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 8; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = list.GetComponent<ScrollRect>(); scroll.viewport = rect; scroll.content = goodCornerRowsRoot; scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 24f; scroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(goodCornerPanel.transform, "Здесь сохраняются добрые сообщения. Это не рейтинг людей — только заметки поддержки.", 11, FontStyle.Italic, new Vector2(20, 14), new Vector2(850, 34), TextAnchor.MiddleLeft).color = new Color(0.65f, 0.82f, 0.72f);
            goodCornerPanel.SetActive(false); RefreshGoodCorner();
        }
        private void ToggleGoodCorner() { if (goodCornerPanel == null) return; bool show = !goodCornerPanel.activeSelf; goodCornerPanel.SetActive(show); if (show) { goodCornerPanel.transform.SetAsLastSibling(); RefreshGoodCorner(); } }
        private void RefreshGoodCorner()
        {
            if (goodCornerRowsRoot == null) return; ClearStatsRows(goodCornerRowsRoot);
            var keys = new List<string>(goodCornerCounts.Keys); keys.Sort((a,b) => goodCornerCounts[b].CompareTo(goodCornerCounts[a]));
            if (keys.Count == 0) { CreateEmptyStatsRow(goodCornerRowsRoot, "Пока нет добрых сообщений."); return; }
            for (int i=0;i<keys.Count;i++) { string key=keys[i]; var card=CreateStatsRow(goodCornerRowsRoot,"Good "+i,i,76); var name=MakeText(card.transform,goodCornerNames[key],14,FontStyle.Bold,new Vector2(12,-5),new Vector2(300,24),TextAnchor.MiddleLeft); name.color=new Color(0.62f,1f,0.78f); List<string> evidence; string latest=goodCornerEvidence.TryGetValue(key,out evidence)&&evidence.Count>0?evidence[evidence.Count-1]:"Поддержка сообщества"; var msg=MakeText(card.transform,latest,12,FontStyle.Normal,new Vector2(12,-31),new Vector2(820,40),TextAnchor.UpperLeft); msg.horizontalOverflow=HorizontalWrapMode.Wrap; msg.verticalOverflow=VerticalWrapMode.Truncate; }
        }
        private void AnalyzeGoodCorner(string displayName, string message)
        {
            string value=(message??"").Trim(); string lower=value.ToLowerInvariant(); if(value.Length==0||IsBotNickname(displayName)) return;
            if(!ContainsAny(lower,new[]{"спасибо","благодар","ценю тебя","ты лучший","ты лучшая","ты классный","ты классная","поддерживаю","люблю твои","твои эфиры","респект","молодец","красава","обожаю","вдохновляешь","удачи","верю в тебя","держись","❤️","❤","♥","💚","💜"})) return;
            string key=(displayName??"").Trim(); if(key.Length==0)return; int count; goodCornerCounts.TryGetValue(key,out count); goodCornerCounts[key]=count+1; goodCornerNames[key]=key; List<string> list; if(!goodCornerEvidence.TryGetValue(key,out list)){list=new List<string>();goodCornerEvidence[key]=list;} list.Add(DateTime.Now.ToString("HH:mm:ss")+" · "+value); if(list.Count>20)list.RemoveAt(0); RefreshGoodCorner();
        }

        private void ToggleShameCorner()
        {
            if (shameCornerPanel == null) return;
            bool show = !shameCornerPanel.activeSelf;
            shameCornerPanel.SetActive(show);
            if (show) { shameCornerPanel.transform.SetAsLastSibling(); RefreshShameCorner(); }
        }

        private bool IsClearlyPositiveMessage(string lower)
        {
            return ContainsAny(lower, new[] { "спасибо", "благодар", "ценю тебя", "ты лучший", "ты лучшая", "ты классный", "ты классная", "ты добрый", "ты добрая", "ты честный", "ты честная", "искренн", "поддерживаю", "люблю твои", "твои видео", "твои эфиры", "помогаешь", "помогают отвлечься", "приятно смотреть", "респект", "молодец", "красава", "♥", "❤", "❤️", "обожаю", "вдохновляешь" });
        }

        private string DetectShameCategory(string name, string value, string lower, string key)
        {
            if (!string.IsNullOrEmpty(name) && name.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            // A long, coherent or supportive message is not misconduct by itself.
            if (value.Length >= 420 && IsClearlyPositiveMessage(lower)) return null;
            bool hasLink = lower.Contains("http://") || lower.Contains("https://") || lower.Contains("www.") || lower.Contains("discord.gg/");
            if (hasLink) return "link";
            string previous; int repeats = 0;
            if (lastUserMessages.TryGetValue(key, out previous) && string.Equals(previous, value, StringComparison.OrdinalIgnoreCase))
                repeatedUserMessages.TryGetValue(key, out repeats);
            else repeatedUserMessages[key] = 0;
            repeats++; lastUserMessages[key] = value; repeatedUserMessages[key] = repeats;
            bool is42Only = System.Text.RegularExpressions.Regex.IsMatch(value, @"^42(?:\s+42)*$");
            int repeated42Tokens = is42Only ? System.Text.RegularExpressions.Regex.Matches(value, @"(?<!\S)42(?!\S)").Count : 0;
            if (is42Only && (repeated42Tokens >= 4 || repeats >= 4)) return "spam";
            if (!is42Only && repeats >= 3) return "spam";
            int letters = 0, upper = 0;
            for (int i = 0; i < value.Length; i++) if (char.IsLetter(value[i])) { letters++; if (char.IsUpper(value[i])) upper++; }
            if (letters >= 10 && upper >= 8 && upper / (float)letters >= 0.78f) return "caps";
            if (ContainsAny(lower, new[] { "идиот", "дебил", "тупой", "заткнись", "сдохни", "урод", "мразь", "пошёл нах", "пошел нах", "fuck you", "kys" })) return "toxic";
            if (ContainsAny(lower, new[] { "подпишись на мой", "мой канал", "заходите ко мне", "мой twitch", "мой youtube", "промокод", "реферальная ссылка" })) return "promo";
            if (ContainsAny(lower, new[] { "бесплатный nitro", "забери приз", "выиграл приз", "раздача ключей", "легкие деньги", "лёгкие деньги", "удвою деньги", "скинь пароль", "free nitro" })) return "scam";
            if (ContainsAny(lower, new[] { "спойлер", "в конце умр", "на самом деле убийца", "финал такой", "босс окажется" })) return "spoiler";
            if (ContainsAny(lower, new[] { "удали игру", "закрой стрим", "ты обязан", "делай как я", "играй нормально", "поставь это", "не туда пошёл", "не туда пошел" })) return "backseat";
            if (ContainsAny(lower, new[] { "ответь мне", "почему игноришь", "читай чат", "заметь меня", "ответь сейчас", "ну ответь" })) return "demand";
            if (ContainsAny(lower, new[] { "клоун", "плачь", "лол ты", "слабак", "ботяра", "skill issue", "тупишь", "🤡" })) return "troll";
            if (ContainsAny(lower, new[] { "разбань", "дай модера", "дай вип", "дай vip", "дай админку", "сделай модером" })) return "privilege";
            if (ContainsAny(lower, new[] { "все против", "давайте его", "накиньтесь", "затравим", "идите к нему", "завалите его" })) return "harassment";
            if (ContainsAny(lower, new[] { "спорим ты не", "бьюсь об заклад", "слабо сделать", "докажи что", "не слабо ли" })) return "bait";
            if (ContainsAny(lower, new[] { "кто со мной в дискорд", "пишите в лс", "напиши мне в личку", "го в личку", "добавь меня в друзья" })) return "offplatform";
            if (value.StartsWith("!") && value.Length > 1 && repeats >= 2) return "command";
            if (ContainsAny(lower, new[] { "kekw kekw kekw", "lul lul lul", "pog pog pog", "😂😂😂😂", "🤣🤣🤣🤣", "💀💀💀💀" })) return "emoteflood";
            if (ContainsAny(lower, new[] { "копирую:", "копипаста", "copypasta", "скопировал", "вставляю текст" })) return "copy";
            if (ContainsAny(lower, new[] { "это провал", "все тупые", "никто не умеет", "сейчас всех научу", "вы ничего не понимаете" })) return "provoker";
            // Length alone deliberately never produces a Shame Corner entry.
            return null;
        }

        private string BuildShameReason(string category, string message, string key)
        {
            string excerpt = (message ?? "").Trim();
            if (excerpt.Length > 110) excerpt = excerpt.Substring(0, 107) + "...";
            switch (category)
            {
                case "banword": return "Обнаружена обсценная лексика: «" + excerpt + "»";
                case "link": return "В сообщении обнаружен внешний адрес. Проверьте, уместна ли эта ссылка: «" + excerpt + "»";
                case "spam": return "Зафиксирован повтор одного и того же сообщения (" + (repeatedUserMessages.ContainsKey(key) ? repeatedUserMessages[key].ToString() : "несколько") + " раз): «" + excerpt + "»";
                case "caps": return "Большая часть букв в сообщении написана заглавными: «" + excerpt + "»";
                case "toxic": return "Обнаружена грубая или оскорбительная формулировка: «" + excerpt + "»";
                case "promo": return "Сообщение содержит прямое продвижение стороннего канала или промокода: «" + excerpt + "»";
                case "scam": return "Обнаружен маркер подозрительного розыгрыша или выманивания данных: «" + excerpt + "»";
                case "copy": return "Сообщение содержит явный маркер копипасты; требуется проверка контекста: «" + excerpt + "»";
                case "emoteflood": return "Обнаружена повторяющаяся последовательность эмотов: «" + excerpt + "»";
                case "provoker": return "Найдена конфликтная обобщающая формулировка: «" + excerpt + "»";
                case "bait": return "Обнаружена провокационная формулировка-вызов: «" + excerpt + "»";
                case "harassment": return "Сообщение призывает направить негатив на другого участника: «" + excerpt + "»";
                case "troll": return "Найден явный маркер насмешки или унижения: «" + excerpt + "»";
                case "spoiler": return "Сообщение содержит возможный спойлер: «" + excerpt + "»";
                case "backseat": return "Сообщение содержит настойчивые указания, как вести игру или эфир: «" + excerpt + "»";
                case "demand": return "Обнаружено требование немедленного внимания: «" + excerpt + "»";
                case "privilege": return "Обнаружена просьба о привилегиях или модераторском статусе: «" + excerpt + "»";
                case "offplatform": return "Сообщение пытается перевести общение в личные сообщения или сторонний сервис: «" + excerpt + "»";
                case "command": return "Повторяется командное сообщение: «" + excerpt + "»";
                default: return "Сработал сигнал «" + category + "». Требуется ручная проверка сообщения: «" + excerpt + "»";
            }
        }

        private void AnalyzeBanwordCorner(string displayName, string message, string userId)
        {
            string name=(displayName??"").Trim(), value=(message??"").Trim(), lower=value.ToLowerInvariant();
            if(name.Length==0 || value.Length==0 || IsBotNickname(name) || !ContainsBanword(lower)) return;
            string key=string.IsNullOrEmpty(userId)?name:userId;
            shameDisplayNames[key]=name; shameUserIds[key]=userId; shameCategories[key]="banword";
            int count; shameCounts.TryGetValue(key,out count); shameCounts[key]=count+1;
            string excerpt=value.Length>130?value.Substring(0,127)+"...":value;
            shameReasons[key]="Обнаружено обсценное слово или оскорбительная лексика в сообщении: «"+excerpt+"». Проверьте контекст и правила канала.";
            List<string> evidence; if(!shameEvidence.TryGetValue(key,out evidence)){evidence=new List<string>();shameEvidence[key]=evidence;}
            evidence.Add(DateTime.Now.ToString("HH:mm:ss")+" · БАНВОРД · "+value); if(evidence.Count>30)evidence.RemoveAt(0);
            RefreshBanwordCorner(); SavePersistentData();
        }

        private void AnalyzeShameCorner(string displayName, string message, string userId)
        {
            string name = (displayName ?? "").Trim(); string value = (message ?? "").Trim();
            if (name.Length == 0 || value.Length == 0) return;
            string key = string.IsNullOrEmpty(userId) ? name : userId;
            string existingCategory;
            if (shameCategories.TryGetValue(key, out existingCategory) && existingCategory == "banword") return;
            string category = DetectShameCategory(name, value, value.ToLowerInvariant(), key);
            if (category == null) return;
            shameDisplayNames[key] = name; shameUserIds[key] = userId;
            int count; shameCounts.TryGetValue(key, out count); shameCounts[key] = count + 1;
            shameCategories[key] = category; shameSentiments[key] = IsClearlyPositiveMessage(value.ToLowerInvariant()) ? "positive" : "unclassified"; shameFalsePositives.Remove(key); shameReasons[key] = BuildShameReason(category, value, key);
            List<string> evidence;
            if (!shameEvidence.TryGetValue(key, out evidence)) { evidence = new List<string>(); shameEvidence[key] = evidence; }
            string evidenceBadge, evidenceIcon; Color evidenceAccent, evidenceColor; GetShameCategoryStyle(category, out evidenceBadge, out evidenceIcon, out evidenceAccent, out evidenceColor);
            evidence.Add(DateTime.Now.ToString("HH:mm:ss") + " · " + evidenceBadge + " · " + value);
            if (evidence.Count > 30) evidence.RemoveAt(0);
            RefreshShameCorner(); SavePersistentData();
        }
        private void AmnestyShameEntry(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            shameFalsePositives.Add(key);
            shameReasons.Remove(key); shameDisplayNames.Remove(key); shameUserIds.Remove(key); shameCounts.Remove(key); shameCategories.Remove(key); shameEvidence.Remove(key); shameSentiments.Remove(key);
            lastUserMessages.Remove(key); repeatedUserMessages.Remove(key);
            SavePersistentData(); RefreshShameCorner();
            if (shameDossierPanel != null) { Destroy(shameDossierPanel); shameDossierPanel = null; }
            SetStatus("Амнистия применена: запись удалена из Угла позора.");
        }

        private void RefreshShameCorner()
        {
            if (shameCornerRowsRoot == null) return;
            ClearStatsRows(shameCornerRowsRoot);
            if (shameReasons.Count == 0)
            {
                CreateEmptyStatsRow(shameCornerRowsRoot, "Пока тихо. Здесь появятся повторные ссылки, флуд, провокации и другие лёгкие чат-экспонаты.");
                return;
            }
            var keys = new List<string>(); foreach (var entry in shameReasons) { string cat; shameCategories.TryGetValue(entry.Key, out cat); if (cat != "banword") keys.Add(entry.Key); }
            keys.Sort((a, b) => shameCounts[b].CompareTo(shameCounts[a]));
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i], userId, category;
                shameUserIds.TryGetValue(key, out userId);
                shameCategories.TryGetValue(key, out category);
                string badge, icon;
                Color accent, badgeColor;
                GetShameCategoryStyle(category, out badge, out icon, out accent, out badgeColor);
                var row = new GameObject("Shame Card " + i, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement), typeof(ContentSizeFitter));
                row.transform.SetParent(shameCornerRowsRoot, false);
                row.GetComponent<Image>().color = new Color(0.105f, 0.065f, 0.12f, 1f);
                var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
                rowLayout.padding = new RectOffset(12, 12, 10, 10); rowLayout.spacing = 12;
                rowLayout.childAlignment = TextAnchor.MiddleLeft; rowLayout.childControlWidth = true; rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = false; rowLayout.childForceExpandHeight = false;
                var rowElement = row.GetComponent<LayoutElement>(); rowElement.minHeight = 82; rowElement.preferredHeight = 82; rowElement.flexibleWidth = 1;
                row.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var avatarSlot = new GameObject("Avatar Slot", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(LayoutElement), typeof(Button));
                avatarSlot.transform.SetParent(row.transform, false);
                avatarSlot.GetComponent<Image>().color = new Color(0.24f, 0.15f, 0.25f, 1f);
                var slotLayout = avatarSlot.GetComponent<LayoutElement>(); slotLayout.minWidth = 54; slotLayout.preferredWidth = 54; slotLayout.minHeight = 54; slotLayout.preferredHeight = 54;
                var avatarObject = new GameObject("Avatar Image", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                avatarObject.transform.SetParent(avatarSlot.transform, false);
                var avatarRect = avatarObject.GetComponent<RectTransform>(); avatarRect.anchorMin = Vector2.zero; avatarRect.anchorMax = Vector2.one; avatarRect.offsetMin = Vector2.zero; avatarRect.offsetMax = Vector2.zero;
                var avatar = avatarObject.GetComponent<Image>(); avatar.color = new Color(0.32f, 0.18f, 0.25f, 1f); avatar.preserveAspect = true;
                if (!string.IsNullOrEmpty(userId)) AttachAvatar(userId, avatar);
                avatarSlot.GetComponent<Button>().onClick.AddListener(() => OpenShameDossier(key));
                var textBlock = new GameObject("Shame Text Block", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                textBlock.transform.SetParent(row.transform, false);
                var textLayout = textBlock.GetComponent<LayoutElement>(); textLayout.flexibleWidth = 1; textLayout.minWidth = 220;
                var vertical = textBlock.GetComponent<VerticalLayoutGroup>();
                vertical.spacing = 4; vertical.childAlignment = TextAnchor.MiddleLeft; vertical.childControlWidth = true; vertical.childControlHeight = true; vertical.childForceExpandWidth = true; vertical.childForceExpandHeight = false;
                var titleLine = new GameObject("Name and Archetype", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                titleLine.transform.SetParent(textBlock.transform, false);
                var titleLayout = titleLine.GetComponent<HorizontalLayoutGroup>(); titleLayout.spacing = 8; titleLayout.childAlignment = TextAnchor.MiddleLeft; titleLayout.childControlWidth = true; titleLayout.childControlHeight = true; titleLayout.childForceExpandWidth = false; titleLayout.childForceExpandHeight = false;
                titleLine.GetComponent<LayoutElement>().preferredHeight = 24;
                var nameText = MakeText(titleLine.transform, shameDisplayNames[key], 15, FontStyle.Bold, Vector2.zero, new Vector2(260, 24), TextAnchor.MiddleLeft);
                nameText.color = new Color(1f, 0.82f, 0.86f); nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                var nameElement = nameText.gameObject.AddComponent<LayoutElement>(); nameElement.flexibleWidth = 1; nameElement.minWidth = 80;
                var badgeText = MakeText(titleLine.transform, icon + " " + badge, 11, FontStyle.Bold, Vector2.zero, new Vector2(112, 22), TextAnchor.MiddleCenter);
                badgeText.color = badgeColor;
                var badgeElement = badgeText.gameObject.AddComponent<LayoutElement>(); badgeElement.minWidth = 100; badgeElement.preferredWidth = 112; badgeElement.preferredHeight = 22;
                var reason = MakeText(textBlock.transform, shameReasons[key], 12, FontStyle.Normal, Vector2.zero, new Vector2(500, 42), TextAnchor.UpperLeft);
                reason.color = new Color(0.84f, 0.78f, 0.86f); reason.horizontalOverflow = HorizontalWrapMode.Wrap; reason.verticalOverflow = VerticalWrapMode.Overflow;
                var reasonElement = reason.gameObject.AddComponent<LayoutElement>(); reasonElement.flexibleWidth = 1; reasonElement.minHeight = 34;
                var countText = MakeText(row.transform, "×" + shameCounts[key], 13, FontStyle.Bold, Vector2.zero, new Vector2(42, 30), TextAnchor.MiddleCenter);
                countText.color = accent;
                var countLayout = countText.gameObject.AddComponent<LayoutElement>(); countLayout.minWidth = 42; countLayout.preferredWidth = 42; countLayout.preferredHeight = 30;
                if (i == 0)
                {
                    var daily = MakeText(row.transform, "ЭКСПОНАТ ДНЯ", 9, FontStyle.Bold, Vector2.zero, new Vector2(74, 30), TextAnchor.MiddleCenter);
                    daily.color = new Color(1f, 0.72f, 0.42f);
                    var dailyLayout = daily.gameObject.AddComponent<LayoutElement>(); dailyLayout.minWidth = 74; dailyLayout.preferredWidth = 74; dailyLayout.preferredHeight = 30;
                }
            }
            Canvas.ForceUpdateCanvases();
            RefreshBanwordCorner();
        }

        private void OpenShameDossier(string key)
        {
            if (shameCornerPanel == null || !shameReasons.ContainsKey(key)) return;
            if (shameDossierPanel != null) Destroy(shameDossierPanel);

            string category, nick;
            shameCategories.TryGetValue(key, out category);
            shameDisplayNames.TryGetValue(key, out nick);
            string badge, icon;
            Color accent, badgeColor;
            GetShameCategoryStyle(category, out badge, out icon, out accent, out badgeColor);

            // Full-screen modal scrim isolates the dossier from every Shame Corner control behind it.
            Transform modalParent = canvas != null ? canvas.transform : shameCornerPanel.transform.parent;
            shameDossierPanel = MakePanel(modalParent, "Shame Dossier Modal", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0.012f, 0.008f, 0.025f, 0.82f));
            var scrimRect = shameDossierPanel.GetComponent<RectTransform>();
            scrimRect.offsetMin = Vector2.zero;
            scrimRect.offsetMax = Vector2.zero;
            shameDossierPanel.transform.SetAsLastSibling();
            var scrimImage = shameDossierPanel.GetComponent<Image>();
            scrimImage.raycastTarget = true;

            var panel = MakePanel(shameDossierPanel.transform, "Dossier Panel", Vector2.zero, Vector2.one,
                new Vector2(36, -36), new Vector2(-72, -72), new Color(0.075f, 0.055f, 0.105f, 1f));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = new Vector2(36, 36);
            panelRect.offsetMax = new Vector2(-36, -36);
            panel.GetComponent<Image>().raycastTarget = true;

            // Header: back, title and close are laid out in one predictable row.
            var header = MakePanel(panel.transform, "Dossier Header", new Vector2(0, 1), new Vector2(1, 1),
                Vector2.zero, new Vector2(0, 62), new Color(0.105f, 0.075f, 0.15f, 1f));
            var headerRect = header.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1); headerRect.anchorMax = new Vector2(1, 1);
            headerRect.pivot = new Vector2(0, 1); headerRect.anchoredPosition = Vector2.zero; headerRect.sizeDelta = new Vector2(0, 62);
            var back = MakeButton(header.transform, "← НАЗАД", new Vector2(16, -12), new Vector2(112, 38),
                () => { if (shameDossierPanel != null) Destroy(shameDossierPanel); shameDossierPanel = null; });
            back.GetComponent<Image>().color = new Color(0.24f, 0.15f, 0.34f, 1f);
            var heading = MakeText(header.transform, "ДОСЬЕ НАРУШИТЕЛЯ", 21, FontStyle.Bold, new Vector2(144, -10), new Vector2(500, 42), TextAnchor.MiddleLeft);
            heading.fontSize = 21; heading.fontStyle = FontStyle.Bold; heading.color = new Color(0.96f, 0.94f, 1f);
            var close = MakeButton(header.transform, "×", Vector2.zero, new Vector2(42, 38),
                () => { if (shameDossierPanel != null) Destroy(shameDossierPanel); shameDossierPanel = null; });
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1, 1); closeRect.anchorMax = new Vector2(1, 1);
            closeRect.pivot = new Vector2(1, 1); closeRect.anchoredPosition = new Vector2(-14, -12);
            close.GetComponent<Image>().color = new Color(0.32f, 0.12f, 0.22f, 1f);

            // Profile block.
            var profile = MakePanel(panel.transform, "Profile Card", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, -78), new Vector2(-32, 82), new Color(0.105f, 0.078f, 0.15f, 1f));
            var profileRect = profile.GetComponent<RectTransform>();
            profileRect.anchorMin = new Vector2(0, 1); profileRect.anchorMax = new Vector2(1, 1);
            profileRect.pivot = new Vector2(0, 1); profileRect.anchoredPosition = new Vector2(16, -78); profileRect.sizeDelta = new Vector2(-32, 82);
            var avatarSlot = new GameObject("Profile Avatar", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            avatarSlot.transform.SetParent(profile.transform, false);
            var avatarRect = avatarSlot.GetComponent<RectTransform>();
            avatarRect.anchorMin = new Vector2(0, 0.5f); avatarRect.anchorMax = new Vector2(0, 0.5f);
            avatarRect.pivot = new Vector2(0, 0.5f); avatarRect.anchoredPosition = new Vector2(14, 0); avatarRect.sizeDelta = new Vector2(58, 58);
            avatarSlot.GetComponent<Image>().color = new Color(0.22f, 0.15f, 0.28f, 1f);
            var avatarImageObject = new GameObject("Avatar Image", typeof(RectTransform), typeof(Image));
            avatarImageObject.transform.SetParent(avatarSlot.transform, false);
            var avatarImageRect = avatarImageObject.GetComponent<RectTransform>();
            avatarImageRect.anchorMin = Vector2.zero; avatarImageRect.anchorMax = Vector2.one;
            avatarImageRect.offsetMin = Vector2.zero; avatarImageRect.offsetMax = Vector2.zero;
            var avatarImage = avatarImageObject.GetComponent<Image>(); avatarImage.preserveAspect = true;
            string userId;
            shameUserIds.TryGetValue(key, out userId);
            if (!string.IsNullOrEmpty(userId)) AttachAvatar(userId, avatarImage);

            var name = MakeText(profile.transform, string.IsNullOrEmpty(nick) ? "Неизвестный зритель" : nick,
                20, FontStyle.Bold, new Vector2(88, -12), new Vector2(420, 30), TextAnchor.MiddleLeft);
            name.color = new Color(0.96f, 0.95f, 1f);
            var archetype = MakePanel(profile.transform, "Archetype Badge", new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(88, -46), new Vector2(180, 25), new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 1f));
            var archetypeText = MakeText(archetype.transform, icon + "  " + badge, 12, FontStyle.Bold,
                new Vector2(8, -1), new Vector2(164, 23), TextAnchor.MiddleLeft);
            archetypeText.color = badgeColor;
            var countLabel = MakeText(profile.transform, "ЭПИЗОДОВ: " + shameCounts[key], 11, FontStyle.Bold,
                new Vector2(0, -26), new Vector2(220, 24), TextAnchor.MiddleRight);
            countLabel.rectTransform.anchorMin = new Vector2(1, 0.5f);
            countLabel.rectTransform.anchorMax = new Vector2(1, 0.5f);
            countLabel.rectTransform.pivot = new Vector2(1, 0.5f);
            countLabel.rectTransform.anchoredPosition = new Vector2(-18, 0);
            countLabel.color = new Color(0.73f, 0.70f, 0.82f);

            var reasonTitle = MakeText(panel.transform, "ЗА ЧТО ОН ЗДЕСЬ", 13, FontStyle.Bold,
                new Vector2(18, -174), new Vector2(300, 22), TextAnchor.MiddleLeft);
            reasonTitle.color = accent;
            var reasonCard = MakePanel(panel.transform, "Reason Card", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, -202), new Vector2(-32, 104), new Color(0.105f, 0.078f, 0.15f, 1f));
            var reasonRect = reasonCard.GetComponent<RectTransform>();
            reasonRect.anchorMin = new Vector2(0, 1); reasonRect.anchorMax = new Vector2(1, 1);
            reasonRect.pivot = new Vector2(0, 1); reasonRect.anchoredPosition = new Vector2(16, -202); reasonRect.sizeDelta = new Vector2(-32, 104);
            var reasonCaption = MakeText(reasonCard.transform, "ПРИЧИНА ВИЗИТА", 10, FontStyle.Bold,
                new Vector2(14, -10), new Vector2(180, 18), TextAnchor.MiddleLeft);
            reasonCaption.color = new Color(0.70f, 0.68f, 0.80f);
            var reasonText = MakeText(reasonCard.transform, shameReasons[key], 14, FontStyle.Normal,
                new Vector2(14, -31), new Vector2(700, 42), TextAnchor.UpperLeft);
            reasonText.color = new Color(0.95f, 0.94f, 0.99f);
            reasonText.horizontalOverflow = HorizontalWrapMode.Wrap;
            reasonText.verticalOverflow = VerticalWrapMode.Truncate;
            var signalLabel = MakeText(reasonCard.transform, "СИГНАЛ: " + badge, 11, FontStyle.Bold,
                new Vector2(14, -78), new Vector2(280, 20), TextAnchor.MiddleLeft);
            signalLabel.color = badgeColor;
            var repeatLabel = MakeText(reasonCard.transform, "ПОВТОРНЫХ ОТМЕТОК: " + shameCounts[key], 11, FontStyle.Bold,
                new Vector2(320, -78), new Vector2(280, 20), TextAnchor.MiddleLeft);
            repeatLabel.color = new Color(0.82f, 0.79f, 0.91f);

            var evidenceTitle = MakeText(panel.transform, "УЛИКИ / СООБЩЕНИЯ", 13, FontStyle.Bold,
                new Vector2(18, -322), new Vector2(400, 22), TextAnchor.MiddleLeft);
            evidenceTitle.color = accent;
            var pardonButton = MakeButton(panel.transform, "АМНИСТИЯ / ОШИБКА", Vector2.zero, new Vector2(190, 30), () => AmnestyShameEntry(key));
            var pardonRect = pardonButton.GetComponent<RectTransform>(); pardonRect.anchorMin = new Vector2(1, 1); pardonRect.anchorMax = new Vector2(1, 1); pardonRect.pivot = new Vector2(1, 1); pardonRect.anchoredPosition = new Vector2(-18, -316);
            pardonButton.GetComponent<Image>().color = new Color(0.16f, 0.32f, 0.24f, 1f);
            var viewportObject = new GameObject("Evidence Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewportObject.transform.SetParent(panel.transform, false);
            var viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(16, 16); viewport.offsetMax = new Vector2(-16, -352);
            viewportObject.GetComponent<Image>().color = new Color(0.045f, 0.035f, 0.075f, 1f);
            var contentObject = new GameObject("Evidence Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            var contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1); contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1); contentRect.sizeDelta = Vector2.zero;
            var layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12); layout.spacing = 12;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewportObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = contentRect; scroll.horizontal = false;
            scroll.vertical = true; scroll.scrollSensitivity = 42f; scroll.movementType = ScrollRect.MovementType.Clamped;

            List<string> entries;
            if (shameEvidence.TryGetValue(key, out entries) && entries.Count > 0)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    string raw = entries[i] ?? "";
                    string[] parts = raw.Split(new[] { " · " }, 3, StringSplitOptions.None);
                    string time = parts.Length > 0 ? parts[0] : "";
                    string signal = parts.Length > 1 ? parts[1] : badge;
                    string message = parts.Length > 2 ? parts[2] : raw;
                    if (signal == "wall" || signal == "link" || signal == "spam" || signal == "caps" || signal == "toxic" || signal == "promo" || signal == "scam" || signal == "copy" || signal == "provoker" || signal == "bait" || signal == "harassment" || signal == "troll" || signal == "spoiler" || signal == "backseat" || signal == "demand" || signal == "privilege" || signal == "offplatform" || signal == "command" || signal == "emoteflood")
                    {
                        string readable, readableIcon; Color readableAccent, readableColor; GetShameCategoryStyle(signal, out readable, out readableIcon, out readableAccent, out readableColor); signal = readable;
                    }
                    Color cardAccent = accent;
                    var evidenceCard = new GameObject("Evidence Card " + i, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                    evidenceCard.transform.SetParent(contentObject.transform, false);
                    evidenceCard.GetComponent<Image>().color = new Color(0.105f, 0.078f, 0.15f, 1f);
                    var cardLayout = evidenceCard.GetComponent<HorizontalLayoutGroup>();
                    cardLayout.padding = new RectOffset(0, 12, 10, 10); cardLayout.spacing = 0;
                    cardLayout.childControlWidth = true; cardLayout.childControlHeight = true;
                    cardLayout.childForceExpandWidth = false; cardLayout.childForceExpandHeight = false;
                    var cardElement = evidenceCard.GetComponent<LayoutElement>();
                    cardElement.minHeight = 82; cardElement.preferredHeight = 82; cardElement.flexibleWidth = 1;
                    var stripe = new GameObject("Accent Stripe", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    stripe.transform.SetParent(evidenceCard.transform, false);
                    stripe.GetComponent<Image>().color = cardAccent;
                    var stripeLayout = stripe.GetComponent<LayoutElement>();
                    stripeLayout.minWidth = 4; stripeLayout.preferredWidth = 4; stripeLayout.minHeight = 60; stripeLayout.flexibleHeight = 1;
                    var body = new GameObject("Evidence Body", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                    body.transform.SetParent(evidenceCard.transform, false);
                    var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
                    bodyLayout.padding = new RectOffset(12, 0, 0, 0); bodyLayout.spacing = 5;
                    bodyLayout.childControlWidth = true; bodyLayout.childControlHeight = true;
                    bodyLayout.childForceExpandWidth = true; bodyLayout.childForceExpandHeight = false;
                    body.GetComponent<LayoutElement>().flexibleWidth = 1;
                    var meta = MakeText(body.transform, time + "   ·   " + signal, 10, FontStyle.Bold,
                        Vector2.zero, new Vector2(600, 18), TextAnchor.MiddleLeft);
                    meta.color = badgeColor;
                    var messageText = MakeText(body.transform, message, 14, FontStyle.Normal,
                        Vector2.zero, new Vector2(600, 42), TextAnchor.UpperLeft);
                    messageText.color = new Color(0.96f, 0.95f, 1f);
                    messageText.horizontalOverflow = HorizontalWrapMode.Wrap;
                    messageText.verticalOverflow = VerticalWrapMode.Overflow;
                    var messageLayout = messageText.gameObject.AddComponent<LayoutElement>();
                    messageLayout.minHeight = 38; messageLayout.preferredHeight = 42; messageLayout.flexibleWidth = 1;
                }
            }
            else
            {
                var empty = MakeText(contentObject.transform, "Улик пока нет.", 14, FontStyle.Normal,
                    Vector2.zero, new Vector2(500, 32), TextAnchor.MiddleLeft);
                empty.color = new Color(0.76f, 0.73f, 0.84f);
            }
            Canvas.ForceUpdateCanvases();
        }

        private void GetShameCategoryStyle(string category, out string badge, out string icon, out Color accent, out Color badgeColor)
        {
            switch (category)
            {
                case "banword": badge = "БАНВОРД"; icon = "⚠"; accent = new Color(1f, 0.42f, 0.32f); badgeColor = new Color(1f, 0.68f, 0.58f); return;
                case "link": badge = "Ссылочник"; icon = "↗"; accent = new Color(1f, 0.62f, 0.38f); badgeColor = new Color(1f, 0.72f, 0.52f); break;
                case "spam": badge = "Флудер"; icon = "≋"; accent = new Color(0.88f, 0.58f, 1f); badgeColor = new Color(0.88f, 0.68f, 1f); break;
                case "caps": badge = "Капс-абьюзер"; icon = "‼"; accent = new Color(1f, 0.48f, 0.58f); badgeColor = new Color(1f, 0.66f, 0.72f); break;
                case "toxic": badge = "Грубиян"; icon = "☁"; accent = new Color(1f, 0.42f, 0.48f); badgeColor = new Color(1f, 0.62f, 0.66f); break;
                case "copy": badge = "Копипастер"; icon = "▤"; accent = new Color(0.66f, 0.72f, 1f); badgeColor = new Color(0.74f, 0.78f, 1f); break;
                case "promo": badge = "Рекламщик"; icon = "▣"; accent = new Color(0.55f, 0.82f, 1f); badgeColor = new Color(0.68f, 0.88f, 1f); break;
                case "scam": badge = "Сомнительный розыгрыш"; icon = "⚠"; accent = new Color(1f, 0.48f, 0.42f); badgeColor = new Color(1f, 0.66f, 0.58f); break;
                case "spoiler": badge = "Спойлерщик"; icon = "◉"; accent = new Color(0.72f, 0.58f, 1f); badgeColor = new Color(0.82f, 0.72f, 1f); break;
                case "backseat": badge = "Режиссёр игры"; icon = "⌖"; accent = new Color(0.50f, 0.78f, 1f); badgeColor = new Color(0.66f, 0.86f, 1f); break;
                case "demand": badge = "Требовательный зритель"; icon = "☷"; accent = new Color(1f, 0.68f, 0.42f); badgeColor = new Color(1f, 0.78f, 0.56f); break;
                case "privilege": badge = "Охотник за привилегиями"; icon = "♜"; accent = new Color(0.78f, 0.66f, 1f); badgeColor = new Color(0.86f, 0.78f, 1f); break;
                case "harassment": badge = "Зазыватель травли"; icon = "⚑"; accent = new Color(1f, 0.42f, 0.52f); badgeColor = new Color(1f, 0.64f, 0.70f); break;
                case "bait": badge = "Провокатор на спор"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
                case "offplatform": badge = "Уводит из чата"; icon = "↗"; accent = new Color(0.58f, 0.78f, 1f); badgeColor = new Color(0.70f, 0.86f, 1f); break;
                case "emoteflood": badge = "Эмоути-флудер"; icon = "☺"; accent = new Color(0.98f, 0.68f, 0.86f); badgeColor = new Color(1f, 0.78f, 0.90f); break;
                case "wall": badge = "Стена текста"; icon = "▥"; accent = new Color(0.64f, 0.72f, 0.90f); badgeColor = new Color(0.76f, 0.82f, 0.96f); break;
                case "provoker": badge = "Заводила споров"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
                case "expert": badge = "Диванный эксперт"; icon = "◈"; accent = new Color(0.54f, 0.78f, 1f); badgeColor = new Color(0.66f, 0.82f, 1f); break;
                case "bot": badge = "Подозрительная активность"; icon = "◎"; accent = new Color(0.68f, 0.72f, 0.78f); badgeColor = new Color(0.76f, 0.80f, 0.86f); break;
                case "double": badge = "Переобуватель"; icon = "⇄"; accent = new Color(0.76f, 0.72f, 1f); badgeColor = new Color(0.84f, 0.78f, 1f); break;
                default: badge = "Провокатор"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
            }
        }

        private void SetLeftTab(int selectedTab)
        {
            if (connectionTabContent != null) connectionTabContent.SetActive(selectedTab == 0);
            if (phrasesChatTabContent != null) phrasesChatTabContent.SetActive(selectedTab == 1);
            if (topPhrasesTabContent != null) topPhrasesTabContent.SetActive(selectedTab == 2);
            if (topChattersTabContent != null) topChattersTabContent.SetActive(selectedTab == 3);
            Color active = new Color(0.55f, 0.34f, 0.88f, 1f);
            Color inactive = new Color(0.16f, 0.11f, 0.25f, 1f);
            if (connectionTabImage != null) connectionTabImage.color = selectedTab == 0 ? active : inactive;
            if (phrasesChatTabImage != null) phrasesChatTabImage.color = selectedTab == 1 ? active : inactive;
            if (topPhrasesTabImage != null) topPhrasesTabImage.color = selectedTab == 2 ? active : inactive;
            if (topChattersTabImage != null) topChattersTabImage.color = selectedTab == 3 ? active : inactive;
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                string response = string.IsNullOrEmpty(value) ? "нет ответа" : value;
                if (!response.StartsWith("Ответ Twitch:", StringComparison.OrdinalIgnoreCase)) response = "Ответ Twitch: " + response;
                statusText.text = response.Length > 180 ? response.Substring(0, 177) + "…" : response;
            }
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
}, 'с')
                .Replace('а', 'а').Replace('е', 'е').Replace('о', 'о').Replace('р', 'р')
                .Replace('с', 'с').Replace('у', 'у').Replace('х', 'х');
            string[] tokens = System.Text.RegularExpressions.Regex.Split(lower, @"[^\p{L}\p{N}@\$]+");
            string[] roots = {
                // Russian
                "хуй", "хуя", "хуе", "хуи", "пизд", "еба", "ебу", "ебл", "ебн", "бля", "бляд",
                "мудак", "мудил", "долбо", "залуп", "шлюх", "гандон", "говн", "дерьм", "сук",
                "нахер", "нахуй", "похер", "похуй", "ублюд", "мраз", "чмо", "сволоч",
                // English
                "fuck", "shit", "bitch", "cunt", "asshole", "motherf", "bastard", "dickhead",
                "dick", "cock", "pussy", "whore", "slut", "twat", "wanker", "prick",
                // Spanish / Portuguese
                "puta", "puto", "mierda", " coño", "joder", "carajo", " porra", "foda", "fod",
                // French / German / Italian / Dutch
                "merde", "putain", "connard", "scheiss", "scheiß", "arsch", "fotze", "hurensohn",
                "stronzo", "cazzo", "merda", "kut", "kanker", "tering"
            };
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (token.Length == 0) continue;
                // Remove separators inside a token to catch forms such as f.u.c.k or х у й.
                string compact = System.Text.RegularExpressions.Regex.Replace(token, @"[^\p{L}\p{N}]", "");
                if (compact.Length < 2) continue;
                for (int j = 0; j < roots.Length; j++)
                {
                    string root = roots[j].Trim();
                    if (root.Length > 0 && compact.Contains(root)) return true;
                }
            }
            // Also catch spaced-out spellings across individual tokens.
            string joined = System.Text.RegularExpressions.Regex.Replace(lower, @"[^\p{L}\p{N}]", "");
            for (int j = 0; j < roots.Length; j++)
            {
                string root = roots[j].Trim();
                if (root.Length >= 3 && joined.Contains(root)) return true;
            }
            return false;
        }

        private void BuildBanwordCorner(Transform parent)
        {
            banwordCornerPanel = MakePanel(parent, "УГОЛ БАНВОРДОВ", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680), new Color(0.075f, 0.035f, 0.035f, 1f));
            var header = MakePanel(banwordCornerPanel.transform, "Banword Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 76), new Color(0.25f, 0.065f, 0.055f, 1f));
            MakeText(header.transform, "⚠  УГОЛ БАНВОРДОВ", 24, FontStyle.Bold, new Vector2(22, -8), new Vector2(650, 38), TextAnchor.MiddleLeft).color = new Color(1f, 0.68f, 0.58f);
            MakeText(header.transform, "Сообщения с обсценной лексикой · автоматическая фиксация для модерации", 12, FontStyle.Italic, new Vector2(24, -43), new Vector2(700, 22), TextAnchor.MiddleLeft).color = new Color(0.88f, 0.70f, 0.66f);
            MakeButton(header.transform, "×", new Vector2(830, -12), new Vector2(48, 42), ToggleBanwordCorner);
            var list = new GameObject("Banword Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)); list.transform.SetParent(banwordCornerPanel.transform, false);
            var rect = list.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(18, 18); rect.offsetMax = new Vector2(-18, -92);
            list.GetComponent<Image>().color = new Color(0.09f, 0.045f, 0.045f, 1f);
            var content = new GameObject("Banword Entries", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(list.transform, false);
            banwordCornerRowsRoot = content.GetComponent<RectTransform>(); banwordCornerRowsRoot.anchorMin = new Vector2(0, 1); banwordCornerRowsRoot.anchorMax = new Vector2(1, 1); banwordCornerRowsRoot.pivot = new Vector2(0.5f, 1); banwordCornerRowsRoot.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 8; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = list.GetComponent<ScrollRect>(); scroll.viewport = rect; scroll.content = banwordCornerRowsRoot; scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 24f; scroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(banwordCornerPanel.transform, "Открой карточку, чтобы увидеть досье и исходные сообщения. Автоматическая метка не заменяет решение модератора.", 11, FontStyle.Italic, new Vector2(20, 14), new Vector2(850, 34), TextAnchor.MiddleLeft).color = new Color(0.80f, 0.68f, 0.65f);
            banwordCornerPanel.SetActive(false); RefreshBanwordCorner();
        }
        private void ToggleBanwordCorner() { if (banwordCornerPanel == null) return; bool show = !banwordCornerPanel.activeSelf; banwordCornerPanel.SetActive(show); if (show) { banwordCornerPanel.transform.SetAsLastSibling(); RefreshBanwordCorner(); } }
        private void RefreshBanwordCorner()
        {
            if (banwordCornerRowsRoot == null) return; ClearStatsRows(banwordCornerRowsRoot);
            var keys = new List<string>(); foreach (var pair in shameCategories) if (pair.Value == "banword" && shameReasons.ContainsKey(pair.Key)) keys.Add(pair.Key);
            keys.Sort((a,b) => shameCounts[b].CompareTo(shameCounts[a]));
            if (keys.Count == 0) { CreateEmptyStatsRow(banwordCornerRowsRoot, "Пока нет сообщений с обнаруженными банвордами."); return; }
            for (int i=0;i<keys.Count;i++)
            {
                string key=keys[i], userId; shameUserIds.TryGetValue(key,out userId);
                var card=CreateStatsRow(banwordCornerRowsRoot,"Banword "+i,i,82);
                var avatarSlot=new GameObject("Banword Avatar",typeof(RectTransform),typeof(Image),typeof(LayoutElement),typeof(Button)); avatarSlot.transform.SetParent(card.transform,false);
                var al=avatarSlot.GetComponent<LayoutElement>(); al.minWidth=52; al.preferredWidth=52; al.minHeight=52; al.preferredHeight=52;
                var avatar=avatarSlot.GetComponent<Image>(); avatar.color=new Color(0.28f,0.12f,0.12f); if(!string.IsNullOrEmpty(userId)) AttachAvatar(userId,avatar);
                avatarSlot.GetComponent<Button>().onClick.AddListener(()=>OpenShameDossier(key));
                string nick; shameDisplayNames.TryGetValue(key,out nick);
                var name=MakeText(card.transform,(nick??key)+"  ·  "+shameCounts[key]+" срабатыв.",14,FontStyle.Bold,new Vector2(10,0),new Vector2(600,28),TextAnchor.MiddleLeft); name.color=new Color(1f,0.78f,0.72f);
                var reason=MakeText(card.transform,shameReasons[key],11,FontStyle.Normal,new Vector2(10,-30),new Vector2(700,36),TextAnchor.UpperLeft); reason.horizontalOverflow=HorizontalWrapMode.Wrap; reason.verticalOverflow=VerticalWrapMode.Truncate;
                var open=MakeButton(card.transform,"ДОСЬЕ",new Vector2(-12,0),new Vector2(86,36),()=>OpenShameDossier(key)); var rr=open.GetComponent<RectTransform>(); rr.anchorMin=new Vector2(1,0.5f); rr.anchorMax=new Vector2(1,0.5f); rr.pivot=new Vector2(1,0.5f);
            }
        }

        private void BuildGoodCorner(Transform parent)
        {
            goodCornerPanel = MakePanel(parent, "УГОЛ ДОБРА И ПОЗИТИВА", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680), new Color(0.035f, 0.065f, 0.075f, 1f));
            var header = MakePanel(goodCornerPanel.transform, "Good Header", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 76), new Color(0.055f, 0.20f, 0.15f, 1f));
            MakeText(header.transform, "♡  УГОЛ ДОБРА И ПОЗИТИВА", 24, FontStyle.Bold, new Vector2(22, -8), new Vector2(650, 38), TextAnchor.MiddleLeft).color = new Color(0.62f, 1f, 0.78f);
            MakeText(header.transform, "Благодарность, поддержка и добрые слова чата", 12, FontStyle.Italic, new Vector2(24, -43), new Vector2(650, 22), TextAnchor.MiddleLeft).color = new Color(0.70f, 0.88f, 0.78f);
            MakeButton(header.transform, "×", new Vector2(830, -12), new Vector2(48, 42), ToggleGoodCorner);
            var list = new GameObject("Good Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)); list.transform.SetParent(goodCornerPanel.transform, false);
            var rect = list.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(18, 18); rect.offsetMax = new Vector2(-18, -92);
            list.GetComponent<Image>().color = new Color(0.045f, 0.085f, 0.075f, 1f);
            var content = new GameObject("Good Entries", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)); content.transform.SetParent(list.transform, false);
            goodCornerRowsRoot = content.GetComponent<RectTransform>(); goodCornerRowsRoot.anchorMin = new Vector2(0, 1); goodCornerRowsRoot.anchorMax = new Vector2(1, 1); goodCornerRowsRoot.pivot = new Vector2(0.5f, 1); goodCornerRowsRoot.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 8; layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = list.GetComponent<ScrollRect>(); scroll.viewport = rect; scroll.content = goodCornerRowsRoot; scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 24f; scroll.movementType = ScrollRect.MovementType.Clamped;
            MakeText(goodCornerPanel.transform, "Здесь сохраняются добрые сообщения. Это не рейтинг людей — только заметки поддержки.", 11, FontStyle.Italic, new Vector2(20, 14), new Vector2(850, 34), TextAnchor.MiddleLeft).color = new Color(0.65f, 0.82f, 0.72f);
            goodCornerPanel.SetActive(false); RefreshGoodCorner();
        }
        private void ToggleGoodCorner() { if (goodCornerPanel == null) return; bool show = !goodCornerPanel.activeSelf; goodCornerPanel.SetActive(show); if (show) { goodCornerPanel.transform.SetAsLastSibling(); RefreshGoodCorner(); } }
        private void RefreshGoodCorner()
        {
            if (goodCornerRowsRoot == null) return; ClearStatsRows(goodCornerRowsRoot);
            var keys = new List<string>(goodCornerCounts.Keys); keys.Sort((a,b) => goodCornerCounts[b].CompareTo(goodCornerCounts[a]));
            if (keys.Count == 0) { CreateEmptyStatsRow(goodCornerRowsRoot, "Пока нет добрых сообщений."); return; }
            for (int i=0;i<keys.Count;i++) { string key=keys[i]; var card=CreateStatsRow(goodCornerRowsRoot,"Good "+i,i,76); var name=MakeText(card.transform,goodCornerNames[key],14,FontStyle.Bold,new Vector2(12,-5),new Vector2(300,24),TextAnchor.MiddleLeft); name.color=new Color(0.62f,1f,0.78f); List<string> evidence; string latest=goodCornerEvidence.TryGetValue(key,out evidence)&&evidence.Count>0?evidence[evidence.Count-1]:"Поддержка сообщества"; var msg=MakeText(card.transform,latest,12,FontStyle.Normal,new Vector2(12,-31),new Vector2(820,40),TextAnchor.UpperLeft); msg.horizontalOverflow=HorizontalWrapMode.Wrap; msg.verticalOverflow=VerticalWrapMode.Truncate; }
        }
        private void AnalyzeGoodCorner(string displayName, string message)
        {
            string value=(message??"").Trim(); string lower=value.ToLowerInvariant(); if(value.Length==0||IsBotNickname(displayName)) return;
            if(!ContainsAny(lower,new[]{"спасибо","благодар","ценю тебя","ты лучший","ты лучшая","ты классный","ты классная","поддерживаю","люблю твои","твои эфиры","респект","молодец","красава","обожаю","вдохновляешь","удачи","верю в тебя","держись","❤️","❤","♥","💚","💜"})) return;
            string key=(displayName??"").Trim(); if(key.Length==0)return; int count; goodCornerCounts.TryGetValue(key,out count); goodCornerCounts[key]=count+1; goodCornerNames[key]=key; List<string> list; if(!goodCornerEvidence.TryGetValue(key,out list)){list=new List<string>();goodCornerEvidence[key]=list;} list.Add(DateTime.Now.ToString("HH:mm:ss")+" · "+value); if(list.Count>20)list.RemoveAt(0); RefreshGoodCorner();
        }

        private void ToggleShameCorner()
        {
            if (shameCornerPanel == null) return;
            bool show = !shameCornerPanel.activeSelf;
            shameCornerPanel.SetActive(show);
            if (show) { shameCornerPanel.transform.SetAsLastSibling(); RefreshShameCorner(); }
        }

        private bool IsClearlyPositiveMessage(string lower)
        {
            return ContainsAny(lower, new[] { "спасибо", "благодар", "ценю тебя", "ты лучший", "ты лучшая", "ты классный", "ты классная", "ты добрый", "ты добрая", "ты честный", "ты честная", "искренн", "поддерживаю", "люблю твои", "твои видео", "твои эфиры", "помогаешь", "помогают отвлечься", "приятно смотреть", "респект", "молодец", "красава", "♥", "❤", "❤️", "обожаю", "вдохновляешь" });
        }

        private string DetectShameCategory(string name, string value, string lower, string key)
        {
            if (!string.IsNullOrEmpty(name) && name.IndexOf("bot", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            // A long, coherent or supportive message is not misconduct by itself.
            if (value.Length >= 420 && IsClearlyPositiveMessage(lower)) return null;
            bool hasLink = lower.Contains("http://") || lower.Contains("https://") || lower.Contains("www.") || lower.Contains("discord.gg/");
            if (hasLink) return "link";
            string previous; int repeats = 0;
            if (lastUserMessages.TryGetValue(key, out previous) && string.Equals(previous, value, StringComparison.OrdinalIgnoreCase))
                repeatedUserMessages.TryGetValue(key, out repeats);
            else repeatedUserMessages[key] = 0;
            repeats++; lastUserMessages[key] = value; repeatedUserMessages[key] = repeats;
            bool is42Only = System.Text.RegularExpressions.Regex.IsMatch(value, @"^42(?:\s+42)*$");
            int repeated42Tokens = is42Only ? System.Text.RegularExpressions.Regex.Matches(value, @"(?<!\S)42(?!\S)").Count : 0;
            if (is42Only && (repeated42Tokens >= 4 || repeats >= 4)) return "spam";
            if (!is42Only && repeats >= 3) return "spam";
            int letters = 0, upper = 0;
            for (int i = 0; i < value.Length; i++) if (char.IsLetter(value[i])) { letters++; if (char.IsUpper(value[i])) upper++; }
            if (letters >= 10 && upper >= 8 && upper / (float)letters >= 0.78f) return "caps";
            if (ContainsAny(lower, new[] { "идиот", "дебил", "тупой", "заткнись", "сдохни", "урод", "мразь", "пошёл нах", "пошел нах", "fuck you", "kys" })) return "toxic";
            if (ContainsAny(lower, new[] { "подпишись на мой", "мой канал", "заходите ко мне", "мой twitch", "мой youtube", "промокод", "реферальная ссылка" })) return "promo";
            if (ContainsAny(lower, new[] { "бесплатный nitro", "забери приз", "выиграл приз", "раздача ключей", "легкие деньги", "лёгкие деньги", "удвою деньги", "скинь пароль", "free nitro" })) return "scam";
            if (ContainsAny(lower, new[] { "спойлер", "в конце умр", "на самом деле убийца", "финал такой", "босс окажется" })) return "spoiler";
            if (ContainsAny(lower, new[] { "удали игру", "закрой стрим", "ты обязан", "делай как я", "играй нормально", "поставь это", "не туда пошёл", "не туда пошел" })) return "backseat";
            if (ContainsAny(lower, new[] { "ответь мне", "почему игноришь", "читай чат", "заметь меня", "ответь сейчас", "ну ответь" })) return "demand";
            if (ContainsAny(lower, new[] { "клоун", "плачь", "лол ты", "слабак", "ботяра", "skill issue", "тупишь", "🤡" })) return "troll";
            if (ContainsAny(lower, new[] { "разбань", "дай модера", "дай вип", "дай vip", "дай админку", "сделай модером" })) return "privilege";
            if (ContainsAny(lower, new[] { "все против", "давайте его", "накиньтесь", "затравим", "идите к нему", "завалите его" })) return "harassment";
            if (ContainsAny(lower, new[] { "спорим ты не", "бьюсь об заклад", "слабо сделать", "докажи что", "не слабо ли" })) return "bait";
            if (ContainsAny(lower, new[] { "кто со мной в дискорд", "пишите в лс", "напиши мне в личку", "го в личку", "добавь меня в друзья" })) return "offplatform";
            if (value.StartsWith("!") && value.Length > 1 && repeats >= 2) return "command";
            if (ContainsAny(lower, new[] { "kekw kekw kekw", "lul lul lul", "pog pog pog", "😂😂😂😂", "🤣🤣🤣🤣", "💀💀💀💀" })) return "emoteflood";
            if (ContainsAny(lower, new[] { "копирую:", "копипаста", "copypasta", "скопировал", "вставляю текст" })) return "copy";
            if (ContainsAny(lower, new[] { "это провал", "все тупые", "никто не умеет", "сейчас всех научу", "вы ничего не понимаете" })) return "provoker";
            // Length alone deliberately never produces a Shame Corner entry.
            return null;
        }

        private string BuildShameReason(string category, string message, string key)
        {
            string excerpt = (message ?? "").Trim();
            if (excerpt.Length > 110) excerpt = excerpt.Substring(0, 107) + "...";
            switch (category)
            {
                case "banword": return "Обнаружена обсценная лексика: «" + excerpt + "»";
                case "link": return "В сообщении обнаружен внешний адрес. Проверьте, уместна ли эта ссылка: «" + excerpt + "»";
                case "spam": return "Зафиксирован повтор одного и того же сообщения (" + (repeatedUserMessages.ContainsKey(key) ? repeatedUserMessages[key].ToString() : "несколько") + " раз): «" + excerpt + "»";
                case "caps": return "Большая часть букв в сообщении написана заглавными: «" + excerpt + "»";
                case "toxic": return "Обнаружена грубая или оскорбительная формулировка: «" + excerpt + "»";
                case "promo": return "Сообщение содержит прямое продвижение стороннего канала или промокода: «" + excerpt + "»";
                case "scam": return "Обнаружен маркер подозрительного розыгрыша или выманивания данных: «" + excerpt + "»";
                case "copy": return "Сообщение содержит явный маркер копипасты; требуется проверка контекста: «" + excerpt + "»";
                case "emoteflood": return "Обнаружена повторяющаяся последовательность эмотов: «" + excerpt + "»";
                case "provoker": return "Найдена конфликтная обобщающая формулировка: «" + excerpt + "»";
                case "bait": return "Обнаружена провокационная формулировка-вызов: «" + excerpt + "»";
                case "harassment": return "Сообщение призывает направить негатив на другого участника: «" + excerpt + "»";
                case "troll": return "Найден явный маркер насмешки или унижения: «" + excerpt + "»";
                case "spoiler": return "Сообщение содержит возможный спойлер: «" + excerpt + "»";
                case "backseat": return "Сообщение содержит настойчивые указания, как вести игру или эфир: «" + excerpt + "»";
                case "demand": return "Обнаружено требование немедленного внимания: «" + excerpt + "»";
                case "privilege": return "Обнаружена просьба о привилегиях или модераторском статусе: «" + excerpt + "»";
                case "offplatform": return "Сообщение пытается перевести общение в личные сообщения или сторонний сервис: «" + excerpt + "»";
                case "command": return "Повторяется командное сообщение: «" + excerpt + "»";
                default: return "Сработал сигнал «" + category + "». Требуется ручная проверка сообщения: «" + excerpt + "»";
            }
        }

        private void AnalyzeBanwordCorner(string displayName, string message, string userId)
        {
            string name=(displayName??"").Trim(), value=(message??"").Trim(), lower=value.ToLowerInvariant();
            if(name.Length==0 || value.Length==0 || IsBotNickname(name) || !ContainsBanword(lower)) return;
            string key=string.IsNullOrEmpty(userId)?name:userId;
            shameDisplayNames[key]=name; shameUserIds[key]=userId; shameCategories[key]="banword";
            int count; shameCounts.TryGetValue(key,out count); shameCounts[key]=count+1;
            string excerpt=value.Length>130?value.Substring(0,127)+"...":value;
            shameReasons[key]="Обнаружено обсценное слово или оскорбительная лексика в сообщении: «"+excerpt+"». Проверьте контекст и правила канала.";
            List<string> evidence; if(!shameEvidence.TryGetValue(key,out evidence)){evidence=new List<string>();shameEvidence[key]=evidence;}
            evidence.Add(DateTime.Now.ToString("HH:mm:ss")+" · БАНВОРД · "+value); if(evidence.Count>30)evidence.RemoveAt(0);
            RefreshBanwordCorner(); SavePersistentData();
        }

        private void AnalyzeShameCorner(string displayName, string message, string userId)
        {
            string name = (displayName ?? "").Trim(); string value = (message ?? "").Trim();
            if (name.Length == 0 || value.Length == 0) return;
            string key = string.IsNullOrEmpty(userId) ? name : userId;
            string existingCategory;
            if (shameCategories.TryGetValue(key, out existingCategory) && existingCategory == "banword") return;
            string category = DetectShameCategory(name, value, value.ToLowerInvariant(), key);
            if (category == null) return;
            shameDisplayNames[key] = name; shameUserIds[key] = userId;
            int count; shameCounts.TryGetValue(key, out count); shameCounts[key] = count + 1;
            shameCategories[key] = category; shameSentiments[key] = IsClearlyPositiveMessage(value.ToLowerInvariant()) ? "positive" : "unclassified"; shameFalsePositives.Remove(key); shameReasons[key] = BuildShameReason(category, value, key);
            List<string> evidence;
            if (!shameEvidence.TryGetValue(key, out evidence)) { evidence = new List<string>(); shameEvidence[key] = evidence; }
            string evidenceBadge, evidenceIcon; Color evidenceAccent, evidenceColor; GetShameCategoryStyle(category, out evidenceBadge, out evidenceIcon, out evidenceAccent, out evidenceColor);
            evidence.Add(DateTime.Now.ToString("HH:mm:ss") + " · " + evidenceBadge + " · " + value);
            if (evidence.Count > 30) evidence.RemoveAt(0);
            RefreshShameCorner(); SavePersistentData();
        }
        private void AmnestyShameEntry(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            shameFalsePositives.Add(key);
            shameReasons.Remove(key); shameDisplayNames.Remove(key); shameUserIds.Remove(key); shameCounts.Remove(key); shameCategories.Remove(key); shameEvidence.Remove(key); shameSentiments.Remove(key);
            lastUserMessages.Remove(key); repeatedUserMessages.Remove(key);
            SavePersistentData(); RefreshShameCorner();
            if (shameDossierPanel != null) { Destroy(shameDossierPanel); shameDossierPanel = null; }
            SetStatus("Амнистия применена: запись удалена из Угла позора.");
        }

        private void RefreshShameCorner()
        {
            if (shameCornerRowsRoot == null) return;
            ClearStatsRows(shameCornerRowsRoot);
            if (shameReasons.Count == 0)
            {
                CreateEmptyStatsRow(shameCornerRowsRoot, "Пока тихо. Здесь появятся повторные ссылки, флуд, провокации и другие лёгкие чат-экспонаты.");
                return;
            }
            var keys = new List<string>(); foreach (var entry in shameReasons) { string cat; shameCategories.TryGetValue(entry.Key, out cat); if (cat != "banword") keys.Add(entry.Key); }
            keys.Sort((a, b) => shameCounts[b].CompareTo(shameCounts[a]));
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i], userId, category;
                shameUserIds.TryGetValue(key, out userId);
                shameCategories.TryGetValue(key, out category);
                string badge, icon;
                Color accent, badgeColor;
                GetShameCategoryStyle(category, out badge, out icon, out accent, out badgeColor);
                var row = new GameObject("Shame Card " + i, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement), typeof(ContentSizeFitter));
                row.transform.SetParent(shameCornerRowsRoot, false);
                row.GetComponent<Image>().color = new Color(0.105f, 0.065f, 0.12f, 1f);
                var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
                rowLayout.padding = new RectOffset(12, 12, 10, 10); rowLayout.spacing = 12;
                rowLayout.childAlignment = TextAnchor.MiddleLeft; rowLayout.childControlWidth = true; rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = false; rowLayout.childForceExpandHeight = false;
                var rowElement = row.GetComponent<LayoutElement>(); rowElement.minHeight = 82; rowElement.preferredHeight = 82; rowElement.flexibleWidth = 1;
                row.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var avatarSlot = new GameObject("Avatar Slot", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(LayoutElement), typeof(Button));
                avatarSlot.transform.SetParent(row.transform, false);
                avatarSlot.GetComponent<Image>().color = new Color(0.24f, 0.15f, 0.25f, 1f);
                var slotLayout = avatarSlot.GetComponent<LayoutElement>(); slotLayout.minWidth = 54; slotLayout.preferredWidth = 54; slotLayout.minHeight = 54; slotLayout.preferredHeight = 54;
                var avatarObject = new GameObject("Avatar Image", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                avatarObject.transform.SetParent(avatarSlot.transform, false);
                var avatarRect = avatarObject.GetComponent<RectTransform>(); avatarRect.anchorMin = Vector2.zero; avatarRect.anchorMax = Vector2.one; avatarRect.offsetMin = Vector2.zero; avatarRect.offsetMax = Vector2.zero;
                var avatar = avatarObject.GetComponent<Image>(); avatar.color = new Color(0.32f, 0.18f, 0.25f, 1f); avatar.preserveAspect = true;
                if (!string.IsNullOrEmpty(userId)) AttachAvatar(userId, avatar);
                avatarSlot.GetComponent<Button>().onClick.AddListener(() => OpenShameDossier(key));
                var textBlock = new GameObject("Shame Text Block", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                textBlock.transform.SetParent(row.transform, false);
                var textLayout = textBlock.GetComponent<LayoutElement>(); textLayout.flexibleWidth = 1; textLayout.minWidth = 220;
                var vertical = textBlock.GetComponent<VerticalLayoutGroup>();
                vertical.spacing = 4; vertical.childAlignment = TextAnchor.MiddleLeft; vertical.childControlWidth = true; vertical.childControlHeight = true; vertical.childForceExpandWidth = true; vertical.childForceExpandHeight = false;
                var titleLine = new GameObject("Name and Archetype", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                titleLine.transform.SetParent(textBlock.transform, false);
                var titleLayout = titleLine.GetComponent<HorizontalLayoutGroup>(); titleLayout.spacing = 8; titleLayout.childAlignment = TextAnchor.MiddleLeft; titleLayout.childControlWidth = true; titleLayout.childControlHeight = true; titleLayout.childForceExpandWidth = false; titleLayout.childForceExpandHeight = false;
                titleLine.GetComponent<LayoutElement>().preferredHeight = 24;
                var nameText = MakeText(titleLine.transform, shameDisplayNames[key], 15, FontStyle.Bold, Vector2.zero, new Vector2(260, 24), TextAnchor.MiddleLeft);
                nameText.color = new Color(1f, 0.82f, 0.86f); nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                var nameElement = nameText.gameObject.AddComponent<LayoutElement>(); nameElement.flexibleWidth = 1; nameElement.minWidth = 80;
                var badgeText = MakeText(titleLine.transform, icon + " " + badge, 11, FontStyle.Bold, Vector2.zero, new Vector2(112, 22), TextAnchor.MiddleCenter);
                badgeText.color = badgeColor;
                var badgeElement = badgeText.gameObject.AddComponent<LayoutElement>(); badgeElement.minWidth = 100; badgeElement.preferredWidth = 112; badgeElement.preferredHeight = 22;
                var reason = MakeText(textBlock.transform, shameReasons[key], 12, FontStyle.Normal, Vector2.zero, new Vector2(500, 42), TextAnchor.UpperLeft);
                reason.color = new Color(0.84f, 0.78f, 0.86f); reason.horizontalOverflow = HorizontalWrapMode.Wrap; reason.verticalOverflow = VerticalWrapMode.Overflow;
                var reasonElement = reason.gameObject.AddComponent<LayoutElement>(); reasonElement.flexibleWidth = 1; reasonElement.minHeight = 34;
                var countText = MakeText(row.transform, "×" + shameCounts[key], 13, FontStyle.Bold, Vector2.zero, new Vector2(42, 30), TextAnchor.MiddleCenter);
                countText.color = accent;
                var countLayout = countText.gameObject.AddComponent<LayoutElement>(); countLayout.minWidth = 42; countLayout.preferredWidth = 42; countLayout.preferredHeight = 30;
                if (i == 0)
                {
                    var daily = MakeText(row.transform, "ЭКСПОНАТ ДНЯ", 9, FontStyle.Bold, Vector2.zero, new Vector2(74, 30), TextAnchor.MiddleCenter);
                    daily.color = new Color(1f, 0.72f, 0.42f);
                    var dailyLayout = daily.gameObject.AddComponent<LayoutElement>(); dailyLayout.minWidth = 74; dailyLayout.preferredWidth = 74; dailyLayout.preferredHeight = 30;
                }
            }
            Canvas.ForceUpdateCanvases();
            RefreshBanwordCorner();
        }

        private void OpenShameDossier(string key)
        {
            if (shameCornerPanel == null || !shameReasons.ContainsKey(key)) return;
            if (shameDossierPanel != null) Destroy(shameDossierPanel);

            string category, nick;
            shameCategories.TryGetValue(key, out category);
            shameDisplayNames.TryGetValue(key, out nick);
            string badge, icon;
            Color accent, badgeColor;
            GetShameCategoryStyle(category, out badge, out icon, out accent, out badgeColor);

            // Full-screen modal scrim isolates the dossier from every Shame Corner control behind it.
            Transform modalParent = canvas != null ? canvas.transform : shameCornerPanel.transform.parent;
            shameDossierPanel = MakePanel(modalParent, "Shame Dossier Modal", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0.012f, 0.008f, 0.025f, 0.82f));
            var scrimRect = shameDossierPanel.GetComponent<RectTransform>();
            scrimRect.offsetMin = Vector2.zero;
            scrimRect.offsetMax = Vector2.zero;
            shameDossierPanel.transform.SetAsLastSibling();
            var scrimImage = shameDossierPanel.GetComponent<Image>();
            scrimImage.raycastTarget = true;

            var panel = MakePanel(shameDossierPanel.transform, "Dossier Panel", Vector2.zero, Vector2.one,
                new Vector2(36, -36), new Vector2(-72, -72), new Color(0.075f, 0.055f, 0.105f, 1f));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = new Vector2(36, 36);
            panelRect.offsetMax = new Vector2(-36, -36);
            panel.GetComponent<Image>().raycastTarget = true;

            // Header: back, title and close are laid out in one predictable row.
            var header = MakePanel(panel.transform, "Dossier Header", new Vector2(0, 1), new Vector2(1, 1),
                Vector2.zero, new Vector2(0, 62), new Color(0.105f, 0.075f, 0.15f, 1f));
            var headerRect = header.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1); headerRect.anchorMax = new Vector2(1, 1);
            headerRect.pivot = new Vector2(0, 1); headerRect.anchoredPosition = Vector2.zero; headerRect.sizeDelta = new Vector2(0, 62);
            var back = MakeButton(header.transform, "← НАЗАД", new Vector2(16, -12), new Vector2(112, 38),
                () => { if (shameDossierPanel != null) Destroy(shameDossierPanel); shameDossierPanel = null; });
            back.GetComponent<Image>().color = new Color(0.24f, 0.15f, 0.34f, 1f);
            var heading = MakeText(header.transform, "ДОСЬЕ НАРУШИТЕЛЯ", 21, FontStyle.Bold, new Vector2(144, -10), new Vector2(500, 42), TextAnchor.MiddleLeft);
            heading.fontSize = 21; heading.fontStyle = FontStyle.Bold; heading.color = new Color(0.96f, 0.94f, 1f);
            var close = MakeButton(header.transform, "×", Vector2.zero, new Vector2(42, 38),
                () => { if (shameDossierPanel != null) Destroy(shameDossierPanel); shameDossierPanel = null; });
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1, 1); closeRect.anchorMax = new Vector2(1, 1);
            closeRect.pivot = new Vector2(1, 1); closeRect.anchoredPosition = new Vector2(-14, -12);
            close.GetComponent<Image>().color = new Color(0.32f, 0.12f, 0.22f, 1f);

            // Profile block.
            var profile = MakePanel(panel.transform, "Profile Card", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, -78), new Vector2(-32, 82), new Color(0.105f, 0.078f, 0.15f, 1f));
            var profileRect = profile.GetComponent<RectTransform>();
            profileRect.anchorMin = new Vector2(0, 1); profileRect.anchorMax = new Vector2(1, 1);
            profileRect.pivot = new Vector2(0, 1); profileRect.anchoredPosition = new Vector2(16, -78); profileRect.sizeDelta = new Vector2(-32, 82);
            var avatarSlot = new GameObject("Profile Avatar", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            avatarSlot.transform.SetParent(profile.transform, false);
            var avatarRect = avatarSlot.GetComponent<RectTransform>();
            avatarRect.anchorMin = new Vector2(0, 0.5f); avatarRect.anchorMax = new Vector2(0, 0.5f);
            avatarRect.pivot = new Vector2(0, 0.5f); avatarRect.anchoredPosition = new Vector2(14, 0); avatarRect.sizeDelta = new Vector2(58, 58);
            avatarSlot.GetComponent<Image>().color = new Color(0.22f, 0.15f, 0.28f, 1f);
            var avatarImageObject = new GameObject("Avatar Image", typeof(RectTransform), typeof(Image));
            avatarImageObject.transform.SetParent(avatarSlot.transform, false);
            var avatarImageRect = avatarImageObject.GetComponent<RectTransform>();
            avatarImageRect.anchorMin = Vector2.zero; avatarImageRect.anchorMax = Vector2.one;
            avatarImageRect.offsetMin = Vector2.zero; avatarImageRect.offsetMax = Vector2.zero;
            var avatarImage = avatarImageObject.GetComponent<Image>(); avatarImage.preserveAspect = true;
            string userId;
            shameUserIds.TryGetValue(key, out userId);
            if (!string.IsNullOrEmpty(userId)) AttachAvatar(userId, avatarImage);

            var name = MakeText(profile.transform, string.IsNullOrEmpty(nick) ? "Неизвестный зритель" : nick,
                20, FontStyle.Bold, new Vector2(88, -12), new Vector2(420, 30), TextAnchor.MiddleLeft);
            name.color = new Color(0.96f, 0.95f, 1f);
            var archetype = MakePanel(profile.transform, "Archetype Badge", new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(88, -46), new Vector2(180, 25), new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 1f));
            var archetypeText = MakeText(archetype.transform, icon + "  " + badge, 12, FontStyle.Bold,
                new Vector2(8, -1), new Vector2(164, 23), TextAnchor.MiddleLeft);
            archetypeText.color = badgeColor;
            var countLabel = MakeText(profile.transform, "ЭПИЗОДОВ: " + shameCounts[key], 11, FontStyle.Bold,
                new Vector2(0, -26), new Vector2(220, 24), TextAnchor.MiddleRight);
            countLabel.rectTransform.anchorMin = new Vector2(1, 0.5f);
            countLabel.rectTransform.anchorMax = new Vector2(1, 0.5f);
            countLabel.rectTransform.pivot = new Vector2(1, 0.5f);
            countLabel.rectTransform.anchoredPosition = new Vector2(-18, 0);
            countLabel.color = new Color(0.73f, 0.70f, 0.82f);

            var reasonTitle = MakeText(panel.transform, "ЗА ЧТО ОН ЗДЕСЬ", 13, FontStyle.Bold,
                new Vector2(18, -174), new Vector2(300, 22), TextAnchor.MiddleLeft);
            reasonTitle.color = accent;
            var reasonCard = MakePanel(panel.transform, "Reason Card", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16, -202), new Vector2(-32, 104), new Color(0.105f, 0.078f, 0.15f, 1f));
            var reasonRect = reasonCard.GetComponent<RectTransform>();
            reasonRect.anchorMin = new Vector2(0, 1); reasonRect.anchorMax = new Vector2(1, 1);
            reasonRect.pivot = new Vector2(0, 1); reasonRect.anchoredPosition = new Vector2(16, -202); reasonRect.sizeDelta = new Vector2(-32, 104);
            var reasonCaption = MakeText(reasonCard.transform, "ПРИЧИНА ВИЗИТА", 10, FontStyle.Bold,
                new Vector2(14, -10), new Vector2(180, 18), TextAnchor.MiddleLeft);
            reasonCaption.color = new Color(0.70f, 0.68f, 0.80f);
            var reasonText = MakeText(reasonCard.transform, shameReasons[key], 14, FontStyle.Normal,
                new Vector2(14, -31), new Vector2(700, 42), TextAnchor.UpperLeft);
            reasonText.color = new Color(0.95f, 0.94f, 0.99f);
            reasonText.horizontalOverflow = HorizontalWrapMode.Wrap;
            reasonText.verticalOverflow = VerticalWrapMode.Truncate;
            var signalLabel = MakeText(reasonCard.transform, "СИГНАЛ: " + badge, 11, FontStyle.Bold,
                new Vector2(14, -78), new Vector2(280, 20), TextAnchor.MiddleLeft);
            signalLabel.color = badgeColor;
            var repeatLabel = MakeText(reasonCard.transform, "ПОВТОРНЫХ ОТМЕТОК: " + shameCounts[key], 11, FontStyle.Bold,
                new Vector2(320, -78), new Vector2(280, 20), TextAnchor.MiddleLeft);
            repeatLabel.color = new Color(0.82f, 0.79f, 0.91f);

            var evidenceTitle = MakeText(panel.transform, "УЛИКИ / СООБЩЕНИЯ", 13, FontStyle.Bold,
                new Vector2(18, -322), new Vector2(400, 22), TextAnchor.MiddleLeft);
            evidenceTitle.color = accent;
            var pardonButton = MakeButton(panel.transform, "АМНИСТИЯ / ОШИБКА", Vector2.zero, new Vector2(190, 30), () => AmnestyShameEntry(key));
            var pardonRect = pardonButton.GetComponent<RectTransform>(); pardonRect.anchorMin = new Vector2(1, 1); pardonRect.anchorMax = new Vector2(1, 1); pardonRect.pivot = new Vector2(1, 1); pardonRect.anchoredPosition = new Vector2(-18, -316);
            pardonButton.GetComponent<Image>().color = new Color(0.16f, 0.32f, 0.24f, 1f);
            var viewportObject = new GameObject("Evidence Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewportObject.transform.SetParent(panel.transform, false);
            var viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(16, 16); viewport.offsetMax = new Vector2(-16, -352);
            viewportObject.GetComponent<Image>().color = new Color(0.045f, 0.035f, 0.075f, 1f);
            var contentObject = new GameObject("Evidence Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            var contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1); contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1); contentRect.sizeDelta = Vector2.zero;
            var layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12); layout.spacing = 12;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewportObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = contentRect; scroll.horizontal = false;
            scroll.vertical = true; scroll.scrollSensitivity = 42f; scroll.movementType = ScrollRect.MovementType.Clamped;

            List<string> entries;
            if (shameEvidence.TryGetValue(key, out entries) && entries.Count > 0)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    string raw = entries[i] ?? "";
                    string[] parts = raw.Split(new[] { " · " }, 3, StringSplitOptions.None);
                    string time = parts.Length > 0 ? parts[0] : "";
                    string signal = parts.Length > 1 ? parts[1] : badge;
                    string message = parts.Length > 2 ? parts[2] : raw;
                    if (signal == "wall" || signal == "link" || signal == "spam" || signal == "caps" || signal == "toxic" || signal == "promo" || signal == "scam" || signal == "copy" || signal == "provoker" || signal == "bait" || signal == "harassment" || signal == "troll" || signal == "spoiler" || signal == "backseat" || signal == "demand" || signal == "privilege" || signal == "offplatform" || signal == "command" || signal == "emoteflood")
                    {
                        string readable, readableIcon; Color readableAccent, readableColor; GetShameCategoryStyle(signal, out readable, out readableIcon, out readableAccent, out readableColor); signal = readable;
                    }
                    Color cardAccent = accent;
                    var evidenceCard = new GameObject("Evidence Card " + i, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                    evidenceCard.transform.SetParent(contentObject.transform, false);
                    evidenceCard.GetComponent<Image>().color = new Color(0.105f, 0.078f, 0.15f, 1f);
                    var cardLayout = evidenceCard.GetComponent<HorizontalLayoutGroup>();
                    cardLayout.padding = new RectOffset(0, 12, 10, 10); cardLayout.spacing = 0;
                    cardLayout.childControlWidth = true; cardLayout.childControlHeight = true;
                    cardLayout.childForceExpandWidth = false; cardLayout.childForceExpandHeight = false;
                    var cardElement = evidenceCard.GetComponent<LayoutElement>();
                    cardElement.minHeight = 82; cardElement.preferredHeight = 82; cardElement.flexibleWidth = 1;
                    var stripe = new GameObject("Accent Stripe", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    stripe.transform.SetParent(evidenceCard.transform, false);
                    stripe.GetComponent<Image>().color = cardAccent;
                    var stripeLayout = stripe.GetComponent<LayoutElement>();
                    stripeLayout.minWidth = 4; stripeLayout.preferredWidth = 4; stripeLayout.minHeight = 60; stripeLayout.flexibleHeight = 1;
                    var body = new GameObject("Evidence Body", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                    body.transform.SetParent(evidenceCard.transform, false);
                    var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
                    bodyLayout.padding = new RectOffset(12, 0, 0, 0); bodyLayout.spacing = 5;
                    bodyLayout.childControlWidth = true; bodyLayout.childControlHeight = true;
                    bodyLayout.childForceExpandWidth = true; bodyLayout.childForceExpandHeight = false;
                    body.GetComponent<LayoutElement>().flexibleWidth = 1;
                    var meta = MakeText(body.transform, time + "   ·   " + signal, 10, FontStyle.Bold,
                        Vector2.zero, new Vector2(600, 18), TextAnchor.MiddleLeft);
                    meta.color = badgeColor;
                    var messageText = MakeText(body.transform, message, 14, FontStyle.Normal,
                        Vector2.zero, new Vector2(600, 42), TextAnchor.UpperLeft);
                    messageText.color = new Color(0.96f, 0.95f, 1f);
                    messageText.horizontalOverflow = HorizontalWrapMode.Wrap;
                    messageText.verticalOverflow = VerticalWrapMode.Overflow;
                    var messageLayout = messageText.gameObject.AddComponent<LayoutElement>();
                    messageLayout.minHeight = 38; messageLayout.preferredHeight = 42; messageLayout.flexibleWidth = 1;
                }
            }
            else
            {
                var empty = MakeText(contentObject.transform, "Улик пока нет.", 14, FontStyle.Normal,
                    Vector2.zero, new Vector2(500, 32), TextAnchor.MiddleLeft);
                empty.color = new Color(0.76f, 0.73f, 0.84f);
            }
            Canvas.ForceUpdateCanvases();
        }

        private void GetShameCategoryStyle(string category, out string badge, out string icon, out Color accent, out Color badgeColor)
        {
            switch (category)
            {
                case "banword": badge = "БАНВОРД"; icon = "⚠"; accent = new Color(1f, 0.42f, 0.32f); badgeColor = new Color(1f, 0.68f, 0.58f); return;
                case "link": badge = "Ссылочник"; icon = "↗"; accent = new Color(1f, 0.62f, 0.38f); badgeColor = new Color(1f, 0.72f, 0.52f); break;
                case "spam": badge = "Флудер"; icon = "≋"; accent = new Color(0.88f, 0.58f, 1f); badgeColor = new Color(0.88f, 0.68f, 1f); break;
                case "caps": badge = "Капс-абьюзер"; icon = "‼"; accent = new Color(1f, 0.48f, 0.58f); badgeColor = new Color(1f, 0.66f, 0.72f); break;
                case "toxic": badge = "Грубиян"; icon = "☁"; accent = new Color(1f, 0.42f, 0.48f); badgeColor = new Color(1f, 0.62f, 0.66f); break;
                case "copy": badge = "Копипастер"; icon = "▤"; accent = new Color(0.66f, 0.72f, 1f); badgeColor = new Color(0.74f, 0.78f, 1f); break;
                case "promo": badge = "Рекламщик"; icon = "▣"; accent = new Color(0.55f, 0.82f, 1f); badgeColor = new Color(0.68f, 0.88f, 1f); break;
                case "scam": badge = "Сомнительный розыгрыш"; icon = "⚠"; accent = new Color(1f, 0.48f, 0.42f); badgeColor = new Color(1f, 0.66f, 0.58f); break;
                case "spoiler": badge = "Спойлерщик"; icon = "◉"; accent = new Color(0.72f, 0.58f, 1f); badgeColor = new Color(0.82f, 0.72f, 1f); break;
                case "backseat": badge = "Режиссёр игры"; icon = "⌖"; accent = new Color(0.50f, 0.78f, 1f); badgeColor = new Color(0.66f, 0.86f, 1f); break;
                case "demand": badge = "Требовательный зритель"; icon = "☷"; accent = new Color(1f, 0.68f, 0.42f); badgeColor = new Color(1f, 0.78f, 0.56f); break;
                case "privilege": badge = "Охотник за привилегиями"; icon = "♜"; accent = new Color(0.78f, 0.66f, 1f); badgeColor = new Color(0.86f, 0.78f, 1f); break;
                case "harassment": badge = "Зазыватель травли"; icon = "⚑"; accent = new Color(1f, 0.42f, 0.52f); badgeColor = new Color(1f, 0.64f, 0.70f); break;
                case "bait": badge = "Провокатор на спор"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
                case "offplatform": badge = "Уводит из чата"; icon = "↗"; accent = new Color(0.58f, 0.78f, 1f); badgeColor = new Color(0.70f, 0.86f, 1f); break;
                case "emoteflood": badge = "Эмоути-флудер"; icon = "☺"; accent = new Color(0.98f, 0.68f, 0.86f); badgeColor = new Color(1f, 0.78f, 0.90f); break;
                case "wall": badge = "Стена текста"; icon = "▥"; accent = new Color(0.64f, 0.72f, 0.90f); badgeColor = new Color(0.76f, 0.82f, 0.96f); break;
                case "provoker": badge = "Заводила споров"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
                case "expert": badge = "Диванный эксперт"; icon = "◈"; accent = new Color(0.54f, 0.78f, 1f); badgeColor = new Color(0.66f, 0.82f, 1f); break;
                case "bot": badge = "Подозрительная активность"; icon = "◎"; accent = new Color(0.68f, 0.72f, 0.78f); badgeColor = new Color(0.76f, 0.80f, 0.86f); break;
                case "double": badge = "Переобуватель"; icon = "⇄"; accent = new Color(0.76f, 0.72f, 1f); badgeColor = new Color(0.84f, 0.78f, 1f); break;
                default: badge = "Провокатор"; icon = "⚡"; accent = new Color(1f, 0.58f, 0.66f); badgeColor = new Color(1f, 0.70f, 0.76f); break;
            }
        }

        private void SetLeftTab(int selectedTab)
        {
            if (connectionTabContent != null) connectionTabContent.SetActive(selectedTab == 0);
            if (phrasesChatTabContent != null) phrasesChatTabContent.SetActive(selectedTab == 1);
            if (topPhrasesTabContent != null) topPhrasesTabContent.SetActive(selectedTab == 2);
            if (topChattersTabContent != null) topChattersTabContent.SetActive(selectedTab == 3);
            Color active = new Color(0.55f, 0.34f, 0.88f, 1f);
            Color inactive = new Color(0.16f, 0.11f, 0.25f, 1f);
            if (connectionTabImage != null) connectionTabImage.color = selectedTab == 0 ? active : inactive;
            if (phrasesChatTabImage != null) phrasesChatTabImage.color = selectedTab == 1 ? active : inactive;
            if (topPhrasesTabImage != null) topPhrasesTabImage.color = selectedTab == 2 ? active : inactive;
            if (topChattersTabImage != null) topChattersTabImage.color = selectedTab == 3 ? active : inactive;
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                string response = string.IsNullOrEmpty(value) ? "нет ответа" : value;
                if (!response.StartsWith("Ответ Twitch:", StringComparison.OrdinalIgnoreCase)) response = "Ответ Twitch: " + response;
                statusText.text = response.Length > 180 ? response.Substring(0, 177) + "…" : response;
            }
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