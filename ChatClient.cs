using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AiCharacterChat
{
    public static class ChatClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };

        // Builds the message array sent to the API: system persona + history.
        public static List<Dictionary<string, string>> BuildMessages(Character ch, List<ChatMessage> history)
        {
            var list = new List<Dictionary<string, string>>();
            if (!string.IsNullOrWhiteSpace(ch.Persona))
                list.Add(new Dictionary<string, string> { { "role", "system" }, { "content", ch.Persona } });
            foreach (var m in history)
                list.Add(new Dictionary<string, string> { { "role", m.Role }, { "content", m.Content } });
            return list;
        }

        public static async Task<string> SendAsync(AppSettings settings, Character ch, List<ChatMessage> history)
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
                throw new InvalidOperationException("还没有填 API Key，请先点右上角「接口设置」填写。");
            string model = !string.IsNullOrWhiteSpace(ch.ModelOverride) ? ch.ModelOverride : settings.Model;
            if (string.IsNullOrWhiteSpace(model))
                throw new InvalidOperationException("还没有填模型名，请在「接口设置」里填写，或给这个角色单独指定模型。");

            string url = settings.BaseUrl.TrimEnd('/') + "/chat/completions";
            var payload = new Dictionary<string, object>
            {
                { "model", model },
                { "messages", BuildMessages(ch, history) },
                { "temperature", ch.Temperature },
                { "stream", false }
            };
            string body = JsonSerializer.Serialize(payload);

            using (var req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (var resp = await Http.SendAsync(req))
                {
                    string text = await resp.Content.ReadAsStringAsync();
                    if (!resp.IsSuccessStatusCode)
                        throw new InvalidOperationException("接口返回错误 " + (int)resp.StatusCode + "：" + Truncate(text, 400));
                    using (var doc = JsonDocument.Parse(text))
                    {
                        var choices = doc.RootElement.GetProperty("choices");
                        if (choices.GetArrayLength() == 0) throw new InvalidOperationException("接口没有返回内容。");
                        return choices[0].GetProperty("message").GetProperty("content").GetString() ?? "";
                    }
                }
            }
        }

        private static string Truncate(string s, int n)
        {
            if (s == null) return "";
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }
    }
}
