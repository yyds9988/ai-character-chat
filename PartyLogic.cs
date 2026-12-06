using System.Collections.Generic;
using System.Linq;

namespace AiCharacterChat
{
    public class PartyLine
    {
        public string CharacterId; // null = the user
        public string Speaker;
        public string Content;
    }

    // Pure party-room logic (kept free of WinForms so it can be unit-tested headlessly).
    public static class PartyLogic
    {
        // Builds the per-character party persona: own persona + party framing.
        public static string PartyPersona(Character self, List<Character> all)
        {
            string others = string.Join("、", all.Where(c => c.Id != self.Id).Select(c => c.Name).ToArray());
            return (self.Persona ?? "") +
                "\n你正在参加一个多角色聊天派对，同场的其他角色有：" + others + "，还有用户本人。" +
                "请完全以你自己的角色身份发言，内容简短自然（一到三句），像朋友聚会聊天一样；" +
                "不要替其他角色说话，不要加旁白或舞台说明。";
        }

        // Converts shared party lines into the message history one character sees:
        // its own lines become assistant, everyone else's become user lines with a name prefix.
        public static List<ChatMessage> HistoryFor(Character self, List<PartyLine> lines)
        {
            var hist = new List<ChatMessage>();
            foreach (var line in lines)
            {
                if (line.CharacterId == self.Id)
                    hist.Add(new ChatMessage { Role = "assistant", Content = line.Content });
                else if (line.CharacterId == null)
                    hist.Add(new ChatMessage { Role = "user", Content = line.Content });
                else
                    hist.Add(new ChatMessage { Role = "user", Content = line.Speaker + "：" + line.Content });
            }
            return hist;
        }
    }
}
