using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace Core.SystemTools
{
    [SupportedOSPlatform("Windows")]
    public class ProcessStart
    {
        private static string s_currentDirectory;
        private static string _cmdPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        private static string _runasPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "runas.exe");

        // Windows usernames: letters, digits, dots, hyphens, underscores, backslash (domain\user), at-sign (user@domain).
        private static readonly Regex s_validUserNameRegex = new Regex(
            @"^[a-zA-Z0-9][a-zA-Z0-9\._\-\\@]{0,99}$",
            RegexOptions.Compiled);

        /// <summary>
        /// Execute process command.
        /// </summary>
        /// <param name="input"></param>
        /// <param name="arguments"></param>
        /// <param name="fileCheck"></param>
        /// <param name="asAdmin"></param>
        /// <param name="waitForExit"></param>
        public static void ProcessExecute(string input, string arguments, bool fileCheck, bool asAdmin, bool waitForExit, bool isWindow, string workingDirectory)
        {
            try
            {
                var process = new Process();
                process.StartInfo = new ProcessStartInfo();
                bool exe = input.Trim().EndsWith(".exe") || input.Trim().EndsWith(".msi");

                if (asAdmin)
                {
                    var arg = arguments;
                    var inp = input;
                    if (!string.IsNullOrEmpty(arguments) && arguments.Contains(" "))
                    {
                        arg = $"\"{arguments}\"";
                        arguments = "/c " + "\"" + input + "\"";
                    }
                    else
                        arguments = "/c " + "\"" + input + "\"" + $" {arg}";
                    process.StartInfo  =  SetProccesStartInfo(process, input, _cmdPath, exe, arguments, waitForExit, isWindow, asAdmin, workingDirectory);      
                }
                else
                {
                    var fileName = input;

                    if (!exe)
                    {
                        if (string.IsNullOrEmpty(arguments))
                        {
                            if (input.Contains(" "))
                                arguments = $@"/c ""{input}""";
                            else
                                arguments = $@"/c {input}";
                        }
                        else
                        {
                            var inp = input;
                            if (input.Contains(" "))
                                inp = $"\"{input}\"";
                            var arg = arguments;
                            if (arguments.Contains(" "))
                                arg = $"\"{arguments}\"";
                            arguments = $@"/c {inp} {arg}";
                        }
                        fileName = _cmdPath;
                    }
                    process.StartInfo = SetProccesStartInfo(process, input, fileName, exe, arguments, waitForExit, isWindow, asAdmin, workingDirectory);
                }

                // Runing non executable files.
                if (!exe)
                {
                    process.Start();
                    if (waitForExit)
                        process.WaitForExit();
                    return;
                }

                if (fileCheck)
                {
                    if (File.Exists(input))
                    {
                        process.Start();
                        if (waitForExit)
                            process.WaitForExit();
                        return;
                    }
                    FileSystem.WarningWriteLine($"Couldn't find file \"{input}\" to execute");
                    return;
                }
                process.Start();
                if (waitForExit)
                    process.WaitForExit();
            }
            catch (System.ComponentModel.Win32Exception win)
            {
                if (win.Message.Contains("The user name or password is incorrect."))
                    FileSystem.ErrorWriteLine("The user name or password is incorrect!");
                else
                    FileSystem.ErrorWriteLine(win.Message);
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message);
            }
        }

        /// <summary>
        /// Check process by name if it is running or not.
        /// </summary>
        /// <param name="processName"></param>
        /// <returns></returns>
        public static bool ProcessCheck(string processName)
        {
            var processes = Process.GetProcessesByName(processName);
            return processes.Length > 0;
        }

        /// <summary>
        /// Process start info settings.
        /// </summary>
        /// <param name="process"></param>
        /// <param name="input"></param>
        /// <param name="filename"></param>
        /// <param name="exe"></param>
        /// <param name="arguments"></param>
        /// <param name="waitForExit"></param>
        /// <param name="isWindow"></param>
        /// <param name="isAdmin"></param>
        /// <returns></returns>

        private static ProcessStartInfo SetProccesStartInfo(Process process,string input, string filename , bool exe, string arguments, bool waitForExit , bool isWindow, bool isAdmin, string workingDirectory)
        {
            if(string.IsNullOrEmpty(workingDirectory))
                workingDirectory = Path.GetDirectoryName(input);
            process.StartInfo.FileName = filename;
            if(isAdmin)
             process.StartInfo.Verb = "runas";
            if (!exe)
                process.StartInfo.WorkingDirectory = Path.GetDirectoryName(input);
            process.StartInfo.Arguments = arguments.Trim();
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.WorkingDirectory = workingDirectory;
            if (!waitForExit)
            {
                if (isWindow)
                {
                    process.StartInfo.UseShellExecute = true;
                }
                else
                {
                    process.StartInfo.RedirectStandardInput = true;
                    process.StartInfo.RedirectStandardError = true;
                    process.StartInfo.RedirectStandardOutput = true;
                }
            }
            return process.StartInfo;
        }

        /// <summary>
        /// Open current directory.
        /// </summary>
        /// <param name="path"></param>
        public static void OpenDirProc(string path)
        {
            var process = new Process();
            process.StartInfo = new ProcessStartInfo("explorer");
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.Arguments = path.Trim();
            process.Start();
        }

        /// <summary>
        /// Process execution in separate window with no args.
        /// </summary>
        /// <param name="input"></param>
        /// <param name="asAdmin"></param>
        public static void ProcessExecute(string input, bool asAdmin)
        {
            try
            {
                var process = new Process();

                if (asAdmin)
                {
                    Console.Write("User name: ");
                    var userName = Console.ReadLine();
                    if (string.IsNullOrEmpty(userName))
                    {
                        Console.WriteLine();
                        FileSystem.WarningWriteLine("User name must be provieded!");
                        return;
                    }
                    if (!s_validUserNameRegex.IsMatch(userName))
                    {
                        FileSystem.WarningWriteLine("Invalid username format.");
                        return;
                    }
                    Console.WriteLine(input);
                    var arg = $"/user:{userName} \"{input}\"";
                    process.StartInfo = new ProcessStartInfo(_runasPath)
                    {
                        Arguments = arg,
                        UseShellExecute = true
                    };
                    process.Start();
                }
                else
                {
                    process.StartInfo = new ProcessStartInfo(input)
                    {
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Normal
                    };
                    process.Start();
                }
            }
            catch (System.ComponentModel.Win32Exception win)
            {
                FileSystem.ErrorWriteLine(win.Message);
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message);
            }
        }

        /// <summary>
        /// Execute comand promt or powershell with params.
        /// </summary>
        /// <param name="input"></param>
        /// <param name="args"></param>
        public static void Execute(string input, string args)
        {
            s_currentDirectory = File.ReadAllText(GlobalVariables.currentDirectory);
            if (input.StartsWith("cmd"))
            {
                args = args.Split(' ').Count() >= 1 ? args.Replace("cmd ", "/c ") : args.Replace("cmd", "");
                ExecutApp("cmd", args, true);
                return;
            }
            if (input.StartsWith("ps"))
            {
                args = args.Split(' ').Count() >= 1 ? args.Replace("ps", "") : args.Replace("ps ", "");
                ExecutApp("powershell", args, true);
                return;
            }
        }

        /// <summary>
        /// Execute a command the same way cmd.exe resolves PATH/PATHEXT commands.
        /// </summary>
        /// <param name="commandLine"></param>
        /// <returns>Process exit code.</returns>
        public static int ExecuteEnvironmentCommand(string commandLine)
        {
            try
            {
                s_currentDirectory = File.Exists(GlobalVariables.currentDirectory)
                    ? File.ReadAllText(GlobalVariables.currentDirectory)
                    : Directory.GetCurrentDirectory();

                if (string.IsNullOrWhiteSpace(s_currentDirectory))
                    s_currentDirectory = Directory.GetCurrentDirectory();

                bool captureOutput = GlobalVariables.isPipeCommand && GlobalVariables.pipeCmdCount > 0;
                var processStartInfo = new ProcessStartInfo(_cmdPath)
                {
                    UseShellExecute = false,
                    WorkingDirectory = s_currentDirectory,
                    Arguments = $"/d /c {commandLine}",
                    RedirectStandardOutput = captureOutput
                };

                var process = Process.Start(processStartInfo);
                if (process == null)
                {
                    GlobalVariables.isErrorCommand = true;
                    return 1;
                }

                string output = captureOutput ? process.StandardOutput.ReadToEnd() : string.Empty;
                process.WaitForExit();

                if (captureOutput)
                    GlobalVariables.pipeCmdOutput = output;

                GlobalVariables.isErrorCommand = process.ExitCode != 0;
                return process.ExitCode;
            }
            catch (System.ComponentModel.Win32Exception win)
            {
                FileSystem.ErrorWriteLine(win.Message);
                GlobalVariables.isErrorCommand = true;
                return 1;
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message);
                GlobalVariables.isErrorCommand = true;
                return 1;
            }
        }

        /// <summary>
        /// Function for execute cmd and powershell commands.
        /// </summary>
        /// <param name="processName"></param>
        /// <param name="arg"></param>
        /// <param name="waitForExit"></param>

        private static void ExecutApp(string processName, string arg, bool waitForExit)
        {
            s_currentDirectory = File.ReadAllText(GlobalVariables.currentDirectory);
            var process = new Process();
            process.StartInfo = new ProcessStartInfo(processName)
            {
                UseShellExecute = false,
                WorkingDirectory = s_currentDirectory,
                Arguments = arg
            };
            process.Start();
            if (waitForExit)
                process.WaitForExit();
        }

        /// <summary>
        /// Run application and show output.
        /// </summary>
        /// <param name="app"></param>
        /// <param name="arguments"></param>
        /// <returns></returns>
        public static StreamReader ExecuteAppWithOutput(string app, string arguments = "")
        {
            s_currentDirectory = File.ReadAllText(GlobalVariables.currentDirectory);
            var processStartInfo = new ProcessStartInfo()
            {
                UseShellExecute = false,
                Arguments = arguments,
                RedirectStandardOutput = true,
                FileName = app,
                CreateNoWindow = true,
                WorkingDirectory = s_currentDirectory
            };
            var process = Process.Start(processStartInfo);
            process.WaitForExit();
            return process.StandardOutput;
        }

        /// <summary>
        /// Execute apps and return pid.
        /// </summary>
        /// <param name="app"></param>
        /// <param name="arguments"></param>
        /// <returns></returns>
        public static string ExecuteWithPidOutput(string app, string arguments = "", bool waitForExit = false)
        {
            s_currentDirectory = File.ReadAllText(GlobalVariables.currentDirectory);
            var processStartInfo = new ProcessStartInfo(app)
            {
                UseShellExecute = false,
                Arguments = arguments,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
                WorkingDirectory = s_currentDirectory
            };
            var process = Process.Start(processStartInfo);
            if(waitForExit)
                process.WaitForExit();
            return process.Id.ToString();
        }
    }
}
