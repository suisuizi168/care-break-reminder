using System;

namespace LanBell
{
    internal static class CareMessages
    {
        private static readonly string[] Messages = {
            "手边有水吗？端起杯子喝两口，给自己一个小歇。",
            "杯子见底了？趁着接水，离开座位走一走吧。",
            "眼睛也该换个风景了。看一会儿窗外，再回来接着忙。",
            "把目光从屏幕上移开，慢慢眨几下眼睛。",
            "忙完这一小段，站起来伸个懒腰，让肩背舒展一下。",
            "松开鼠标，让双手歇一会儿，轻轻活动一下手指。",
            "不赶时间的话，起来走几步，再带着轻松的步子回来。",
            "肩膀是不是又悄悄抬高了？放松一下，舒服地坐好。"
        };
        private static readonly Random Random = new Random();
        private static int last = -1;

        internal static bool Contains(string text) { return Array.IndexOf(Messages, text) >= 0; }

        internal static string Pick()
        {
            lock (Random)
            {
                int index = last < 0 ? Random.Next(Messages.Length) : (last + 1 + Random.Next(Messages.Length - 1)) % Messages.Length;
                last = index;
                return Messages[index];
            }
        }
    }
}
