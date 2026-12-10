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
#if HOST
        private string displayedRoom;
#endif

        private Network NewRoom()
        {
            var room = new Network(profile);
            net = room;
            room.Changed = delegate { if (net == room && !IsDisposed) SyncRoom(); };
            room.Ended = text => { if (net == room) { net=null; SyncRoom(); ReportStatus(text); } };
            room.Received = (id, name, time) => {
                if (net == room && room.Online)
                    ReceiveReminder(id, name, DeviceGroups.BuiltIn, time);
            };
            SyncRoom();
            return room;
        }

        private void SyncRoom()
        {
            bool was = profile.Data.Joined;
            bool online = net != null && net.Online;
            profile.Data.Memberships = online ? new[] { DeviceGroups.BuiltIn } : new string[0];
#if HOST
            if (online && displayedRoom != net.RoomId)
            {
                displayedRoom = net.RoomId;
                profile.Data.LastReminderSenderId = net.LastSender;
                profile.Data.LastReminderSentUtc = net.LastTime;
            }
            else if (online && net.LastTime > profile.Data.LastReminderSentUtc)
                MarkLastReminder(net.LastSender, net.LastTime);
#endif
            if (!was && online) RegisterInitial();
            if (was && !online)
            {
                ReleaseShortcuts();
#if !HOST
                deliveryReceipt.Text=string.Empty;
#endif
            }
#if HOST
            PaintPeers();
#endif
            UpdateGroupActions();
        }

#if HOST
        private async void CreateRoom()
        {
            if (net != null || leavingRoom) return;
            var room = NewRoom();
            try
            {
                await room.Host();
                if (net == room) status.Text = "已创建组。";
            }
            catch (Exception ex)
            {
                if (net == room) { net=null; room.Dispose(); SyncRoom(); status.Text=ConnectionError(ex); }
            }
        }

#endif
        private static string ConnectionError(Exception ex)
        {
            if (ex is FormatException || ex is System.IO.InvalidDataException) return ex.Message;
            if (ex is AuthenticationException) return "无法验证主机，请重新获取邀请。";
#if HOST
            var socket = ex.GetBaseException() as SocketException;
            if (socket != null && socket.SocketErrorCode == SocketError.AddressAlreadyInUse)
                return "创建失败，主机端口已被占用。";
            return "创建失败 · " + ex.GetBaseException().Message;
#else
            return "无法连接主机，请确认主机在线并核对邀请。";
#endif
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
#if HOST
            if (MessageBox.Show(this,"解散后，所有成员都将退出本组。","解散组",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
#endif
            await LeaveRoom();
#if HOST
            if (!IsDisposed && net == null) status.Text="已解散组。";
#endif
        }

        private void InviteDialog()
        {
            if (leavingRoom) return;
#if HOST
            if (net == null || net.Invitation == null) return;
            const string title="邀请加入", prompt="组邀请", action="复制邀请";
#else
            if (net != null) return;
            const string title="加入组", prompt="粘贴组邀请", action="加入组";
#endif
            using (var dialog = new Form { Text=title, Font=Font, BackColor=Color.White,
                FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
                ShowInTaskbar=false, MaximizeBox=false, MinimizeBox=false, ClientSize=new Size(458,156) })
            {
                var grid=Grid(1); grid.Padding=new Padding(10); Row(grid,27); Row(grid,30); FillRow(grid); Row(grid,38);
                grid.Controls.Add(LabelOf(prompt),0,0);
                var input=new TextBox { Dock=DockStyle.Fill, MaxLength=512 };
                var feedback=LabelOf("",9);
                var button=new TextAction();
#if HOST
                input.ReadOnly=true; input.Text=net.Invitation;
                ActionButton(action,delegate {
                    try { Clipboard.SetText(input.Text); feedback.Text="邀请已复制。"; }
                    catch (System.Runtime.InteropServices.ExternalException) { input.SelectAll(); feedback.Text="请按 Ctrl+C 复制邀请。"; }
                },false,button);
#else
                Network attempt=null;
                ActionButton(action,async delegate {
                    if (net != null) return;
                    var room=NewRoom(); attempt=room; button.Enabled=false; feedback.Text="正在连接主机…";
                    try
                    {
                        await room.Join(input.Text);
                        if (!dialog.IsDisposed && net==room)
                        {
                            attempt=null; dialog.DialogResult=DialogResult.OK;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (net==room) { net=null; room.Dispose(); SyncRoom(); }
                        if (!dialog.IsDisposed) { feedback.Text=ConnectionError(ex); button.Enabled=true; }
                    }
                },false,button);
                dialog.FormClosing+=delegate {
                    if (attempt!=null && net==attempt) { net=null; attempt.Dispose(); SyncRoom(); }
                };
#endif
                grid.Controls.Add(input,0,1); grid.Controls.Add(feedback,0,2);
                button.Anchor=AnchorStyles.Right; grid.Controls.Add(button,0,3); dialog.Controls.Add(grid);
                dialog.AcceptButton=button;
                dialog.ShowDialog(this);
            }
        }
    }
}
