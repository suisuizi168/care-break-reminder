using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Button sendButton=new SageButton(), shortcutButton=new SageButton();
        private readonly Button roomPrimary=new SageButton(), roomSecondary=new SageButton();
        private readonly Label memberState=new Label(), shortcutState=new Label();

        private Control BuildActions(bool group)
        {
            var panel=Grid(1);
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(panel,34); Row(panel,35); FillRow(panel);
            panel.Controls.Add(LabelOf(group ? "组操作" : "提醒操作",12,true),0,0);
            var caption=group ? memberState : shortcutState;
            caption.Dock=DockStyle.Fill; caption.ForeColor=Sage.Muted; caption.TextAlign=ContentAlignment.MiddleLeft;
            panel.Controls.Add(caption,0,1);
            if (group)
            {
                ActionButton("创建组",delegate { if (net==null) CreateRoom(); else EndGroup(); },true,roomPrimary);
                ActionButton("加入组",delegate { InviteDialog(net!=null); },false,roomSecondary);
                panel.Controls.Add(Bar(roomPrimary,roomSecondary),0,2);
            }
            else
            {
                ActionButton("发送通知",delegate { SendGroup(DeviceGroups.BuiltIn); },true,sendButton);
                ActionButton("设置快捷键",delegate { ConfigureShortcut(DeviceGroups.BuiltIn); UpdateGroupActions(); },false,shortcutButton);
                panel.Controls.Add(Bar(sendButton,shortcutButton),0,2);
            }
            return Card(panel,new Padding(12,8,12,8),new Padding(5,group ? 0 : 5,0,group ? 5 : 0));
        }

        private void UpdateGroupActions()
        {
            bool host=net!=null && net.State==RoomState.Hosting;
            bool online=net!=null && net.Online;
            roomPrimary.Text=net==null ? "创建组" : host ? "解散组" : "退出组";
            roomPrimary.Enabled=!leavingRoom && (net==null || net.State!=RoomState.Joining);
            roomSecondary.Text=host ? "邀请加入" : "加入组";
            roomSecondary.Visible=net==null || host;
            roomSecondary.Enabled=!leavingRoom;
            memberState.Text=net==null ? "尚未加入组" : host ? "你是主机" : online ? "已连接主机" :
                net.State==RoomState.Reconnecting ? "正在重连主机…" : "正在建立组连接…";
            var binding=profile.Data.GroupShortcuts.FirstOrDefault(b=>b.Group==DeviceGroups.BuiltIn);
            shortcutState.Text=online ? (binding==null ? "未设置快捷键" : "快捷键 · "+binding.Keys) : "加入组后可发送提醒";
            shortcutButton.Enabled=online;
            UpdateCooldownButtons();
        }

        private void UpdateCooldownButtons()
        {
            int seconds=RemainingSeconds(DeviceGroups.BuiltIn);
            sendButton.Enabled=net!=null && net.Online && !busy && seconds==0;
            sendButton.Text=seconds==0 ? "发送通知" : "发送通知（"+seconds+" 秒）";
        }
    }
}
