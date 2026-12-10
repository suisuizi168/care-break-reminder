using System;
using System.Drawing;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private bool leavingRoom;
        private string displayedRoom;

        private Network NewRoom()
        {
            var room = new Network(profile, localTest);
            net = room;
            room.Changed = delegate { if (net == room && !IsDisposed) SyncRoom(); };
            room.Ended = text => { if (net == room) { net=null; SyncRoom(); status.Text=text; } };
            room.Received = (id, name, body, time) => {
                if (net == room && room.Online)
                    ReceiveReminder(id, name, body, DeviceGroups.BuiltIn, time);
            };
            SyncRoom();
            return room;
        }

        private void SyncRoom()
        {
            bool was = profile.Data.Joined;
            bool online = net != null && net.Online;
            profile.Data.Memberships = online ? new[] { DeviceGroups.BuiltIn } : new string[0];
            if (online && displayedRoom != net.RoomId)
            {
                displayedRoom = net.RoomId;
                profile.Data.LastReminderSenderId = net.LastSender;
                profile.Data.LastReminderSentUtc = net.LastTime;
            }
            else if (online && net.LastTime > profile.Data.LastReminderSentUtc)
                MarkLastReminder(net.LastSender, net.LastTime);
            if (!was && online) RegisterInitial();
            if (was && !online) ReleaseShortcuts();
            PaintPeers();
        }

        private async void CreateRoom()
        {
            if (net != null || leavingRoom) return;
            var room = NewRoom();
            try
            {
                await room.Host();
                if (net == room) status.Text = "组已创建，可以邀请同事加入。";
            }
            catch (Exception ex)
            {
                if (net == room) { net=null; room.Dispose(); SyncRoom(); status.Text=ConnectionError(ex, true); }
            }
        }

        private static string ConnectionError(Exception ex, bool host)
        {
            if (ex is FormatException || ex is System.IO.InvalidDataException) return ex.Message;
            if (ex is AuthenticationException) return "无法验证主机，请重新获取邀请。";
            var socket = ex.GetBaseException() as SocketException;
            if (host && socket != null && socket.SocketErrorCode == SocketError.AddressAlreadyInUse)
                return "创建失败，主机端口已被占用。";
            return host ? "创建失败 · " + ex.GetBaseException().Message : "无法连接主机，请确认主机在线并核对邀请。";
        }

        private async Task LeaveRoom()
        {
            var room = net;
            if (room == null) return;
            leavingRoom = true; net = null;
            SyncRoom();
            try { await room.Leave(); }
            finally { leavingRoom=false; if (!IsDisposed) UpdateGroupActions(); }
        }

        private async void EndGroup()
        {
            if (net == null) return;
            bool host=net.State == RoomState.Hosting;
            if (host && MessageBox.Show(this,"解散后，所有成员都将退出本组。","解散组",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            await LeaveRoom();
            if (!IsDisposed && net == null) status.Text=host ? "已解散组。" : "已退出组。";
        }

        private void InviteDialog(bool host)
        {
            if (leavingRoom || (host ? net == null || net.Invitation == null : net != null)) return;
            using (var dialog = new Form { Text=host ? "邀请加入" : "加入组", Font=Font, BackColor=Sage.Canvas,
                FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
                ShowInTaskbar=false, MaximizeBox=false, MinimizeBox=false, ClientSize=new Size(470,200) })
            {
                var grid=Grid(1); grid.Padding=new Padding(16); Row(grid,32); Row(grid,32); FillRow(grid); Row(grid,42);
                grid.Controls.Add(LabelOf(host ? "复制邀请并发给同事" : "粘贴主机发来的完整邀请",10,true),0,0);
                var input=new TextBox { Dock=DockStyle.Fill, ReadOnly=host, MaxLength=512, Text=host ? net.Invitation : "" };
                grid.Controls.Add(input,0,1);
                var feedback=LabelOf("",9); feedback.ForeColor=Sage.Muted; grid.Controls.Add(feedback,0,2);
                var button=new SageButton(); Network attempt=null;
                ActionButton(host ? "复制邀请" : "加入组",async delegate {
                    if (host)
                    {
                        try { Clipboard.SetText(input.Text); feedback.Text="邀请已复制。"; }
                        catch (System.Runtime.InteropServices.ExternalException) { input.SelectAll(); feedback.Text="请按 Ctrl+C 复制邀请。"; }
                        return;
                    }
                    if (net != null) return;
                    var room=NewRoom(); attempt=room; button.Enabled=false; feedback.Text="正在连接主机…";
                    try
                    {
                        await room.Join(input.Text);
                        if (!dialog.IsDisposed && net == room)
                        {
                            attempt=null; status.Text="已加入组。"; dialog.DialogResult=DialogResult.OK;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (net == room) { net=null; room.Dispose(); SyncRoom(); }
                        if (!dialog.IsDisposed) { feedback.Text=ConnectionError(ex,false); button.Enabled=true; }
                    }
                },true,button);
                button.Anchor=AnchorStyles.Right; grid.Controls.Add(button,0,3); dialog.Controls.Add(grid);
                dialog.AcceptButton=button;
                dialog.FormClosing+=delegate {
                    if (attempt!=null && net==attempt) { net=null; attempt.Dispose(); SyncRoom(); }
                };
                dialog.ShowDialog(this);
            }
        }

        private void OpenLocalTest()
        {
            foreach (var args in new[] { "--local-test", "--local-test --second" })
                System.Diagnostics.Process.Start(Application.ExecutablePath, args);
        }
    }
}
