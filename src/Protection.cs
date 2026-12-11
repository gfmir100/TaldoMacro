using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TaldoMacro
{
    /// <summary>
    /// Basic anti-debug / anti-analysis checks. This is a deterrent, not an
    /// unbreakable protection. Licensed developers can use a signed dev license.
    /// </summary>
    internal static class Protection
    {
        [DllImport("kernel32.dll")]
        private static extern bool IsDebuggerPresent();

        [DllImport("kernel32.dll")]
        private static extern bool CheckRemoteDebuggerPresent(IntPtr hProcess, out bool debuggerPresent);

        private static readonly string[] BadTools = new string[]
        {
            "dnspy", "dnspy-x86", "ilspy", "dotpeek",
            "ida", "ida64", "ida32", "ghidra",
            "x64dbg", "x32dbg", "ollydbg", "windbg", "cdb",
            "cheatengine", "cheatengine-x86_64", "scylla",
            "reshacker", "hxd", "megadumper", "artmoney"
        };

        public static bool IsTampered(out string reason)
        {
            reason = null;

            if (Debugger.IsAttached)
            {
                reason = "Depurador gerenciado anexado.";
                return true;
            }

            try
            {
                if (IsDebuggerPresent())
                {
                    reason = "Depurador nativo anexado.";
                    return true;
                }
            }
            catch { }

            try
            {
                bool remote;
                if (CheckRemoteDebuggerPresent(Process.GetCurrentProcess().Handle, out remote) && remote)
                {
                    reason = "Depurador remoto anexado.";
                    return true;
                }
            }
            catch { }

            try
            {
                Process[] processes = Process.GetProcesses();
                for (int i = 0; i < processes.Length; i++)
                {
                    string name;
                    try { name = processes[i].ProcessName.ToLowerInvariant(); }
                    catch { continue; }

                    for (int j = 0; j < BadTools.Length; j++)
                    {
                        if (name == BadTools[j])
                        {
                            reason = "Ferramenta de engenharia reversa detectada: " +
                                     processes[i].ProcessName + ".";
                            return true;
                        }
                    }
                }
            }
            catch { }

            return false;
        }
    }
}
