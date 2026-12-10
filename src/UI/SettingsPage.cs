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
        private readonly ComboBox receiveMethod = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,
            AccessibleName="通知方式", Anchor=AnchorStyles.Left | AnchorStyles.Right };
        private readonly TextBox programPath = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly TextBox browserUrl = new TextBox { AccessibleName = "访问网址", Anchor = AnchorStyles.Left | AnchorStyles.Right };
        private readonly ComboBox displays = new ComboBox();
        private readonly NumericUpDown silenceMinutes = new NumericUpDown { Minimum = 0, Maximum = 30, Width = 55,
            TextAlign = HorizontalAlignment.Center, AccessibleName = "被提醒后静默（分钟）" };
        private readonly ToolTip optionTip = new ToolTip();
        private readonly Button previewRule = new TextAction();
        private TableLayoutPanel programFields;
        private bool loadingRule;
        private Control BuildBehavior()
        {
            var label = FieldLabel("被提醒后静默");
            label.Margin = new Padding(16,7,3,0);
            notifyLocal.Margin = new Padding(3,7,3,0);
            var minutesLabel = FieldLabel("分钟");
            minutesLabel.Margin = new Padding(2,7,0,0);
#if HOST
            optionTip.SetToolTip(label,"静默期间只记录，不提醒。设为 0 可关闭。");
#else
            optionTip.SetToolTip(label,"静默期间不提示。设为 0 可关闭。");
#endif
            optionTip.SetToolTip(notifyLocal, "发送组提醒时，也按本机规则提醒自己。");
            notifyLocal.Checked = profile.Data.NotifyLocal;
            silenceMinutes.Value = profile.Data.DefaultReceiveRule.SilenceMinutes;
            notifyLocal.CheckedChanged += delegate {
                if (!loadingRule) ApplyRule(profile.Data.DefaultReceiveRule);
            };
            silenceMinutes.ValueChanged += delegate { ApplySilence((int)silenceMinutes.Value); };
            silenceMinutes.TextChanged += delegate {
                int minutes;
                if (int.TryParse(silenceMinutes.Text, out minutes) && minutes >= 0 && minutes <= 30)
                    ApplySilence(minutes);
            };
#if HOST
            return Bar(notifyLocal,label,silenceMinutes,minutesLabel);
#else
            var rules=Grid(2);
            rules.Padding=new Padding(3,2,3,2);
            rules.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            rules.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            rules.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            rules.RowStyles.Add(new RowStyle(SizeType.Percent,50));

            notifyLocal.Margin=new Padding(0,0,5,0);
            notifyLocal.CheckAlign=ContentAlignment.MiddleRight;
            rules.Controls.Add(notifyLocal,0,0);
            deliveryReceipt.Dock=DockStyle.Fill;
            deliveryReceipt.TextAlign=ContentAlignment.MiddleRight;
            deliveryReceipt.ForeColor=Sage.Muted;
            rules.Controls.Add(deliveryReceipt,1,0);

            var silence=Grid(3);
            FillRow(silence);
            silence.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            silence.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            silence.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            label.Margin=new Padding(0,0,6,0);
            silenceMinutes.Anchor=AnchorStyles.Left;
            silenceMinutes.Margin=new Padding(0,0,5,0);
            minutesLabel.Margin=Padding.Empty;
            silence.Controls.Add(label,0,0);
            silence.Controls.Add(silenceMinutes,1,0);
            silence.Controls.Add(minutesLabel,2,0);
            rules.Controls.Add(silence,0,1);
            rules.SetColumnSpan(silence,2);
            return rules;
#endif
        }

        private void BuildNotificationEditor(TableLayoutPanel grid)
        {
            var options = Grid(2);
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            FillRow(options);
            receiveMethod.Items.AddRange(new object[] { "弹窗通知","本地程序","浏览器" });
            options.Controls.Add(receiveMethod,0,0);
            options.Controls.Add(ActionButton("本机测试",PreviewReceiveRule,false,previewRule),1,0);
            grid.Controls.Add(FieldLabel("通知方式"),0,0);
            grid.Controls.Add(options,1,0);
            programFields = Grid(2);
            programFields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            programFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) Row(programFields, 38);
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
            displays.DropDownStyle = ComboBoxStyle.DropDownList;
            displays.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            displays.AccessibleName = "打开屏幕";
            programFields.Controls.Add(displays, 1, 2);
            grid.Controls.Add(programFields,0,1);
            grid.SetColumnSpan(programFields,2);

            receiveMethod.SelectionChangeCommitted += delegate {
                FinishUrlEdit(true);
                var rule = profile.Data.DefaultReceiveRule.Copy();
                rule.LaunchProgram = receiveMethod.SelectedIndex == 1;
                rule.LaunchBrowser = receiveMethod.SelectedIndex == 2;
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
            displays.DropDown += delegate { FillDisplays(profile.Data.DefaultReceiveRule); };
            displays.SelectedIndexChanged += delegate {
                var display = displays.SelectedItem as NotificationDisplay;
                if (loadingRule || display == null) return;
                var rule = profile.Data.DefaultReceiveRule.Copy();
                rule.DisplayId = display.Id; rule.DisplayLabel = display.Label;
                ApplyRule(rule);
            };
            LoadRuleEditor();
        }

        private bool SaveCloseAction(WindowCloseAction action, Form errorOwner = null)
        {
            var previous = profile.Data.CloseAction;
            profile.Data.CloseAction = action;
            try { profile.Save(); }
            catch (Exception ex)
            {
                profile.Data.CloseAction = previous;
                string message = "关闭偏好保存失败 · " + ex.Message;
                ReportStatus(message);
                if (errorOwner != null)
                    MessageBox.Show(errorOwner,message,"保存失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);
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
                if (programFields == null) return;
                receiveMethod.SelectedIndex = rule.LaunchBrowser ? 2 : rule.LaunchProgram ? 1 : 0;
                programFields.Visible = rule.OpensWindow;
                ResizeSettings(rule.OpensWindow);
                foreach (Control field in programFields.Controls)
                {
                    int row = programFields.GetRow(field);
                    if (row < 2) field.Visible = row == (rule.LaunchBrowser ? 1 : 0);
                }
                float fieldHeight = programFields.RowStyles[2].Height;
                programFields.RowStyles[0].Height = rule.LaunchBrowser ? 0 : fieldHeight;
                programFields.RowStyles[1].Height = rule.LaunchBrowser ? fieldHeight : 0;
                browserUrl.Text = rule.BrowserUrl ?? "";
                programPath.Text = rule.ProgramPath ?? "";
                FillDisplays(rule);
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
                catch (Exception ex) { ReportStatus(ex.Message); return null; }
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
                    ReportStatus("已保留原网址。" + ex.Message);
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
                ReportStatus("规则未能保存 · " + ex.Message);
            }
        }

        private async void PreviewReceiveRule()
        {
            FinishUrlEdit(true);
            var rule = profile.Data.DefaultReceiveRule.Copy();
            previewRule.Enabled = false;
            try
            {
                if (rule.OpensWindow)
#if HOST
                    status.Text = await windowLauncher.Open(rule);
#else
                    await windowLauncher.Open(rule);
#endif
                else ShowReminderBalloon();
            }
            catch (Exception ex) { if (!IsDisposed) ReportStatus("本机测试失败 · " + ex.Message); }
            finally { if (!IsDisposed) previewRule.Enabled = true; }
        }
    }
}
