using System;
using System.Runtime.InteropServices;

namespace FootRace
{
    /// <summary>Windows' own window for choosing a file. The game waits while it's open.</summary>
    public static class FilePicker
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Ask
        {
            public int Size;
            public IntPtr Owner, Instance;
            [MarshalAs(UnmanagedType.LPWStr)] public string Filter;
            public IntPtr CustomFilter;
            public int MostCustom, FilterIndex;
            public IntPtr File;
            public int MostFile;
            public IntPtr FileTitle;
            public int MostTitle;
            [MarshalAs(UnmanagedType.LPWStr)] public string Folder, Title;
            public int Flags;
            public short FileOffset, Extension;
            [MarshalAs(UnmanagedType.LPWStr)] public string Ending;
            public IntPtr Data, Hook, Template, Reserved;
            public int Reserved2, FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] private static extern bool GetOpenFileNameW(ref Ask ask);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();

        private const int NoChangeFolder = 0x8, PathExists = 0x800, FileExists = 0x1000, HideReadOnly = 0x4, Explorer = 0x80000, Room = 4096;

        public static bool IsHere => true;

        /// <summary>The file they chose, or null.</summary>
        public static string Choose(string title, string kinds, string[] endings)
        {
            var file = Marshal.AllocHGlobal(Room * 2);
            try
            {
                Marshal.WriteInt16(file, 0);
                string all = string.Join(";", Array.ConvertAll(endings, e => "*." + e));
                var ask = new Ask
                {
                    Size = Marshal.SizeOf<Ask>(), Owner = GetActiveWindow(), Filter = $"{kinds} ({all})\0{all}\0\0", FilterIndex = 1, File = file, MostFile = Room, Title = title,
                    Flags = NoChangeFolder | PathExists | FileExists | HideReadOnly | Explorer
                };
                return GetOpenFileNameW(ref ask) ? Marshal.PtrToStringUni(file) : null;
            }
            finally { Marshal.FreeHGlobal(file); }
        }
#else
        public static bool IsHere => false;
        public static string Choose(string title, string kinds, string[] endings) => null;
#endif
    }
}
