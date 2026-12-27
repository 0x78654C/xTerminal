using System;
using System.IO;
using System.Runtime.Versioning;

namespace Core
{
    [SupportedOSPlatform("windows")]
    public class FileDirManager
    {
        /// <summary>
        /// Copy directories.
        /// </summary>
        /// <param name="sourceDir"></param>
        /// <param name="destinationDir"></param>
        /// <param name="recursive"></param>
        public static void CopyDirectory(string sourceDir, string destinationDir, bool recursive)
        {
            var dir = new DirectoryInfo(sourceDir);

            if (!dir.Exists)
            {
                FileSystem.WarningWriteLine($"Source directory not found: {dir.FullName}");
                return;
            }
            DirectoryInfo[] dirs = dir.GetDirectories();

            Directory.CreateDirectory(destinationDir);

            foreach (FileInfo file in dir.GetFiles())
            {
                string targetFilePath = Path.Combine(destinationDir, file.Name);
                file.CopyTo(targetFilePath);
            }

            if (recursive)
            {
                foreach (DirectoryInfo subDir in dirs)
                {
                    string newDestinationDir = Path.Combine(destinationDir, subDir.Name);
                    CopyDirectory(subDir.FullName, newDestinationDir, true);
                }
            }
        }


        /// <summary>
        /// Recursive directory delete with file atribute set.
        /// </summary>
        /// <param name="directory"></param>
        public static void RecursiveDeleteDir(DirectoryInfo directory)
        {
            if (!directory.Exists)
            {
                FileSystem.WarningWriteLine($"Directory '{directory}' does not exist!");
                return;
            }

            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                directory.Delete(false);
                return;
            }

            foreach (var dir in directory.EnumerateDirectories())
            {
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                    dir.Delete(false);
                else
                    RecursiveDeleteDir(dir);
            }
            var files = directory.GetFiles();
            foreach (var file in files)
            {
                file.IsReadOnly = false;
                file.Delete();
            }
            directory.Delete();
        }

        /// <summary>
        /// Extracting exact directory name with correct letter case from the file system.
        /// </summary>
        /// <param name="dir"></param>
        /// <returns></returns>
        public static string GetExactDirectoryName(DirectoryInfo dir)
        {
            if (dir.Parent == null)
                return dir.FullName; // root, like C:\

            string parentPath = GetExactDirectoryName(dir.Parent);

            foreach (var subDir in dir.Parent.GetDirectories())
            {
                if (string.Equals(subDir.Name, dir.Name, StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(parentPath, subDir.Name);
            }

            return dir.FullName;
        }
    }
}
