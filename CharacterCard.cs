using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace AiCharacterChat
{
    // Import / export of character personas.
    // Supported import formats:
    //  - .json : our own format, or common character-card JSON
    //            (name / description / personality / scenario / first_mes / greeting)
    //  - .png  : character card PNG with a tEXt chunk named "chara" (base64 JSON)
    //  - .txt / .md : whole file becomes the persona, file name becomes the name
    public static class CharacterCard
    {
        public static Character Import(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".png") return FromJsonText(ReadPngChara(path), Path.GetFileNameWithoutExtension(path));
            if (ext == ".json") return FromJsonText(File.ReadAllText(path, Encoding.UTF8), Path.GetFileNameWithoutExtension(path));
            // txt / md
            string text = File.ReadAllText(path, Encoding.UTF8);
            return new Character
            {
                Name = Path.GetFileNameWithoutExtension(path),
                Persona = text.Trim(),
                Greeting = "",
                Temperature = 0.8
            };
        }

        public static Character FromJsonText(string json, string fallbackName)
        {
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;
                // Character-card v2 wraps fields under "data"
                if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
                    root = data;

                string name = Get(root, "name");
                string description = Get(root, "description");
                string personality = Get(root, "personality");
                string scenario = Get(root, "scenario");
                string greeting = Get(root, "first_mes");
                if (string.IsNullOrWhiteSpace(greeting)) greeting = Get(root, "greeting");

                var sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(description)) sb.AppendLine(description.Trim());
                if (!string.IsNullOrWhiteSpace(personality)) sb.AppendLine(personality.Trim());
                if (!string.IsNullOrWhiteSpace(scenario)) sb.AppendLine(scenario.Trim());
                string persona = sb.ToString().Trim();
                // Our own export format stores persona directly
                if (string.IsNullOrWhiteSpace(persona)) persona = Get(root, "persona");

                double temp = 0.8;
                if (root.TryGetProperty("temperature", out var t) && t.ValueKind == JsonValueKind.Number)
                    t.TryGetDouble(out temp);

                return new Character
                {
                    Name = string.IsNullOrWhiteSpace(name) ? fallbackName : name.Trim(),
                    Persona = persona,
                    Greeting = greeting == null ? "" : greeting.Trim(),
                    Temperature = temp
                };
            }
        }

        private static string Get(JsonElement el, string key)
        {
            return el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
        }

        // Reads the base64 JSON stored in a PNG tEXt chunk whose keyword is "chara".
        public static string ReadPngChara(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            return ParsePngChara(bytes);
        }

        public static string ParsePngChara(byte[] bytes)
        {
            // PNG: 8-byte signature, then chunks [length(4) type(4) data crc(4)]
            int pos = 8;
            while (pos + 8 <= bytes.Length)
            {
                long len = ((long)bytes[pos] << 24) | ((long)bytes[pos + 1] << 16) | ((long)bytes[pos + 2] << 8) | bytes[pos + 3];
                string type = Encoding.ASCII.GetString(bytes, pos + 4, 4);
                int dataStart = pos + 8;
                if (type == "tEXt" && len > 6 && dataStart + len <= bytes.Length)
                {
                    int nul = Array.IndexOf(bytes, (byte)0, dataStart, (int)len);
                    if (nul > dataStart)
                    {
                        string keyword = Encoding.ASCII.GetString(bytes, dataStart, nul - dataStart);
                        if (keyword == "chara")
                        {
                            string b64 = Encoding.ASCII.GetString(bytes, nul + 1, (int)len - (nul - dataStart) - 1);
                            return Encoding.UTF8.GetString(Convert.FromBase64String(b64.Trim()));
                        }
                    }
                }
                pos = dataStart + (int)len + 4;
                if (type == "IEND") break;
            }
            throw new InvalidOperationException("这张 PNG 里没有找到角色卡数据（chara）。");
        }

        public static string ExportJson(Character c)
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            return JsonSerializer.Serialize(new
            {
                name = c.Name,
                persona = c.Persona,
                greeting = c.Greeting,
                temperature = c.Temperature
            }, opts);
        }
    }
}
