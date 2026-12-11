using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GabeTaoHax
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    internal struct MODULEENTRY32
    {
        public uint dwSize;
        public uint th32ModuleID;
        public uint th32ProcessID;
        public uint GlblcntUsage;
        public uint ProccntUsage;
        public IntPtr modBaseAddr;
        public uint modBaseSize;
        public IntPtr hModule;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szModule;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        public int X;
        public int Y;
    }

    internal static class Native
    {
        public const int PROCESS_VM_READ = 0x0010;
        public const int PROCESS_VM_WRITE = 0x0020;
        public const int PROCESS_VM_OPERATION = 0x0008;
        public const int PROCESS_QUERY_INFORMATION = 0x0400;

        public const uint TH32CS_SNAPMODULE = 0x00000008;
        public const uint TH32CS_SNAPMODULE32 = 0x00000010;

        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int SM_XVIRTUALSCREEN = 76;
        public const int SM_YVIRTUALSCREEN = 77;
        public const int SM_CXVIRTUALSCREEN = 78;
        public const int SM_CYVIRTUALSCREEN = 79;

        public const uint MOUSEEVENTF_MOVE = 0x0001;

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "OpenProcess")]
        private static extern IntPtr OpenProcessRaw(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "CloseHandle")]
        private static extern bool CloseHandleRaw(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "ReadProcessMemory")]
        private static extern bool ReadProcessMemoryRaw(IntPtr handle, IntPtr address, byte[] buffer, int size, out IntPtr read);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "WriteProcessMemory")]
        private static extern bool WriteProcessMemoryRaw(IntPtr handle, IntPtr address, byte[] buffer, int size, out IntPtr written);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "CreateToolhelp32Snapshot")]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto, EntryPoint = "Module32First")]
        private static extern bool Module32First(IntPtr snapshot, ref MODULEENTRY32 entry);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto, EntryPoint = "Module32Next")]
        private static extern bool Module32Next(IntPtr snapshot, ref MODULEENTRY32 entry);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint period);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint period);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hwnd);

        public static IntPtr OpenProcess(int pid)
        {
            return OpenProcessRaw(
                PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION,
                false, pid);
        }

        public static bool CloseHandle(IntPtr handle)
        {
            return CloseHandleRaw(handle);
        }

        public static bool ReadProcessMemory(IntPtr handle, ulong address, byte[] buffer, int size, out int read)
        {
            read = 0;
            IntPtr got;
            if (!ReadProcessMemoryRaw(handle, (IntPtr)(long)address, buffer, size, out got)) return false;
            read = (int)got.ToInt64();
            return true;
        }

        public static bool WriteProcessMemory(IntPtr handle, ulong address, byte[] buffer, int size, out int written)
        {
            written = 0;
            IntPtr put;
            if (!WriteProcessMemoryRaw(handle, (IntPtr)(long)address, buffer, size, out put)) return false;
            written = (int)put.ToInt64();
            return true;
        }

        public static ulong ModuleBase(int pid, string name)
        {
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, (uint)pid);
            if (snap == IntPtr.Zero || snap == (IntPtr)(-1)) return 0;

            MODULEENTRY32 entry = new MODULEENTRY32();
            entry.dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32));

            try
            {
                if (Module32First(snap, ref entry))
                {
                    do
                    {
                        if (string.Equals(entry.szModule, name, StringComparison.OrdinalIgnoreCase))
                            return (ulong)entry.modBaseAddr.ToInt64();
                    }
                    while (Module32Next(snap, ref entry));
                }
            }
            catch { }
            finally { CloseHandleRaw(snap); }

            return 0;
        }

        public static bool KeyDown(int key)
        {
            return (GetAsyncKeyState(key) & 0x8000) != 0;
        }

        public static bool IsForeground(int pid)
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;
            int owner;
            GetWindowThreadProcessId(hwnd, out owner);
            return owner == pid;
        }
    }
}