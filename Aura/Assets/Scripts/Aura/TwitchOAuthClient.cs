using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Aura
{
    [Serializable]
    public sealed class TwitchTokenResponse
    {
        public string access_token;
        public string refresh_token;
        public int expires_in;
        public string[] scope;
        public string token_type;
    }

    [Serializable]
    public sealed class TwitchUsersResponse
    {
        public TwitchUserData[] data;
    }

    [Serializable]
    public sealed class TwitchUserData
    {
        public string id;
        public string login;
        public string display_name;
        public string profile_image_url;
    }

    public sealed class TwitchLoginResult
    {
        public string AccessToken;
        public string Login;
        public string UserId;
        public string AvatarUrl;
    }

    public static class TwitchOAuthClient
    {
        private const string ClientId = "ew9j2rbmn2z50313b6nue0veqaw679";
        private const string RedirectUri = "http://localhost:3000/";
        private const string AuthorizeUrl = "https://id.twitch.tv/oauth2/authorize";
        private const string TokenUrl = "https://id.twitch.tv/oauth2/token";

        public static async Task<TwitchLoginResult> LoginAsync()
        {
            string verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
            string challenge;
            using (var sha = SHA256.Create())
                challenge = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));

            string state = Base64Url(RandomNumberGenerator.GetBytes(24));
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(RedirectUri);
                listener.Start();

                string url = AuthorizeUrl
                    + "?client_id=" + Uri.EscapeDataString(ClientId)
                    + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                    + "&response_type=code"
                    + "&scope=" + Uri.EscapeDataString("chat:read")
                    + "&state=" + Uri.EscapeDataString(state)
                    + "&code_challenge=" + Uri.EscapeDataString(challenge)
                    + "&code_challenge_method=S256";

                Application.OpenURL(url);
                var context = await listener.GetContextAsync();
                string code = context.Request.QueryString["code"];
                string returnedState = context.Request.QueryString["state"];
                string error = context.Request.QueryString["error"];

                byte[] page = Encoding.UTF8.GetBytes("<html><meta charset='utf-8'><body><h2>Aura Tracker</h2><p>Авторизация завершена. Можно закрыть это окно и вернуться в игру.</p></body></html>");
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.ContentLength64 = page.Length;
                await context.Response.OutputStream.WriteAsync(page, 0, page.Length);
                context.Response.Close();

                if (!string.IsNullOrEmpty(error))
                    throw new Exception("Twitch отклонил авторизацию: " + error);
                if (string.IsNullOrEmpty(code) || returnedState != state)
                    throw new Exception("Не удалось проверить ответ авторизации Twitch (state).");

                var tokenJson = await PostForm(TokenUrl, new Dictionary<string, string>
                {
                    { "client_id", ClientId },
                    { "grant_type", "authorization_code" },
                    { "code", code },
                    { "redirect_uri", RedirectUri },
                    { "code_verifier", verifier }
                });

                var token = JsonUtility.FromJson<TwitchTokenResponse>(tokenJson);
                if (token == null || string.IsNullOrEmpty(token.access_token))
                    throw new Exception("Twitch не вернул access token.");

                var usersJson = await GetUsers(token.access_token);
                var users = JsonUtility.FromJson<TwitchUsersResponse>(usersJson);
                if (users == null || users.data == null || users.data.Length == 0)
                    throw new Exception("Не удалось получить профиль Twitch.");
                return new TwitchLoginResult
                {
                    AccessToken = token.access_token,
                    Login = users.data[0].login,
                    UserId = users.data[0].id,
                    AvatarUrl = users.data[0].profile_image_url
                };
            }
        }

        private static async Task<string> PostForm(string url, Dictionary<string, string> fields)
        {
            var pairs = new List<string>();
            foreach (var field in fields)
                pairs.Add(Uri.EscapeDataString(field.Key) + "=" + Uri.EscapeDataString(field.Value));
            using (var request = new UnityEngine.Networking.UnityWebRequest(url, "POST"))
            {
                request.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(Encoding.UTF8.GetBytes(string.Join("&", pairs)));
                request.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
                var operation = request.SendWebRequest();
                var completion = new TaskCompletionSource<bool>();
                operation.completed += _ => completion.TrySetResult(true);
                await completion.Task;
                if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                    throw new Exception("Ошибка обмена OAuth-кода: " + request.error + " " + request.downloadHandler.text);
                return request.downloadHandler.text;
            }
        }

        private static async Task<string> GetUsers(string accessToken)
        {
            using (var request = UnityEngine.Networking.UnityWebRequest.Get("https://api.twitch.tv/helix/users"))
            {
                request.SetRequestHeader("Client-Id", ClientId);
                request.SetRequestHeader("Authorization", "Bearer " + accessToken);
                var operation = request.SendWebRequest();
                var completion = new TaskCompletionSource<bool>();
                operation.completed += _ => completion.TrySetResult(true);
                await completion.Task;
                if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                    throw new Exception("Не удалось получить профиль Twitch: " + request.error);
                return request.downloadHandler.text;
            }
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }
}