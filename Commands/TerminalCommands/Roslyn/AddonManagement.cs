using Core;
using Core.SystemTools;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using GetRef = Core.SystemTools.Roslyn;

namespace Commands.TerminalCommands.Roslyn
{
    [SupportedOSPlatform("Windows")]
    public class AddonManagement : ITerminalCommand
    {

        /*
        Add-on management class for running C# code with Roslyn 
        Link: https://github.com/dotnet/roslyn
         */

        public string Name => "!";

        private string _codeToRun;
        private string _codePath;
        private string[] _commandLineArgs;
        private bool _commandCheck = false;
        private string _currentLocation = string.Empty;
        private string _addonDir = string.Empty;
        private string _helpMessage = @"
 Usage: ! <command_name>
 Can be used with the following parameters:

   -h     :  Displays help message.
   -p     :  Uses command with parameters.
                Example: ! <command_name> -p <parameters>
   -add   :  Adds new code from a file and stores in Add-ons directory under xTerminal.exe
             current directory with a command name.
                Example: ! -add <file_name_with_code> -c <command_name>*<command_description>
   -del   :  Deletes an Add-on.
                Example: ! -del <command_name>
   -list  :  Displays the list of the saved add-ons with description.

 NuGet packages:
   Add package directives near the top of add-on C# files before ! -add:
                // nuget: Newtonsoft.Json 13.0.3
   xte can create these with :nuget <package> for latest stable, or :nuget add <package> [version].
";


        public void Execute(string args)
        {
            _currentLocation = File.ReadAllText(GlobalVariables.currentDirectory);
            _addonDir = GlobalVariables.addonDirectory;

            GlobalVariables.isErrorCommand = false;
            if (args == Name)
            {
                FileSystem.SuccessWriteLine($"Use -h param for {Name} command usage!");
                return;
            }
            string param = string.Empty;
            string command = args.Split(' ').ParameterAfter("!");
            if (args.ContainsText("-p"))
            {
                param = args.Replace($"! {command} -p ", "");
                CompileAndRun(_addonDir, command, param);
                return;
            }
            else if (command.StartsWith("-add"))
            {
                SaveAddon(args, _addonDir);
                return;
            }
            else if (args == $"{Name} -h")
            {
                Console.WriteLine(_helpMessage);
                return;
            }
            else if (command.StartsWith("-list"))
            {
                Console.WriteLine(ListAddons(_addonDir));
                return;
            }
            else if (command.StartsWith("-del"))
            {
                string fileName = args.Split(' ').ParameterAfter("-del");
                DeleteAddon(_addonDir, fileName);
                return;
            }
            CompileAndRun(_addonDir, command, param);
        }

        private string ListAddons(string addonDir)
        {
            string fileName;
            string description;
            string outList = "List of Add-on commands:\n\n";
            if (!Directory.Exists(addonDir))
            {
                FileSystem.WarningWriteLine($"Directory {addonDir} does not exist!");
                GlobalVariables.isErrorCommand = true;
            }
            else
            {
                var files = Directory.GetFiles(addonDir);
                foreach (var file in files)
                {
                    if (file.Contains(".x"))
                    {
                        var fileInfo = new FileInfo(file);
                        fileName = fileInfo.Name.Replace(".x", "").PadRight(15, ' ');
                        string line = File.ReadAllLines(file).First();
                        description = line.Replace("//D:", "") + "\n";
                        outList += $"{fileName}  :  {description}";
                    }
                }
            }

            return outList;
        }

