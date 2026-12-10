using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace LanBell
{
    internal sealed class PacketCodec
    {
        internal const int MaxFrame = 16384;
        private readonly byte[] key;

        internal PacketCodec(bool localTest)
        {
            key = Encoding.UTF8.GetBytes(localTest ? "LanBell-local-v1" : "LanBell-shared-lan-v1");
        }

        internal byte[] Encode(Packet p)
        {
            var body=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(p));
            using (var sign=new HMACSHA256(key)) return sign.ComputeHash(body).Concat(body).ToArray();
        }

        internal Packet Decode(byte[] frame)
        {
            if (frame.Length<=32 || frame.Length>MaxFrame) return null;
            using(var sign=new HMACSHA256(key))
            {
                var mac=sign.ComputeHash(frame,32,frame.Length-32);
                int diff=0; for(int i=0;i<32;i++) diff |= mac[i]^frame[i];
                if(diff!=0) return null;
            }
            var p=new JavaScriptSerializer().Deserialize<Packet>(Encoding.UTF8.GetString(frame,32,frame.Length-32));
            Guid unused;
            long now=DateTime.UtcNow.Ticks, tolerance=TimeSpan.FromMinutes(5).Ticks;
            if(p==null || p.App!="LanBell/1" || !Guid.TryParseExact(p.Id,"N",out unused) || !Guid.TryParseExact(p.Token,"N",out unused)
                || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length>64 || p.Port<1 || p.Port>65535 || p.Time<now-tolerance || p.Time>now+tolerance) return null;
            p.Memberships = DeviceGroups.Normalize(p.Memberships);
            return p;
        }

        internal static void WriteFrame(Stream stream,byte[] bytes)
        {
            var size=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(bytes.Length)); stream.Write(size,0,4); stream.Write(bytes,0,bytes.Length);
        }
        internal static byte[] ReadFrame(Stream stream)
        {
            int size=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(stream,4),0));
            if(size<=32 || size>MaxFrame) throw new InvalidDataException("无效消息长度");
            return Read(stream,size);
        }
        private static byte[] Read(Stream stream,int count)
        {
            var bytes=new byte[count]; int offset=0;
            while(offset<count) { int read=stream.Read(bytes,offset,count-offset); if(read==0) throw new EndOfStreamException(); offset+=read; }
            return bytes;
        }
    }
}
