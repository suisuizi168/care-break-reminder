using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Button sendButton=new SageButton(), shortcutButton=new TextAction();
        private readonly Button roomPrimary=new TextAction();
#if HOST
        private readonly Button inviteButton=new TextAction();
#endif
        private readonly Label memberState=new Label();

        private Control BuildRoomActions()
        {
            var line=Grid(3);
            FillRow(line);
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            memberState.Dock=DockStyle.Fill; memberState.TextAlign=ContentAlignment.MiddleLeft;
            line.Controls.Add(memberState,0,0);
#if HOST
            ActionButton("邀请加入",InviteDialog,false,inviteButton);
            line.Controls.Add(inviteButton,1,0);
            ActionButton("创建组",delegate { if(net==null) CreateRoom(); else EndGroup(); },false,roomPrimary);
#else
            memberState.Font=new Font(Font,FontStyle.Bold);
            memberState.AutoEllipsis=true;
            ActionButton("加入组",delegate { if(net==null) InviteDialog(); else EndGroup(); },false,roomPrimary);
            roomPrimary.Padding=Padding.Empty; roomPrimary.Margin=Padding.Empty;
#endif
            line.Controls.Add(roomPrimary,2,0);
            return line;
        }

        private Control BuildSendBar()
        {
            ActionButton("设置快捷键",delegate { ConfigureShortcut(DeviceGroups.BuiltIn); UpdateGroupActions(); },false,shortcutButton);
            ActionButton("发送通知",SendGroup,true,sendButton);
#if HOST
            var line=Grid(3);
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status.Dock=DockStyle.Fill; status.TextAlign=ContentAlignment.MiddleLeft; status.AutoEllipsis=true;
            line.Controls.Add(status,0,0); line.Controls.Add(shortcutButton,1,0); line.Controls.Add(sendButton,2,0);
#else
            var line=Grid(2);
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            shortcutButton.Padding=Padding.Empty; shortcutButton.Margin=Padding.Empty;
            sendButton.Padding=new Padding(6,2,6,2);
            line.Controls.Add(shortcutButton,0,0); line.Controls.Add(sendButton,1,0);
#endif
            FillRow(line);
            return line;
        }

        private void UpdateGroupActions()
        {
            bool online=net!=null && net.Online;
#if HOST
            if (capacityInput != null) capacityInput.Enabled = net == null && !leavingRoom;
            roomPrimary.Text=net==null ? "创建组" : "解散组";
            inviteButton.Visible=online;
            memberState.Text=online ? "组成员 · "+net.Members.Length+"/"+profile.Data.RoomCapacity : "尚未创建组";
#else
            roomPrimary.Text=net==null ? "加入组" : "退出组";
            memberState.Text=online ? "当前在线 "+net.OnlineCount+" 人" : net==null ? "尚未加入组" :
                net.State==RoomState.Reconnecting ? "正在重连主机…" : "正在加入组…";
#endif
            roomPrimary.Enabled=!leavingRoom && (net==null || net.State!=RoomState.Joining);
            shortcutButton.Enabled=online;
            var binding=profile.Data.GroupShortcuts.FirstOrDefault(b=>b.Group==DeviceGroups.BuiltIn);
            optionTip.SetToolTip(shortcutButton,binding==null ? "未设置快捷键" : binding.Keys);
            UpdateCooldownButtons();
        }

        private void UpdateCooldownButtons()
        {
            int seconds=RemainingSeconds();
            cooldownTimer.Enabled=seconds>0;
            sendButton.Enabled=net!=null && net.Online && !busy && seconds==0;
            sendButton.Text=seconds==0 ? "发送通知" : "发送通知（"+seconds+" 秒）";
        }
    }
}
