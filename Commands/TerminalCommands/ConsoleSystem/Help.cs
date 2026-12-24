using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using Core;

namespace Commands.TerminalCommands.ConsoleSystem
{
    [SupportedOSPlatform("windows")]
    public class Help : ITerminalCommand
    {
        public string Name => "help";

        public void Execute(string arg)
        {
            var versionInfo = FileVersionInfo.GetVersionInfo(Assembly.GetEntryAssembly().Location);
            string helpMGS = $@"
----------------------------------------------------------------
xTerminal {versionInfo.LegalCopyright}
Version: {GlobalVariables.version}
Contact: xcoding.dev@gmail.com
Source : https://github.com/0x78654C/xTerminal
----------------------------------------------------------------

This is the full list of commands that can be used in xTerminal:

    ------------------------ System -----------------------
    ls        -- List directories and files on a directory. Use -h for additional parameters.
    ch        -- Displays a list of previous commands typed in terminal. Use -h for additional help.
    chistory  -- Clears the current history of commands!
    ./        -- Starts an application. Use -h for additional help.
    kill     -- Kills a running process by name or id. Use -h for additional help.
    plist     -- List current running processes and their child processes. Use -h for additional help.
    clear     -- Clears the console.
    cd        -- Sets the current directory. (cd .. for parent directory, cd ../.. and so on for multi backward directory navigation).
    odir      -- Open current directory or other directory path provided with Windows Explorer.
    ps        -- Opens Windows Powershell.
    cmd       -- Opens Windows Command Prompt.
    ver       -- Displays the xTerminal version.
    reboot    -- Reboot the Windows OS. Use -h for additional parameters.
    shutdown  -- Shutdown the Windows OS. Use -h for additional parameters.
    sleep     -- Sleep/Hibernate the Windows OS.
    logoff    -- Forces logoff of the current user.
    lock      -- Locks the screen (similar to Win+L key combination).
    bios      -- Displays BIOS information on local machine or remote. Use -h for additional parameters.
    sinfo     -- Displays Storage devices information on local machine or remote. Use -h for additional parameters.
    hex       -- Displays a hex dump of a file. Use -h for additional parameters.
    pcinfo    -- Displays System Information.
    nt        -- Starts new xTerminal console. Use -h for additional parameters.
    alias     -- Create alias commands for built in xTerminal commands. Use -h for additional parameters.
    shred     -- Overwrites and deletes a file that will be difficult to recover after. Use -h for additional help.
    file      -- Check file type singatures (magic numbers). Use -h for additional help.
    pwd       -- Prints current working directory. Use -h for additional help.
    cal       -- Display current date calendar. Use -h for additional help.
    time      -- Display current time.
    sc        -- Manage local or remote computer services. Use -h for additional help.
    fw        -- Manage local firewall rules. Use -h for additional help.
    enc       -- Set input/output encoding for xTerminal. Use -h for additional help.
    ln        -- Create shortcut of a file/folder. Use -h for additional help.
    zip       -- Create Zip archive files. Use -h for additional help.
    tee       -- Stores previous pipe command stdout to a file. Use -h for additional help. 
    xclip     -- Copies previous pipe command stdout to the clipboard and passes it through. Use -h for additional help.
    bc        -- Display running background commands. Use -h for additional help.
    hash      -- Display the MD5, SHA256 and SHA512 hash of a file. Use -h for additional help.
    wtop      -- Displays running processes and live per-core CPU usage. Use -h for additional help.
    ssh       -- (Wrapper for built in) SSH, or Secure Shell, is a network protocol that provides a secure, encrypted way for computers to communicate over an unsecured network. Use -h for additional help.
    env       -- Process environment variable manager: list, get, set, del, load .env, export. Use -h for additional help.
    watch     -- Re-run any command on a fixed interval with live refresh (like Linux watch). Use -h for additional help.
    note      -- Persistent terminal sticky-notes: add, list, del, clear. Use -h for additional help.
    fsmon     -- Real-time filesystem monitor — shows created/modified/deleted events live. Use -h for additional help.
    bench     -- Benchmark any command: reports min/avg/max/total time over N runs. Use -h for additional help.
    ctx       -- Terminal context manager: save/load/list named cwd + env-var snapshots. Use -h for additional help.
    chain     -- Named reusable command chains: create, run, add, show, list, del. Use -h for additional help.
    uninstall -- Uninstall installed applications. Use -h for additional help.
    xup       -- Check for new version of xTerminal and update it. Use -h for additional help.

    ---------------------- File System ---------------------
    cat       -- Displays the content of a file. Use -h for additional parameters.
    grep      -- Searches text files or piped text for matching lines. Use --help for options.
    mkdir     -- Creates a directory in the current place.
    mkfile    -- Creates a file in the current place.
    fcopy     -- Copies a file with CRC checksum control. Use -h for additional parameters.
    mv        -- Renames a file or directory in a specific directory(s). Use -h for additional parameters.
                 Example: mv <old_file/dir_name> -o <new_file/dir_name>
    fmove     -- Moves a file with CRC checksum control. Use -h for additional parameters.
    edit      -- Sets a text editor for open files(default is notpead). Use -h for additional help.
    del       -- Deletes a file or folder without recover.  Use -h for additional parameters.
    cp        -- Check file/folder permissions.
    md5       -- Checks the md5 checksum of a file. Use -h for additional help.
    sort      -- Sorts ascending/desceding data in a file. Use -h for additional help.
    locate    -- Searches for files and directories, in the current directory and subdirectories that contains a specific text. Use -h for additional help.
    echo      -- Write/append data to a file. Use -h for additional help.
    diff      -- Outputs the difference between two files. Use -h for additional help.
    exif      -- Extracts image metadata. Use -h for additional help.
    xcel      -- Opens .xlsx, .xls, .csv, .tsv and .txt spreadsheets in a terminal grid editor. Use -h for additional help.
    pjson     -- Prettify the JSON data. Use -h for additional help.
    attr      -- Displays/Sets/Removes the current attributes of a file or directory. Use -h for additional help.
    cmp       -- Check if two files are identical by comparing MD5 hash. Use -h for additional help.
    waifu     -- Host temporary files on https://waifuvault.moe/. Use -h for additional help.
    fxp       -- Opens built in console file explorer; accepts an optional folder. Use fxp --help for controls.
    snap      -- Directory snapshot + diff: save state and compare later to see what changed. Use -h for additional help.

    ---------------------- Networking ----------------------
    ifconfig  -- Display onboard Network Interface Cards configuration (Ethernet and Wireless). Use -h for additional parameters.
    ispeed    -- Checks the internet speed with Google.
    icheck    -- Checks if a Domain or IP address is online.
    extip     -- Displays the current external IP address.
    wget      -- Download files from a specific website. Use -h for additional help.
    ping      -- Pings a IP/Hostname. Use -h for additional parameters.
    cport     -- Checks if a specific port is open/closed on a Hostname/IP. Use -h for additional parameters.
    wol       -- Sends Wake over LAN packet to a machine.  Use -h for additional parameters.
    dspoof    -- The command detects MITM(man in the middle) attacks using ARP spoof method. Use -h for additional parameters.
    trace     -- Traces the route to a specific IP/Hostname. Use -h for additional parameters.
    latmon    -- Real-time multi-host latency monitor dashboard. Use -h for additional help.

    ---------- TermXT /C# Core Runner and Add-on -----------
    ccs       -- Compiles and runs in memory C# code directly from a file using Roslyn. Use -h for additional help.
    !         -- Run or add custom C# code add-ons as a command. Use -h for additional help.
    xt        -- TermXT: run .xt script files with variables, loops, conditionals, pipes and more. Use -h for additional help.
    xte       -- Built-in Vim-style code editor with TermXT/C#/C/C++/Rust/JavaScript/Python syntax highlighting and C# NuGet package directives. Use -h for additional help.

    -------------------- UI Customization -------------------
    ui        -- Customize the PS1(Prompt String 1). Use -h for additional help.

    -------------------- Password Manager -------------------
    pwm       -- A simple password manager using AES-256-GCM and an Argon2id-derived master key.
                 Disclaimer: Use it at your OWN risk.
                 Use -h for additional help.

    -------------------- OpenAI/OpenRouter -------------------
    cgpt      -- Ask OpenAI(chatGPT), OpenRouter and Ollama questions and display answer in terminal. Use -h for additional help.

    ------------------------ Games --------------------------
    flappy    -- Play Flappy Birds in console!
    snake     -- Play Snake game in console!



    ------------- Multiple commands run legend --------------
    A; B      -- Run A and then B, regardless of success of A
    A && B    -- Run B if and only if A succeeded
    A || B    -- Run B if and only if A failed
    A &       -- Run A in background.



    [-----------------------Support ------------------------]
    If you like this application and want to support the project just buy your self a coffee and have a nice day ;).

                        ";
            if (GlobalVariables.isPipeCommand && GlobalVariables.pipeCmdCount > 0)
                GlobalVariables.pipeCmdOutput = helpMGS;
            else
                Console.WriteLine(helpMGS);
        }
    }
}
