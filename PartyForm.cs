using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AiCharacterChat
{
    // Multi-character voice party: several characters take turns replying to the
    // user and to each other in one shared room, each reply read aloud with the
    // character's own voice settings before the next character speaks.
    public class PartyForm : Form
    {
        private AppData _data;
        private CheckedListBox _pick;
        private RichTextBox _log;
        private TextBox _input;
        private NumericUpDown _rounds;
        private CheckBox _voiceBox;
        private Button _goBtn, _stopBtn;
        private Label _status;
        private List<PartyLine> _lines = new List<PartyLine>();
        private volatile bool _stop;

        public PartyForm(AppData data)
        {
            _data = data;
            Text = "多角色语音派对";
            Width = 900; Height = 680;
            MinimumSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 10f);

            var top = new Panel { Dock = DockStyle.Top, Height = 168, Padding = new Padding(10) };
            var label = new Label { Text = "勾选参加派对的角色（至少 2 个）：", Dock = DockStyle.Top, Height = 22 };
            _pick = new CheckedListBox { Dock = DockStyle.Top, Height = 92, Font = new Font("Microsoft YaHei UI", 11f) };
            foreach (var c in _data.Characters) _pick.Items.Add(c, true);
            _pick.DisplayMember = "Name";
            var opts = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36 };
            opts.Controls.Add(new Label { Text = "自动续聊轮数", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
            _rounds = new NumericUpDown { Minimum = 1, Maximum = 5, Value = 2, Width = 52 };
            opts.Controls.Add(_rounds);
            _voiceBox = new CheckBox { Text = "派对朗读（每个角色用自己的音色）", AutoSize = true, Checked = true, Margin = new Padding(14, 6, 0, 0) };
            opts.Controls.Add(_voiceBox);
            var exportBtn = new Button { Text = "导出派对记录", Width = 110, Height = 28 };
            exportBtn.Click += (s, e) => ExportLog();
            opts.Controls.Add(exportBtn);
            top.Controls.Add(opts);
            top.Controls.Add(_pick);
            top.Controls.Add(label);
            Controls.Add(top);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 104 };
            _status = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Color.Gray, Text = "在下面说一句话，点「发言」——角色们会轮流接话。" };
            var row = new Panel { Dock = DockStyle.Fill };
            _input = new TextBox { Multiline = true, Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 11f) };
            _input.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; RunParty(); }
            };
            _goBtn = new Button { Text = "发言", Dock = DockStyle.Right, Width = 84, Font = new Font("Microsoft YaHei UI", 11f) };
            _goBtn.Click += (s, e) => RunParty();
            _stopBtn = new Button { Text = "停止派对", Dock = DockStyle.Right, Width = 84, Enabled = false };
            _stopBtn.Click += (s, e) => { _stop = true; Voice.Stop(); _status.Text = "正在停止…"; };
            row.Controls.Add(_input);
            row.Controls.Add(_goBtn);
            row.Controls.Add(_stopBtn);
            bottom.Controls.Add(row);
            bottom.Controls.Add(_status);
            Controls.Add(bottom);

            _log = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, Font = new Font("Microsoft YaHei UI", 11f), BackColor = Color.White };
            Controls.Add(_log);
            _log.BringToFront();
        }

        private List<Character> Selected()
        {
            var list = new List<Character>();
            foreach (var item in _pick.CheckedItems) list.Add((Character)item);
            return list;
        }

        private async void RunParty()
        {
            var chars = Selected();
            if (chars.Count < 2) { MessageBox.Show("至少勾选 2 个角色才能开派对。"); return; }
            string text = _input.Text.Trim();
            if (text.Length == 0 && _lines.Count == 0) { MessageBox.Show("先说一句话开场吧。"); return; }
            if (text.Length > 0)
            {
                _input.Clear();
                AddLine(null, "我", text);
            }
            _stop = false;
            _goBtn.Enabled = false;
            _stopBtn.Enabled = true;
            try
            {
                int rounds = (int)_rounds.Value;
                for (int round = 0; round < rounds && !_stop; round++)
                {
                    foreach (var c in chars)
                    {
                        if (_stop) break;
                        _status.Text = c.Name + " 正在想…";
                        var temp = new Character
                        {
                            Name = c.Name,
                            Persona = PartyLogic.PartyPersona(c, chars),
                            Temperature = c.Temperature,
                            ModelOverride = c.ModelOverride
                        };
                        string reply;
                        try
                        {
                            reply = (await ChatClient.SendAsync(_data.Settings, temp, PartyLogic.HistoryFor(c, _lines))).Trim();
                        }
                        catch (Exception ex)
                        {
                            AddLine(c.Id, c.Name, "（出错了：" + ex.Message + "）");
                            _stop = true;
                            break;
                        }
                        if (_stop) break;
                        AddLine(c.Id, c.Name, reply);
                        if (_voiceBox.Checked)
                        {
                            _status.Text = c.Name + " 正在说话…";
                            try { await Voice.SpeakAsync(_data.Settings, reply, c, _data.Settings.VoiceMode == "api"); }
                            catch (Exception ex) { _status.Text = "朗读失败：" + ex.Message; }
                        }
                    }
                }
                if (!_stop) _status.Text = "这一轮派对结束，可以继续发言或改轮数再开。";
                else _status.Text = "派对已停止。";
            }
            finally
            {
                _goBtn.Enabled = true;
                _stopBtn.Enabled = false;
            }
        }

        private void AddLine(string charId, string speaker, string content)
        {
            _lines.Add(new PartyLine { CharacterId = charId, Speaker = speaker, Content = content });
            _log.SelectionStart = _log.TextLength;
            _log.SelectionColor = charId == null ? Color.FromArgb(0, 120, 215) : Color.FromArgb(16, 140, 60);
            _log.SelectionFont = new Font(_log.Font, FontStyle.Bold);
            _log.AppendText(speaker + "\n");
            _log.SelectionColor = Color.Black;
            _log.SelectionFont = _log.Font;
            _log.AppendText(content + "\n\n");
            _log.ScrollToCaret();
        }

        private void ExportLog()
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "文本文件|*.txt";
                dlg.FileName = "语音派对记录.txt";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var sb = new StringBuilder();
                foreach (var l in _lines) sb.AppendLine(l.Speaker + "：\n" + l.Content + "\n");
                File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                _status.Text = "已导出到 " + dlg.FileName;
            }
        }
    }
}
