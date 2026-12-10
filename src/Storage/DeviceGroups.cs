using System;
using System.Collections.Generic;
using System.Linq;

namespace LanBell
{
    internal static class DeviceGroups
    {
        internal const string BuiltIn = "关爱社畜健康组";
        internal static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        internal static string[] Normalize(IEnumerable<string> names)
        {
            return names != null && names.Any(name => name != null && name.Trim() == BuiltIn)
                ? new[] { BuiltIn } : new string[0];
        }
    }
}
