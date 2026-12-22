using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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

        private readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();
        private ClientWebSocket socket;
        private CancellationTokenSource cancellation;
        private Task receiveTask;
        private Canvas canvas;
        private GameObject panel;
        private InputField channelInput;
        private Text statusText;
        private Text auraText;
        private Text chatText;
        private Text achievementText;
        private int aura;
        private bool isConnecting;
        private bool isConnected;
        private string currentChannel = "lui_trix";

        private void Awake()
        {
            aura = PlayerPrefs.GetInt(SaveKey, 0);
            BuildUi();
            RefreshAura();
            SetStatus("Отключено");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame && panel != null)
                panel.SetActive(!panel.activeSelf);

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
            canvas.sortingOrder = 500;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            panel = MakePanel(canvasObject.transform, "Panel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(560, 650), new Color(0.055f, 0.06f, 0.09f, 0.96f));
            var title = MakeText(panel.transform, "Aura Tracker v2", 28, FontStyle.Bold, new Vector2(16, -14), new Vector2(520, 42), TextAnchor.MiddleLeft);
            title.color = new Color(0.72f, 0.55f, 1f);

            auraText = MakeText(panel.transform, "Аура: 0", 25, FontStyle.Bold, new Vector2(16, -64), new Vector2(520, 42), TextAnchor.MiddleLeft);
            statusText = MakeText(panel.transform, "Отключено", 15, FontStyle.Normal, new Vector2(16, -108), new Vector2(520, 28), TextAnchor.MiddleLeft);
            channelInput = MakeInput(panel.transform, DefaultChannelUrl, new Vector2(16, -146), new Vector2(370, 42));
            MakeButton(panel.transform, "Старт", new Vector2(396, -146), new Vector2(148, 42), StartChat);
            MakeButton(panel.transform, "Стоп", new Vector2(396, -194), new Vector2(148, 36), StopChat);
            achievementText = MakeText(panel.transform, "", 18, FontStyle.Bold, new Vector2(16, -198), new Vector2(360, 40), TextAnchor.MiddleLeft);
            MakeText(panel.transform, "Сообщения Twitch", 17, FontStyle.Bold, new Vector2(16, -250), new Vector2(520, 30), TextAnchor.MiddleLeft);
            chatText = MakeText(panel.transform, "", 14, FontStyle.Normal, new Vector2(16, -286), new Vector2(520, 340), TextAnchor.UpperLeft);
            chatText.horizontalOverflow = HorizontalWrapMode.Wrap;
            chatText.verticalOverflow = VerticalWrapMode.Truncate;
            chatText.color = new Color(0.88f, 0.89f, 0.94f);
            MakeText(panel.transform, "F1 — скрыть/показать панель. Сбор ауры продолжится в фоне.", 12, FontStyle.Italic, new Vector2(16, -625), new Vector2(520, 20), TextAnchor.MiddleLeft);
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
            go.GetComponent<Image>().color = new Color(0.35f, 0.22f, 0.58f, 1f);
            go.GetComponent<Button>().onClick.AddListener(() => callback());
            var text = MakeText(go.transform, label, 15, FontStyle.Bold, Vector2.zero, dimensions, TextAnchor.MiddleCenter);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero; text.rectTransform.offsetMax = Vector2.zero;
        }

        private void StartChat()
        {
            if (cancellation != null) return;
            if (!TryGetChannel(channelInput != null ? channelInput.text : DefaultChannelUrl, out currentChannel))
            {
                SetStatus("Не удалось определить канал. Вставь Twitch URL или имя канала.");
                return;
            }
            cancellation = new CancellationTokenSource();
            isConnecting = true;
            SetStatus("Подключение к #" + currentChannel + "…");
            receiveTask = ConnectAndReceive(cancellation.Token);
        }

        private bool TryGetChannel(string value, out string channel)
        {
            channel = (value ?? "").Trim().TrimStart('#');
            if (Uri.TryCreate(channel, UriKind.Absolute, out var uri) && (uri.Host.Equals("twitch.tv", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".twitch.tv", StringComparison.OrdinalIgnoreCase)))
            {
                var parts = uri.AbsolutePath.Trim('/').Split('/');
                channel = parts.Length > 0 ? parts[0] : "";
            }
            channel = channel.Trim().TrimStart('#').ToLowerInvariant();
            return channel.Length > 0 && channel.IndexOfAny(new[] { '/', ' ', '?' }) < 0;
        }

        private async Task ConnectAndReceive(CancellationToken token)
        {
            try
            {
                socket = new ClientWebSocket();
                await socket.ConnectAsync(new Uri(TwitchWebSocketUrl), token);
                await SendLine("PASS SCHMOOPIIE", token);
                await SendLine("NICK justinfan" + UnityEngine.Random.Range(10000, 99999), token);
                await SendLine("CAP REQ :twitch.tv/commands", token);
                await SendLine("JOIN #" + currentChannel, token);
                mainThreadQueue.Enqueue(() => SetStatus("Запрос на вход в #" + currentChannel + " отправлен. Жду подтверждение Twitch…"));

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
                mainThreadQueue.Enqueue(() => SetStatus("Twitch авторизовал соединение. Ожидаю вход в чат…"));

            if (line.IndexOf(" JOIN #" + currentChannel, StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(() => { isConnecting = false; isConnected = true; SetStatus("Подключено к #" + currentChannel); });

            if (line.IndexOf(" NOTICE ", StringComparison.Ordinal) >= 0 || line.IndexOf("Login authentication failed", StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(() => { AppendChat("Twitch: " + line); SetStatus("Ответ Twitch: " + line); });

            if (line.IndexOf(" RECONNECT", StringComparison.Ordinal) >= 0)
                mainThreadQueue.Enqueue(() => SetStatus("Twitch просит переподключиться. Нажми Стоп, затем Старт."));

            var marker = line.IndexOf(" PRIVMSG ", StringComparison.Ordinal);
            if (marker < 0) return;
            var userStart = line.StartsWith(":") ? 1 : 0;
            var userEnd = line.IndexOf('!', userStart);
            var bodyStart = line.IndexOf(" :", marker, StringComparison.Ordinal);
            if (userEnd <= userStart || bodyStart < 0) return;
            var username = line.Substring(userStart, userEnd - userStart);
            var message = line.Substring(bodyStart + 2);
            mainThreadQueue.Enqueue(() => AppendChat(username + ": " + message));
            if (message.IndexOf("+1000 аура", StringComparison.OrdinalIgnoreCase) >= 0)
                mainThreadQueue.Enqueue(AddAura);
        }

        private void AddAura()
        {
            aura += 1;
            PlayerPrefs.SetInt(SaveKey, aura);
            PlayerPrefs.Save();
            RefreshAura();
            if (aura == 1 || aura == 5 || aura == 10 || aura == 25)
            {
                achievementText.text = "Достижение: " + aura + " ауры!";
                SetStatus("Новое достижение разблокировано!");
            }
        }

        private void AppendChat(string line)
        {
            if (chatText == null) return;
            var lines = (chatText.text + (chatText.text.Length == 0 ? "" : "\n") + line).Split('\n');
            var start = Math.Max(0, lines.Length - 14);
            chatText.text = string.Join("\n", lines, start, lines.Length - start);
        }

        private void RefreshAura()
        {
            if (auraText != null) auraText.text = "Аура: " + aura;
        }

        private void SetStatus(string value)
        {
            if (statusText != null) statusText.text = value;
        }

        private void StopChat()
        {
            try { cancellation?.Cancel(); } catch { }
            try { socket?.Abort(); socket?.Dispose(); } catch { }
            cancellation?.Dispose();
            cancellation = null;
            isConnecting = false;
            isConnected = false;
            SetStatus("Отключено");
        }
    }
}