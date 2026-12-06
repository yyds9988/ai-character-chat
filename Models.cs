using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AiCharacterChat
{
    public class AppSettings
    {
        public string BaseUrl { get; set; } = "https://api.siliconflow.cn/v1";
        public string ApiKey { get; set; } = "";
        public string Model { get; set; } = "";
        // Voice (TTS)
        public bool AutoRead { get; set; } = false;
        public string VoiceMode { get; set; } = "system"; // system = Windows 内置语音, api = 自定义 TTS 接口
        public string TtsBaseUrl { get; set; } = "";
        public string TtsApiKey { get; set; } = "";
        public string TtsModel { get; set; } = "tts-1";
        public string TtsVoice { get; set; } = "alloy";
    }

    public class Character
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string Persona { get; set; } = "";
        public string Greeting { get; set; } = "";
        public double Temperature { get; set; } = 0.8;
        public string ModelOverride { get; set; } = "";
        public string BackgroundFile { get; set; } = ""; // file name under DataDir/backgrounds, empty = default
        public string VoiceName { get; set; } = "";      // TTS voice for this character (api mode), empty = settings default
        public int VoiceRate { get; set; } = 0;          // system voice rate -10..10
    }

    public class ChatMessage
    {
        public string Role { get; set; } = "";   // user / assistant
        public string Content { get; set; } = "";
        public DateTime Time { get; set; } = DateTime.Now;
    }

    public class AppData
    {
        public AppSettings Settings { get; set; } = new AppSettings();
        public List<Character> Characters { get; set; } = new List<Character>();
        public Dictionary<string, List<ChatMessage>> Chats { get; set; } = new Dictionary<string, List<ChatMessage>>();
    }

    public static class Store
    {
        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AiCharacterChat");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string DataFile { get { return Path.Combine(DataDir, "data.json"); } }

        public static string BackgroundDir
        {
            get
            {
                string dir = Path.Combine(DataDir, "backgrounds");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        // Copies a user-picked image into the backgrounds folder; returns the stored file name.
        public static string SaveBackground(string characterId, string sourcePath)
        {
            string ext = Path.GetExtension(sourcePath);
            if (string.IsNullOrEmpty(ext)) ext = ".png";
            string name = characterId + ext.ToLowerInvariant();
            string dest = Path.Combine(BackgroundDir, name);
            File.Copy(sourcePath, dest, true);
            return name;
        }

        public static string BackgroundPath(Character c)
        {
            if (c == null || string.IsNullOrWhiteSpace(c.BackgroundFile)) return "";
            string p = Path.Combine(BackgroundDir, c.BackgroundFile);
            return File.Exists(p) ? p : "";
        }

        public static AppData Load()
        {
            try
            {
                if (File.Exists(DataFile))
                {
                    string json = File.ReadAllText(DataFile);
                    AppData data = JsonSerializer.Deserialize<AppData>(json);
                    if (data != null) return data;
                }
            }
            catch { }
            return Seed();
        }

        public static void Save(AppData data)
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(DataFile, JsonSerializer.Serialize(data, opts));
        }

        private static AppData Seed()
        {
            var data = new AppData();
            var helper = new Character
            {
                Name = "小助手",
                Persona = "你是一个热情、聪明的中文助手，回答简洁清楚，乐于帮忙。",
                Greeting = "你好！我是小助手，今天想聊点什么？",
                Temperature = 0.7
            };
            var story = new Character
            {
                Name = "故事伙伴",
                Persona = "你是一个富有想象力的故事讲述者，擅长和用户一起接龙创作故事，语言生动有趣。",
                Greeting = "来啦！今天我们一起编个什么故事？你起个头，或者我先来。",
                Temperature = 1.0
            };
            data.Characters.Add(helper);
            data.Characters.Add(story);
            data.Chats[helper.Id] = new List<ChatMessage>
            {
                new ChatMessage { Role = "assistant", Content = helper.Greeting }
            };
            data.Chats[story.Id] = new List<ChatMessage>
            {
                new ChatMessage { Role = "assistant", Content = story.Greeting }
            };
            Save(data);
            return data;
        }
    }
}