        private void DeleteAddon(string addonDir, string fileName)
        {
            try
            {
                if (!Directory.Exists(addonDir))
                {
                    FileSystem.WarningWriteLine($"Directory {addonDir} does not exist!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }
                var files = Directory.GetFiles(addonDir);
                foreach (var file in files)
                {
                    if (Path.GetFileName(file) == fileName + ".x")
                    {
                        File.Delete(file);
                        FileSystem.SuccessWriteLine($"Deleted Add-on: {fileName}");
                    }
                }

            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message + " Check Command!");
                GlobalVariables.isErrorCommand = true;
            }
        }
        private void SaveAddon(string argument, string addonDir)
        {
            try
            {
                if (!Directory.Exists(addonDir))
                {
                    FileSystem.WarningWriteLine($"Directory {addonDir} does not exist!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }
                string dirFirst = argument.SplitByText("-add ", 1);
                string dir = dirFirst.SplitByText(" -c ", 0);
                string file = FileSystem.SanitizePath(dir, _currentLocation);

                if (!File.Exists(file))
                {
                    FileSystem.WarningWriteLine($"File {file} does not exist!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }

                string argParse = dirFirst.SplitByText(" -c ", 1);
                string command = argParse.Split('*')[0].Trim();
                if(command.Length < 2)
                {
                    FileSystem.WarningWriteLine("Command name should be at least 2 characters long!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }
                if(command.Length > 14)
                {
                    FileSystem.WarningWriteLine($"Command name should be maxim 14 characters!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }
                int countSpace = Regex.Matches(argument, " ").Count;
                string description = argument.Split('*')[1].Trim();

                using (StreamReader stringReader = new StreamReader(file))
                {
                    string fileContent = $"//D:{description}" + Environment.NewLine;
                    fileContent += stringReader.ReadToEnd();
                    File.WriteAllText(addonDir + $"\\{command}.x", fileContent);
                    FileSystem.SuccessWriteLine($"Add-on '{command}' added!");
                }
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message + " Check Command!");
                GlobalVariables.isErrorCommand = true;
            }
        }

        /// <summary>
        /// Run addon code.
        /// </summary>
        /// <param name="addonDir"></param>
        /// <param name="command"></param>
        /// <param name="param"></param>
        private void CompileAndRun(string addonDir, string command, string param)
        {
            try
            {
                SplitArguments splitArguments = new SplitArguments(param);
                _commandLineArgs = splitArguments.CommandLineToArgs() ?? Array.Empty<string>();
                ParseCode(addonDir, command);
                if (_commandCheck)
                {
                    FileSystem.WarningWriteLine($"The following Add-on does not exist: {command}");
                    GlobalVariables.isErrorCommand = true;
                    _commandCheck = false;
                    return;
                }
                Assembly assembly = null;
                SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(_codeToRun, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest));
                string assemblyName = Path.GetRandomFileName();
                RoslynReferenceSet referenceSet = GetRef.ReferenceSet(_codePath, _codeToRun);
                var references = referenceSet.References;
                foreach (string warning in referenceSet.Warnings)
                    FileSystem.WarningWriteLine(warning);

                CSharpCompilation compilation = CSharpCompilation.Create(
                    assemblyName,
                    syntaxTrees: new[] { syntaxTree },
                    references: references,
                    options: new CSharpCompilationOptions(OutputKind.ConsoleApplication));

                using (var ms = new MemoryStream())
                {
                    EmitResult result = compilation.Emit(ms);

                    if (!result.Success)
                    {
                        IEnumerable<Diagnostic> failures = result.Diagnostics.Where(diagnostic =>
                            diagnostic.IsWarningAsError ||
                            diagnostic.Severity == DiagnosticSeverity.Error);

                        foreach (Diagnostic diagnostic in failures)
                        {
                            var lineError = diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1;
                            Console.Error.WriteLine("{0}: {1} -> line {2}", diagnostic.Id, diagnostic.GetMessage(), lineError);
                        }
                    }
                    else
                    {
                        ms.Seek(0, SeekOrigin.Begin);
                        assembly = Assembly.Load(ms.ToArray());
                    }

                    ms.Close();
                }
                if (assembly == null)
                    return;

                LoadReferencedAssemblies(referenceSet.AssemblyPaths);
                MethodInfo myMethod = assembly.EntryPoint;
                myMethod.Invoke(null, new object[] { _commandLineArgs });
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message);
                GlobalVariables.isErrorCommand = true;
            }
        }

        private static void LoadReferencedAssemblies(IEnumerable<string> assemblyPaths)
        {
            foreach (string path in assemblyPaths)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                        continue;

                    AssemblyName assemblyName = AssemblyName.GetAssemblyName(path);
                    bool alreadyLoaded = AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
                    {
                        AssemblyName loadedName = assembly.GetName();
                        return string.Equals(loadedName.Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase);
                    });

                    if (!alreadyLoaded)
                        Assembly.LoadFrom(path);
                }
                catch
                {
                }
            }
        }

        private void ParseCode(string addonDir, string commandFile)
        {
            try
            {

                if (!Directory.Exists(addonDir))
                {
                    FileSystem.WarningWriteLine($"Directory {addonDir} does not exist!");
                    GlobalVariables.isErrorCommand = true;
                    return;
                }

                var dirFiles = Directory.GetFiles(addonDir);
                string files = string.Join("|", dirFiles);
                if (!files.Contains(commandFile + ".x"))
                {
                    _commandCheck = true;
                    return;
                }
                foreach (var file in dirFiles)
                {
                    var fileInfo = new FileInfo(file);
                    if (fileInfo.Name.Contains(commandFile + ".x"))
                    {

                        string fileName = FileSystem.SanitizePath(fileInfo.FullName, _currentLocation);
                        if (!File.Exists(fileName))
                        {
                            FileSystem.WarningWriteLine($"File {fileName} does not exist!");
                            GlobalVariables.isErrorCommand = true;
                            return;
                        }
                        _codePath = fileName;
                        _codeToRun = File.ReadAllText(fileName);
                    }
                }
            }
            catch (Exception e)
            {
                FileSystem.ErrorWriteLine(e.Message);
                GlobalVariables.isErrorCommand = true;
            }
        }
    }
}
