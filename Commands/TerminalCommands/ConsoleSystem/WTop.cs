using Core;
using Core.SystemTools;
using System;
using System.Runtime.Versioning;


namespace Commands.TerminalCommands.ConsoleSystem
{
    [SupportedOSPlatform("Windows")]
    public class WTop : ITerminalCommand
    {
        public string Name => "wtop";
        private static string s_helpMessage = @"Usage of wtop command:
 -h: Display this help message.
 -tree: Open in process tree view.

The header shows physical cores (C) and hardware threads (T).
Core (C) shows combined usage. Thr (T) shows each logical processor. A dash means usage is unavailable.

Inside the wtop command:
    q / Esc / Ctrl+C : Quit the wtop interface.
    ↑/↓ : To navigate through the process list.
    PageUp/PageDown, Home/End : Move by a page or jump to the first/last process.
    k   : Kill the selected process.
    /   : Search for a process by name or exact PID.
    F3  : Jump to the next search match. Empty Enter repeats the previous search.
    R   : Refresh process data immediately.
    T / F5 : Toggle flat list and process tree view.
    F6  : Cycle through cores and threads when they don't all fit.
    ←/→ : In tree view, collapse/expand a branch or move to its parent/first child.
    Space : Toggle the selected tree branch.
    C   : Sort processes by CPU usage.
    M   : Sort processes by memory usage.
    N   : Sort processes by name.

Tree view sorts sibling processes together. Search reveals matches in collapsed branches.
K kills only the selected process, including in tree view.

System and registered service accounts are also shown when running as a normal user.
USER ending in * is the service's configured logon account when its process owner cannot be read.
Worker processes without their own service entry cannot use that fallback, even when they run as
NETWORK SERVICE or LOCAL SERVICE. If Windows denies access to their owner, USER shows —.
Run xTerminal as administrator to read those owners; a parent's account is not proof of a worker's account.
";

        public void Execute(string arg)
        {
            GlobalVariables.isErrorCommand = false;
            try
            {
                string options = arg.Length > Name.Length ? arg[Name.Length..].Trim() : string.Empty;
                if (string.Equals(options, "-h", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine(s_helpMessage);
                    return;
                }

                var wtop = new ProcessListingUI(string.Equals(options, "-tree", StringComparison.OrdinalIgnoreCase));
                wtop.Run();
            }
            catch (Exception ex)
            {
                FileSystem.ErrorWriteLine(ex.Message);
                GlobalVariables.isErrorCommand = true;
                return;
            }
        }
    }
}
