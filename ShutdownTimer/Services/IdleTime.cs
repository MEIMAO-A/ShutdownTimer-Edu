using System;
using System.Runtime.InteropServices;

namespace ShutdownTimer.Services
{
    /// <summary>用户空闲时长（GetLastInputInfo：鼠标 / 键盘无输入的时间）。</summary>
    public static class IdleTime
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        /// <summary>距离最后一次用户输入的时长；失败时返回 0。</summary>
        public static TimeSpan GetIdleTime()
        {
            try
            {
                var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
                uint now = unchecked((uint)Environment.TickCount);
                uint idleMs = unchecked(now - info.dwTime);
                return TimeSpan.FromMilliseconds(idleMs);
            }
            catch { return TimeSpan.Zero; }
        }
    }
}
