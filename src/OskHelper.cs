using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace TaldoMacro
{
    internal sealed class OskKey
    {
        public int Vk;
        public int Scan;
        public bool Extended;
        public bool Shift;
        public bool Ctrl;
        public bool Alt;
        public string Label;
    }

    /// <summary>
    /// Maps a click on the Windows on-screen keyboard (osk.exe) to a key.
    /// The OSK sends keys with SendInput; its buttons expose the scan code in
    /// the UI Automation AutomationId, so we can record the key directly and
    /// playback does not need the OSK window.
    /// </summary>
    internal static class OskHelper
    {
        private const string OskClass = "OSKMainClass";
        private const uint MAPVK_VK_TO_VSC = 0;
        private const uint MAPVK_VSC_TO_VK_EX = 3;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern short VkKeyScanEx(char ch, IntPtr layout);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static IntPtr FindOskWindow()
        {
            IntPtr h = FindWindow(OskClass, null);
            if (h == IntPtr.Zero) return IntPtr.Zero;
            if (!IsWindowVisible(h) || IsIconic(h)) return IntPtr.Zero;
            return h;
        }

        public static bool IsPointInOsk(Point pt)
        {
            IntPtr h = FindOskWindow();
            if (h == IntPtr.Zero) return false;
            RECT r;
            if (!GetWindowRect(h, out r)) return false;
            return pt.X >= r.Left && pt.X < r.Right && pt.Y >= r.Top && pt.Y < r.Bottom;
        }

        /// <summary>
        /// Finds the OSK button under the point and returns the key it represents.
        /// Returns false when the point is not a mappable key (modifier, gap, etc.).
        /// The out parameter may still carry a label for feedback.
        /// </summary>
        public static bool TryMapClick(Point pt, out OskKey key)
        {
            key = null;
            IntPtr h = FindOskWindow();
            if (h == IntPtr.Zero) return false;

            AutomationElement root;
            try { root = AutomationElement.FromHandle(h); }
            catch { return false; }
            if (root == null) return false;

            AutomationElement best = null;
            double bestArea = double.MaxValue;
            try
            {
                Condition cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                AutomationElementCollection buttons = root.FindAll(TreeScope.Descendants, cond);
                for (int i = 0; i < buttons.Count; i++)
                {
                    AutomationElement b = buttons[i];
                    System.Windows.Rect r;
                    try { r = b.Current.BoundingRectangle; }
                    catch { continue; }
                    if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;
                    if (pt.X < r.X || pt.X >= r.X + r.Width || pt.Y < r.Y || pt.Y >= r.Y + r.Height) continue;
                    double area = r.Width * r.Height;
                    if (area < bestArea) { best = b; bestArea = area; }
                }
            }
            catch { return false; }

            if (best == null) return false;

            string name;
            string auto;
            try
            {
                name = best.Current.Name ?? "";
                auto = best.Current.AutomationId ?? "";
            }
            catch { return false; }

            string lower = name.Trim().ToLowerInvariant();
            OskKey candidate = new OskKey();
            candidate.Label = string.IsNullOrEmpty(name) ? auto : name;

            if (lower == "shift" || lower == "ctrl" || lower == "control" || lower == "alt" ||
                lower == "alt gr" || lower == "caps lock" || lower == "capslock")
            {
                candidate.Label = name + " (modificador nao gravado)";
                key = candidate;
                return false;
            }

            int vk;
            int scan;
            bool extended;

            if (IsFunctionKeyName(name))
            {
                candidate.Label = name + " (F1-F12 nao gravadas)";
                key = candidate;
                return false;
            }

            if (TryNamedKey(lower, out vk, out scan, out extended))
            {
                candidate.Vk = vk;
                candidate.Scan = scan;
                candidate.Extended = extended;
                key = candidate;
                return true;
            }

            IntPtr layout = GetForegroundLayout();

            // Single character: VkKeyScanEx gives the key and the Shift/Ctrl/Alt state.
            if (name.Length == 1)
            {
                short vks = VkKeyScanEx(name[0], layout);
                if (vks != -1)
                {
                    int state = (vks >> 8) & 0xFF;
                    candidate.Vk = vks & 0xFF;
                    candidate.Scan = (int)(MapVirtualKeyEx((uint)candidate.Vk, MAPVK_VK_TO_VSC, layout) & 0xFF);
                    candidate.Shift = (state & 1) != 0;
                    candidate.Ctrl = (state & 2) != 0;
                    candidate.Alt = (state & 4) != 0;
                    key = candidate;
                    return true;
                }
            }

            // The OSK button AutomationId is usually the scan code in hex.
            int code;
            if (int.TryParse(auto, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code) &&
                code > 0 && code <= 0x1FF)
            {
                int baseScan = code & 0x7F;
                bool ext = (code & 0x80) != 0;
                uint mapped = MapVirtualKeyEx((uint)baseScan, MAPVK_VSC_TO_VK_EX, layout);
                if (mapped != 0)
                {
                    if (mapped >= 0x70 && mapped <= 0x7B)
                    {
                        candidate.Label = name + " (F1-F12 nao gravadas)";
                        key = candidate;
                        return false;
                    }
                    candidate.Vk = (int)mapped;
                    candidate.Scan = baseScan;
                    candidate.Extended = ext;
                    key = candidate;
                    return true;
                }
            }

            key = candidate;
            return false;
        }

        private static IntPtr GetForegroundLayout()
        {
            uint pid;
            IntPtr fg = GetForegroundWindow();
            uint tid = GetWindowThreadProcessId(fg, out pid);
            return GetKeyboardLayout(tid);
        }

        private static bool TryNamedKey(string name, out int vk, out int scan, out bool extended)
        {
            vk = 0;
            scan = 0;
            extended = false;
            switch (name)
            {
                case "escape": case "esc": vk = 0x1B; scan = 0x01; return true;
                case "enter": case "return": vk = 0x0D; scan = 0x1C; return true;
                case "tab": vk = 0x09; scan = 0x0F; return true;
                case "espaço": case "espaco": case "space": vk = 0x20; scan = 0x39; return true;
                case "backspace": case "retroceder": vk = 0x08; scan = 0x0E; return true;
                case "delete": case "excluir": vk = 0x2E; scan = 0x53; extended = true; return true;
                case "insert": case "inserir": vk = 0x2D; scan = 0x52; extended = true; return true;
                case "home": case "início": case "inicio": vk = 0x24; scan = 0x47; extended = true; return true;
                case "end": case "fim": vk = 0x23; scan = 0x4F; extended = true; return true;
                case "page up": case "página acima": case "pagina acima": vk = 0x21; scan = 0x49; extended = true; return true;
                case "page down": case "página abaixo": case "pagina abaixo": vk = 0x22; scan = 0x51; extended = true; return true;
                case "seta para a esquerda": case "left": vk = 0x25; scan = 0x4B; extended = true; return true;
                case "seta para a direita": case "right": vk = 0x27; scan = 0x4D; extended = true; return true;
                case "seta para cima": case "up": vk = 0x26; scan = 0x48; extended = true; return true;
                case "seta para baixo": case "down": vk = 0x28; scan = 0x50; extended = true; return true;
            }

            return false;
        }

        public static bool IsFunctionKeyName(string name)
        {
            string s = (name ?? "").Trim();
            if (s.Length < 2 || (s[0] != 'F' && s[0] != 'f')) return false;
            int n;
            return int.TryParse(s.Substring(1), out n) && n >= 1 && n <= 12;
        }
    }
}
