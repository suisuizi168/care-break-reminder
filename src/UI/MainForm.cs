using System.Windows.Forms;
using System;
using System.Drawing;

namespace LanBell
{
    internal sealed partial class MainForm : Form, IMessageFilter
    {
        private readonly Profile profile;
        private readonly bool localTest;
        private readonly Color ink=Sage.Ink, accent=Sage.Accent;
        private readonly Label status=new Label();
        private readonly TabControl tabs=new PageHost();

        private readonly NotifyIcon tray=new NotifyIcon();
        private readonly Timer timer=new Timer();

        private Network net;
        private bool quitting;
        internal LocalDataReset PendingReset { get; private set; }
        private int activeDeliveries;
        private bool busy { get { return activeDeliveries > 0; } }

        internal MainForm(Profile profile,bool localTest)
        {
            this.profile=profile; this.localTest=localTest;
            string caption = localTest ? "本机测试 " + (System.IO.Path.GetFileName(profile.Folder) == "second" ? "B" : "A") : "";
            Text = localTest ? Program.DisplayName + " · " + caption : Program.DisplayName;
            Font=new Font("Microsoft YaHei UI",9.5f); ForeColor=ink; BackColor=Sage.Canvas;
            AutoScaleMode=AutoScaleMode.Dpi; StartPosition=FormStartPosition.CenterScreen;
            MinimumSize=new Size(760,570); ClientSize=new Size(1012,648);
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var baseGrid=Grid(1); baseGrid.Padding=new Padding(16,4,16,8);
            Row(baseGrid,66); FillRow(baseGrid); Row(baseGrid,42); Controls.Add(baseGrid);
            var header=Grid(4);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,46));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,74));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,26));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); FillRow(header);
            var mark=new PictureBox { Width=38, Height=38, SizeMode=PictureBoxSizeMode.Zoom, Anchor=AnchorStyles.Left, Image=Sage.MarkBitmap(76) };
            mark.Disposed += delegate { mark.Image.Dispose(); };
            header.Controls.Add(mark,0,0);
            header.Controls.Add(LabelOf(Program.DisplayName,15,true),1,0);
            header.Controls.Add(BuildDeviceNameEditor(),2,0);
            var localSettings=ActionButton("本机设置",OpenLocalSettings);
            localSettings.Anchor=AnchorStyles.Right; localSettings.Margin=new Padding(12,0,0,0); header.Controls.Add(localSettings,3,0);
            baseGrid.Controls.Add(header,0,0);
            var body=Grid(2);body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,146));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); FillRow(body);baseGrid.Controls.Add(body,0,1);
            tabs.Dock=DockStyle.Fill;tabs.Margin=Padding.Empty; body.Controls.Add(tabs,1,0);
            status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=Sage.Muted;
            status.AutoEllipsis=true;baseGrid.Controls.Add(BuildFooter(),0,2);
            BuildDirectory(); BuildSettings(); BuildRecords();
            body.Controls.Add(BuildNavigation(),0,0);
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开" + Program.DisplayName,null,delegate { Reveal(); });
            AddDutyMenu(menu);
            menu.Items.Add("退出",null,delegate { quitting=true; Close(); });
            tray.Icon=Icon; tray.Text=Text; tray.ContextMenuStrip=menu; tray.Visible=true;
            tray.DoubleClick+=delegate { Reveal(); }; tray.BalloonTipClicked+=delegate { Reveal(); tabs.SelectedTab=tabs.TabPages["定时/记录"]; };
            Shown+=delegate
            {
                if (!ConfirmWelcome()) { quitting = true; Close(); return; }
                InitializeConnection(); RegisterInitial();
                ReminderScheduler.Recover(profile.Data.Jobs);
                profile.Save(); PaintJobs(); timer.Interval=1000; timer.Tick+=OnTick; timer.Start();
            };
            FormClosing += HandleWindowClose;
        }

        private Control BuildNavigation()
        {
            var rail=Grid(1);rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var links=new Button[tabs.TabPages.Count];
            for(int i=0;i<links.Length;i++)
            {
                int index=i; Row(rail,48);
                var page=tabs.TabPages[i];
                var link=new SageButton { Text=page.Name, AccessibleName=page.Name, Dock=DockStyle.Fill,
                    Margin=new Padding(0,2,0,6), Image=Sage.NavIcon(i), TabStop=true };
                link.FlatAppearance.BorderSize=0;link.Click+=delegate { tabs.SelectedIndex=index; };
                link.Disposed+=delegate { link.Image.Dispose(); };
                links[i]=link;rail.Controls.Add(link,0,i);
            }
            FillRow(rail);
            Action sync=delegate {
                for(int i=0;i<links.Length;i++){
                    bool active=tabs.SelectedIndex==i;
                    links[i].BackColor=active?Sage.Selected:Color.White;
                    links[i].ForeColor=active?Sage.Ink:Sage.Muted;
                    links[i].FlatAppearance.MouseOverBackColor=active?Sage.Selected:Sage.Canvas;
                }
            };
            tabs.SelectedIndexChanged+=delegate { sync(); };Shown+=delegate { sync(); };sync();
            return Card(rail,new Padding(6,12,6,8),new Padding(0,0,10,0));
        }

        private void HandleWindowClose(object sender, FormClosingEventArgs e)
        {
            if (quitting || e.CloseReason != CloseReason.UserClosing) return;
            var action = profile.Data.CloseAction;
            if (action == WindowCloseAction.Ask)
            {
                using (var dialog = new CloseActionDialog())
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
        }

        private void Ui(Network owner,Action action)
        {
            if(IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)delegate { if(!IsDisposed && net==owner) action(); }); }
            catch(InvalidOperationException) { }
        }

        private void Reveal() { Show(); WindowState=FormWindowState.Normal; Activate(); }
        private void Info(string s) { MessageBox.Show(this,s,Program.DisplayName,MessageBoxButtons.OK,MessageBoxIcon.Information); }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                Application.RemoveMessageFilter(this);
                if (!localTest) System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= NetworkAddressChanged;
                windowLauncher.Dispose(); timer.Dispose(); groupMenu.Dispose(); deviceDialog.Dispose(); jobMenu.Dispose(); urlTimer.Dispose(); optionTip.Dispose(); ReleaseShortcuts();
                if(net!=null) { var n=net; net=null; n.Dispose(); }
                tray.Visible=false; if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose(); tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
