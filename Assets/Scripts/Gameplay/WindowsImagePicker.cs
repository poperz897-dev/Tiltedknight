#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TiltedKnight.Gameplay
{
    /// <summary>Native multi-select image picker for standalone Windows players.</summary>
    internal static class WindowsImagePicker
    {
        const int OFN_HIDEREADONLY = 0x00000004;
        const int OFN_NOCHANGEDIR = 0x00000008;
        const int OFN_ALLOWMULTISELECT = 0x00000200;
        const int OFN_PATHMUSTEXIST = 0x00000800;
        const int OFN_FILEMUSTEXIST = 0x00001000;
        const int OFN_EXPLORER = 0x00080000;
        const int FileBufferCapacity = 65536;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPENFILENAME
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetOpenFileNameW")]
        static extern bool GetOpenFileName(ref OPENFILENAME ofn);

        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
        static extern IntPtr GetForegroundWindow();

        public static string[] Open(string title)
        {
            IntPtr fileBuffer = Marshal.AllocHGlobal(FileBufferCapacity * 2);
            try
            {
                for (int i = 0; i < FileBufferCapacity; i++) Marshal.WriteInt16(fileBuffer, i * 2, 0);
                var ofn = new OPENFILENAME
                {
                    lStructSize = Marshal.SizeOf(typeof(OPENFILENAME)),
                    hwndOwner = GetForegroundWindow(),
                    lpstrFilter = "Image files\0*.png;*.jpg;*.jpeg;*.bmp;*.tga\0All files\0*.*\0\0",
                    nFilterIndex = 1,
                    lpstrFile = fileBuffer,
                    nMaxFile = FileBufferCapacity,
                    lpstrTitle = title,
                    Flags = OFN_EXPLORER | OFN_HIDEREADONLY | OFN_NOCHANGEDIR
                        | OFN_ALLOWMULTISELECT | OFN_PATHMUSTEXIST | OFN_FILEMUSTEXIST
                };
                if (!GetOpenFileName(ref ofn)) return new string[0];

                string buffer = Marshal.PtrToStringUni(fileBuffer, FileBufferCapacity);
                string[] parts = buffer.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return new string[0];
                if (parts.Length == 1) return new[] { parts[0] };

                string directory = parts[0];
                var paths = new List<string>(parts.Length - 1);
                for (int i = 1; i < parts.Length; i++)
                {
                    string path = Path.Combine(directory, parts[i]);
                    if (File.Exists(path)) paths.Add(path);
                }
                return paths.ToArray();
            }
            finally
            {
                Marshal.FreeHGlobal(fileBuffer);
            }
        }
    }
}
#endif
