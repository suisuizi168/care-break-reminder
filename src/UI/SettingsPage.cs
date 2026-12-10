using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Timer urlTimer = new Timer { Interval = 450 };
        private readonly LocalWindowLauncher windowLauncher = new LocalWindowLauncher();
        private readonly CheckBox notifyLocal = new CheckBox { Text = "同步通知本地", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly RadioButton balloonRule = new MethodChoice { Text = "弹窗通知", AutoSize = true };
        private readonly RadioButton programRule = new MethodChoice { Text = "本地程序", AutoSize = true };
        private readonly RadioButton browserRule = new MethodChoice { Text = "浏览器", AutoSize = true };
        private readonly TextBox programPath = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly TextBox browserUrl = new TextBox { AccessibleName = "访问网址", Anchor = AnchorStyles.Left | AnchorStyles.Right };
        private readonly ComboBox displays = new ComboBox(), windowMode = new ComboBox();
        private readonly NumericUpDown silenceMinutes = new NumericUpDown { Minimum = 0, Maximum = 30, Width = 55,
            TextAlign = HorizontalAlignment.Center, AccessibleName = "被提醒后静默（分钟）" };
        private readonly ToolTip optionTip = new ToolTip();
        private readonly Button previewRule = new SageButton();
        private TableLayoutPanel programFields, method;
        private Surface methodCard;
        private bool loadingRule;
        private void BuildSettings()
        {
            var page = Page("  规则  ", 1);
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Row(page,80); FillRow(page);
            var preferences=Grid(1); preferences.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(preferences,27);FillRow(preferences);
            preferences.Controls.Add(LabelOf("提醒行为",11,true),0,0);
            notifyLocal.Checked=profile.Data.NotifyLocal;
            var silenceLabel=FieldLabel("被提醒后静默"); silenceLabel.Margin=new Padding(20,0,3,0);
            var help=new HelpIcon { Anchor=AnchorStyles.Left };
            optionTip.SetToolTip(notifyLocal, "主动发送组提醒时，也按本机规则提醒自己。");
            optionTip.SetToolTip(balloonRule, "在 Windows 右下角显示弹窗提醒。");
            optionTip.SetToolTip(programRule, "收到提醒时打开指定程序，放松一下。");
            optionTip.SetToolTip(browserRule, "收到提醒时用默认浏览器打开指定网址，休息一下。");
            optionTip.SetToolTip(help, "静默期间只记录，不提醒。设为 0 可关闭。");
            preferences.Controls.Add(Bar(notifyLocal,silenceLabel,silenceMinutes,FieldLabel("分钟"),help),0,1);
            page.Controls.Add(Card(preferences,new Padding(14,6,12,6),new Padding(0,0,0,8)),0,0);
            method=Grid(1);method.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(method,28); Row(method,42); FillRow(method); Row(method,44);
            method.Controls.Add(LabelOf("通知方式",11,true),0,0);
            var options=Bar(balloonRule,programRule,browserRule);
            foreach(Control option in options.Controls)option.Margin=new Padding(3,4,5,2);
            method.Controls.Add(options,0,1);
            methodCard=Card(method,new Padding(14,7,14,7),Padding.Empty);
            methodCard.Dock=DockStyle.Top;
            page.Controls.Add(methodCard,0,1);

            programFields = Grid(2);
            programFields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            programFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) Row(programFields, 32);
            FillRow(programFields);
            programFields.Controls.Add(FieldLabel("本地程序"), 0, 0);
            var file = Grid(2);
            file.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            file.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            programPath.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            programPath.Dock = DockStyle.None; programPath.AccessibleName = "本地程序路径";
            file.Controls.Add(programPath, 0, 0);
            file.Controls.Add(ActionButton("浏览…", BrowseProgram), 1, 0);
            programFields.Controls.Add(file, 1, 0);
            programFields.Controls.Add(FieldLabel("访问网址"), 0, 1);
            programFields.Controls.Add(browserUrl, 1, 1);
            programFields.Controls.Add(FieldLabel("打开屏幕"), 0, 2);
            programFields.Controls.Add(FieldLabel("窗口方式"), 0, 3);
            foreach (var box in new[] { displays, windowMode })
            {
                box.DropDownStyle = ComboBoxStyle.DropDownList;
                box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            }
            displays.AccessibleName = "打开屏幕"; windowMode.AccessibleName = "窗口方式";
            windowMode.Items.AddRange(new object[] { "普通窗口", "最大化" });
            programFields.Controls.Add(displays, 1, 2); programFields.Controls.Add(windowMode, 1, 3);
            method.Controls.Add(programFields, 0, 2);

            var actions = Bar(ActionButton("本机测试", PreviewReceiveRule, false, previewRule));
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.Padding=new Padding(0,5,0,0);
            method.Controls.Add(actions,0,3);

            notifyLocal.CheckedChanged += delegate {
                if (!loadingRule) ApplyRule(profile.Data.DefaultReceiveRule);
            };
            silenceMinutes.ValueChanged += delegate { ApplySilence((int)silenceMinutes.Value); };
            silenceMinutes.TextChanged += delegate {
                int minutes;
                if (int.TryParse(silenceMinutes.Text, out minutes) && minutes >= 0 && minutes <= 30)
                    ApplySilence(minutes);
            };
            foreach (var option in new[] { balloonRule, programRule, browserRule })
                option.CheckedChanged += delegate {
                    if (loadingRule || !option.Checked) return;
                    FinishUrlEdit(true);
                    var rule = profile.Data.DefaultReceiveRule.Copy();
                    rule.LaunchProgram = option == programRule;
                    rule.LaunchBrowser = option == browserRule;
                    if (rule.LaunchProgram && !File.Exists(rule.ProgramPath))
                    {
                        rule.ProgramPath = PickProgram();
                        if (rule.ProgramPath == null) { LoadRuleEditor(); return; }
                    }
                    ApplyRule(rule);
                    LoadRuleEditor();
                };
            urlTimer.Tick += delegate { FinishUrlEdit(false); };
            browserUrl.TextChanged += delegate {
                if (loadingRule) return;
                urlTimer.Stop(); urlTimer.Start();
            };
            browserUrl.Leave += delegate { FinishUrlEdit(true); };
            browserUrl.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; FinishUrlEdit(true); }
            };
            tabs.Deselecting += delegate(object sender, TabControlCancelEventArgs e) {
                if (e.TabPage != null && e.TabPage.Contains(page)) FinishUrlEdit(true);
            };
            FormClosing += delegate { FinishUrlEdit(true); };
            displays.DropDown += delegate { FillDisplays(profile.Data.DefaultReceiveRule); };
            displays.SelectedIndexChanged += delegate {
                var display = displays.SelectedItem as NotificationDisplay;
                if (loadingRule || display == null) return;
                var rule = profile.Data.DefaultReceiveRule.Copy();
                rule.DisplayId = display.Id; rule.DisplayLabel = display.Label;
                ApplyRule(rule);
            };
            windowMode.SelectedIndexChanged += delegate {
                if (loadingRule) return;
                var rule = profile.Data.DefaultReceiveRule.Copy();
                rule.Maximize = windowMode.SelectedIndex == 1;
                ApplyRule(rule);
            };
            LoadRuleEditor();
        }

        private bool SaveCloseAction(WindowCloseAction action)
        {
            var previous = profile.Data.CloseAction;
            profile.Data.CloseAction = action;
            try { profile.Save(); }
            catch (Exception ex)
            {
                profile.Data.CloseAction = previous;
                status.Text = "关闭偏好保存失败 · " + ex.Message;
                return false;
            }
            return true;
        }

        private Label FieldLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 0, 10, 0) };
        }

        private void LoadRuleEditor()
        {
            loadingRule = true;
            try
            {
                var rule = profile.Data.DefaultReceiveRule;
                notifyLocal.Checked = profile.Data.NotifyLocal;
                silenceMinutes.Value = rule.SilenceMinutes;
                balloonRule.Checked = !rule.OpensWindow;
                programRule.Checked = rule.LaunchProgram && !rule.LaunchBrowser;
                browserRule.Checked = rule.LaunchBrowser;
                programFields.Visible = rule.OpensWindow;
                int extra = rule.OpensWindow ? (int)(programFields.RowStyles[2].Height * 3) : 0;
                methodCard.Height = methodCard.Padding.Vertical + (int)(method.RowStyles[0].Height +
                    method.RowStyles[1].Height + method.RowStyles[3].Height) + extra + 4;
                foreach (Control field in programFields.Controls)
                {
                    int row = programFields.GetRow(field);
                    if (row < 2) field.Visible = row == (rule.LaunchBrowser ? 1 : 0);
                }
                float fieldHeight = programFields.RowStyles[2].Height;
                programFields.RowStyles[0].Height = rule.LaunchBrowser ? 0 : fieldHeight;
                programFields.RowStyles[1].Height = rule.LaunchBrowser ? fieldHeight : 0;
                browserUrl.Text = rule.BrowserUrl ?? "";
                windowMode.Enabled = !rule.LaunchBrowser;
                programPath.Text = rule.ProgramPath ?? "";
                FillDisplays(rule);
                windowMode.SelectedIndex = rule.LaunchBrowser || rule.Maximize ? 1 : 0;
            }
            finally { loadingRule = false; }
        }

        private void FillDisplays(ReceiveRule rule)
        {
            bool previous = loadingRule; loadingRule = true;
            try
            {
                displays.Items.Clear();
                displays.Items.Add(new NotificationDisplay { Label = "主屏幕（随系统）" });
                displays.Items.AddRange(NotificationDisplay.Connected());
                var match = displays.Items.Cast<NotificationDisplay>().FirstOrDefault(d =>
                    string.Equals(d.Id ?? "", rule.DisplayId ?? "", StringComparison.OrdinalIgnoreCase));
                if (match == null)
                {
                    match = new NotificationDisplay { Id = rule.DisplayId, Label = rule.DisplayLabel ?? rule.DisplayId };
                    displays.Items.Add(match);
                }
                displays.SelectedItem = match;
            }
            finally { loadingRule = previous; }
        }

        private string PickProgram()
        {
            using (var picker = new OpenFileDialog { Title = "选择本地程序", Filter = "Windows 程序 (*.exe)|*.exe",
                Multiselect = false, CheckFileExists = true, RestoreDirectory = true })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return null;
                try { return LocalWindowLauncher.LocalExecutable(picker.FileName); }
                catch (Exception ex) { status.Text = ex.Message; return null; }
            }
        }

        private void BrowseProgram()
        {
            var path = PickProgram();
            if (path == null) return;
            var rule = profile.Data.DefaultReceiveRule.Copy();
            rule.ProgramPath = path;
            ApplyRule(rule);
            LoadRuleEditor();
        }

        private void ApplySilence(int minutes)
        {
            if (loadingRule || minutes == profile.Data.DefaultReceiveRule.SilenceMinutes) return;
            var rule = profile.Data.DefaultReceiveRule.Copy();
            rule.SilenceMinutes = minutes;
            ApplyRule(rule);
        }

        private void FinishUrlEdit(bool finished)
        {
            urlTimer.Stop();
            var previous = profile.Data.DefaultReceiveRule;
            if (loadingRule || !previous.LaunchBrowser || browserUrl.Text == (previous.BrowserUrl ?? "")) return;
            string url;
            try { url = LocalWindowLauncher.WebAddress(browserUrl.Text); }
            catch (FormatException ex)
            {
                if (finished)
                {
                    loadingRule = true;
                    try { browserUrl.Text = previous.BrowserUrl ?? ""; }
                    finally { loadingRule = false; }
                    status.Text = "已保留原网址。" + ex.Message;
                }
                return;
            }
            if (url == (previous.BrowserUrl ?? "")) return;
            var rule = previous.Copy();
            rule.BrowserUrl = url;
            ApplyRule(rule);
        }

        private void ApplyRule(ReceiveRule rule)
        {
            var data = profile.Data;
            var previous = data.DefaultReceiveRule;
            bool oldLocal = data.NotifyLocal;
            long oldAlert = data.LastAlertUtcTicks;
            data.DefaultReceiveRule = rule;
            data.NotifyLocal = notifyLocal.Checked;
            if (rule.SilenceMinutes == 0) data.LastAlertUtcTicks = 0;
            try { profile.Save(); }
            catch (Exception ex)
            {
                data.DefaultReceiveRule = previous;
                data.NotifyLocal = oldLocal;
                data.LastAlertUtcTicks = oldAlert;
                LoadRuleEditor();
                status.Text = "规则未能保存 · " + ex.Message;
            }
        }

        private async void PreviewReceiveRule()
        {
            FinishUrlEdit(true);
            var rule = profile.Data.DefaultReceiveRule.Copy();
            previewRule.Enabled = false;
            try
            {
                if (rule.OpensWindow) status.Text = await windowLauncher.Open(rule);
                else { ShowReminderBalloon("本机测试", CareMessages.Pick()); status.Text = "已请求显示测试通知。"; }
            }
            catch (Exception ex) { if (!IsDisposed) status.Text = "本机测试失败 · " + ex.Message; }
            finally { if (!IsDisposed) previewRule.Enabled = true; }
        }
    }
}
