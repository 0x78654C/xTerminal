/*
      Description: xTerminal uninstaller

      This app is distributed under the MIT License.
      Copyright © 2022 - 2026 x_coding. All rights reserved.

      THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
      IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
      FITNESS FOR A PARTICULAR PURPOSE AND NON INFRINGEMENT. IN NO EVENT SHALL THE
      AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
      LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
      OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
      SOFTWARE.
*/

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
namespace xUninstaller
{
    [SupportedOSPlatform("windows")]
    internal class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int MessageBox(IntPtr hWnd, String text, String caption, uint type);


        private static string s_installPath = $@"{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}\Programs\xTerminal";
        private static string s_profilePath = $@"{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}\xTerminal\Error\";
        private static string s_desktopFolder = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        private static string s_shortcuDesktop = Path.Combine(s_desktopFolder, "xTerminal.lnk");
        private static string s_shortcutStartMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", $"xTerminal.lnk");


        static void Main(string[] args)
        {
            try
            {
                var result = MessageBox(IntPtr.Zero, "Do you want to uninstall xTerminal?", "xTerminal-Uninstaller", 0x00000004 | 0x00000020);
                if (result == 6)
                {
                    // Kill xTerminal process.
                    var processKiller = new ProcessManager();
                    processKiller.KillProcess("xTerminal");

                    // Delete directory
                    if (Directory.Exists(s_installPath))
                        Directory.Delete(s_installPath, true);

                    // Delete shortcut from desktop.
                    if (File.Exists(s_shortcuDesktop))
                        File.Delete(s_shortcuDesktop);

                    // Delete shortcut from start menu.
                    if (File.Exists(s_shortcutStartMenu))
                        File.Delete(s_shortcutStartMenu);

                    // Delete from registry. (remove from installed apps)
                    const string uninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
                    RegistryManagement.regKey_Delete(uninstallRegPath, "xTerminal");

                    // Delete xTerminal user data and uninstaller.
                    var ask = MessageBox(IntPtr.Zero, "Do you want to keep xTerminal user data?", "xTerminal-Uninstaller", 0x00000004 | 0x00000020);
                    if (ask != 6)
                    {
                        RegistryManagement.regKey_Delete("", "xTerminal", true);
                        processKiller.Delete(s_profilePath);
                    }
                    MessageBox(IntPtr.Zero, "xTerminal was uninstalled!", "xTerminal-Uninstaller", 0x00000000 | 0x00000030);
                }
            }
            catch (Exception ex)
            {
                // Error message display.
                MessageBox(IntPtr.Zero, $"Error: {ex.Message}.\nCheck log in: {s_profilePath}", "xTerminal-Uninstaller", 0x00000016);

                // Error store in log file.
                var date = DateTime.Now.ToString("ddMMyyyy_HHmm");
                var pathLogErr = $"{s_profilePath}\\{date}_errLog.log";
                File.AppendAllText(pathLogErr, $"\n\n{date}:\n{ex.Message}");
            }
        }
    }
}
