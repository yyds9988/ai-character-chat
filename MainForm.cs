using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Windows.Forms;

namespace AiCharacterChat
{
    public class MainForm : Form
    {
        private AppData _data;
        private Character _current;

        private ListBox _charList;
        private WebBrowser _chatView;
        private TextBox _input;
        private Button _sendBtn;
        private Label _status;
        private Label _title;
        private CheckBox _autoReadBox;

        public MainForm()
        {
            TryEnableIe11Emulation();
            _data = Store.Load();
            BuildUi();
            RefreshCharList();
            if (_data.Characters.Count > 0) SelectCharacter(_data.Characters[0]);
        }

        // Lets the WebBrowser control render modern CSS (bubbles, background-size).
        private static void TryEnableIe11Emulation()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION"))
                {
                    key.SetValue(Path.GetFileName(Application.ExecutablePath), 11001, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private void BuildUi()
        {
            Text = "AI 角色聊天";
            Width = 1120;
            Height = 740;
            MinimumSize = new Size(860, 540);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 10f);

            var top = new Panel { Dock = DockStyle.Top, Height = 46 };
            _title = new Label { Text = "AI 角色聊天", Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold), AutoSize = true, Location = new Point(12, 10) };
            var partyBtn = new Button { Text = "🎉 语音派对", Width = 110, Height = 30, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            partyBtn.Location = new Point(Width - 240, 8);
            partyBtn.Click += (s, e) => { using (var f = new PartyForm(_data)) f.ShowDialog(this); };
            var settingsBtn = new Button { Text = "接口设置", Width = 96, Height = 30, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            settingsBtn.Location = new Point(Width - 120, 8);
            settingsBtn.Click += (s, e) => EditSettings();
            top.Controls.Add(_title);
            top.Controls.Add(partyBtn);
            top.Controls.Add(settingsBtn);
            Controls.Add(top);

            var left = new Panel { Dock = DockStyle.Left, Width = 216 };
            var charLabel = new Label { Text = "我的角色", Dock = DockStyle.Top, Height = 24, Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold) };
            _charList = new ListBox { Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 11f) };
            _charList.SelectedIndexChanged += (s, e) =>
            {
                if (_charList.SelectedItem is Character c && c != _current) SelectCharacter(c);
            };
            var charBtns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 112 };
            var addBtn = new Button { Text = "＋ 新建角色", Width = 96, Height = 32 };
            addBtn.Click += (s, e) => AddCharacter();
            var editBtn = new Button { Text = "编辑角色", Width = 96, Height = 32 };
            editBtn.Click += (s, e) => { if (_current != null) EditCharacter(_current); };
            var importBtn = new Button { Text = "导入角色", Width = 96, Height = 32 };
            importBtn.Click += (s, e) => ImportCharacter();
            var exportCharBtn = new Button { Text = "导出角色", Width = 96, Height = 32 };
            exportCharBtn.Click += (s, e) => ExportCharacter();
            var delBtn = new Button { Text = "删除角色", Width = 96, Height = 32 };
            delBtn.Click += (s, e) => DeleteCharacter();
            var clearBtn = new Button { Text = "清空聊天", Width = 96, Height = 32 };
            clearBtn.Click += (s, e) => ClearChat();
            charBtns.Controls.AddRange(new Control[] { addBtn, editBtn, importBtn, exportCharBtn, delBtn, clearBtn });
            left.Controls.Add(_charList);
            left.Controls.Add(charBtns);
            left.Controls.Add(charLabel);
            Controls.Add(left);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 150 };
            _status = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Color.Gray, Text = "就绪" };
            var voiceRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34 };
            _autoReadBox = new CheckBox { Text = "自动朗读回复", AutoSize = true, Checked = _data.Settings.AutoRead, Margin = new Padding(4, 6, 8, 0) };
            _autoReadBox.CheckedChanged += (s, e) => { _data.Settings.AutoRead = _autoReadBox.Checked; Store.Save(_data); };
            var readBtn = new Button { Text = "🔊 朗读上一条", Width = 118, Height = 28 };
            readBtn.Click += async (s, e) => await ReadLastAsync();
            var stopBtn = new Button { Text = "⏹ 停止朗读", Width = 104, Height = 28 };
            stopBtn.Click += (s, e) => Voice.Stop();
            voiceRow.Controls.AddRange(new Control[] { _autoReadBox, readBtn, stopBtn });
            var inputRow = new Panel { Dock = DockStyle.Fill };
            _input = new TextBox { Multiline = true, Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 11f), ScrollBars = ScrollBars.Vertical };
            _input.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    SendCurrent();
                }
            };
            _sendBtn = new Button { Text = "发送\n(Enter)", Dock = DockStyle.Right, Width = 92, Font = new Font("Microsoft YaHei UI", 11f) };
            _sendBtn.Click += (s, e) => SendCurrent();
            var exportBtn = new Button { Text = "导出聊天", Dock = DockStyle.Right, Width = 76 };
            exportBtn.Click += (s, e) => ExportChat();
            inputRow.Controls.Add(_input);
            inputRow.Controls.Add(_sendBtn);
            inputRow.Controls.Add(exportBtn);
            bottom.Controls.Add(inputRow);
            bottom.Controls.Add(voiceRow);
            bottom.Controls.Add(_status);
            Controls.Add(bottom);

            _chatView = new WebBrowser { Dock = DockStyle.Fill, AllowNavigation = false, ScriptErrorsSuppressed = true };
            Controls.Add(_chatView);
            _chatView.BringToFront();
        }

        private void RefreshCharList()
        {
            _charList.Items.Clear();
            foreach (var c in _data.Characters) _charList.Items.Add(c);
            _charList.DisplayMember = "Name";
        }

        private void SelectCharacter(Character c)
        {
            _current = c;
            _title.Text = "正在和「" + c.Name + "」聊天";
            _charList.SelectedItem = c;
            RenderChat();
        }

        private List<ChatMessage> History()
        {
            if (_current == null) return new List<ChatMessage>();
            if (!_data.Chats.TryGetValue(_current.Id, out var list))
            {
                list = new List<ChatMessage>();
                _data.Chats[_current.Id] = list;
            }
            return list;
        }

        private void RenderChat()
        {
            if (_current == null) { _chatView.DocumentText = "<html><body></body></html>"; return; }
            var sb = new StringBuilder();
            sb.Append("<html><head><meta charset='utf-8'><style>");
            sb.Append("body{font-family:'Microsoft YaHei UI',sans-serif;margin:0;padding:14px;background-color:#f2f4f7;");
            string bg = Store.BackgroundPath(_current);
            if (bg.Length > 0)
                sb.Append("background-image:url('file:///" + bg.Replace("\\", "/") + "');background-size:cover;background-position:center;background-attachment:fixed;");
            sb.Append("}");
            sb.Append(".row{margin:8px 0;clear:both;}");
            sb.Append(".name{font-size:12px;color:#555;margin-bottom:2px;}");
            sb.Append(".bubble{display:inline-block;max-width:75%;padding:9px 12px;border-radius:12px;background:rgba(255,255,255,0.92);color:#111;line-height:1.55;word-wrap:break-word;}");
            sb.Append(".me{text-align:right;}");
            sb.Append(".me .bubble{background:rgba(0,120,215,0.92);color:#fff;}");
            sb.Append("</style></head><body>");
            foreach (var m in History())
            {
                bool me = m.Role == "user";
                sb.Append("<div class='row").Append(me ? " me" : "").Append("'>");
                sb.Append("<div class='name'>").Append(HttpUtility.HtmlEncode(me ? "我" : _current.Name)).Append("</div>");
                sb.Append("<div class='bubble'>").Append(HttpUtility.HtmlEncode(m.Content).Replace("\n", "<br>")).Append("</div>");
                sb.Append("</div>");
            }
            sb.Append("<script>window.scrollTo(0,document.body.scrollHeight);</script>");
            sb.Append("</body></html>");
            _chatView.DocumentText = sb.ToString();
        }

        private async void SendCurrent()
        {
            if (_current == null) { MessageBox.Show("先选一个角色。"); return; }
            string text = _input.Text.Trim();
            if (text.Length == 0) return;
            _input.Clear();
            var history = History();
            history.Add(new ChatMessage { Role = "user", Content = text });
            Store.Save(_data);
            RenderChat();

            _sendBtn.Enabled = false;
            _status.Text = _current.Name + " 正在输入…";
            string reply = null;
            try
            {
                reply = (await ChatClient.SendAsync(_data.Settings, _current, history)).Trim();
                history.Add(new ChatMessage { Role = "assistant", Content = reply });
                _status.Text = "就绪";
            }
            catch (Exception ex)
            {
                history.Add(new ChatMessage { Role = "assistant", Content = "（出错了：" + ex.Message + "）" });
                _status.Text = "发送失败：" + ex.Message;
            }
            finally
            {
                Store.Save(_data);
                RenderChat();
                _sendBtn.Enabled = true;
                _input.Focus();
            }
            if (reply != null && _data.Settings.AutoRead)
            {
                try { await Voice.SpeakAsync(_data.Settings, reply, _current); }
                catch (Exception ex) { _status.Text = "朗读失败：" + ex.Message; }
            }
        }

        private async Task ReadLastAsync()
        {
            if (_current == null) return;
            var last = History().LastOrDefault(m => m.Role == "assistant");
            if (last == null) { MessageBox.Show("还没有可朗读的回复。"); return; }
            try { await Voice.SpeakAsync(_data.Settings, last.Content, _current); }
            catch (Exception ex) { MessageBox.Show("朗读失败：" + ex.Message); }
        }

        private void AddCharacter()
        {
            var c = new Character { Name = "新角色", Persona = "", Greeting = "" };
            using (var f = new CharacterForm(c))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    _data.Characters.Add(c);
                    ApplyPendingBackground(c, f);
                    if (!string.IsNullOrWhiteSpace(c.Greeting))
                        _data.Chats[c.Id] = new List<ChatMessage> { new ChatMessage { Role = "assistant", Content = c.Greeting } };
                    Store.Save(_data);
                    RefreshCharList();
                    SelectCharacter(c);
                }
            }
        }

        private void EditCharacter(Character c)
        {
            using (var f = new CharacterForm(c))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    ApplyPendingBackground(c, f);
                    Store.Save(_data);
                    RefreshCharList();
                    SelectCharacter(c);
                }
            }
        }

        private void ApplyPendingBackground(Character c, CharacterForm f)
        {
            if (!string.IsNullOrWhiteSpace(f.PendingBackgroundPath))
                c.BackgroundFile = Store.SaveBackground(c.Id, f.PendingBackgroundPath);
            else if (f.BackgroundCleared)
                c.BackgroundFile = "";
        }

        private void ImportCharacter()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "角色文件|*.json;*.txt;*.md;*.png|JSON|*.json|文本|*.txt;*.md|角色卡 PNG|*.png|所有文件|*.*";
                dlg.Title = "导入角色人格";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var c = CharacterCard.Import(dlg.FileName);
                    // If a PNG card was imported, also use the PNG itself as the chat background.
                    _data.Characters.Add(c);
                    if (Path.GetExtension(dlg.FileName).Equals(".png", StringComparison.OrdinalIgnoreCase))
                        c.BackgroundFile = Store.SaveBackground(c.Id, dlg.FileName);
                    if (!string.IsNullOrWhiteSpace(c.Greeting))
                        _data.Chats[c.Id] = new List<ChatMessage> { new ChatMessage { Role = "assistant", Content = c.Greeting } };
                    Store.Save(_data);
                    RefreshCharList();
                    SelectCharacter(c);
                    _status.Text = "已导入角色「" + c.Name + "」";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导入失败：" + ex.Message);
                }
            }
        }

        private void ExportCharacter()
        {
            if (_current == null) return;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "JSON|*.json";
                dlg.FileName = _current.Name + ".json";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, CharacterCard.ExportJson(_current), Encoding.UTF8);
                _status.Text = "角色已导出到 " + dlg.FileName;
            }
        }

        private void DeleteCharacter()
        {
            if (_current == null) return;
            if (MessageBox.Show("确定删除角色「" + _current.Name + "」和它的全部聊天记录？", "删除角色",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            _data.Chats.Remove(_current.Id);
            _data.Characters.Remove(_current);
            _current = null;
            Store.Save(_data);
            RefreshCharList();
            if (_data.Characters.Count > 0) SelectCharacter(_data.Characters[0]);
            else { _chatView.DocumentText = "<html><body></body></html>"; _title.Text = "AI 角色聊天"; }
        }

        private void ClearChat()
        {
            if (_current == null) return;
            if (MessageBox.Show("清空和「" + _current.Name + "」的聊天记录？", "清空聊天",
                    MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            _data.Chats[_current.Id] = new List<ChatMessage>();
            Store.Save(_data);
            RenderChat();
        }

        private void ExportChat()
        {
            if (_current == null) return;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "文本文件|*.txt";
                dlg.FileName = _current.Name + "-聊天记录.txt";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var sb = new StringBuilder();
                foreach (var m in History())
                    sb.AppendLine((m.Role == "user" ? "我" : _current.Name) + "（" + m.Time.ToString("yyyy-MM-dd HH:mm") + "）：\n" + m.Content + "\n");
                File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                _status.Text = "已导出到 " + dlg.FileName;
            }
        }

        private void EditSettings()
        {
            using (var f = new SettingsForm(_data.Settings))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    _autoReadBox.Checked = _data.Settings.AutoRead;
                    Store.Save(_data);
                }
            }
        }
    }

    public class CharacterForm : Form
    {
        private Character _c;
        private TextBox _name, _persona, _greeting, _model, _voice;
        private NumericUpDown _temp, _rate;
        private Label _bgLabel;

        public string PendingBackgroundPath = "";
        public bool BackgroundCleared = false;

        public CharacterForm(Character c)
        {
            _c = c;
            Text = "角色设置";
            Width = 540; Height = 600;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _name = new TextBox { Text = c.Name, Dock = DockStyle.Fill };
            _persona = new TextBox { Text = c.Persona, Multiline = true, Height = 130, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
            _greeting = new TextBox { Text = c.Greeting, Multiline = true, Height = 60, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
            _temp = new NumericUpDown { Minimum = 0, Maximum = 2, DecimalPlaces = 1, Increment = 0.1M, Value = (decimal)c.Temperature, Width = 90 };
            _model = new TextBox { Text = c.ModelOverride, Dock = DockStyle.Fill };
            _voice = new TextBox { Text = c.VoiceName, Dock = DockStyle.Fill };
            _rate = new NumericUpDown { Minimum = -10, Maximum = 10, Value = Math.Max(-10, Math.Min(10, c.VoiceRate)), Width = 90 };

            var bgRow = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 34 };
            var bgBtn = new Button { Text = "选择背景图", Width = 104, Height = 28 };
            var bgClear = new Button { Text = "清除", Width = 60, Height = 28 };
            _bgLabel = new Label { Text = string.IsNullOrEmpty(c.BackgroundFile) ? "（未设置）" : c.BackgroundFile, AutoSize = true, Margin = new Padding(6, 6, 0, 0), ForeColor = Color.Gray };
            bgBtn.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Filter = "图片|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp";
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        PendingBackgroundPath = dlg.FileName;
                        BackgroundCleared = false;
                        _bgLabel.Text = Path.GetFileName(dlg.FileName);
                    }
                }
            };
            bgClear.Click += (s, e) => { PendingBackgroundPath = ""; BackgroundCleared = true; _bgLabel.Text = "（未设置）"; };
            bgRow.Controls.AddRange(new Control[] { bgBtn, bgClear, _bgLabel });

            layout.Controls.Add(new Label { Text = "名字", Anchor = AnchorStyles.Left }, 0, 0);
            layout.Controls.Add(_name, 1, 0);
            layout.Controls.Add(new Label { Text = "人设", Anchor = AnchorStyles.Top }, 0, 1);
            layout.Controls.Add(_persona, 1, 1);
            layout.Controls.Add(new Label { Text = "开场白", Anchor = AnchorStyles.Top }, 0, 2);
            layout.Controls.Add(_greeting, 1, 2);
            layout.Controls.Add(new Label { Text = "背景图", Anchor = AnchorStyles.Left }, 0, 3);
            layout.Controls.Add(bgRow, 1, 3);
            layout.Controls.Add(new Label { Text = "音色名", Anchor = AnchorStyles.Left }, 0, 4);
            layout.Controls.Add(_voice, 1, 4);
            layout.Controls.Add(new Label { Text = "语速", Anchor = AnchorStyles.Left }, 0, 5);
            layout.Controls.Add(_rate, 1, 5);
            layout.Controls.Add(new Label { Text = "温度", Anchor = AnchorStyles.Left }, 0, 6);
            layout.Controls.Add(_temp, 1, 6);
            layout.Controls.Add(new Label { Text = "专用模型", Anchor = AnchorStyles.Left }, 0, 7);
            layout.Controls.Add(_model, 1, 7);

            var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft };
            var ok = new Button { Text = "保存", Width = 90, Height = 32, DialogResult = DialogResult.OK };
            ok.Click += (s, e) =>
            {
                if (_name.Text.Trim().Length == 0) { MessageBox.Show("名字不能为空。"); DialogResult = DialogResult.None; return; }
                _c.Name = _name.Text.Trim();
                _c.Persona = _persona.Text.Trim();
                _c.Greeting = _greeting.Text.Trim();
                _c.Temperature = (double)_temp.Value;
                _c.ModelOverride = _model.Text.Trim();
                _c.VoiceName = _voice.Text.Trim();
                _c.VoiceRate = (int)_rate.Value;
            };
            var cancel = new Button { Text = "取消", Width = 90, Height = 32, DialogResult = DialogResult.Cancel };
            btns.Controls.Add(ok); btns.Controls.Add(cancel);

            var hint = new Label
            {
                Text = "音色名是语音接口（api 模式）里这个角色用的 voice，留空用设置里的默认音色；语速只对系统语音有效。",
                ForeColor = Color.Gray, Dock = DockStyle.Bottom, Height = 28
            };
            Controls.Add(layout);
            Controls.Add(hint);
            Controls.Add(btns);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    public class SettingsForm : Form
    {
        public SettingsForm(AppSettings settings)
        {
            Text = "接口设置";
            Width = 580; Height = 480;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var baseUrl = new TextBox { Text = settings.BaseUrl, Dock = DockStyle.Fill };
            var apiKey = new TextBox { Text = settings.ApiKey, Dock = DockStyle.Fill, UseSystemPasswordChar = true };
            var model = new TextBox { Text = settings.Model, Dock = DockStyle.Fill };

            var voiceMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            voiceMode.Items.AddRange(new object[] { "系统语音（免 key）", "自定义 TTS 接口" });
            voiceMode.SelectedIndex = settings.VoiceMode == "api" ? 1 : 0;
            var ttsUrl = new TextBox { Text = settings.TtsBaseUrl, Dock = DockStyle.Fill };
            var ttsKey = new TextBox { Text = settings.TtsApiKey, Dock = DockStyle.Fill, UseSystemPasswordChar = true };
            var ttsModel = new TextBox { Text = settings.TtsModel, Dock = DockStyle.Fill };
            var ttsVoice = new TextBox { Text = settings.TtsVoice, Dock = DockStyle.Fill };
            var autoRead = new CheckBox { Text = "收到回复后自动朗读", AutoSize = true, Checked = settings.AutoRead };

            int r = 0;
            layout.Controls.Add(new Label { Text = "聊天接口地址", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(baseUrl, 1, r++);
            layout.Controls.Add(new Label { Text = "API Key", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(apiKey, 1, r++);
            layout.Controls.Add(new Label { Text = "默认模型", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(model, 1, r++);
            layout.Controls.Add(new Label { Text = "语音方式", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(voiceMode, 1, r++);
            layout.Controls.Add(new Label { Text = "TTS 接口地址", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(ttsUrl, 1, r++);
            layout.Controls.Add(new Label { Text = "TTS Key", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(ttsKey, 1, r++);
            layout.Controls.Add(new Label { Text = "TTS 模型", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(ttsModel, 1, r++);
            layout.Controls.Add(new Label { Text = "默认音色", Anchor = AnchorStyles.Left }, 0, r); layout.Controls.Add(ttsVoice, 1, r++);
            layout.Controls.Add(autoRead, 1, r++);
            var hint = new Label
            {
                Text = "聊天和 TTS 都是 OpenAI 兼容格式。TTS 接口走 /audio/speech；用系统语音则不用填 TTS 那几项。\nKey 只保存在本机 %AppData% 里，不上传别处。",
                ForeColor = Color.Gray, Dock = DockStyle.Fill
            };
            layout.Controls.Add(hint, 1, r);

            var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft };
            var ok = new Button { Text = "保存", Width = 90, Height = 32, DialogResult = DialogResult.OK };
            ok.Click += (s, e) =>
            {
                settings.BaseUrl = baseUrl.Text.Trim();
                settings.ApiKey = apiKey.Text.Trim();
                settings.Model = model.Text.Trim();
                settings.VoiceMode = voiceMode.SelectedIndex == 1 ? "api" : "system";
                settings.TtsBaseUrl = ttsUrl.Text.Trim();
                settings.TtsApiKey = ttsKey.Text.Trim();
                settings.TtsModel = ttsModel.Text.Trim();
                settings.TtsVoice = ttsVoice.Text.Trim();
                settings.AutoRead = autoRead.Checked;
            };
            var cancel = new Button { Text = "取消", Width = 90, Height = 32, DialogResult = DialogResult.Cancel };
            btns.Controls.Add(ok); btns.Controls.Add(cancel);
            Controls.Add(layout);
            Controls.Add(btns);
            AcceptButton = ok; CancelButton = cancel;
        }
    }
}
