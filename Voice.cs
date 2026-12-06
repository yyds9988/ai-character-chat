using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AiCharacterChat
{
    // Text-to-speech for assistant replies.
    // Mode "system": Windows built-in SAPI voice (no key, no network).
    // Mode "api":    any OpenAI-compatible /audio/speech endpoint; the returned
    //                mp3 is played through winmm (mciSendString).
    public static class Voice
    {
        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr hwnd);

        private static object _sapi; // SAPI.SpVoice COM object (dynamic via reflection-free dynamic)
        private static string _alias = "aichar_tts";
        public static volatile bool StopRequested;

        public static async Task SpeakAsync(AppSettings s, string text)
        {
            await SpeakAsync(s, text, null);
        }

        // Speaks text; when waitDone is true and the mode is api, waits until playback ends
        // (used by the voice party so characters speak one after another).
        public static async Task SpeakAsync(AppSettings s, string text, Character ch, bool waitDone = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            text = StripForSpeech(text);
            if (text.Length == 0) return;
            StopRequested = false;
            if (s.VoiceMode == "api")
            {
                await SpeakApiAsync(s, text, ch);
                if (waitDone) await WaitPlaybackDoneAsync();
            }
            else SpeakSystem(text, ch);
        }

        // Removes markdown decoration so it is not read aloud.
        public static string StripForSpeech(string text)
        {
            if (text == null) return "";
            var sb = new StringBuilder();
            foreach (char ch in text)
            {
                if (ch == '*' || ch == '#' || ch == '`' || ch == '>' || ch == '|') continue;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private static void SpeakSystem(string text, Character ch)
        {
            Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
            if (t == null) throw new InvalidOperationException("这台电脑没有可用的系统语音（SAPI）。");
            if (_sapi == null) _sapi = Activator.CreateInstance(t);
            dynamic voice = _sapi;
            try { if (ch != null) voice.Rate = ch.VoiceRate; } catch { }
            // 1 = SVSFlagsAsync: do not block the UI thread; SAPI queues calls in order
            voice.Speak(text, 1);
        }

        private static async Task SpeakApiAsync(AppSettings s, string text, Character ch)
        {
            if (string.IsNullOrWhiteSpace(s.TtsBaseUrl))
                throw new InvalidOperationException("还没有填语音接口地址，请在「接口设置」里填写 TTS 接口。");
            string url = s.TtsBaseUrl.TrimEnd('/') + "/audio/speech";
            string voiceName = (ch != null && !string.IsNullOrWhiteSpace(ch.VoiceName)) ? ch.VoiceName : s.TtsVoice;
            var payload = new { model = s.TtsModel, voice = voiceName, input = text, response_format = "mp3" };
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) })
            using (var req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                if (!string.IsNullOrWhiteSpace(s.TtsApiKey))
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.TtsApiKey.Trim());
                req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                using (var resp = await http.SendAsync(req))
                {
                    if (!resp.IsSuccessStatusCode)
                    {
                        string err = await resp.Content.ReadAsStringAsync();
                        throw new InvalidOperationException("语音接口返回错误 " + (int)resp.StatusCode + "：" + (err.Length > 200 ? err.Substring(0, 200) : err));
                    }
                    byte[] mp3 = await resp.Content.ReadAsByteArrayAsync();
                    string file = Path.Combine(Path.GetTempPath(), "aichar_tts.mp3");
                    File.WriteAllBytes(file, mp3);
                    PlayMp3(file);
                }
            }
        }

        private static void PlayMp3(string file)
        {
            mciSendString("close " + _alias, null, 0, IntPtr.Zero);
            int r = mciSendString("open \"" + file + "\" type mpegvideo alias " + _alias, null, 0, IntPtr.Zero);
            if (r != 0) throw new InvalidOperationException("音频播放失败（winmm 返回 " + r + "）。");
            mciSendString("play " + _alias, null, 0, IntPtr.Zero);
        }

        private static async Task WaitPlaybackDoneAsync()
        {
            var sb = new StringBuilder(64);
            for (int i = 0; i < 480 && !StopRequested; i++) // up to ~2 minutes
            {
                sb.Clear();
                mciSendString("status " + _alias + " mode", sb, sb.Capacity, IntPtr.Zero);
                string mode = sb.ToString().Trim().ToLowerInvariant();
                if (mode != "playing") break;
                await Task.Delay(250);
            }
        }

        public static void Stop()
        {
            StopRequested = true;
            try { mciSendString("stop " + _alias, null, 0, IntPtr.Zero); mciSendString("close " + _alias, null, 0, IntPtr.Zero); } catch { }
            try
            {
                if (_sapi != null)
                {
                    dynamic voice = _sapi;
                    voice.Speak("", 3); // purge queued speech
                }
            }
            catch { }
        }
    }
}
