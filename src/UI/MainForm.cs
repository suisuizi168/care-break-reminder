using System.Windows.Forms;
using System;
using System.Drawing;

namespace LanBell
{
    internal sealed partial class MainForm : Form
    {
        private readonly Profile profile;
        private readonly Color ink=Sage.Ink, accent=Sage.Accent;
#if HOST
        private readonly Label status=new Label();
        private readonly TabControl tabs=new PageHost();
#else
        private readonly Label deliveryReceipt=new Label();
#endif

        [System.Diagnostics.Conditional("HOST"), System.Diagnostics.Conditional("DEBUG")]
        private void ReportStatus(string text)
        {
#if HOST
            status.Text=text;
#else
            System.Diagnostics.Debug.WriteLine(text);
#endif
        }

        private readonly NotifyIcon tray=new NotifyIcon();
        private readonly Timer cooldownTimer=new Timer { Interval = 1000 };

        private Network net;
        private bool quitting, finishingClose;
        internal LocalDataReset PendingReset { get; private set; }
        private int activeDeliveries;
        private bool busy { get { return activeDeliveries > 0; } }

        internal MainForm(Profile profile)
        {
            this.profile=profile;
            Text=Program.DisplayName;
            MinimizeBox=MaximizeBox=false;
            Font=new Font("Microsoft YaHei UI",9.5f); ForeColor=ink; BackColor=Color.White;
            AutoScaleMode=AutoScaleMode.Dpi; StartPosition=FormStartPosition.CenterScreen;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var baseGrid=Grid(1); baseGrid.Padding=new Padding(10,4,10,5);
            Row(baseGrid,42); Row(baseGrid,1); FillRow(baseGrid); Row(baseGrid,1); Row(baseGrid,42);
            Controls.Add(baseGrid);
            foreach (int row in new[] { 1,3 })
                baseGrid.Controls.Add(new Panel { Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Sage.Line },0,row);
            var header=Grid(3);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            FillRow(header);
            var localSettings=ActionButton("本机设置",OpenLocalSettings);
            header.Controls.Add(localSettings,2,0);
            baseGrid.Controls.Add(header,0,0);
#if HOST
            MinimumSize=new Size(405,244); ClientSize=new Size(446,270);
            BuildDirectory(); BuildHistory();
            header.Controls.Add(BuildNavigation(),0,0);
            tabs.Dock=DockStyle.Fill; tabs.Margin=Padding.Empty;
            baseGrid.Controls.Add(tabs,0,2);
#else
            ClientSize=new Size(252,172); MinimumSize=Size;
            localSettings.Padding=Padding.Empty; localSettings.Margin=Padding.Empty;
            header.Controls.Add(BuildRoomActions(),1,0);
            baseGrid.Controls.Add(BuildBehavior(),0,2);
#endif
            baseGrid.Controls.Add(BuildSendBar(),0,4);
            UpdateGroupActions();
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开" + Program.DisplayName,null,delegate { Reveal(); });
            AddDutyMenu(menu);
            menu.Items.Add("退出",null,delegate { quitting=true; Close(); });
            tray.Icon=Icon; tray.Text=Text; tray.ContextMenuStrip=menu; tray.Visible=true;
            tray.DoubleClick+=delegate { Reveal(); }; tray.BalloonTipClicked+=delegate {
                Reveal();
#if HOST
                tabs.SelectedIndex=1;
#endif
            };
            Shown+=delegate { profile.Save(); };
#if !HOST
            Shown+=delegate {
                try { PrepareGuestNotifications(); }
                catch (Exception ex) { ReportStatus("通知初始化失败 · " + ex.Message); }
            };
#endif
            cooldownTimer.Tick += delegate { UpdateCooldownButtons(); };
            FormClosing += HandleWindowClose;
        }

#if HOST
        private Control BuildNavigation()
        {
            var nav=new FlowLayoutPanel { AutoSize=true, WrapContents=false, Margin=Padding.Empty };
            for (int i=0;i<tabs.TabPages.Count;i++)
            {
                int index=i;
                var button=new Button { Text=tabs.TabPages[i].Name, FlatStyle=FlatStyle.Flat,
                    AutoSize=true, Height=32, BackColor=Color.White, Margin=Padding.Empty };
                button.FlatAppearance.BorderSize=0;
                button.Click+=delegate { tabs.SelectedIndex=index; };
                button.Paint+=delegate(object sender,PaintEventArgs e) {
                    if (tabs.SelectedIndex==index)
                        using (var pen=new Pen(accent,2))
                            e.Graphics.DrawLine(pen,4,button.Height-2,button.Width-4,button.Height-2);
                };
                Action select=delegate {
                    button.ForeColor=tabs.SelectedIndex==index ? accent : ink;
                    button.Invalidate();
                };
                nav.Controls.Add(button);
                tabs.SelectedIndexChanged+=delegate { select(); };
                Shown+=delegate { select(); };
            }
            return nav;
        }
#endif

        private async void HandleWindowClose(object sender, FormClosingEventArgs e)
        {
            if (finishingClose) { e.Cancel = true; return; }
            if (e.CloseReason != CloseReason.UserClosing) return;
            var action = quitting ? WindowCloseAction.Exit : profile.Data.CloseAction;
            if (action == WindowCloseAction.Ask)
            {
                using (var dialog = new CloseActionDialog(net != null && net.State == RoomState.Hosting))
                {
                    var choice = dialog.ShowDialog(this);
                    if (choice == DialogResult.Yes) action = WindowCloseAction.MinimizeToTray;
                    else if (choice == DialogResult.OK) action = WindowCloseAction.Exit;
                    else { e.Cancel = true; return; }
                    if (dialog.RememberChoice && !SaveCloseAction(action)) { e.Cancel = true; return; }
                }
            }
            quitting = action == WindowCloseAction.Exit;
            e.Cancel = !quitting;
            if (action == WindowCloseAction.MinimizeToTray) Hide();
            else if (net != null)
            {
                e.Cancel = true; finishingClose = true; Enabled = false;
                await LeaveRoom();
                finishingClose = false;
                if (!IsDisposed) BeginInvoke((Action)Close);
            }
        }

        private void Reveal() { Show(); WindowState=FormWindowState.Normal; Activate(); }
        private void Info(string s) { MessageBox.Show(this,s,Program.DisplayName,MessageBoxButtons.OK,MessageBoxIcon.Information); }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
#if !HOST
                ReleaseGuestActivation();
#endif
                if (settingsDialog!=null) settingsDialog.Dispose();
                windowLauncher.Dispose(); cooldownTimer.Dispose(); urlTimer.Dispose(); optionTip.Dispose(); ReleaseShortcuts();
                if(net!=null) { var n=net; net=null; n.Dispose(); }
                tray.Visible=false; if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose(); tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
