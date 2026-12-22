using UnityEngine;
using UnityEngine.UI;

namespace Aura
{
    /// <summary>
    /// Lightweight uGUI view for the currently selected Twitch channel.
    /// The controller owns Twitch API requests and sprite caching.
    /// </summary>
    public sealed class StreamerAvatarWidget : MonoBehaviour
    {
        [SerializeField] private Image avatarImage;
        [SerializeField] private Text channelNameText;
        [SerializeField] private Text connectionStatusText;
        [SerializeField] private Text liveStatusText;

        public string ChannelLogin { get; private set; }

        public void Initialize(Image portrait, Text channelName, Text connectionStatus, Text liveStatus)
        {
            avatarImage = portrait;
            channelNameText = channelName;
            connectionStatusText = connectionStatus;
            liveStatusText = liveStatus;
        }

        public void SetChannel(string login)
        {
            ChannelLogin = (login ?? string.Empty).Trim().TrimStart('#');
            if (channelNameText != null)
                channelNameText.text = string.IsNullOrEmpty(ChannelLogin) ? "Канал не выбран" : "#" + ChannelLogin;
        }

        public void SetStatus(string value, bool connected)
        {
            if (connectionStatusText == null) return;
            connectionStatusText.text = string.IsNullOrEmpty(value) ? "ОЖИДАНИЕ" : value;
            connectionStatusText.color = connected
                ? new Color(0.48f, 0.91f, 0.68f, 1f)
                : new Color(0.72f, 0.62f, 0.92f, 1f);
        }

        public void SetLiveStatus(string value, bool isLive, bool known)
        {
            if (liveStatusText == null) return;
            liveStatusText.text = string.IsNullOrEmpty(value) ? "СТАТУС НЕИЗВЕСТЕН" : value;
            liveStatusText.color = !known
                ? new Color(0.72f, 0.62f, 0.92f, 1f)
                : (isLive ? new Color(0.35f, 0.95f, 0.58f, 1f) : new Color(0.72f, 0.72f, 0.82f, 1f));
        }

        public void SetAvatar(Sprite sprite)
        {
            if (avatarImage == null || sprite == null) return;
            avatarImage.sprite = sprite;
            avatarImage.preserveAspect = true;
            avatarImage.color = Color.white;
        }

        public void ResetAvatar(Sprite placeholder)
        {
            if (avatarImage == null) return;
            avatarImage.sprite = placeholder;
            avatarImage.preserveAspect = true;
            avatarImage.color = Color.white;
        }
    }
}
