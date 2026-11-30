using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DeepVisuals
{
    static class N
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] public struct BLEND { public byte Op, Flags, Alpha, Fmt; }
        [StructLayout(LayoutKind.Sequential)] public struct MSLL { public PT Pt; public int Data, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] public struct BMI { public int Size, W, H; public short Planes, Bpp; public int Comp, ImgSize, Xppm, Yppm, ClrUsed, ClrImp; }
        [StructLayout(LayoutKind.Sequential)] public struct ACCENT { public int State, Flags, Color, Anim; }
        [StructLayout(LayoutKind.Sequential)] public struct WCAD { public int Attr; public IntPtr Data; public int Size; }

        const string U = "user32.dll", G = "gdi32.dll", K = "kernel32.dll";

        [DllImport(U)] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport(U)] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport(U)] public static extern bool IsIconic(IntPtr h);
        [DllImport(U, EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport(U)] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport(U)] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport(U)] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport(U)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport(U)] public static extern bool ClientToScreen(IntPtr h, ref PT p);
        [DllImport(U)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport(U)] public static extern IntPtr SetWindowsHookEx(int id, HookProc cb, IntPtr mod, uint tid);
        [DllImport(U)] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport(U)] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport(U)] public static extern short GetAsyncKeyState(int k);
        [DllImport(U)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pd, ref SZ sz, IntPtr src, ref PT ps, int key, ref BLEND b, int flags);
        [DllImport(U)] public static extern IntPtr GetDC(IntPtr h);
        [DllImport(U)] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport(U)] public static extern int SetWindowCompositionAttribute(IntPtr h, ref WCAD d);

        [DllImport(G)] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport(G)] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport(G)] public static extern bool DeleteDC(IntPtr dc);
        [DllImport(G)] public static extern bool DeleteObject(IntPtr o);
        [DllImport(G)] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI bmi, uint usage, out IntPtr bits, IntPtr sec, uint off);

        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int sz);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int sz);

        [DllImport(K)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport(K)] public static extern IntPtr OpenProcess(uint acc, bool inh, uint pid);
        [DllImport(K)] public static extern bool CloseHandle(IntPtr h);
        [DllImport(K)] public static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr a, UIntPtr sz, uint type, uint prot);
        [DllImport(K)] public static extern bool VirtualFreeEx(IntPtr p, IntPtr a, UIntPtr sz, uint type);
        [DllImport(K)] public static extern bool ReadProcessMemory(IntPtr p, IntPtr a, byte[] buf, int sz, out IntPtr n);
        [DllImport(K)] public static extern bool WriteProcessMemory(IntPtr p, IntPtr a, byte[] buf, int sz, out IntPtr n);
    }
}
